namespace NominaApi.Application.Settings;

public sealed class JwtSettings
{
    public const string SectionName = "JwtSettings";

    public string SecretKey { get; set; } = string.Empty;
    public string Issuer { get; set; } = string.Empty;
    public string Audience { get; set; } = string.Empty;
    public int AccessTokenExpirationMinutes { get; set; } = 15;
    public int RefreshTokenExpirationDays { get; set; } = 7;

    /// <summary>Vigencia del MfaChallengeToken (3-5 minutos).</summary>
    public int MfaChallengeExpirationMinutes { get; set; } = 5;
}
