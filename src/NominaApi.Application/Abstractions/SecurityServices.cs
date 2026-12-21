using NominaApi.Domain.Entities;

namespace NominaApi.Application.Abstractions;

public interface IPasswordHasherService
{
    string Hash(string password);
    bool Verify(string hash, string password);
}

public sealed record AccessTokenResult(string Token, DateTime ExpiresAt);

public interface ITokenService
{
    AccessTokenResult CreateAccessToken(User user);

    /// <summary>Token temporal (3-5 min) que solo sirve para /api/auth/verify-mfa.</summary>
    string CreateMfaChallengeToken(Guid userId);

    /// <summary>Devuelve el UserId si el token de desafío es válido; null en otro caso.</summary>
    Task<Guid?> ValidateMfaChallengeTokenAsync(string token);

    string GenerateRefreshToken();

    /// <summary>SHA-256 en Base64 del token; es lo único que se persiste.</summary>
    string HashToken(string token);
}

public interface ITotpService
{
    string GenerateSecret();
    string BuildOtpAuthUri(string accountEmail, string base32Secret);

    /// <summary>Valida un código TOTP de 6 dígitos con ventana de tolerancia de ±1 intervalo (30 s).</summary>
    bool VerifyCode(string base32Secret, string code);
}

public sealed record RecoveryCodesResult(IReadOnlyList<string> PlainCodes, string HashesJson);

public interface IRecoveryCodeService
{
    RecoveryCodesResult Generate(int count = 10);

    /// <summary>Si el código es válido lo consume y devuelve el nuevo JSON de hashes.</summary>
    bool TryConsume(string? hashesJson, string code, out string updatedHashesJson);
}
