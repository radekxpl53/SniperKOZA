using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using SniperKOZA.Modules.Identity.Options;

namespace SniperKOZA.Modules.Identity.Services;

public sealed class AesSecretProtector
{
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private readonly byte[] _key;

    public AesSecretProtector(IOptions<EncryptionOptions> options, IHostEnvironment environment)
    {
        var configured = options.Value.AesKey?.Trim();
        if (string.IsNullOrEmpty(configured))
        {
            if (!environment.IsDevelopment())
            {
                throw new InvalidOperationException("Encryption:AesKey musi być ustawione poza środowiskiem Development.");
            }

            // klucz awaryjny wyłącznie do lokalnych testów w trybie Development
            configured = "sniperkoza-dev-aes-key-do-not-use-in-prod";
        }

        _key = SHA256.HashData(Encoding.UTF8.GetBytes(configured));
    }

    public string Protect(string plaintext)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(plaintext);

        var nonce = RandomNumberGenerator.GetBytes(NonceSize);
        var plainBytes = Encoding.UTF8.GetBytes(plaintext);
        var cipherBytes = new byte[plainBytes.Length];
        var tag = new byte[TagSize];

        using var aes = new AesGcm(_key, TagSize);
        aes.Encrypt(nonce, plainBytes, cipherBytes, tag);

        return $"v1:{Convert.ToBase64String(nonce)}:{Convert.ToBase64String(tag)}:{Convert.ToBase64String(cipherBytes)}";
    }

    public string Unprotect(string protectedText)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(protectedText);

        var parts = protectedText.Split(':');
        if (parts.Length != 4 || parts[0] != "v1")
        {
            throw new CryptographicException("nieprawidłowy format zaszyfrowanego sekretu");
        }

        var nonce = Convert.FromBase64String(parts[1]);
        var tag = Convert.FromBase64String(parts[2]);
        var cipherBytes = Convert.FromBase64String(parts[3]);
        var plainBytes = new byte[cipherBytes.Length];

        using var aes = new AesGcm(_key, TagSize);
        aes.Decrypt(nonce, cipherBytes, tag, plainBytes);

        return Encoding.UTF8.GetString(plainBytes);
    }
}
