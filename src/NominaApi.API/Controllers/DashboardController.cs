using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NominaApi.API.Extensions;
using NominaApi.Application.Abstractions;
using NominaApi.Application.DTOs.Dashboard;

namespace NominaApi.API.Controllers;

[ApiController]
[Authorize]
[Route("api/dashboard")]
[Produces("application/json")]
public class DashboardController(IDashboardService dashboard) : ControllerBase
{
    /// <summary>KPIs y totales mensuales. Ej.: /api/dashboard/summary?year=2026&amp;rfc=XAXX010101000</summary>
    [HttpGet("summary")]
    public async Task<ActionResult<DashboardSummary>> Summary(
        [FromQuery] int? year, [FromQuery] string? rfc, CancellationToken ct) =>
        Ok(await dashboard.GetSummaryAsync(User.GetUserId(), year, rfc, ct));

    /// <summary>Años y empresas emisoras disponibles para el usuario.</summary>
    [HttpGet("filters")]
    public async Task<ActionResult<DashboardFilters>> Filters(CancellationToken ct) =>
        Ok(await dashboard.GetFiltersAsync(User.GetUserId(), ct));
}
