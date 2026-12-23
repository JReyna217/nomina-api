using NominaApi.Application.DTOs.Dashboard;
using NominaApi.Domain.Entities;

namespace NominaApi.Application.Abstractions;

/// <summary>Todas las consultas reciben el userId: el aislamiento por usuario es obligatorio.</summary>
public interface ICfdiNominaRepository
{
    /// <summary>Inserta el CFDI con sus partidas de forma atómica. false si (UserId, Uuid) ya existe.</summary>
    Task<bool> TryAddAsync(CfdiNomina cfdi, CancellationToken ct = default);

    Task<(IReadOnlyList<CfdiNomina> Items, int Total)> ListAsync(
        Guid userId, int? year, string? rfc, int page, int pageSize, CancellationToken ct = default);

    Task<CfdiNomina?> GetByIdAsync(Guid userId, Guid id, CancellationToken ct = default);

    Task<DashboardFilters> GetFiltersAsync(Guid userId, CancellationToken ct = default);

    /// <summary>Totales por mes (solo meses con datos), agrupados por mes de FechaPago.</summary>
    Task<IReadOnlyList<MonthlyTotals>> GetMonthlyTotalsAsync(
        Guid userId, int year, string? rfc, CancellationToken ct = default);
}
