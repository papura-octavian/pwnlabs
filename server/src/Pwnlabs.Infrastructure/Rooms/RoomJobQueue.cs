using System.Threading.Channels;
using Pwnlabs.Application.Rooms.Teacher;

namespace Pwnlabs.Infrastructure.Rooms;

public class RoomJobQueue : IRoomJobQueue
{
    private readonly Channel<IRoomJob> _jobs = Channel.CreateUnbounded<IRoomJob>();

    public void Add(IRoomJob job) => _jobs.Writer.TryWrite(job);
    public IAsyncEnumerable<IRoomJob> ReadAllAsync(CancellationToken ct) => _jobs.Reader.ReadAllAsync(ct);
}
