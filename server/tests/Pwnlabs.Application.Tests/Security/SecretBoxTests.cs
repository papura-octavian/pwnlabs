using Microsoft.Extensions.Options;
using Pwnlabs.Infrastructure.Security;

namespace Pwnlabs.Application.Tests.Security;

public class SecretBoxTests
{
    private readonly SecretBox _box = Of("a secret of this server that is long enough");

    [Fact]
    public void Locked_OpensOnlyHereAndForTheSamePurpose()
    {
        var locked = _box.Lock("my key", "key");
        Assert.DoesNotContain("my key", locked);
        Assert.NotEqual(locked, _box.Lock("my key", "key"));
        Assert.Equal("my key", _box.Open(locked, "key"));
        Assert.Null(_box.Open(locked, "lab"));
        Assert.Null(Of("the secret of another server, also long").Open(locked, "key"));
    }

    [Fact]
    public void Changed_DoesNotOpen()
    {
        var locked = _box.Lock("my key", "key");
        Assert.Null(_box.Open((locked[0] == 'A' ? 'B' : 'A') + locked[1..], "key"));
        foreach (var broken in new[] { "", "abc", "not base64!", locked[..^4] }) Assert.Null(_box.Open(broken, "key"));
    }

    private static SecretBox Of(string secret) => new(Options.Create(new JwtOptions { Key = secret }));
}
