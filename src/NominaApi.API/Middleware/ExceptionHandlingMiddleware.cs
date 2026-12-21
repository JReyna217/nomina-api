using Microsoft.AspNetCore.Mvc;
using NominaApi.Application.Exceptions;

namespace NominaApi.API.Middleware;

/// <summary>
/// Manejo global de excepciones: errores de negocio → ProblemDetails con su código;
/// errores inesperados → 500 genérico con un incidentId (el detalle solo se registra en el log).
/// </summary>
public sealed class ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            context.Response.StatusCode = 499; // cliente canceló
        }
        catch (Exception ex)
        {
            if (context.Response.HasStarted)
            {
                logger.LogError(ex, "Excepción tras iniciar la respuesta");
                throw;
            }
            await HandleAsync(context, ex);
        }
    }

    private async Task HandleAsync(HttpContext context, Exception ex)
    {
        ProblemDetails problem;

        if (ex is AppException app)
        {
            logger.LogWarning("Error controlado {Status}: {Message}", app.StatusCode, app.Message);
            problem = new ProblemDetails { Status = app.StatusCode, Title = app.Title, Detail = app.Message };
        }
        else if (ex is BadHttpRequestException bad)
        {
            problem = new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Solicitud inválida",
                Detail = "La solicitud no pudo ser procesada."
            };
            logger.LogWarning(bad, "Solicitud HTTP inválida");
        }
        else
        {
            var incidentId = Guid.NewGuid();
            logger.LogError(ex, "Error no controlado. IncidentId={IncidentId}", incidentId);
            problem = new ProblemDetails
            {
                Status = StatusCodes.Status500InternalServerError,
                Title = "Error interno del servidor",
                Detail = "Ocurrió un error inesperado. Si el problema persiste, comunica el identificador de incidente."
            };
            problem.Extensions["incidentId"] = incidentId;
        }

        problem.Instance = context.Request.Path;
        problem.Extensions["traceId"] = context.TraceIdentifier;

        context.Response.Clear();
        context.Response.StatusCode = problem.Status!.Value;
        await context.Response.WriteAsJsonAsync(problem, options: null, contentType: "application/problem+json");
    }
}
