using NominaApi.Application.DTOs.Auth;

namespace NominaApi.Application.Abstractions;

public interface IAuthService
{
    Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken ct = default);
    Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken ct = default);
    Task<AuthResponse> VerifyMfaAsync(VerifyMfaRequest request, CancellationToken ct = default);
    Task<AuthResponse> RefreshAsync(RefreshRequest request, CancellationToken ct = default);
    Task LogoutAsync(LogoutRequest request, CancellationToken ct = default);
    Task<MfaSetupResponse> SetupMfaAsync(Guid userId, CancellationToken ct = default);
    Task<MfaConfirmResponse> ConfirmMfaAsync(Guid userId, MfaConfirmRequest request, CancellationToken ct = default);
    Task DisableMfaAsync(Guid userId, MfaDisableRequest request, CancellationToken ct = default);
}
