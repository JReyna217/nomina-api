using System.Security.Cryptography;
using System.Text;
using NominaApi.Application.Abstractions;

namespace NominaApi.Infrastructure.Security;

/// <summary>TOTP según RFC 6238 (HMAC-SHA1, 6 dígitos, periodo de 30 s), compatible con Google/Microsoft Authenticator y Authy.</summary>
public sealed class TotpService : ITotpService
{
    private const string Issuer = "NominaApp";
    private const int Digits = 6;
    private const int StepSeconds = 30;
    private const int WindowSteps = 1; // ±30 s de tolerancia
    private const string Base32Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

    public string GenerateSecret() => Base32Encode(RandomNumberGenerator.GetBytes(20)); // 160 bits

    public string BuildOtpAuthUri(string accountEmail, string base32Secret)
    {
        var label = Uri.EscapeDataString($"{Issuer}:{accountEmail}");
        return $"otpauth://totp/{label}?secret={base32Secret}&issuer={Uri.EscapeDataString(Issuer)}" +
               $"&algorithm=SHA1&digits={Digits}&period={StepSeconds}";
    }

    public bool VerifyCode(string base32Secret, string code)
    {
        if (code.Length != Digits || !code.All(char.IsAsciiDigit)) return false;

        byte[] key;
        try { key = Base32Decode(base32Secret); }
        catch (FormatException) { return false; }

        var counter = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / StepSeconds;
        var provided = Encoding.ASCII.GetBytes(code);
        var valid = false;

        // Se recorre toda la ventana sin cortocircuito para mantener tiempo constante.
        for (var i = -WindowSteps; i <= WindowSteps; i++)
        {
            var expected = Encoding.ASCII.GetBytes(ComputeCode(key, counter + i));
            valid |= CryptographicOperations.FixedTimeEquals(expected, provided);
        }
        return valid;
    }

    internal static string ComputeCode(byte[] key, long counter)
    {
        Span<byte> msg = stackalloc byte[8];
        System.Buffers.Binary.BinaryPrimitives.WriteInt64BigEndian(msg, counter);

        Span<byte> hash = stackalloc byte[20];
        HMACSHA1.HashData(key, msg, hash);

        var offset = hash[^1] & 0x0F;
        var binary = ((hash[offset] & 0x7F) << 24)
                     | (hash[offset + 1] << 16)
                     | (hash[offset + 2] << 8)
                     | hash[offset + 3];

        return (binary % 1_000_000).ToString("D" + Digits);
    }

    internal static string Base32Encode(byte[] data)
    {
        var sb = new StringBuilder((data.Length * 8 + 4) / 5);
        int buffer = 0, bits = 0;
        foreach (var b in data)
        {
            buffer = (buffer << 8) | b;
            bits += 8;
            while (bits >= 5)
            {
                sb.Append(Base32Alphabet[(buffer >> (bits - 5)) & 0x1F]);
                bits -= 5;
            }
        }
        if (bits > 0) sb.Append(Base32Alphabet[(buffer << (5 - bits)) & 0x1F]);
        return sb.ToString();
    }

    internal static byte[] Base32Decode(string input)
    {
        var clean = input.Trim().TrimEnd('=').Replace(" ", "").ToUpperInvariant();
        var result = new List<byte>(clean.Length * 5 / 8);
        int buffer = 0, bits = 0;
        foreach (var c in clean)
        {
            var val = Base32Alphabet.IndexOf(c);
            if (val < 0) throw new FormatException("Base32 inválido.");
            buffer = (buffer << 5) | val;
            bits += 5;
            if (bits >= 8)
            {
                result.Add((byte)((buffer >> (bits - 8)) & 0xFF));
                bits -= 8;
            }
        }
        return [.. result];
    }
}
