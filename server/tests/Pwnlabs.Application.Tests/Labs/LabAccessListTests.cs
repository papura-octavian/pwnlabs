using System.Net;
using Microsoft.Extensions.Options;
using Pwnlabs.Application.Labs;

namespace Pwnlabs.Application.Tests.Labs;

public class LabAccessListTests
{
    private readonly LabAccessList _sut = new(Options.Create(new LabOptions { LifetimeMinutes = 60 }));
    private readonly Guid _userId = Guid.NewGuid();

    // "localhost" is often ::1, while the address of a lab has 127.0.0.1.
    [Theory]
    [InlineData("::1", "127.0.0.1")]
    [InlineData("127.0.0.1", "::1")]
    [InlineData("::ffff:127.0.0.1", "127.0.0.1")]
    [InlineData("::ffff:192.168.0.10", "192.168.0.10")]
    public void SameMachine_IsAllowed(string signedInFrom, string opensFrom)
    {
        _sut.Remember(_userId, IPAddress.Parse(signedInFrom));
        Assert.True(_sut.IsAllowed(_userId, IPAddress.Parse(opensFrom)));
    }

    [Fact]
    public void AnotherMachine_IsRefused()
    {
        _sut.Remember(_userId, IPAddress.Parse("192.168.0.10"));
        Assert.False(_sut.IsAllowed(_userId, IPAddress.Parse("192.168.0.11")));
        Assert.False(_sut.IsAllowed(Guid.NewGuid(), IPAddress.Parse("192.168.0.10")));
    }
}
