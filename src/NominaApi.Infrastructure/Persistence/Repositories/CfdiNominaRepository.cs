using Microsoft.EntityFrameworkCore;
using Npgsql;
using NominaApi.Application.Abstractions;
using NominaApi.Application.DTOs.Dashboard;
using NominaApi.Domain.Entities;

namespace NominaApi.Infrastructure.Persistence.Repositories;

public sealed class CfdiNominaRepository(ApplicationDbContext db) : ICfdiNominaRepository
{
    public async Task<bool> TryAddAsync(CfdiNomina cfdi, CancellationToken ct = default)
    {
        if (await db.CfdiNominas.AnyAsync(c => c.UserId == cfdi.UserId && c.Uuid == cfdi.Uuid, ct))
            return false;

        try
        {
            db.CfdiNominas.Add(cfdi);
            // SaveChanges ejecuta CFDI + partidas dentro de una única transacción: o se guarda todo o nada.
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return false; // carrera: otro request insertó el mismo (UserId, Uuid)
        }
        finally
        {
            // El contexto es compartido por todo el lote: se limpia para que un fallo no contamine el siguiente archivo.
            db.ChangeTracker.Clear();
        }
    }

    public async Task<(IReadOnlyList<CfdiNomina> Items, int Total)> ListAsync(
        Guid userId, int? year, string? rfc, int page, int pageSize, CancellationToken ct = default)
    {
        var query = Filtered(userId, year, rfc);
        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(c => c.FechaPago).ThenByDescending(c => c.CreatedAt)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(ct);
        return (items, total);
    }

    public Task<CfdiNomina?> GetByIdAsync(Guid userId, Guid id, CancellationToken ct = default) =>
        db.CfdiNominas.AsNoTracking()
            .Include(c => c.Partidas)
            .FirstOrDefaultAsync(c => c.UserId == userId && c.Id == id, ct);

    public async Task<DashboardFilters> GetFiltersAsync(Guid userId, CancellationToken ct = default)
    {
        var years = await YearsQuery(userId).ToListAsync(ct);
        var emisores = await EmisoresQuery(userId).ToListAsync(ct);
        return new DashboardFilters(years, emisores);
    }

    internal IQueryable<int> YearsQuery(Guid userId) =>
        db.CfdiNominas.AsNoTracking().Where(c => c.UserId == userId)
            .Select(c => c.FechaPago.Year).Distinct()
            .OrderByDescending(y => y);

    // El OrderBy va antes de proyectar al record: EF no traduce ordenar sobre un constructor.
    internal IQueryable<EmisorOption> EmisoresQuery(Guid userId) =>
        db.CfdiNominas.AsNoTracking().Where(c => c.UserId == userId)
            .GroupBy(c => c.EmisorRfc)
            .OrderBy(g => g.Max(c => c.EmisorNombre))
            .Select(g => new EmisorOption(g.Key, g.Max(c => c.EmisorNombre)!));

    public async Task<IReadOnlyList<MonthlyTotals>> GetMonthlyTotalsAsync(
        Guid userId, int year, string? rfc, CancellationToken ct = default) =>
        await MonthlyTotalsQuery(userId, year, rfc).ToListAsync(ct);

    internal IQueryable<MonthlyTotals> MonthlyTotalsQuery(Guid userId, int year, string? rfc) =>
        Filtered(userId, year, rfc)
            .GroupBy(c => c.FechaPago.Month)
            .OrderBy(g => g.Key)
            .Select(g => new MonthlyTotals(
                g.Key,
                g.Sum(c => c.TotalPercepciones),
                g.Sum(c => c.TotalDeducciones),
                g.Sum(c => c.TotalOtrosPagos),
                g.Sum(c => c.NetoPagado),
                g.Count()));

    /// <summary>Base de toda consulta: siempre restringida al usuario autenticado.</summary>
    internal IQueryable<CfdiNomina> Filtered(Guid userId, int? year, string? rfc)
    {
        var q = db.CfdiNominas.AsNoTracking().Where(c => c.UserId == userId);

        if (year is { } y)
        {
            var from = new DateOnly(y, 1, 1);
            var to = new DateOnly(y + 1, 1, 1);
            q = q.Where(c => c.FechaPago >= from && c.FechaPago < to);
        }

        if (!string.IsNullOrEmpty(rfc))
            q = q.Where(c => c.EmisorRfc == rfc);

        return q;
    }
}
