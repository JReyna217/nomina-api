using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NominaApi.Application.Abstractions;
using NominaApi.Application.DTOs.Auth;
using NominaApi.Application.Exceptions;
using NominaApi.Application.Settings;
using NominaApi.Domain.Entities;

namespace NominaApi.Application.Services;

public sealed partial class AuthService(
    IUserRepository users,
    IRefreshTokenRepository refreshTokens,
    IPasswordHasherService hasher,
    ITokenService tokens,
    ITotpService totp,
    IRecoveryCodeService recoveryCodes,
    IEncryptionService encryption,
    IOptions<JwtSettings> jwtOptions,
    ILogger<AuthService> logger) : IAuthService
{
    private const string InvalidCredentials = "Credenciales inválidas.";
    private const string InvalidMfaCode = "Código de verificación inválido.";

    // Hash ficticio para igualar tiempos de respuesta cuando el usuario no existe.
    private static string? _dummyHash;

    private readonly JwtSettings _jwt = jwtOptions.Value;

    [GeneratedRegex(@"^\d{6}$")]
    private static partial Regex SixDigits();

    private static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

    // ---------------------------------------------------------------- registro / login

    public async Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken ct = default)
    {
        ValidatePasswordPolicy(request.Password);
        var email = NormalizeEmail(request.Email);

        if (await users.EmailExistsAsync(email, ct))
            throw new ConflictException("No fue posible completar el registro con los datos proporcionados.");

        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = email,
            FullName = request.FullName.Trim(),
            PasswordHash = hasher.Hash(request.Password),
            MfaEnabled = false,
            CreatedAt = DateTime.UtcNow
        };

        await users.AddAsync(user, ct);
        await users.SaveChangesAsync(ct);

        logger.LogInformation("Usuario registrado {UserId}", user.Id);
        return await IssueTokensAsync(user, ct);
    }

    public async Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        var user = await users.GetByEmailAsync(NormalizeEmail(request.Email), ct);

        if (user is null)
        {
            // Mitiga enumeración de usuarios por tiempo de respuesta.
            hasher.Verify(GetDummyHash(), request.Password);
            throw new UnauthorizedAppException(InvalidCredentials);
        }

        if (!hasher.Verify(user.PasswordHash, request.Password))
        {
            logger.LogWarning("Login fallido para usuario {UserId}", user.Id);
            throw new UnauthorizedAppException(InvalidCredentials);
        }

        if (user.MfaEnabled)
            return LoginResponse.Challenge(tokens.CreateMfaChallengeToken(user.Id));

        return LoginResponse.FromAuth(await IssueTokensAsync(user, ct));
    }

    public async Task<AuthResponse> VerifyMfaAsync(VerifyMfaRequest request, CancellationToken ct = default)
    {
        var userId = await tokens.ValidateMfaChallengeTokenAsync(request.MfaChallengeToken)
            ?? throw new UnauthorizedAppException("El desafío MFA es inválido o expiró. Inicia sesión nuevamente.");

        var user = await users.GetByIdAsync(userId, ct)
            ?? throw new UnauthorizedAppException("El desafío MFA es inválido o expiró. Inicia sesión nuevamente.");

        if (!user.MfaEnabled || string.IsNullOrEmpty(user.EncryptedMfaSecret))
            throw new UnauthorizedAppException("El desafío MFA es inválido o expiró. Inicia sesión nuevamente.");

        var code = request.Code.Trim();

        if (SixDigits().IsMatch(code))
        {
            var secret = encryption.Decrypt(user.EncryptedMfaSecret);
            if (!totp.VerifyCode(secret, code))
                throw new UnauthorizedAppException(InvalidMfaCode);
        }
        else
        {
            if (!recoveryCodes.TryConsume(user.RecoveryCodesHash, code, out var updated))
                throw new UnauthorizedAppException(InvalidMfaCode);

            user.RecoveryCodesHash = updated;
            user.UpdatedAt = DateTime.UtcNow;
            await users.SaveChangesAsync(ct);
            logger.LogInformation("Código de recuperación usado por {UserId}", user.Id);
        }

        return await IssueTokensAsync(user, ct);
    }

    // ---------------------------------------------------------------- refresh / logout

    public async Task<AuthResponse> RefreshAsync(RefreshRequest request, CancellationToken ct = default)
    {
        var hash = tokens.HashToken(request.RefreshToken);
        var stored = await refreshTokens.GetByHashAsync(hash, ct)
            ?? throw new UnauthorizedAppException("Refresh token inválido.");

        var now = DateTime.UtcNow;

        if (stored.RevokedAt is not null)
        {
            // Reutilización de un token ya rotado/revocado: posible robo → se invalidan todas las sesiones.
            logger.LogWarning("Reutilización de refresh token detectada para {UserId}", stored.UserId);
            await refreshTokens.RevokeAllForUserAsync(stored.UserId, now, ct);
            throw new UnauthorizedAppException("Refresh token inválido.");
        }

        if (stored.ExpiresAt <= now)
            throw new UnauthorizedAppException("Refresh token expirado.");

        var user = await users.GetByIdAsync(stored.UserId, ct)
            ?? throw new UnauthorizedAppException("Refresh token inválido.");

        stored.RevokedAt = now; // rotación
        return await IssueTokensAsync(user, ct);
    }

    public async Task LogoutAsync(LogoutRequest request, CancellationToken ct = default)
    {
        var stored = await refreshTokens.GetByHashAsync(tokens.HashToken(request.RefreshToken), ct);
        if (stored is null || stored.RevokedAt is not null) return; // idempotente

        stored.RevokedAt = DateTime.UtcNow;
        await refreshTokens.SaveChangesAsync(ct);
    }

    // ---------------------------------------------------------------- MFA

    public async Task<MfaSetupResponse> SetupMfaAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await GetUserAsync(userId, ct);
        if (user.MfaEnabled)
            throw new ConflictException("MFA ya está activo. Desactívalo antes de configurarlo nuevamente.");

        var secret = totp.GenerateSecret();
        user.EncryptedMfaSecret = encryption.Encrypt(secret); // pendiente hasta /mfa/confirm
        user.UpdatedAt = DateTime.UtcNow;
        await users.SaveChangesAsync(ct);

        return new MfaSetupResponse(secret, totp.BuildOtpAuthUri(user.Email, secret));
    }

    public async Task<MfaConfirmResponse> ConfirmMfaAsync(Guid userId, MfaConfirmRequest request, CancellationToken ct = default)
    {
        var user = await GetUserAsync(userId, ct);
        if (user.MfaEnabled)
            throw new ConflictException("MFA ya está activo.");
        if (string.IsNullOrEmpty(user.EncryptedMfaSecret))
            throw new BadRequestException("Primero inicia la configuración de MFA.");

        var secret = encryption.Decrypt(user.EncryptedMfaSecret);
        if (!totp.VerifyCode(secret, request.Code))
            throw new BadRequestException(InvalidMfaCode);

        var generated = recoveryCodes.Generate();
        user.MfaEnabled = true;
        user.RecoveryCodesHash = generated.HashesJson;
        user.UpdatedAt = DateTime.UtcNow;
        await users.SaveChangesAsync(ct);

        logger.LogInformation("MFA activado para {UserId}", user.Id);
        return new MfaConfirmResponse(generated.PlainCodes);
    }

    public async Task DisableMfaAsync(Guid userId, MfaDisableRequest request, CancellationToken ct = default)
    {
        var user = await GetUserAsync(userId, ct);
        if (!user.MfaEnabled || string.IsNullOrEmpty(user.EncryptedMfaSecret))
            throw new BadRequestException("MFA no está activo.");

        if (!hasher.Verify(user.PasswordHash, request.Password))
            throw new UnauthorizedAppException(InvalidCredentials);

        if (!totp.VerifyCode(encryption.Decrypt(user.EncryptedMfaSecret), request.Code))
            throw new UnauthorizedAppException(InvalidMfaCode);

        user.MfaEnabled = false;
        user.EncryptedMfaSecret = null;
        user.RecoveryCodesHash = null;
        user.UpdatedAt = DateTime.UtcNow;
        await users.SaveChangesAsync(ct);

        logger.LogInformation("MFA desactivado para {UserId}", user.Id);
    }

    // ---------------------------------------------------------------- helpers

    private async Task<User> GetUserAsync(Guid userId, CancellationToken ct) =>
        await users.GetByIdAsync(userId, ct) ?? throw new UnauthorizedAppException("Usuario no encontrado.");

    private async Task<AuthResponse> IssueTokensAsync(User user, CancellationToken ct)
    {
        var access = tokens.CreateAccessToken(user);
        var rawRefresh = tokens.GenerateRefreshToken();
        var now = DateTime.UtcNow;

        await refreshTokens.AddAsync(new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TokenHash = tokens.HashToken(rawRefresh),
            CreatedAt = now,
            ExpiresAt = now.AddDays(_jwt.RefreshTokenExpirationDays)
        }, ct);
        await refreshTokens.SaveChangesAsync(ct); // también persiste la revocación del token rotado

        return new AuthResponse(
            access.Token,
            rawRefresh,
            (int)(access.ExpiresAt - now).TotalSeconds,
            "Bearer",
            new UserInfo(user.Id, user.Email, user.FullName, user.MfaEnabled));
    }

    private string GetDummyHash() => _dummyHash ??= hasher.Hash("dummy-password-for-timing");

    private static void ValidatePasswordPolicy(string password)
    {
        if (password.Length < 10
            || !password.Any(char.IsUpper)
            || !password.Any(char.IsLower)
            || !password.Any(char.IsDigit))
        {
            throw new BadRequestException(
                "La contraseña debe tener al menos 10 caracteres e incluir mayúsculas, minúsculas y números.");
        }
    }
}
