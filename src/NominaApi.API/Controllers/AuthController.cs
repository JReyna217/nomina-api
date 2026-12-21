using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using NominaApi.Application.Abstractions;
using NominaApi.Application.DTOs.Auth;
using NominaApi.Application.Exceptions;

namespace NominaApi.API.Controllers;

[ApiController]
[Route("api/auth")]
[Produces("application/json")]
public class AuthController(IAuthService auth) : ControllerBase
{
    [HttpPost("register")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<AuthResponse>> Register(RegisterRequest request, CancellationToken ct) =>
        Ok(await auth.RegisterAsync(request, ct));

    /// <summary>Devuelve tokens, o un MfaChallengeToken si el usuario tiene MFA activo.</summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<LoginResponse>> Login(LoginRequest request, CancellationToken ct) =>
        Ok(await auth.LoginAsync(request, ct));

    /// <summary>Valida el código TOTP (6 dígitos) o un código de recuperación y emite los tokens definitivos.</summary>
    [HttpPost("verify-mfa")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<AuthResponse>> VerifyMfa(VerifyMfaRequest request, CancellationToken ct) =>
        Ok(await auth.VerifyMfaAsync(request, ct));

    [HttpPost("refresh")]
    [AllowAnonymous]
    public async Task<ActionResult<AuthResponse>> Refresh(RefreshRequest request, CancellationToken ct) =>
        Ok(await auth.RefreshAsync(request, ct));

    [HttpPost("logout")]
    [AllowAnonymous]
    public async Task<IActionResult> Logout(LogoutRequest request, CancellationToken ct)
    {
        await auth.LogoutAsync(request, ct);
        return NoContent();
    }

    [HttpPost("mfa/setup")]
    [Authorize]
    public async Task<ActionResult<MfaSetupResponse>> SetupMfa(CancellationToken ct) =>
        Ok(await auth.SetupMfaAsync(GetUserId(), ct));

    [HttpPost("mfa/confirm")]
    [Authorize]
    public async Task<ActionResult<MfaConfirmResponse>> ConfirmMfa(MfaConfirmRequest request, CancellationToken ct) =>
        Ok(await auth.ConfirmMfaAsync(GetUserId(), request, ct));

    [HttpPost("mfa/disable")]
    [Authorize]
    public async Task<IActionResult> DisableMfa(MfaDisableRequest request, CancellationToken ct)
    {
        await auth.DisableMfaAsync(GetUserId(), request, ct);
        return NoContent();
    }

    private Guid GetUserId()
    {
        var sub = User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(sub, out var id)
            ? id
            : throw new UnauthorizedAppException("Token inválido.");
    }
}
