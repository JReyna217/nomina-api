using NominaApi.Domain.Enums;

namespace NominaApi.Domain.Entities;

public class CfdiNomina
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string Uuid { get; set; } = string.Empty;
    public CfdiVersion Version { get; set; }
    public TipoNomina TipoNomina { get; set; }
    public string? Serie { get; set; }
    public string? Folio { get; set; }

    public DateTime FechaEmision { get; set; }
    public DateTime FechaTimbrado { get; set; }
    public DateOnly FechaPago { get; set; }
    public DateOnly FechaInicialPago { get; set; }
    public DateOnly FechaFinalPago { get; set; }
    public decimal NumDiasPagados { get; set; }

    public string EmisorRfc { get; set; } = string.Empty;
    public string EmisorNombre { get; set; } = string.Empty;
    public string ReceptorRfc { get; set; } = string.Empty;
    public string ReceptorNombre { get; set; } = string.Empty;

    /// <summary>CURP del receptor cifrada con AES-256.</summary>
    public string? EncryptedReceptorCurp { get; set; }

    /// <summary>NSS del receptor cifrado con AES-256.</summary>
    public string? EncryptedReceptorNss { get; set; }

    public decimal TotalPercepciones { get; set; }
    public decimal TotalDeducciones { get; set; }
    public decimal TotalOtrosPagos { get; set; }
    public decimal NetoPagado { get; set; }

    public DateTime CreatedAt { get; set; }

    public User User { get; set; } = null!;
    public ICollection<CfdiNominaPartida> Partidas { get; set; } = new List<CfdiNominaPartida>();
}
