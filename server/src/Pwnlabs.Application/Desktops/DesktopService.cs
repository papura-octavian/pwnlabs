using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Application.Common.Exceptions;
using Pwnlabs.Application.Server;
using Pwnlabs.Application.Sessions;
using Pwnlabs.Domain.Entities;
using Pwnlabs.Domain.Enums;

namespace Pwnlabs.Application.Desktops;

public record DesktopResponse(bool IsRunning);

/// <param name="IsOffered">False when this server has no Kali.</param>
public record OwnDesktopResponse(bool IsRunning, bool IsOffered);

public record DesktopScreen(Guid DesktopId, int Port);

public interface IDesktopService
{
    /// <summary>Does this server have Kali in the browser at all?</summary>
    Task<bool> IsOfferedAsync();

    /// <param name="sessionId">The session a student works in; null for a teacher who tries the rooms.</param>
    Task<DesktopResponse> GetAsync(Guid userId, Guid? sessionId);
    Task StartAsync(Guid userId, Guid? sessionId);
    Task StopAsync(Guid userId);
    Task StopSessionAsync(Guid sessionId);
    Task<int> StopIdleAsync();
    Task ReconcileAsync();

    /// <summary>The own screen of a student or teacher.</summary>
    Task<DesktopScreen> GetScreenAsync(Guid userId);

    /// <summary>The screen of a student, only to watch. It is written in the student's log.</summary>
    Task<DesktopScreen> WatchAsync(Guid teacherId, Guid sessionId, Guid studentId);

    /// <summary>Called when a lab starts, so a desktop that already runs can reach it.</summary>
    Task LinkLabAsync(LabInstance lab, Room room);
    Task UnlinkLabAsync(Guid labId);
}

public class DesktopService(
    IDesktopRepository desktops,
    IDesktopOrchestrator orchestrator,
    ILabOrchestrator images,
    ISessionRepository sessions,
    ILabRepository labs,
    ISessionNotifier notifier,
    DesktopScreens screens,
    IServerCapacity capacity,
    IOptions<DesktopOptions> options,
    ILogger<DesktopService> logger) : IDesktopService
{
    public async Task<bool> IsOfferedAsync() =>
        (await capacity.GetLimitsAsync()).DesktopLimit > 0 && await images.ImageExistsAsync(options.Value.Image);

    public async Task<DesktopResponse> GetAsync(Guid userId, Guid? sessionId)
    {
        var desktop = await desktops.GetByUserAsync(userId);
        return new DesktopResponse(desktop is { ScreenPort: > 0 } && desktop.SessionId == sessionId);
    }

    public async Task StartAsync(Guid userId, Guid? sessionId)
    {
        var session = sessionId is { } id ? await FindSessionAsync(userId, id) : null;
        if (session is null && !await IsOfferedAsync()) throw new ConflictException("This server has no Kali desktops.");

        Desktop desktop;
        await screens.Places.WaitAsync();
        try
        {
            if (await desktops.GetByUserAsync(userId) is { } existing)
            {
                if (existing.SessionId == sessionId) return;
                await StopManyAsync([existing]);
            }

            var limits = await capacity.GetLimitsAsync();
            var use = await capacity.GetUseAsync();
            if (use.Desktops >= limits.DesktopLimit)
            {
                throw new ConflictException($"All {limits.DesktopLimit} desktops of this server are in use. Use your own tools, or try again later.");
            }

            if (use.MemoryMb + options.Value.UsualMemoryMb > limits.MemoryMb)
            {
                throw new ConflictException("The server has no memory left for another desktop. Use your own tools, or try again later.");
            }

            // Saved before the container starts: this is what holds the place.
            desktop = new Desktop { UserId = userId, SessionId = sessionId };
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
            if (session is not null)
            {
                sessions.AddEvent(new SessionEvent { SessionId = session.Id, StudentId = userId, Type = SessionEventType.DesktopStarted });
            }

            await desktops.SaveChangesAsync();
        }
        catch
        {
            await StopManyAsync([desktop]);
            throw;
        }

        foreach (var lab in await labs.GetActiveByUserAsync(userId)) await LinkAsync(desktop, lab, lab.Room!);
        if (session is not null) await notifier.ChangedAsync(session);
    }

    private async Task<Session> FindSessionAsync(Guid studentId, Guid sessionId)
    {
        var session = await sessions.GetForStudentAsync(studentId, sessionId) ?? throw new NotFoundException("Session not found.");
        SessionRules.EnsureCanWork(session, studentId, DateTime.UtcNow);
        if (!session.HasDesktop) throw new ConflictException("Your teacher did not turn on Kali for this session.");
        return session;
    }

    public async Task StopAsync(Guid userId)
    {
        if (await desktops.GetByUserAsync(userId) is { } desktop) await StopManyAsync([desktop]);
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

    public async Task<DesktopScreen> GetScreenAsync(Guid userId)
    {
        var desktop = await desktops.GetByUserAsync(userId);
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
            await orchestrator.LinkAsync(desktop.Id, lab, room.Slug, room.ContainerPort, room.Ports);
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
