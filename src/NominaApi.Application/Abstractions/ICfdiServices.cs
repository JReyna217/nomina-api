using NominaApi.Application.DTOs.Cfdi;
using NominaApi.Application.DTOs.Dashboard;

namespace NominaApi.Application.Abstractions;

public interface ICfdiBatchProcessorService
{
    Task<CfdiBatchResult> ProcessAsync(Guid userId, IReadOnlyList<CfdiFileInput> files, CancellationToken ct = default);
}

public interface ICfdiService
{
    Task<PagedResult<CfdiListItem>> ListAsync(Guid userId, int? year, string? rfc, int page, int pageSize, CancellationToken ct = default);
    Task<CfdiDetail> GetAsync(Guid userId, Guid id, CancellationToken ct = default);
}

public interface IDashboardService
{
    Task<DashboardFilters> GetFiltersAsync(Guid userId, CancellationToken ct = default);
    Task<DashboardSummary> GetSummaryAsync(Guid userId, int? year, string? rfc, CancellationToken ct = default);
}
