using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using NominaApi.Application.Abstractions;
using NominaApi.Application.Settings;
using NominaApi.Domain.Entities;

namespace NominaApi.Infrastructure.Security;

public sealed class JwtTokenService(IOptions<JwtSettings> options) : ITokenService
{
    private const string PurposeClaim = "purpose";
    private const string MfaChallengePurpose = "mfa_challenge";

    private readonly JwtSettings _s = options.Value;
    private readonly JsonWebTokenHandler _handler = new();

    private string ChallengeAudience => _s.Audience + ":mfa-challenge";

    private SymmetricSecurityKey Key => new(Encoding.UTF8.GetBytes(_s.SecretKey));

    public AccessTokenResult CreateAccessToken(User user)
    {
        var expires = DateTime.UtcNow.AddMinutes(_s.AccessTokenExpirationMinutes);
        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(
            [
                new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
                new Claim(JwtRegisteredClaimNames.Email, user.Email),
                new Claim("name", user.FullName),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
            ]),
            Issuer = _s.Issuer,
            Audience = _s.Audience,
            Expires = expires,
            SigningCredentials = new SigningCredentials(Key, SecurityAlgorithms.HmacSha256)
        };
        return new AccessTokenResult(_handler.CreateToken(descriptor), expires);
    }

    public string CreateMfaChallengeToken(Guid userId)
    {
        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(
            [
                new Claim(JwtRegisteredClaimNames.Sub, userId.ToString()),
                new Claim(PurposeClaim, MfaChallengePurpose),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
            ]),
            Issuer = _s.Issuer,
            Audience = ChallengeAudience, // distinta a la del access token: no sirve para [Authorize]
            Expires = DateTime.UtcNow.AddMinutes(_s.MfaChallengeExpirationMinutes),
            SigningCredentials = new SigningCredentials(Key, SecurityAlgorithms.HmacSha256)
        };
        return _handler.CreateToken(descriptor);
    }

    public async Task<Guid?> ValidateMfaChallengeTokenAsync(string token)
    {
        var result = await _handler.ValidateTokenAsync(token, new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = _s.Issuer,
            ValidateAudience = true,
            ValidAudience = ChallengeAudience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = Key,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(15),
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256]
        });

        if (!result.IsValid) return null;

        var purpose = result.ClaimsIdentity.FindFirst(PurposeClaim)?.Value;
        var sub = result.ClaimsIdentity.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        return purpose == MfaChallengePurpose && Guid.TryParse(sub, out var id) ? id : null;
    }

    public string GenerateRefreshToken() =>
        Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(64));

    public string HashToken(string token) =>
        Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
