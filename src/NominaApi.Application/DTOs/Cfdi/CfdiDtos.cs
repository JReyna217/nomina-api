using System.Text.Json.Serialization;
using NominaApi.Domain.Enums;

namespace NominaApi.Application.DTOs.Cfdi;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum UploadStatus
{
    Success,
    Duplicate,
    Error
}

public sealed record CfdiFileResult(string FileName, UploadStatus Status, string? Uuid, string? Message);

public sealed record CfdiBatchResult(
    int Total,
    int Processed,
    int Duplicates,
    int Errors,
    IReadOnlyList<CfdiFileResult> Files);

/// <summary>Archivo recibido; el contenido se abre de forma diferida para controlar el tamaño leído.</summary>
public sealed record CfdiFileInput(string FileName, long Length, Func<Stream> OpenRead);

public sealed record CfdiListItem(
    Guid Id,
    string Uuid,
    int Version,
    int TipoNomina,
    string? Serie,
    string? Folio,
    DateOnly FechaPago,
    DateOnly FechaInicialPago,
    DateOnly FechaFinalPago,
    string EmisorRfc,
    string EmisorNombre,
    decimal TotalPercepciones,
    decimal TotalDeducciones,
    decimal TotalOtrosPagos,
    decimal NetoPagado);

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);

public sealed record CfdiPartidaDto(
    int TipoMovimiento,
    string ClaveSat,
    string ClaveInterna,
    string Concepto,
    decimal ImporteGravado,
    decimal ImporteExento,
    decimal TotalImporte);

public sealed record CfdiDetail(
    Guid Id,
    string Uuid,
    int Version,
    int TipoNomina,
    string? Serie,
    string? Folio,
    DateTime FechaEmision,
    DateTime FechaTimbrado,
    DateOnly FechaPago,
    DateOnly FechaInicialPago,
    DateOnly FechaFinalPago,
    decimal NumDiasPagados,
    string EmisorRfc,
    string EmisorNombre,
    string ReceptorRfc,
    string ReceptorNombre,
    string? ReceptorCurp,
    string? ReceptorNss,
    decimal TotalPercepciones,
    decimal TotalDeducciones,
    decimal TotalOtrosPagos,
    decimal NetoPagado,
    DateTime CreatedAt,
    IReadOnlyList<CfdiPartidaDto> Partidas);
