using System.Net;
using Pwnlabs.Application.Ai;
using Pwnlabs.Application.Common.Exceptions;
using Pwnlabs.Infrastructure.Ai;

namespace Pwnlabs.Application.Tests.Ai;

public class AiAddressTests
{
    [Theory]
    [InlineData(" https://api.company.example/v1/ ", "https://api.company.example/v1")]
    [InlineData("https://API.company.example/v1/chat/completions", "https://api.company.example/v1")]
    [InlineData("https://api.company.example:8443/v1?key=1#x", "https://api.company.example:8443/v1")]
    public void Company_KeepsOnlyTheAddress(string typed, string address) => Assert.Equal(address, AiAddress.ForCompany(typed));

    [Theory]
    [InlineData("http://api.company.example/v1")]
    [InlineData("api.company.example/v1")]
    [InlineData("https://me:secret@api.company.example")]
    [InlineData("file:///c:/x")]
    [InlineData("")]
    public void Company_OnlyHttps(string typed) => Assert.Throws<ConflictException>(() => AiAddress.ForCompany(typed));

    [Fact]
    public void Computer_CanBeWithoutHttps()
    {
        Assert.Equal("http://big-pc:11434", AiAddress.ForComputer("http://big-pc:11434/"));
        Assert.Throws<ConflictException>(() => AiAddress.ForComputer("big-pc:11434"));
    }

    [Theory]
    [InlineData("8.8.8.8", true)]
    [InlineData("2606:4700::1111", true)]
    [InlineData("127.0.0.1", false)]
    [InlineData("10.1.2.3", false)]
    [InlineData("172.31.0.1", false)]
    [InlineData("172.32.0.1", true)]
    [InlineData("192.168.1.1", false)]
    [InlineData("169.254.169.254", false)]
    [InlineData("100.100.1.1", false)]
    [InlineData("0.0.0.0", false)]
    [InlineData("224.0.0.1", false)]
    [InlineData("255.255.255.255", false)]
    [InlineData("::1", false)]
    [InlineData("::", false)]
    [InlineData("::ffff:192.168.1.1", false)]
    [InlineData("::ffff:8.8.8.8", true)]
    [InlineData("64:ff9b::a00:1", false)]
    [InlineData("2002:a00:1::", false)]
    [InlineData("fe80::1", false)]
    [InlineData("fd00::1", false)]
    public void Internet_IsNotTheNetworkOfTheServer(string address, bool internet) => Assert.Equal(internet, InternetAddress.Is(IPAddress.Parse(address)));
}
