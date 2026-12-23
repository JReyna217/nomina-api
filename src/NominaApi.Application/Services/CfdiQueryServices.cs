using NominaApi.Application.Abstractions;
using NominaApi.Application.DTOs.Cfdi;
using NominaApi.Application.DTOs.Dashboard;
using NominaApi.Application.Exceptions;

namespace NominaApi.Application.Services;

public sealed class CfdiService(ICfdiNominaRepository repository, IEncryptionService encryption) : ICfdiService
{
    public async Task<PagedResult<CfdiListItem>> ListAsync(
        Guid userId, int? year, string? rfc, int page, int pageSize, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var (items, total) = await repository.ListAsync(userId, year, NormalizeRfc(rfc), page, pageSize, ct);

        var dtos = items.Select(c => new CfdiListItem(
            c.Id, c.Uuid, (int)c.Version, (int)c.TipoNomina, c.Serie, c.Folio,
            c.FechaPago, c.FechaInicialPago, c.FechaFinalPago,
            c.EmisorRfc, c.EmisorNombre,
            c.TotalPercepciones, c.TotalDeducciones, c.TotalOtrosPagos, c.NetoPagado)).ToList();

        return new PagedResult<CfdiListItem>(dtos, page, pageSize, total);
    }

    public async Task<CfdiDetail> GetAsync(Guid userId, Guid id, CancellationToken ct = default)
    {
        // Filtra por userId: un CFDI ajeno es indistinguible de uno inexistente (404).
        var c = await repository.GetByIdAsync(userId, id, ct)
            ?? throw new NotFoundException("CFDI no encontrado.");

        return new CfdiDetail(
            c.Id, c.Uuid, (int)c.Version, (int)c.TipoNomina, c.Serie, c.Folio,
            c.FechaEmision, c.FechaTimbrado, c.FechaPago, c.FechaInicialPago, c.FechaFinalPago,
            c.NumDiasPagados, c.EmisorRfc, c.EmisorNombre, c.ReceptorRfc, c.ReceptorNombre,
            c.EncryptedReceptorCurp is null ? null : encryption.Decrypt(c.EncryptedReceptorCurp),
            c.EncryptedReceptorNss is null ? null : encryption.Decrypt(c.EncryptedReceptorNss),
            c.TotalPercepciones, c.TotalDeducciones, c.TotalOtrosPagos, c.NetoPagado, c.CreatedAt,
            c.Partidas
                .OrderBy(p => p.TipoMovimiento).ThenBy(p => p.ClaveSat)
                .Select(p => new CfdiPartidaDto((int)p.TipoMovimiento, p.ClaveSat, p.ClaveInterna, p.Concepto,
                    p.ImporteGravado, p.ImporteExento, p.TotalImporte))
                .ToList());
    }

    internal static string? NormalizeRfc(string? rfc) =>
        string.IsNullOrWhiteSpace(rfc) ? null : rfc.Trim().ToUpperInvariant();
}

public sealed class DashboardService(ICfdiNominaRepository repository) : IDashboardService
{
    public Task<DashboardFilters> GetFiltersAsync(Guid userId, CancellationToken ct = default) =>
        repository.GetFiltersAsync(userId, ct);

    public async Task<DashboardSummary> GetSummaryAsync(Guid userId, int? year, string? rfc, CancellationToken ct = default)
    {
        if (year is < 2000 or > 2100)
            throw new BadRequestException("El año es inválido.");

        rfc = CfdiService.NormalizeRfc(rfc);

        if (year is null)
        {
            var filters = await repository.GetFiltersAsync(userId, ct);
            year = filters.Years.Count > 0 ? filters.Years[0] : DateTime.UtcNow.Year;
        }

        var rows = await repository.GetMonthlyTotalsAsync(userId, year.Value, rfc, ct);

        // 12 meses siempre presentes (en cero si no hay datos) para graficar de corrido.
        var monthly = Enumerable.Range(1, 12)
            .Select(m => rows.FirstOrDefault(r => r.Month == m) ?? new MonthlyTotals(m, 0, 0, 0, 0, 0))
            .ToList();

        var monthsWithData = monthly.Count(m => m.Cfdis > 0);
        var neto = monthly.Sum(m => m.IngresoNeto);

        return new DashboardSummary(
            year.Value, rfc,
            monthly.Sum(m => m.Cfdis),
            neto,
            monthsWithData == 0 ? 0m : Math.Round(neto / monthsWithData, 4),
            monthly.Sum(m => m.Percepciones),
            monthly.Sum(m => m.Deducciones),
            monthly.Sum(m => m.OtrosPagos),
            monthly);
    }
}
