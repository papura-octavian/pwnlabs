using Pwnlabs.Domain.Entities;

namespace Pwnlabs.Application.Abstractions;

public interface IRoomRepository
{
    Task<List<Room>> GetPublishedAsync();
    Task<Room?> GetPublishedBySlugAsync(string slug);

    /// <summary>Every room, published or not (used by the catalogue sync).</summary>
    Task<List<Room>> GetAllAsync();
    void Add(Room room);
    Task SaveChangesAsync();
}
