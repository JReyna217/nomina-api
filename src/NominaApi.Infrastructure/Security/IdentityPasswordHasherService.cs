using Microsoft.AspNetCore.Identity;
using NominaApi.Application.Abstractions;

namespace NominaApi.Infrastructure.Security;

/// <summary>ASP.NET Core Identity PasswordHasher (PBKDF2-HMAC-SHA512, salt aleatoria, formato V3).</summary>
public sealed class IdentityPasswordHasherService : IPasswordHasherService
{
    private readonly PasswordHasher<object> _hasher = new();
    private static readonly object Marker = new();

    public string Hash(string password) => _hasher.HashPassword(Marker, password);

    public bool Verify(string hash, string password)
    {
        try
        {
            return _hasher.VerifyHashedPassword(Marker, hash, password) != PasswordVerificationResult.Failed;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
