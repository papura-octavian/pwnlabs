namespace Pwnlabs.Application.Labs;

/// <summary>
/// Students who look for a rival. Their page asks again every few seconds; who stops asking is no
/// longer waiting. Lives in memory, like <see cref="LabStartGate"/>.
/// </summary>
public class DuelQueue
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);
    private readonly Dictionary<Guid, (Guid SessionId, Guid RoomId, DateTime Seen)> _waiting = [];

    /// <summary>Returns a waiting classmate and takes them out of the queue. When there is none, the student waits.</summary>
    public Guid? Match(Guid sessionId, Guid roomId, Guid studentId, DateTime now)
    {
        lock (_waiting)
        {
            foreach (var (id, place) in _waiting.ToList())
            {
                if (now - place.Seen > Patience) _waiting.Remove(id);
            }

            foreach (var (id, place) in _waiting)
            {
                if (id == studentId || place.SessionId != sessionId || place.RoomId != roomId) continue;
                _waiting.Remove(id);
                _waiting.Remove(studentId);
                return id;
            }

            _waiting[studentId] = (sessionId, roomId, now);
            return null;
        }
    }

    public void Leave(Guid studentId)
    {
        lock (_waiting) _waiting.Remove(studentId);
    }
}
