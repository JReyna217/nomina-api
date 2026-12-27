namespace NominaApi.Application.DTOs.Dashboard;

public sealed record EmisorOption(string Rfc, string Nombre, IReadOnlyList<int> Years);

public sealed record DashboardFilters(IReadOnlyList<int> Years, IReadOnlyList<EmisorOption> Emisores);

public sealed record MonthlyTotals(
    int Month,
    decimal Percepciones,
    decimal Deducciones,
    decimal OtrosPagos,
    decimal IngresoNeto,
    int Cfdis);

public sealed record DashboardSummary(
    int Year,
    string? Rfc,
    int CfdiCount,
    decimal IngresoNetoTotal,
    /// <summary>Ingreso neto total / meses del año con al menos un CFDI.</summary>
    decimal SueldoPromedioMensual,
    decimal TotalPercepciones,
    decimal TotalDeducciones,
    decimal TotalOtrosPagos,
    IReadOnlyList<MonthlyTotals> Monthly);
