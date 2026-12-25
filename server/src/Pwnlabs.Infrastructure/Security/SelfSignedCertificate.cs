using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Pwnlabs.Infrastructure.Security;

/// <summary>
/// The HTTPS certificate of an installation that has none of its own. It is kept in a file, so a browser
/// that accepted it once is not asked again after a restart.
/// </summary>
public static class SelfSignedCertificate
{
    // Apple devices refuse certificates that are valid for more than 825 days.
    private static readonly TimeSpan Lifetime = TimeSpan.FromDays(800);
    private static readonly TimeSpan RenewBefore = TimeSpan.FromDays(30);

    /// <param name="file">Where the certificate is kept, together with its private key.</param>
    /// <param name="hosts">Every name and address the server is opened at.</param>
    public static X509Certificate2 GetOrCreate(string file, IReadOnlyCollection<string> hosts, DateTimeOffset now)
    {
        if (Load(file) is { } kept)
        {
            if (kept.NotAfter - RenewBefore > now.LocalDateTime && hosts.All(host => kept.MatchesHostname(host))) return kept;
            kept.Dispose();
        }

        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest("CN=pwnlabs", key, HashAlgorithmName.SHA256);
        var names = new SubjectAlternativeNameBuilder();
        foreach (var host in hosts)
        {
            if (IPAddress.TryParse(host, out var address)) names.AddIpAddress(address);
            else names.AddDnsName(host);
        }

        request.CertificateExtensions.Add(names.Build());
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, true));
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.1")], false)); // for servers

        using var created = request.CreateSelfSigned(now.AddDays(-1), now + Lifetime);
        Save(file, created.Export(X509ContentType.Pfx));

        // Read back from the file: Windows cannot use a key that lives only in memory for HTTPS.
        return Load(file) ?? throw new InvalidOperationException($"The certificate in {file} cannot be read.");
    }

    private static X509Certificate2? Load(string file)
    {
        if (!File.Exists(file)) return null;
        try
        {
            return X509CertificateLoader.LoadPkcs12FromFile(file, null);
        }
        catch (CryptographicException)
        {
            return null; // damaged: a new one takes its place
        }
    }

    private static void Save(string file, byte[] content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
        File.Delete(file);
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
        if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        using var stream = new FileStream(file, options);
        stream.Write(content);
    }
}
