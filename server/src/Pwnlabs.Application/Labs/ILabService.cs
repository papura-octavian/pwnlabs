using Pwnlabs.Application.Labs.Dtos;

namespace Pwnlabs.Application.Labs;

public interface ILabService
{
    Task<LabResponse> StartAsync(Guid userId, string roomSlug, Guid? sessionId = null);
    Task<List<LabResponse>> GetMyLabsAsync(Guid userId);
    Task StopAsync(Guid userId, Guid labId);

    /// <summary>Stops every running lab of the user, for example before the account is deleted.</summary>
    Task StopAllAsync(Guid userId);
    Task<int> ExpireLabsAsync();
    Task ReconcileAsync();
    Task<SubmitFlagResponse> SubmitFlagAsync(Guid userId, Guid labId, string flag);
    Task<List<string>> GetMySolvedRoomsAsync(Guid userId);
    Task<RoomProgressResponse> GetMyRoomProgressAsync(Guid userId, string roomSlug);
}
