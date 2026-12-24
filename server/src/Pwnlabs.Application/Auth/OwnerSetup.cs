using System.Security.Cryptography;
using System.Text;

namespace Pwnlabs.Application.Auth;

/// <summary>
/// The link that creates the owner of a new installation. It is only in memory: every start of pwnlabs makes another
/// one and shows it where pwnlabs was started, so only somebody who can see that place can use it.
/// </summary>
public class OwnerSetup
{
    public string Token { get; } = InvitationTokens.New();

    public bool Matches(string token) =>
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(token), Encoding.UTF8.GetBytes(Token));
}
