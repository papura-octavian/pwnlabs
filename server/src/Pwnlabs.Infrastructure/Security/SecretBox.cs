using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Pwnlabs.Application.Ai;

namespace Pwnlabs.Infrastructure.Security;

/// <summary>
/// AES-GCM with a key made from the secret this server signs its tokens with, so there is no second secret to look
/// after. On a server with another secret nothing opens, and the teachers put their keys in again.
/// </summary>
public class SecretBox(IOptions<JwtOptions> options) : ISecretBox
{
    private const int NonceSize = 12;
    private const int TagSize = 16;

    private readonly byte[] _key = HKDF.DeriveKey(HashAlgorithmName.SHA256, Encoding.UTF8.GetBytes(options.Value.Key), 32,
        info: "pwnlabs secret box"u8.ToArray());

    public string Lock(string text, string purpose)
    {
        var plain = Encoding.UTF8.GetBytes(text);
        var box = new byte[NonceSize + TagSize + plain.Length];
        RandomNumberGenerator.Fill(box.AsSpan(0, NonceSize));

        using var aes = new AesGcm(_key, TagSize);
        aes.Encrypt(box.AsSpan(0, NonceSize), plain, box.AsSpan(NonceSize + TagSize), box.AsSpan(NonceSize, TagSize), Encoding.UTF8.GetBytes(purpose));
        return Base64Url.EncodeToString(box);
    }

    public string? Open(string locked, string purpose)
    {
        try
        {
            var box = Base64Url.DecodeFromChars(locked);
            if (box.Length < NonceSize + TagSize) return null;

            var plain = new byte[box.Length - NonceSize - TagSize];
            using var aes = new AesGcm(_key, TagSize);
            aes.Decrypt(box.AsSpan(0, NonceSize), box.AsSpan(NonceSize + TagSize), box.AsSpan(NonceSize, TagSize), plain, Encoding.UTF8.GetBytes(purpose));
            return Encoding.UTF8.GetString(plain);
        }
        catch (Exception ex) when (ex is FormatException or CryptographicException)
        {
            return null;
        }
    }
}
