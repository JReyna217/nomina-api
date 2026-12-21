namespace NominaApi.Application.Exceptions;

/// <summary>Error de negocio controlado; el mensaje es seguro para mostrarse al cliente.</summary>
public abstract class AppException(string message, int statusCode, string title) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
    public string Title { get; } = title;
}

public sealed class BadRequestException(string message) : AppException(message, 400, "Solicitud inválida");
public sealed class UnauthorizedAppException(string message) : AppException(message, 401, "No autorizado");
public sealed class ForbiddenAppException(string message) : AppException(message, 403, "Prohibido");
public sealed class NotFoundException(string message) : AppException(message, 404, "No encontrado");
public sealed class ConflictException(string message) : AppException(message, 409, "Conflicto");
