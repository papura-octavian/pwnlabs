namespace Pwnlabs.Application.Auth;

public class SignInOptions
{
    // Tabs of one browser share the cookie. For this long after one of them exchanged it, the others may still use
    // the old one. After that, an old cookie means that somebody copied it.
    public int SharedCookieSeconds { get; set; } = 10;
}
