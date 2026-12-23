using System.Security.Claims;
using NominaApi.Application.Exceptions;

namespace NominaApi.API.Extensions;

public static class ClaimsPrincipalExtensions
{
    /// <summary>UserId del JWT autenticado (claim "sub"). Única fuente de identidad para el aislamiento de datos.</summary>
    public static int GetUserId(this ClaimsPrincipal user)
    {
        var sub = user.FindFirstValue("sub") ?? user.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(sub, out var id)
            ? id
            : throw new UnauthorizedAppException("Token inválido.");
    }
}
