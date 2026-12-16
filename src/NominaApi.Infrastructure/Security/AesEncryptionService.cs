using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;
using NominaApi.Application.Abstractions;

namespace NominaApi.Infrastructure.Security;

public sealed class AesEncryptionService : IEncryptionService
{
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private readonly byte[] _key;

    public AesEncryptionService(IConfiguration configuration)
    {
        var masterKey = configuration["SecuritySettings:EncryptionMasterKey"];
        if (string.IsNullOrWhiteSpace(masterKey))
            throw new InvalidOperationException("SecuritySettings:EncryptionMasterKey no está configurada.");

        try
        {
            _key = Convert.FromBase64String(masterKey);
        }
        catch (FormatException)
        {
            throw new InvalidOperationException("SecuritySettings:EncryptionMasterKey debe estar en Base64.");
        }

        if (_key.Length != 32)
            throw new InvalidOperationException("SecuritySettings:EncryptionMasterKey debe ser de 32 bytes (AES-256) en Base64.");
    }

    public string Encrypt(string plainText)
    {
        ArgumentNullException.ThrowIfNull(plainText);

        var plain = Encoding.UTF8.GetBytes(plainText);
        var nonce = RandomNumberGenerator.GetBytes(NonceSize);
        var cipher = new byte[plain.Length];
        var tag = new byte[TagSize];

        using var aes = new AesGcm(_key, TagSize);
        aes.Encrypt(nonce, plain, cipher, tag);

        var result = new byte[NonceSize + TagSize + cipher.Length];
        nonce.CopyTo(result, 0);
        tag.CopyTo(result, NonceSize);
        cipher.CopyTo(result, NonceSize + TagSize);
        return Convert.ToBase64String(result);
    }

    public string Decrypt(string cipherText)
    {
        ArgumentNullException.ThrowIfNull(cipherText);

        var data = Convert.FromBase64String(cipherText);
        if (data.Length < NonceSize + TagSize)
            throw new CryptographicException("Datos cifrados inválidos.");

        var nonce = data.AsSpan(0, NonceSize);
        var tag = data.AsSpan(NonceSize, TagSize);
        var cipher = data.AsSpan(NonceSize + TagSize);
        var plain = new byte[cipher.Length];

        using var aes = new AesGcm(_key, TagSize);
        aes.Decrypt(nonce, cipher, tag, plain);
        return Encoding.UTF8.GetString(plain);
    }
}
