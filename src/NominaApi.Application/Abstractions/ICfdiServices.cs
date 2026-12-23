using NominaApi.Application.DTOs.Cfdi;
using NominaApi.Application.DTOs.Dashboard;

namespace NominaApi.Application.Abstractions;

public interface ICfdiBatchProcessorService
{
    Task<CfdiBatchResult> ProcessAsync(int userId, IReadOnlyList<CfdiFileInput> files, CancellationToken ct = default);
}

public interface ICfdiService
{
    Task<PagedResult<CfdiListItem>> ListAsync(int userId, int? year, string? rfc, int page, int pageSize, CancellationToken ct = default);
    Task<CfdiDetail> GetAsync(int userId, int id, CancellationToken ct = default);
}

public interface IDashboardService
{
    Task<DashboardFilters> GetFiltersAsync(int userId, CancellationToken ct = default);
    Task<DashboardSummary> GetSummaryAsync(int userId, int? year, string? rfc, CancellationToken ct = default);
}
