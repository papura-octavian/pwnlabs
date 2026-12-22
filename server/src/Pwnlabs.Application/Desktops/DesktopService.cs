using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Application.Common.Exceptions;
using Pwnlabs.Application.Sessions;
using Pwnlabs.Domain.Entities;
using Pwnlabs.Domain.Enums;

namespace Pwnlabs.Application.Desktops;

public record DesktopTarget(string Room, string Url);

/// <param name="IsWatched">The teacher has the screen open right now.</param>
/// <param name="Targets">The student's running labs and their addresses inside Kali.</param>
public record DesktopResponse(bool IsRunning, bool IsWatched, List<DesktopTarget> Targets);

public record DesktopScreen(Guid DesktopId, int Port);

public interface IDesktopService
{
    Task<DesktopResponse> GetAsync(Guid studentId, Guid sessionId);
    Task StartAsync(Guid studentId, Guid sessionId);
    Task StopAsync(Guid studentId);
    Task StopSessionAsync(Guid sessionId);
    Task<int> StopIdleAsync();
    Task ReconcileAsync();

    /// <summary>The student's own screen.</summary>
    Task<DesktopScreen> GetScreenAsync(Guid studentId);

    /// <summary>The screen of a student, only to watch. It is written in the student's log.</summary>
    Task<DesktopScreen> WatchAsync(Guid teacherId, Guid sessionId, Guid studentId);
    Task WatchersChangedAsync(Guid teacherId, Guid sessionId);

    /// <summary>Called when a lab starts, so a desktop that already runs can reach it.</summary>
    Task LinkLabAsync(LabInstance lab, Room room);
    Task UnlinkLabAsync(Guid labId);
}

public class DesktopService(
    IDesktopRepository desktops,
    IDesktopOrchestrator orchestrator,
    ISessionRepository sessions,
    ILabRepository labs,
    ISessionNotifier notifier,
    DesktopScreens screens,
    IOptions<DesktopOptions> options,
    ILogger<DesktopService> logger) : IDesktopService
{
    public async Task<DesktopResponse> GetAsync(Guid studentId, Guid sessionId)
    {
        var desktop = await desktops.GetByUserAsync(studentId);
        if (desktop is null || desktop.SessionId != sessionId || desktop.ScreenPort == 0) return new DesktopResponse(false, false, []);

        var running = await labs.GetActiveByUserAsync(studentId);
        return new DesktopResponse(true, screens.IsWatched(desktop.Id),
            running.Select(l => new DesktopTarget(l.Room!.Title, $"http://{l.Room.Slug}")).ToList());
    }

    public async Task StartAsync(Guid studentId, Guid sessionId)
    {
        var session = await sessions.GetForStudentAsync(studentId, sessionId) ?? throw new NotFoundException("Session not found.");
        SessionRules.EnsureCanWork(session, studentId, DateTime.UtcNow);
        if (!session.HasDesktop) throw new ConflictException("Your teacher did not turn on Kali for this session.");

        Desktop desktop;
        await screens.Places.WaitAsync();
        try
        {
            var existing = await desktops.GetByUserAsync(studentId);
            if (existing?.SessionId == sessionId) return;
            if (existing is not null) await StopManyAsync([existing]);

            if (await desktops.CountAsync() >= options.Value.Max)
            {
                throw new ConflictException($"All {options.Value.Max} desktops of this server are in use. Use your own tools, or try again later.");
            }

            // Saved before the container starts: this is what holds the place.
            desktop = new Desktop { UserId = studentId, SessionId = sessionId };
            desktops.Add(desktop);
            await desktops.SaveChangesAsync();
        }
        finally
        {
            screens.Places.Release();
        }

        try
        {
            var started = await orchestrator.StartAsync(desktop.Id);
            desktop.ScreenPort = started.ScreenPort;
            desktop.WatchPort = started.WatchPort;
            sessions.AddEvent(new SessionEvent { SessionId = sessionId, StudentId = studentId, Type = SessionEventType.DesktopStarted });
            await desktops.SaveChangesAsync();
        }
        catch
        {
            await StopManyAsync([desktop]);
            throw;
        }

        foreach (var lab in await labs.GetActiveByUserAsync(studentId)) await LinkAsync(desktop, lab, lab.Room!);
        await notifier.ChangedAsync(session);
    }

    public async Task StopAsync(Guid studentId)
    {
        if (await desktops.GetByUserAsync(studentId) is { } desktop) await StopManyAsync([desktop]);
    }

    public async Task StopSessionAsync(Guid sessionId) => await StopManyAsync(await desktops.GetAllAsync(sessionId));

    public async Task<int> StopIdleAsync()
    {
        var limit = TimeSpan.FromMinutes(options.Value.IdleMinutes);
        var idle = (await desktops.GetAllAsync()).Where(d => screens.IsIdle(d.Id, d.CreatedAt, limit)).ToList();
        await StopManyAsync(idle);
        return idle.Count;
    }

    public async Task ReconcileAsync()
    {
        var known = await desktops.GetAllAsync();
        var running = await orchestrator.GetRunningAsync();

        foreach (var id in running.Except(known.Where(d => d.ScreenPort != 0).Select(d => d.Id))) await orchestrator.StopAsync(id);
        foreach (var desktop in known.Where(d => d.ScreenPort == 0 || !running.Contains(d.Id))) desktops.Remove(desktop);
        await desktops.SaveChangesAsync();
    }

    public async Task<DesktopScreen> GetScreenAsync(Guid studentId)
    {
        var desktop = await desktops.GetByUserAsync(studentId);
        return desktop is { ScreenPort: > 0 } ? new DesktopScreen(desktop.Id, desktop.ScreenPort) : throw new NotFoundException("Kali is not running.");
    }

    public async Task<DesktopScreen> WatchAsync(Guid teacherId, Guid sessionId, Guid studentId)
    {
        var session = await sessions.GetAsync(teacherId, sessionId) ?? throw new NotFoundException("Session not found.");
        if (session.Group!.Students.All(s => s.Id != studentId)) throw new NotFoundException("Student not found.");

        var desktop = await desktops.GetByUserAsync(studentId);
        if (desktop is not { WatchPort: > 0 } || desktop.SessionId != sessionId) throw new NotFoundException("Kali is not running.");

        sessions.AddEvent(new SessionEvent { SessionId = sessionId, StudentId = studentId, Type = SessionEventType.ScreenWatched });
        await sessions.SaveChangesAsync();
        return new DesktopScreen(desktop.Id, desktop.WatchPort);
    }

    public async Task WatchersChangedAsync(Guid teacherId, Guid sessionId)
    {
        if (await sessions.GetAsync(teacherId, sessionId) is { } session) await notifier.ChangedAsync(session);
    }

    public async Task LinkLabAsync(LabInstance lab, Room room)
    {
        if (await desktops.GetByUserAsync(lab.UserId) is { ScreenPort: > 0 } desktop) await LinkAsync(desktop, lab, room);
    }

    public Task UnlinkLabAsync(Guid labId) => orchestrator.UnlinkAsync(labId);

    // A lab that Kali cannot reach is still a working lab, so this never stops it from starting.
    private async Task LinkAsync(Desktop desktop, LabInstance lab, Room room)
    {
        try
        {
            await orchestrator.LinkAsync(desktop.Id, lab, room.Slug, room.ContainerPort);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Desktop {DesktopId} could not be connected to lab {LabId}", desktop.Id, lab.Id);
        }
    }

    // The places are free at once; Docker removes the containers after that.
    private async Task StopManyAsync(IReadOnlyList<Desktop> list)
    {
        if (list.Count == 0) return;
        foreach (var desktop in list)
        {
            desktops.Remove(desktop);
            screens.Forget(desktop.Id);
        }

        await desktops.SaveChangesAsync();
        foreach (var id in list.Select(d => d.Id).ToList()) _ = RemoveAsync(id);
    }

    private async Task RemoveAsync(Guid desktopId)
    {
        for (var attempt = 1; attempt <= 3; attempt++)
        {
            try
            {
                await orchestrator.StopAsync(desktopId);
                return;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Could not stop desktop {DesktopId}, attempt {Attempt}", desktopId, attempt);
                await Task.Delay(TimeSpan.FromSeconds(2 * attempt));
            }
        }
    }
}
