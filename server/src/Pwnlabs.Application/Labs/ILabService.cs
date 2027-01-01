using Pwnlabs.Application.Labs.Dtos;
using Pwnlabs.Domain.Entities;

namespace Pwnlabs.Application.Labs;

public interface ILabService
{
    Task<LabResponse> StartAsync(Guid userId, string roomSlug, Guid? sessionId = null);

    /// <summary>Starts a duel with a classmate who is waiting for one. Null: nobody is, so the student waits now.</summary>
    Task<LabResponse?> JoinDuelAsync(Guid studentId, string roomSlug, Guid sessionId);
    void LeaveDuelQueue(Guid studentId);
    Task<List<LabResponse>> GetMyLabsAsync(Guid userId);
    Task StopAsync(Guid userId, Guid labId);

    /// <summary>The user adds time to their own lab, within the limits of <see cref="LabOptions"/>.</summary>
    Task<LabResponse> ExtendAsync(Guid userId, Guid labId);

    /// <summary>Stops all the labs of a session. Students are shut out at once; the containers are
    /// removed after this returns, because Docker needs about half a second for each lab.</summary>
    Task StopManyAsync(IReadOnlyList<LabInstance> labs);

    /// <summary>Passes a line to the rooms that keep a clock of their own, by container id. A room that
    /// cannot be reached is logged: the session itself has already changed.</summary>
    Task TellRoomsAsync(IReadOnlyDictionary<string, string> lines);

    /// <summary>Stops every running lab and the desktop of the user, for example before the account is deleted.</summary>
    Task StopAllAsync(Guid userId);
    Task<int> ExpireLabsAsync();
    Task ReconcileAsync();
    Task<SubmitFlagResponse> SubmitFlagAsync(Guid userId, Guid labId, string flag);
    Task<List<string>> GetMySolvedRoomsAsync(Guid userId);
    Task<RoomProgressResponse> GetMyRoomProgressAsync(Guid userId, string roomSlug);
}
