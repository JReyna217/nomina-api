using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NominaApi.Application.Abstractions;
using NominaApi.Application.DTOs.Auth;
using NominaApi.Application.Exceptions;
using NominaApi.Application.Services;
using NominaApi.Application.Settings;
using NominaApi.Domain.Entities;
using NominaApi.Infrastructure.Security;

namespace NominaApi.Tests;

public class SecurityPrimitivesTests
{
    [Fact]
    public void Totp_MatchesRfc6238Vector()
    {
        // RFC 6238, clave "12345678901234567890", T=59 → counter 1 → 94287082 (6 díg.: 287082)
        var key = Encoding.ASCII.GetBytes("12345678901234567890");
        Assert.Equal("287082", TotpService.ComputeCode(key, 1));
    }

    [Fact]
    public void Base32_RoundTrips()
    {
        var data = new byte[] { 1, 2, 3, 250, 251, 252, 0, 99, 100, 7 };
        Assert.Equal(data, TotpService.Base32Decode(TotpService.Base32Encode(data)));
    }

    [Fact]
    public void Totp_AcceptsCurrentCode_RejectsWrong()
    {
        var totp = new TotpService();
        var secret = totp.GenerateSecret();
        var counter = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 30;
        var code = TotpService.ComputeCode(TotpService.Base32Decode(secret), counter);
        Assert.True(totp.VerifyCode(secret, code));
        Assert.False(totp.VerifyCode(secret, code == "000000" ? "000001" : "000000"));
        Assert.False(totp.VerifyCode(secret, "12345"));
    }

    [Fact]
    public void RecoveryCodes_AreSingleUse()
    {
        var svc = new RecoveryCodeService();
        var r = svc.Generate();
        Assert.Equal(10, r.PlainCodes.Count);
        Assert.True(svc.TryConsume(r.HashesJson, r.PlainCodes[0].ToLowerInvariant(), out var after));
        Assert.False(svc.TryConsume(after, r.PlainCodes[0], out _));
        Assert.True(svc.TryConsume(after, r.PlainCodes[1], out _));
    }

    [Fact]
    public void Encryption_RoundTrips_AndRejectsTampering()
    {
        var key = Convert.ToBase64String(new byte[32].Select((_, i) => (byte)i).ToArray());
        var cfg = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["SecuritySettings:EncryptionMasterKey"] = key })
            .Build();
        var enc = new AesEncryptionService(cfg);
        var c = enc.Encrypt("CURP123");
        Assert.Equal("CURP123", enc.Decrypt(c));
        Assert.NotEqual(c, enc.Encrypt("CURP123")); // nonce aleatorio

        var bytes = Convert.FromBase64String(c);
        bytes[^1] ^= 1;
        Assert.ThrowsAny<Exception>(() => enc.Decrypt(Convert.ToBase64String(bytes)));
    }
}

public class AuthServiceFlowTests
{
    private sealed class FakeUsers : IUserRepository
    {
        public List<User> Items { get; } = [];
        public Task<User?> GetByIdAsync(int id, CancellationToken ct = default) => Task.FromResult(Items.FirstOrDefault(u => u.Id == id));
        public Task<User?> GetByEmailAsync(string e, CancellationToken ct = default) => Task.FromResult(Items.FirstOrDefault(u => u.Email == e));
        public Task<bool> EmailExistsAsync(string e, CancellationToken ct = default) => Task.FromResult(Items.Any(u => u.Email == e));
        public Task AddAsync(User u, CancellationToken ct = default) { u.Id = Items.Count + 1; Items.Add(u); return Task.CompletedTask; }
        public Task SaveChangesAsync(CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class FakeTokens : IRefreshTokenRepository
    {
        public List<RefreshToken> Items { get; } = [];
        public Task<RefreshToken?> GetByHashAsync(string h, CancellationToken ct = default) => Task.FromResult(Items.FirstOrDefault(t => t.TokenHash == h));
        public Task AddAsync(RefreshToken t, CancellationToken ct = default) { t.Id = Items.Count + 1; Items.Add(t); return Task.CompletedTask; }
        public Task RevokeAllForUserAsync(int id, DateTime at, CancellationToken ct = default)
        { foreach (var t in Items.Where(t => t.UserId == id && t.RevokedAt == null)) t.RevokedAt = at; return Task.CompletedTask; }
        public Task SaveChangesAsync(CancellationToken ct = default) => Task.CompletedTask;
    }

    private static (AuthService svc, JwtTokenService jwt) Create()
    {
        var settings = Options.Create(new JwtSettings
        {
            SecretKey = new string('k', 48), Issuer = "iss", Audience = "aud"
        });
        var cfg = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["SecuritySettings:EncryptionMasterKey"] = Convert.ToBase64String(new byte[32])
        }).Build();
        var jwt = new JwtTokenService(settings);
        var svc = new AuthService(new FakeUsers(), new FakeTokens(), new IdentityPasswordHasherService(), jwt,
            new TotpService(), new RecoveryCodeService(), new AesEncryptionService(cfg), settings,
            NullLogger<AuthService>.Instance);
        return (svc, jwt);
    }

    private const string Pwd = "Str0ngPassword!";

    [Fact]
    public async Task FullMfaFlow()
    {
        var (svc, jwt) = Create();
        var reg = await svc.RegisterAsync(new RegisterRequest("A@Test.com", Pwd, "Ana"));
        var userId = reg.User.Id;

        var setup = await svc.SetupMfaAsync(userId);
        var key = TotpService.Base32Decode(setup.Secret);
        string Now() => TotpService.ComputeCode(key, DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 30);

        await Assert.ThrowsAsync<BadRequestException>(() => svc.ConfirmMfaAsync(userId, new MfaConfirmRequest("000000")));
        var confirm = await svc.ConfirmMfaAsync(userId, new MfaConfirmRequest(Now()));
        Assert.Equal(10, confirm.RecoveryCodes.Count);

        // Login con MFA: solo desafío, sin tokens definitivos
        var login = await svc.LoginAsync(new LoginRequest("a@test.com", Pwd));
        Assert.True(login.RequiresMfa);
        Assert.Null(login.AccessToken);

        await Assert.ThrowsAsync<UnauthorizedAppException>(() =>
            svc.VerifyMfaAsync(new VerifyMfaRequest(login.MfaChallengeToken!, "000000")));

        var ok = await svc.VerifyMfaAsync(new VerifyMfaRequest(login.MfaChallengeToken!, Now()));
        Assert.False(string.IsNullOrEmpty(ok.AccessToken));

        // Código de recuperación: válido una sola vez
        var rc = confirm.RecoveryCodes[0];
        await svc.VerifyMfaAsync(new VerifyMfaRequest(login.MfaChallengeToken!, rc));
        await Assert.ThrowsAsync<UnauthorizedAppException>(() =>
            svc.VerifyMfaAsync(new VerifyMfaRequest(login.MfaChallengeToken!, rc)));

        // Un access token no sirve como desafío MFA
        Assert.Null(await jwt.ValidateMfaChallengeTokenAsync(ok.AccessToken));

        // Desactivar exige contraseña y TOTP correctos
        await Assert.ThrowsAsync<UnauthorizedAppException>(() => svc.DisableMfaAsync(userId, new MfaDisableRequest("bad", Now())));
        await svc.DisableMfaAsync(userId, new MfaDisableRequest(Pwd, Now()));
        Assert.False((await svc.LoginAsync(new LoginRequest("a@test.com", Pwd))).RequiresMfa);
    }

    [Fact]
    public async Task Refresh_Rotates_AndDetectsReuse()
    {
        var (svc, _) = Create();
        var reg = await svc.RegisterAsync(new RegisterRequest("b@test.com", Pwd, "Beto"));

        var second = await svc.RefreshAsync(new RefreshRequest(reg.RefreshToken));
        Assert.NotEqual(reg.RefreshToken, second.RefreshToken);

        // Reusar el token viejo invalida también el nuevo
        await Assert.ThrowsAsync<UnauthorizedAppException>(() => svc.RefreshAsync(new RefreshRequest(reg.RefreshToken)));
        await Assert.ThrowsAsync<UnauthorizedAppException>(() => svc.RefreshAsync(new RefreshRequest(second.RefreshToken)));
    }

    [Fact]
    public async Task Logout_RevokesRefreshToken()
    {
        var (svc, _) = Create();
        var reg = await svc.RegisterAsync(new RegisterRequest("c@test.com", Pwd, "Cris"));
        await svc.LogoutAsync(new LogoutRequest(reg.RefreshToken));
        await Assert.ThrowsAsync<UnauthorizedAppException>(() => svc.RefreshAsync(new RefreshRequest(reg.RefreshToken)));
    }

    [Fact]
    public async Task Register_RejectsDuplicatesAndWeakPasswords()
    {
        var (svc, _) = Create();
        await svc.RegisterAsync(new RegisterRequest("d@test.com", Pwd, "Dani"));
        await Assert.ThrowsAsync<ConflictException>(() => svc.RegisterAsync(new RegisterRequest("D@test.com", Pwd, "Dani")));
        await Assert.ThrowsAsync<BadRequestException>(() => svc.RegisterAsync(new RegisterRequest("e@test.com", "short", "Eli")));
        await Assert.ThrowsAsync<UnauthorizedAppException>(() => svc.LoginAsync(new LoginRequest("d@test.com", "wrong")));
        await Assert.ThrowsAsync<UnauthorizedAppException>(() => svc.LoginAsync(new LoginRequest("nobody@test.com", Pwd)));
    }
}
