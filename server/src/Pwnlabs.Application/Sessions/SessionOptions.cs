namespace Pwnlabs.Application.Sessions;

public class SessionOptions
{
    // A student who did nothing for this long is shown as inactive to the teacher.
    public int IdleMinutes { get; set; } = 20;

    // The longest session a teacher can make; 0 means any length.
    public int MaxDurationMinutes { get; set; }
}
