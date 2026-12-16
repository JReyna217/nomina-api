using Microsoft.EntityFrameworkCore;
using NominaApi.Domain.Entities;

namespace NominaApi.Infrastructure.Persistence;

public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<CfdiNomina> CfdiNominas => Set<CfdiNomina>();
    public DbSet<CfdiNominaPartida> CfdiNominaPartidas => Set<CfdiNominaPartida>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }
}
