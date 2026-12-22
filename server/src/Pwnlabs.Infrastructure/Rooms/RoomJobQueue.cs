using System.Threading.Channels;
using Pwnlabs.Application.Rooms.Teacher;

namespace Pwnlabs.Infrastructure.Rooms;

public class RoomJobQueue : IRoomJobQueue
{
    private readonly Channel<RoomJob> _jobs = Channel.CreateUnbounded<RoomJob>();

    public void Add(RoomJob job) => _jobs.Writer.TryWrite(job);
    public IAsyncEnumerable<RoomJob> ReadAllAsync(CancellationToken ct) => _jobs.Reader.ReadAllAsync(ct);
}
