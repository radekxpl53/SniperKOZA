using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace SniperKOZA.Modules.Identity.Services;

public sealed class TotpService
{
    private const string Base32Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
    private const int StepSeconds = 30;
    private const int Digits = 6;

    public string GenerateSecret(int byteLength = 20)
    {
        var bytes = RandomNumberGenerator.GetBytes(byteLength);
        return ToBase32(bytes);
    }

    public string BuildOtpAuthUri(string email, string secret)
    {
        var label = Uri.EscapeDataString($"SniperKOZA:{email}");
        var issuer = Uri.EscapeDataString("SniperKOZA");
        return $"otpauth://totp/{label}?secret={secret}&issuer={issuer}&digits={Digits}&period={StepSeconds}";
    }

    public string BuildQrCodeUrl(string otpAuthUri)
    {
        var encoded = Uri.EscapeDataString(otpAuthUri);
        return $"https://api.qrserver.com/v1/create-qr-code/?data={encoded}&size=300x300&ecc=M";
    }

    public string ComputeCode(string base32Secret, DateTime utcNow)
    {
        var key = FromBase32(base32Secret);
        var counter = new DateTimeOffset(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc)).ToUnixTimeSeconds() / StepSeconds;
        return ComputeHotp(key, counter);
    }

    public bool VerifyCode(string base32Secret, string code, DateTime utcNow, int allowedDriftWindows = 1)
    {
        if (string.IsNullOrWhiteSpace(base32Secret) || string.IsNullOrWhiteSpace(code))
        {
            return false;
        }

        var normalizedCode = code.Trim();
        if (normalizedCode.Length != Digits || !normalizedCode.All(char.IsDigit))
        {
            return false;
        }

        byte[] key;
        try
        {
            key = FromBase32(base32Secret);
        }
        catch (FormatException)
        {
            return false;
        }

        var currentStep = new DateTimeOffset(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc)).ToUnixTimeSeconds() / StepSeconds;
        for (var offset = -allowedDriftWindows; offset <= allowedDriftWindows; offset++)
        {
            var candidate = ComputeHotp(key, currentStep + offset);
            if (CryptographicOperations.FixedTimeEquals(
                    Encoding.ASCII.GetBytes(candidate),
                    Encoding.ASCII.GetBytes(normalizedCode)))
            {
                return true;
            }
        }

        return false;
    }

    private static string ComputeHotp(byte[] key, long counter)
    {
        Span<byte> counterBytes = stackalloc byte[8];
        BinaryPrimitives.WriteInt64BigEndian(counterBytes, counter);

        var hash = HMACSHA1.HashData(key, counterBytes);
        var offset = hash[^1] & 0x0F;
        var binaryCode =
            ((hash[offset] & 0x7F) << 24)
            | ((hash[offset + 1] & 0xFF) << 16)
            | ((hash[offset + 2] & 0xFF) << 8)
            | (hash[offset + 3] & 0xFF);

        var otp = binaryCode % 1_000_000;
        return otp.ToString("D6");
    }

    private static string ToBase32(byte[] data)
    {
        var output = new StringBuilder((data.Length * 8 + 4) / 5);
        int buffer = 0;
        int bitsLeft = 0;

        foreach (var b in data)
        {
            buffer = (buffer << 8) | b;
            bitsLeft += 8;
            while (bitsLeft >= 5)
            {
                output.Append(Base32Alphabet[(buffer >> (bitsLeft - 5)) & 0x1F]);
                bitsLeft -= 5;
            }
        }

        if (bitsLeft > 0)
        {
            output.Append(Base32Alphabet[(buffer << (5 - bitsLeft)) & 0x1F]);
        }

        return output.ToString();
    }

    private static byte[] FromBase32(string base32)
    {
        var cleaned = base32.Trim().TrimEnd('=').ToUpperInvariant();
        if (cleaned.Length == 0)
        {
            throw new FormatException("pusty sekret Base32");
        }

        var output = new List<byte>(cleaned.Length * 5 / 8);
        int buffer = 0;
        int bitsLeft = 0;

        foreach (var c in cleaned)
        {
            var index = Base32Alphabet.IndexOf(c);
            if (index < 0)
            {
                throw new FormatException($"nieprawidłowy znak Base32: {c}");
            }

            buffer = (buffer << 5) | index;
            bitsLeft += 5;
            if (bitsLeft >= 8)
            {
                output.Add((byte)((buffer >> (bitsLeft - 8)) & 0xFF));
                bitsLeft -= 8;
            }
        }

        return output.ToArray();
    }
}
