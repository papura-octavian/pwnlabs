namespace Pwnlabs.Application.Labs;

/// <summary>
/// Keeps the lab limits true when many labs start at once. A lab is saved only after its container
/// runs, which takes seconds, so counting saved labs alone lets a whole class through the limit.
/// The limits are checked one request at a time and count the labs that are still starting;
/// the containers themselves start in parallel. Lives in memory: the platform is one API process.
/// </summary>
public class LabStartGate
{
    private readonly SemaphoreSlim _turn = new(1, 1);
    private readonly HashSet<LabReservation> _starting = [];

    /// <summary>Waits for the turn to check the limits. Dispose the result to let the next one in.</summary>
    public async Task<IDisposable> EnterAsync()
    {
        await _turn.WaitAsync();
        return new Turn(_turn);
    }

    public int CountStarting()
    {
        lock (_starting) return _starting.Count;
    }

    public int CountStarting(Guid userId)
    {
        lock (_starting) return _starting.Count(r => r.UserId == userId);
    }

    public bool IsStarting(Guid userId, Guid roomId)
    {
        lock (_starting) return _starting.Any(r => r.UserId == userId && r.RoomId == roomId);
    }

    /// <summary>Holds a place until the lab is saved or failed to start; then dispose it.</summary>
    public IDisposable Reserve(Guid userId, Guid roomId)
    {
        var reservation = new LabReservation(this, userId, roomId);
        lock (_starting) _starting.Add(reservation);
        return reservation;
    }

    private void Release(LabReservation reservation)
    {
        lock (_starting) _starting.Remove(reservation);
    }

    private sealed class Turn(SemaphoreSlim turn) : IDisposable
    {
        public void Dispose() => turn.Release();
    }

    // A class, not a record: two reservations of the same user must stay two entries.
    private sealed class LabReservation(LabStartGate gate, Guid userId, Guid roomId) : IDisposable
    {
        public Guid UserId => userId;
        public Guid RoomId => roomId;
        public void Dispose() => gate.Release(this);
    }
}
