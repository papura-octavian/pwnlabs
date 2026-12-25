using System.Security.Cryptography.X509Certificates;
using Pwnlabs.Infrastructure.Security;

namespace Pwnlabs.Application.Tests.Security;

public sealed class SelfSignedCertificateTests : IDisposable
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;
    private readonly string _folder = Directory.CreateTempSubdirectory("pwnlabs-cert-").FullName;

    private string File => Path.Combine(_folder, "data", "certificate.pfx");

    [Fact]
    public void A_new_certificate_is_for_every_name_and_address_of_the_server()
    {
        using var certificate = SelfSignedCertificate.GetOrCreate(File, ["localhost", "192.168.0.10"], Now);

        Assert.True(certificate.HasPrivateKey);
        Assert.True(certificate.MatchesHostname("localhost"));
        Assert.True(certificate.MatchesHostname("192.168.0.10"));
        Assert.False(certificate.MatchesHostname("192.168.0.11"));
    }

    [Fact]
    public void The_same_certificate_is_used_after_a_restart()
    {
        using var first = SelfSignedCertificate.GetOrCreate(File, ["localhost"], Now);
        using var second = SelfSignedCertificate.GetOrCreate(File, ["localhost"], Now.AddDays(300));

        Assert.Equal(first.Thumbprint, second.Thumbprint);
    }

    [Fact]
    public void A_server_with_a_new_address_gets_a_new_certificate()
    {
        using var first = SelfSignedCertificate.GetOrCreate(File, ["localhost", "192.168.0.10"], Now);
        using var second = SelfSignedCertificate.GetOrCreate(File, ["localhost", "192.168.0.11"], Now);

        Assert.NotEqual(first.Thumbprint, second.Thumbprint);
        Assert.True(second.MatchesHostname("192.168.0.11"));
    }

    [Fact]
    public void A_certificate_about_to_expire_is_replaced()
    {
        using var first = SelfSignedCertificate.GetOrCreate(File, ["localhost"], Now.AddDays(-790));
        using var second = SelfSignedCertificate.GetOrCreate(File, ["localhost"], Now);

        Assert.NotEqual(first.Thumbprint, second.Thumbprint);
    }

    [Fact]
    public void A_damaged_file_is_replaced()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(File)!);
        System.IO.File.WriteAllText(File, "not a certificate");

        using var certificate = SelfSignedCertificate.GetOrCreate(File, ["localhost"], Now);

        Assert.True(certificate.HasPrivateKey);
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);
}
