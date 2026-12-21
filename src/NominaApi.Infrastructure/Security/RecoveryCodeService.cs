using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NominaApi.Application.Abstractions;

namespace NominaApi.Infrastructure.Security;

/// <summary>Códigos de respaldo de un solo uso: 80 bits de entropía, almacenados como SHA-256.</summary>
public sealed class RecoveryCodeService : IRecoveryCodeService
{
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"; // sin caracteres ambiguos
    private const int GroupCount = 4;
    private const int GroupLength = 4;

    public RecoveryCodesResult Generate(int count = 10)
    {
        var plain = new List<string>(count);
        var hashes = new List<string>(count);

        for (var i = 0; i < count; i++)
        {
            var groups = Enumerable.Range(0, GroupCount)
                .Select(_ => new string(Enumerable.Range(0, GroupLength)
                    .Select(_ => Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)]).ToArray()));
            var code = string.Join('-', groups);
            plain.Add(code);
            hashes.Add(Hash(code));
        }
        return new RecoveryCodesResult(plain, JsonSerializer.Serialize(hashes));
    }

    public bool TryConsume(string? hashesJson, string code, out string updatedHashesJson)
    {
        updatedHashesJson = hashesJson ?? "[]";
        if (string.IsNullOrWhiteSpace(hashesJson)) return false;

        List<string> hashes;
        try { hashes = JsonSerializer.Deserialize<List<string>>(hashesJson) ?? []; }
        catch (JsonException) { return false; }

        var candidate = Encoding.ASCII.GetBytes(Hash(code));
        var matchIndex = -1;
        for (var i = 0; i < hashes.Count; i++)
        {
            if (CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(hashes[i]), candidate))
                matchIndex = i;
        }
        if (matchIndex < 0) return false;

        hashes.RemoveAt(matchIndex);
        updatedHashesJson = JsonSerializer.Serialize(hashes);
        return true;
    }

    private static string Hash(string code)
    {
        var normalized = code.Replace("-", "").Replace(" ", "").Trim().ToUpperInvariant();
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(normalized)));
    }
}
