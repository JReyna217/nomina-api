using System.ComponentModel.DataAnnotations.Schema;
using NominaApi.Domain.Enums;

namespace NominaApi.Domain.Entities;

public class CfdiNominaPartida
{
    public Guid Id { get; set; }
    public Guid CfdiNominaId { get; set; }
    public TipoMovimientoNomina TipoMovimiento { get; set; }
    public string ClaveSat { get; set; } = string.Empty;
    public string ClaveInterna { get; set; } = string.Empty;
    public string Concepto { get; set; } = string.Empty;

    /// <summary>Percepciones: ImporteGravado. Deducciones/OtrosPagos: Importe.</summary>
    public decimal ImporteGravado { get; set; }

    /// <summary>Percepciones: ImporteExento. 0 en Deducciones/OtrosPagos.</summary>
    public decimal ImporteExento { get; set; }

    [NotMapped]
    public decimal TotalImporte => ImporteGravado + ImporteExento;

    public CfdiNomina CfdiNomina { get; set; } = null!;
}
