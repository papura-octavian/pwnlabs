namespace Pwnlabs.Application.Desktops;

/// <summary>Which students have their screen open right now. A teacher who watches does not keep a desktop running.</summary>
public class DesktopScreens
{
    private readonly Dictionary<Guid, State> _screens = [];

    // Held while the free places are counted and one is taken.
    public SemaphoreSlim Places { get; } = new(1, 1);

    public IDisposable Open(Guid desktopId)
    {
        lock (_screens)
        {
            if (!_screens.TryGetValue(desktopId, out var state)) _screens[desktopId] = state = new State();
            state.Working++;
        }

        return new Visit(() =>
        {
            lock (_screens)
            {
                if (!_screens.TryGetValue(desktopId, out var state)) return;
                state.Working--;
                state.LastSeen = DateTime.UtcNow;
            }
        });
    }

    /// <summary>True when the student's screen has been closed for this long.</summary>
    public bool IsIdle(Guid desktopId, DateTime startedAt, TimeSpan limit)
    {
        lock (_screens)
        {
            _screens.TryGetValue(desktopId, out var state);
            var since = state is null || state.LastSeen < startedAt ? startedAt : state.LastSeen;
            return state is not { Working: > 0 } && DateTime.UtcNow - since > limit;
        }
    }

    public void Forget(Guid desktopId)
    {
        lock (_screens) _screens.Remove(desktopId);
    }

    private sealed class State
    {
        public int Working;
        public DateTime LastSeen;
    }

    private sealed class Visit(Action leave) : IDisposable
    {
        private Action? _leave = leave;
        public void Dispose() => Interlocked.Exchange(ref _leave, null)?.Invoke();
    }
}
