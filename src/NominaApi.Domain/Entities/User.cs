namespace NominaApi.Domain.Entities;

public class User
{
    public Guid Id { get; set; }
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public bool MfaEnabled { get; set; }

    /// <summary>Secreto TOTP cifrado con AES-256.</summary>
    public string? EncryptedMfaSecret { get; set; }

    /// <summary>JSON con los hashes de los códigos de respaldo.</summary>
    public string? RecoveryCodesHash { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }

    public ICollection<RefreshToken> RefreshTokens { get; set; } = new List<RefreshToken>();
    public ICollection<CfdiNomina> CfdiNominas { get; set; } = new List<CfdiNomina>();
}
