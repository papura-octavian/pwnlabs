using Microsoft.Extensions.Options;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Application.Ai;
using Pwnlabs.Application.Common.Exceptions;
using Pwnlabs.Application.Desktops;
using Pwnlabs.Application.Labs;
using Pwnlabs.Application.Server;
using Pwnlabs.Domain.Entities;

namespace Pwnlabs.Application.Sessions;

public enum ServerLimit { Memory, Labs, Desktops }

/// <summary>Can this server carry the session now? Only a warning: the teacher can open it anyway.</summary>
/// <param name="Fits">How many of the students can work at the same time.</param>
/// <param name="NeededMb">What the whole class needs, with Kali for every student when it is on.</param>
/// <param name="MemoryMb">What all the labs of the server may use.</param>
/// <param name="Limit">What stops the others: Memory, Labs or Desktops. Null when everybody fits.</param>
/// <param name="LimitCount">For labs and desktops: how many the server allows at the same time.</param>
/// <param name="FitsWithoutKali">Everybody fits once Kali is turned off.</param>
/// <param name="Worst">What NeededMb is made of.</param>
/// <param name="Others">Null when no other class works now.</param>
/// <param name="Ai">Null when no room of the session has an AI in it.</param>
public record ServerCheck(int StudentCount, bool HasDesktop, int Fits, long NeededMb, long MemoryMb, string? Limit, int LimitCount,
    bool FitsWithoutKali, WorstCase Worst, OtherClasses? Others, List<string> MissingRooms, SessionAi? Ai);

/// <summary>Every student keeps as many labs open as they may, in the heaviest rooms, and Kali next to them.</summary>
/// <param name="Rooms">The titles of those rooms, the heaviest first.</param>
public record WorstCase(List<string> Rooms, long LabsMb, long DesktopsMb);

/// <summary>Whose classes they are is not said: a teacher does not see the groups of another one.</summary>
/// <param name="FitsAfter">When enough of them are over for this whole class to fit; null when that does not help or is not needed.</param>
public record OtherClasses(int Count, long NeededMb, DateTime? FitsAfter);

/// <param name="HasOllama">False when Ollama, which runs the models, does not answer.</param>
/// <param name="NeededMb">The graphics memory all the models need together, about.</param>
/// <param name="CardMb">Null without a graphics card that is known.</param>
/// <param name="IsElsewhere">Another computer runs the models, so nothing is known about its graphics card.</param>
/// <param name="Key">The rooms that answer through the API key of the teacher; null when none does. They are not in Models.</param>
public record SessionAi(bool HasOllama, List<SessionModel> Models, long NeededMb, long? CardMb, bool IsElsewhere = false, SessionAiKey? Key = null);

/// <param name="Works">False when the key was removed or cannot be read any more.</param>
/// <param name="Rooms">Their titles.</param>
/// <param name="AnswersEach">The most AI answers one student gets in this session.</param>
public record SessionAiKey(bool Works, List<string> Models, List<string> Rooms, int AnswersEach);

/// <param name="Rooms">The rooms of this session that use it; none when only another class does.</param>
public record SessionModel(string Name, bool IsHere, long? NeededMb, List<string> Rooms);

public interface ISessionCheckService
{
    Task<ServerCheck> CheckAsync(Guid teacherId, Guid sessionId, CancellationToken ct);

    /// <summary>The AI models of rooms that are not in a session yet. Null when none of them has an AI in it.</summary>
    Task<SessionAi?> CheckAiAsync(Guid teacherId, IReadOnlyList<string> slugs, CancellationToken ct);
}

/// <summary>
/// Compares what a class needs with what the server has left. An open session counts with its whole class, also before
/// its students start their labs: they will.
/// </summary>
public class SessionCheckService(
    ISessionRepository sessions,
    IRoomRepository rooms,
    ILabOrchestrator orchestrator,
    IServerCapacity capacity,
    IServerHardware hardware,
    IAiModels models,
    IAiRepository keys,
    ISecretBox box,
    IOptions<LabOptions> labOptions,
    IOptions<DesktopOptions> desktopOptions) : ISessionCheckService
{
    private readonly LabOptions _labs = labOptions.Value;
    private readonly DesktopOptions _desktops = desktopOptions.Value;

    /// <param name="Rooms">The rooms one student has open in the worst case.</param>
    /// <param name="StudentMb">One student in all of them, without Kali.</param>
    private record Class(int Students, List<string> Rooms, long StudentMb, bool HasDesktop, DateTime? EndsAt)
    {
        public int LabsEach => Math.Max(1, Rooms.Count);
    }

    private record Left(long MemoryMb, int Labs, int Desktops);

    public async Task<ServerCheck> CheckAsync(Guid teacherId, Guid sessionId, CancellationToken ct)
    {
        var session = await sessions.GetAsync(teacherId, sessionId) ?? throw new NotFoundException("Session not found.");
        var limits = await capacity.GetLimitsAsync();
        var openSessions = await sessions.GetOthersAtWorkAsync(session.Id);

        var mine = ToClass(session, limits.LabsEach);
        var others = openSessions.Select(s => ToClass(s, limits.LabsEach)).OrderBy(c => c.EndsAt).ToList();
        var (fits, limit) = Fit(mine, LeftBy(others, limits));
        var all = fits >= mine.Students;

        return new ServerCheck(mine.Students, mine.HasDesktop, fits, mine.Students * EachOf(mine), limits.MemoryMb,
            all ? null : limit.ToString(), all ? 0 : limit switch { ServerLimit.Labs => limits.LabLimit, ServerLimit.Desktops => limits.DesktopLimit, _ => 0 },
            !all && mine.HasDesktop && FitsAll(mine with { HasDesktop = false }, others, limits),
            new WorstCase(mine.Rooms, mine.Students * mine.StudentMb, mine.HasDesktop ? (long)mine.Students * _desktops.UsualMemoryMb : 0),
            others.Count == 0 ? null : new OtherClasses(others.Count, others.Sum(c => TakenBy(c, limits)), all ? null : FitsAfter(mine, others, limits)),
            await GetMissingAsync(session), await GetAiAsync(teacherId, session.Rooms.Select(r => r.Room!), openSessions, session.AiAnswersEach, ct));
    }

    public async Task<SessionAi?> CheckAiAsync(Guid teacherId, IReadOnlyList<string> slugs, CancellationToken ct)
    {
        var wanted = slugs.ToHashSet();
        var chosen = (await rooms.GetPublishedAsync(teacherId)).Where(r => r.UsesAi && wanted.Contains(r.Slug));
        return await GetAiAsync(teacherId, chosen, [], null, ct);
    }

    private Class ToClass(Session session, int labsEach)
    {
        var open = session.Rooms.Select(r => r.Room!).OrderByDescending(_labs.UsualStudentMemoryMb).Take(labsEach).ToList();
        return new Class(session.Group!.Students.Count, open.Select(r => r.Title).ToList(),
            open.Count == 0 ? _labs.MemoryLimitMb : open.Sum(r => (long)_labs.UsualStudentMemoryMb(r)), session.HasDesktop, SessionRules.LastEnd(session));
    }

    // No more desktops than the server starts.
    private long EachOf(Class c) => c.StudentMb + (c.HasDesktop ? _desktops.UsualMemoryMb : 0);

    // A class at work never has more desktops than the server allows, also when more students would need one.
    private long TakenBy(Class c, ServerLimits limits) =>
        c.Students * c.StudentMb + (c.HasDesktop ? (long)Math.Min(c.Students, limits.DesktopLimit) * _desktops.UsualMemoryMb : 0);

    private Left LeftBy(IReadOnlyCollection<Class> others, ServerLimits limits) => new(
        Math.Max(0, limits.MemoryMb - others.Sum(c => TakenBy(c, limits))),
        Math.Max(0, limits.LabLimit - others.Sum(c => c.Students * c.LabsEach)),
        Math.Max(0, limits.DesktopLimit - others.Where(c => c.HasDesktop).Sum(c => c.Students)));

    private (int Students, ServerLimit Limit) Fit(Class mine, Left left)
    {
        var each = Math.Max(1, EachOf(mine));
        var most = new List<(long Students, ServerLimit Limit)> { (left.MemoryMb / each, ServerLimit.Memory), (left.Labs / mine.LabsEach, ServerLimit.Labs) };
        if (mine.HasDesktop) most.Add((left.Desktops, ServerLimit.Desktops));

        var tightest = most.MinBy(m => m.Students);
        return ((int)Math.Min(mine.Students, tightest.Students), tightest.Limit);
    }

    private bool FitsAll(Class mine, IReadOnlyCollection<Class> others, ServerLimits limits) => Fit(mine, LeftBy(others, limits)).Students >= mine.Students;

    private DateTime? FitsAfter(Class mine, List<Class> others, ServerLimits limits)
    {
        for (var over = 1; over <= others.Count; over++)
        {
            if (FitsAll(mine, others.Skip(over).ToList(), limits)) return others[over - 1].EndsAt;
        }

        return null;
    }

    private async Task<List<string>> GetMissingAsync(Session session)
    {
        var missing = new List<string>();
        foreach (var room in session.Rooms.OrderBy(r => r.Order).Select(r => r.Room!))
        {
            foreach (var image in room.Companions.Select(c => c.Image).Append(room.Image).Append(_labs.GatewayImage))
            {
                if (await orchestrator.ImageExistsAsync(image)) continue;
                missing.Add(room.Title);
                break;
            }
        }

        if (session.HasDesktop && !await orchestrator.ImageExistsAsync(_desktops.Image)) missing.Add("Kali desktop");
        return missing;
    }

    private async Task<SessionAi?> GetAiAsync(Guid teacherId, IEnumerable<Room> chosen, List<Session> others, int? answersEach, CancellationToken ct)
    {
        var used = new List<(string Model, string? Room)>();
        var withKey = new List<(string Model, string Room)>();
        foreach (var room in chosen.Where(r => r.UsesAi))
        {
            var model = await ModelOfAsync(teacherId, room);
            if (model.WithKey) withKey.Add((model.Name, room.Title));
            else used.Add((model.Name, room.Title));
        }

        var key = withKey.Count == 0 ? null : await GetKeyAsync(teacherId, withKey, answersEach);
        if (used.Count == 0) return key is null ? null : new SessionAi(true, [], 0, null, Key: key);

        foreach (var session in others)
        {
            foreach (var room in session.Rooms.Select(r => r.Room!).Where(r => r.UsesAi))
            {
                if (await ModelOfAsync(session.Group!.TeacherId, room) is { WithKey: false } model) used.Add((model.Name, null));
            }
        }

        var installed = await models.GetAsync(ct);
        var elsewhere = await models.AreElsewhereAsync();
        var card = elsewhere ? null : (await hardware.GetAsync()).Card;
        var list = used.GroupBy(u => u.Model).Select(group =>
        {
            var here = installed?.FirstOrDefault(m => m.Is(group.Key));
            var sizeMb = here?.SizeMb ?? _labs.AiModels.FirstOrDefault(m => m.Name == group.Key)?.SizeMb;
            return new SessionModel(group.Key, here is not null, sizeMb is { } size && !elsewhere ? InstalledModel.NeededMb(size) : null,
                group.Select(u => u.Room).OfType<string>().Distinct().ToList());
        }).ToList();
        return new SessionAi(installed is not null, list, list.Sum(m => m.NeededMb ?? 0), card?.MemoryMb, elsewhere, key);
    }

    private async Task<SessionAiKey> GetKeyAsync(Guid teacherId, List<(string Model, string Room)> withKey, int? answersEach)
    {
        var key = await keys.GetKeyAsync(teacherId);
        return new SessionAiKey(key is not null && box.Open(key.LockedKey, AiSecrets.Key) is not null, withKey.Select(r => r.Model).Distinct().ToList(),
            withKey.Select(r => r.Room).ToList(), answersEach ?? key?.AnswersEach ?? TeacherAiKey.UsualAnswers);
    }

    private async Task<ChosenModel> ModelOfAsync(Guid teacherId, Room room) =>
        await rooms.GetChosenModelAsync(teacherId, room) ?? new ChosenModel(_labs.AiModelOf(room));
}
