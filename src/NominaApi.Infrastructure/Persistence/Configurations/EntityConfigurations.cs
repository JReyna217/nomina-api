using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NominaApi.Domain.Entities;

namespace NominaApi.Infrastructure.Persistence.Configurations;

public class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> b)
    {
        b.ToTable("users");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityByDefaultColumn(); // id secuencial (identity)
        b.Property(x => x.Email).IsRequired().HasMaxLength(150);
        b.HasIndex(x => x.Email).IsUnique();
        b.Property(x => x.PasswordHash).IsRequired().HasMaxLength(256);
        b.Property(x => x.FullName).IsRequired().HasMaxLength(150);
        b.Property(x => x.MfaEnabled).HasDefaultValue(false);
        b.Property(x => x.EncryptedMfaSecret).HasMaxLength(512);
        b.Property(x => x.RecoveryCodesHash).HasMaxLength(1024);
        b.Property(x => x.CreatedAt).IsRequired();
    }
}

public class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> b)
    {
        b.ToTable("refresh_tokens");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityByDefaultColumn(); // id secuencial (identity)
        b.Property(x => x.TokenHash).IsRequired().HasMaxLength(256);
        b.HasIndex(x => x.TokenHash);
        b.HasOne(x => x.User)
            .WithMany(u => u.RefreshTokens)
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class CfdiNominaConfiguration : IEntityTypeConfiguration<CfdiNomina>
{
    public void Configure(EntityTypeBuilder<CfdiNomina> b)
    {
        b.ToTable("cfdi_nominas");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityByDefaultColumn(); // id secuencial (identity)

        b.Property(x => x.Uuid).IsRequired().HasMaxLength(36);
        b.HasIndex(x => new { x.UserId, x.Uuid }).IsUnique();
        b.HasIndex(x => x.EmisorRfc);

        b.Property(x => x.Version).HasConversion<int>();
        b.Property(x => x.TipoNomina).HasConversion<int>();

        b.Property(x => x.Serie).HasMaxLength(25);
        b.Property(x => x.Folio).HasMaxLength(40);

        b.Property(x => x.FechaPago).HasColumnType("date");
        b.Property(x => x.FechaInicialPago).HasColumnType("date");
        b.Property(x => x.FechaFinalPago).HasColumnType("date");
        b.Property(x => x.NumDiasPagados).HasPrecision(10, 3);

        b.Property(x => x.EmisorRfc).IsRequired().HasMaxLength(13);
        b.Property(x => x.EmisorNombre).IsRequired().HasMaxLength(254);
        b.Property(x => x.ReceptorRfc).IsRequired().HasMaxLength(13);
        b.Property(x => x.ReceptorNombre).IsRequired().HasMaxLength(254);
        b.Property(x => x.EncryptedReceptorCurp).HasMaxLength(512);
        b.Property(x => x.EncryptedReceptorNss).HasMaxLength(512);

        b.Property(x => x.TotalPercepciones).HasColumnType("numeric(18,4)").HasDefaultValue(0m);
        b.Property(x => x.TotalDeducciones).HasColumnType("numeric(18,4)").HasDefaultValue(0m);
        b.Property(x => x.TotalOtrosPagos).HasColumnType("numeric(18,4)").HasDefaultValue(0m);
        b.Property(x => x.NetoPagado).HasColumnType("numeric(18,4)");

        b.HasOne(x => x.User)
            .WithMany(u => u.CfdiNominas)
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class CfdiNominaPartidaConfiguration : IEntityTypeConfiguration<CfdiNominaPartida>
{
    public void Configure(EntityTypeBuilder<CfdiNominaPartida> b)
    {
        b.ToTable("cfdi_nomina_partidas");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityByDefaultColumn(); // id secuencial (identity)

        b.Property(x => x.TipoMovimiento).HasConversion<int>();
        b.Property(x => x.ClaveSat).IsRequired().HasMaxLength(10);
        b.Property(x => x.ClaveInterna).IsRequired().HasMaxLength(20);
        b.Property(x => x.Concepto).IsRequired().HasMaxLength(250);
        b.Property(x => x.ImporteGravado).HasColumnType("numeric(18,4)").HasDefaultValue(0m);
        b.Property(x => x.ImporteExento).HasColumnType("numeric(18,4)").HasDefaultValue(0m);
        b.Ignore(x => x.TotalImporte);

        b.HasOne(x => x.CfdiNomina)
            .WithMany(c => c.Partidas)
            .HasForeignKey(x => x.CfdiNominaId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
