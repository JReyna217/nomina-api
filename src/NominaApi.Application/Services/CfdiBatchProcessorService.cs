using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NominaApi.Application.Abstractions;
using NominaApi.Application.DTOs.Cfdi;
using NominaApi.Application.Exceptions;
using NominaApi.Application.Parsing;
using NominaApi.Application.Settings;

namespace NominaApi.Application.Services;

public sealed class CfdiBatchProcessorService(
    ICfdiNominaParserFactory parserFactory,
    ICfdiNominaRepository repository,
    IOptions<UploadSettings> options,
    ILogger<CfdiBatchProcessorService> logger) : ICfdiBatchProcessorService
{
    private readonly UploadSettings _settings = options.Value;

    public async Task<CfdiBatchResult> ProcessAsync(
        Guid userId, IReadOnlyList<CfdiFileInput> files, CancellationToken ct = default)
    {
        if (files.Count == 0)
            throw new BadRequestException("Debes enviar al menos un archivo XML.");
        if (files.Count > _settings.MaxFilesPerBatch)
            throw new BadRequestException($"Máximo {_settings.MaxFilesPerBatch} archivos por lote.");

        var results = new List<CfdiFileResult>(files.Count);

        foreach (var file in files)
        {
            ct.ThrowIfCancellationRequested();
            results.Add(await ProcessFileAsync(userId, file, ct));
        }

        return new CfdiBatchResult(
            results.Count,
            results.Count(r => r.Status == UploadStatus.Success),
            results.Count(r => r.Status == UploadStatus.Duplicate),
            results.Count(r => r.Status == UploadStatus.Error),
            results);
    }

    private async Task<CfdiFileResult> ProcessFileAsync(Guid userId, CfdiFileInput file, CancellationToken ct)
    {
        var name = SafeName(file.FileName);
        try
        {
            if (!string.Equals(Path.GetExtension(name), ".xml", StringComparison.OrdinalIgnoreCase))
                return Error(name, "Solo se permiten archivos con extensión .xml.");

            var maxBytes = _settings.MaxFileSizeKb * 1024L;
            if (file.Length <= 0)
                return Error(name, "El archivo está vacío.");
            if (file.Length > maxBytes)
                return Error(name, $"El archivo excede el tamaño máximo de {_settings.MaxFileSizeKb} KB.");

            var bytes = await ReadBoundedAsync(file, maxBytes, ct);
            if (bytes is null)
                return Error(name, $"El archivo excede el tamaño máximo de {_settings.MaxFileSizeKb} KB.");

            var parser = parserFactory.Create(bytes);
            var cfdi = parser.Parse(bytes);

            cfdi.Id = Guid.NewGuid();
            cfdi.UserId = userId; // siempre el del token, nunca del cliente
            foreach (var partida in cfdi.Partidas)
                partida.CfdiNominaId = cfdi.Id;

            // Inserción atómica por archivo (CFDI + partidas en una sola transacción).
            var added = await repository.TryAddAsync(cfdi, ct);

            return added
                ? new CfdiFileResult(name, UploadStatus.Success, cfdi.Uuid, "CFDI procesado correctamente.")
                : new CfdiFileResult(name, UploadStatus.Duplicate, cfdi.Uuid, "El CFDI ya existía; se omitió.");
        }
        catch (CfdiValidationException ex)
        {
            return Error(name, ex.Message);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            var incidentId = Guid.NewGuid();
            logger.LogError(ex, "Error procesando CFDI {File}. IncidentId={IncidentId}", name, incidentId);
            return Error(name, $"Error interno al procesar el archivo (incidente {incidentId}).");
        }
    }

    private static async Task<byte[]?> ReadBoundedAsync(CfdiFileInput file, long maxBytes, CancellationToken ct)
    {
        await using var stream = file.OpenRead();
        using var ms = new MemoryStream();
        var buffer = new byte[8192];
        int read;
        while ((read = await stream.ReadAsync(buffer, ct)) > 0)
        {
            if (ms.Length + read > maxBytes) return null;
            ms.Write(buffer, 0, read);
        }
        return ms.ToArray();
    }

    private static CfdiFileResult Error(string name, string message) =>
        new(name, UploadStatus.Error, null, message);

    /// <summary>Solo el nombre (sin rutas) y acotado, para devolverlo con seguridad al cliente.</summary>
    private static string SafeName(string? fileName)
    {
        var name = Path.GetFileName((fileName ?? "").Replace('\\', '/'));
        name = new string(name.Where(c => !char.IsControl(c)).ToArray());
        if (string.IsNullOrWhiteSpace(name)) name = "(sin nombre)";
        return name.Length <= 150 ? name : name[..150];
    }
}
