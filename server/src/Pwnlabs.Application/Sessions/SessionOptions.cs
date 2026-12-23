namespace Pwnlabs.Application.Sessions;

public class SessionOptions
{
    // A student who did nothing for this long is shown as inactive to the teacher.
    public int IdleMinutes { get; set; } = 20;
    public int MaxDurationMinutes { get; set; } = 480;
}
