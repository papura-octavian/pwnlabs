using System.Security.Cryptography;
using System.Text;
using Pwnlabs.Application.Abstractions;

namespace Pwnlabs.Infrastructure.Security;

public class FlagGenerator : IFlagGenerator
{
    public string Generate()
    {
        var secret = RandomNumberGenerator.GetHexString(32, lowercase: true);
        return $"pwnlabs{{{secret}}}";
    }

    public string Hash(string flag)
    {
        var bytes = Encoding.UTF8.GetBytes(flag);
        var hash = SHA256.HashData(bytes);
        return Convert.ToHexString(hash);
    }
}
