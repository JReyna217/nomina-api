using System.ComponentModel.DataAnnotations;

namespace NominaApi.Application.DTOs.Auth;

public sealed record RegisterRequest(
    [Required, EmailAddress, StringLength(150)] string Email,
    [Required, StringLength(128, MinimumLength = 10)] string Password,
    [Required, StringLength(150, MinimumLength = 2)] string FullName);

public sealed record LoginRequest(
    [Required, EmailAddress, StringLength(150)] string Email,
    [Required, StringLength(128)] string Password);

public sealed record VerifyMfaRequest(
    [Required] string MfaChallengeToken,
    /// <summary>Código TOTP de 6 dígitos o código de recuperación.</summary>
    [Required, StringLength(32, MinimumLength = 6)] string Code);

public sealed record RefreshRequest([Required] string RefreshToken);

public sealed record LogoutRequest([Required] string RefreshToken);

public sealed record MfaConfirmRequest(
    [Required, RegularExpression(@"^\d{6}$", ErrorMessage = "El código debe tener 6 dígitos.")] string Code);

public sealed record MfaDisableRequest(
    [Required, StringLength(128)] string Password,
    [Required, RegularExpression(@"^\d{6}$", ErrorMessage = "El código debe tener 6 dígitos.")] string Code);

public sealed record UserInfo(Guid Id, string Email, string FullName, bool MfaEnabled);

public sealed record AuthResponse(
    string AccessToken,
    string RefreshToken,
    int ExpiresInSeconds,
    string TokenType,
    UserInfo User);

/// <summary>Si RequiresMfa = true solo se entrega MfaChallengeToken; los tokens definitivos vienen nulos.</summary>
public sealed record LoginResponse(
    bool RequiresMfa,
    string? MfaChallengeToken,
    string? AccessToken,
    string? RefreshToken,
    int? ExpiresInSeconds,
    string? TokenType,
    UserInfo? User)
{
    public static LoginResponse Challenge(string token) =>
        new(true, token, null, null, null, null, null);

    public static LoginResponse FromAuth(AuthResponse a) =>
        new(false, null, a.AccessToken, a.RefreshToken, a.ExpiresInSeconds, a.TokenType, a.User);
}

public sealed record MfaSetupResponse(string Secret, string OtpAuthUri);

public sealed record MfaConfirmResponse(IReadOnlyList<string> RecoveryCodes);
