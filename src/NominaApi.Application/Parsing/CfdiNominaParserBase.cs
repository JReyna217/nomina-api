using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using NominaApi.Application.Abstractions;
using NominaApi.Domain.Entities;
using NominaApi.Domain.Enums;

namespace NominaApi.Application.Parsing;

/// <summary>Lógica común de extracción; cada versión aporta su namespace de cfdi:Comprobante.</summary>
public abstract class CfdiNominaParserBase(IEncryptionService encryption) : ICfdiNominaParser
{
    protected const string Nomina12Ns = "http://www.sat.gob.mx/nomina12";
    protected const string TfdNs = "http://www.sat.gob.mx/TimbreFiscalDigital";

    public abstract CfdiVersion Version { get; }
    protected abstract string CfdiNamespace { get; }
    protected abstract string VersionText { get; }

    public CfdiNomina Parse(byte[] xml)
    {
        XDocument doc;
        try
        {
            using var reader = SecureXml.CreateReader(xml);
            doc = XDocument.Load(reader, LoadOptions.None);
        }
        catch (XmlException)
        {
            throw new CfdiValidationException("El archivo no es un XML válido (o contiene una DTD, lo cual está prohibido).");
        }

        var cfdi = (XNamespace)CfdiNamespace;
        var nom = (XNamespace)Nomina12Ns;
        var tfdNs = (XNamespace)TfdNs;

        var root = doc.Root;
        if (root is null || root.Name != cfdi + "Comprobante")
            throw new CfdiValidationException(
                $"El nodo raíz no es cfdi:Comprobante con el namespace oficial del SAT ({CfdiNamespace}).");

        if (Attr(root, "Version") != VersionText)
            throw new CfdiValidationException($"La versión del CFDI no corresponde a {VersionText}.");

        if (Attr(root, "TipoDeComprobante") != "N")
            throw new CfdiValidationException("El CFDI no es de tipo Nómina (TipoDeComprobante debe ser \"N\").");

        var nomina = root.Element(cfdi + "Complemento")?.Element(nom + "Nomina")
            ?? throw new CfdiValidationException("El CFDI no contiene el complemento nomina12:Nomina.");

        var tfd = root.Element(cfdi + "Complemento")?.Element(tfdNs + "TimbreFiscalDigital")
            ?? throw new CfdiValidationException("El CFDI no está timbrado (falta tfd:TimbreFiscalDigital).");

        var emisor = root.Element(cfdi + "Emisor")
            ?? throw new CfdiValidationException("Falta el nodo cfdi:Emisor.");
        var receptor = root.Element(cfdi + "Receptor")
            ?? throw new CfdiValidationException("Falta el nodo cfdi:Receptor.");
        var nomReceptor = nomina.Element(nom + "Receptor");

        var uuid = Required(tfd, "UUID").ToUpperInvariant();
        if (uuid.Length > 36) throw new CfdiValidationException("UUID inválido.");

        var tipoNomina = Required(nomina, "TipoNomina") switch
        {
            "O" => TipoNomina.Ordinaria,
            "E" => TipoNomina.Extraordinaria,
            var other => throw new CfdiValidationException($"TipoNomina no soportado: \"{Truncate(other, 10)}\".")
        };

        var entity = new CfdiNomina
        {
            Uuid = uuid,
            Version = Version,
            TipoNomina = tipoNomina,
            Serie = Optional(root, "Serie", 25),
            Folio = Optional(root, "Folio", 40),
            FechaEmision = ParseDateTime(root, "Fecha"),
            FechaTimbrado = ParseDateTime(tfd, "FechaTimbrado"),
            FechaPago = ParseDate(nomina, "FechaPago"),
            FechaInicialPago = ParseDate(nomina, "FechaInicialPago"),
            FechaFinalPago = ParseDate(nomina, "FechaFinalPago"),
            NumDiasPagados = ParseDecimal(nomina, "NumDiasPagados", required: true),
            EmisorRfc = Required(emisor, "Rfc", 13),
            EmisorNombre = Attr(emisor, "Nombre") is { Length: > 0 } en ? Truncate(en, 254) : Required(emisor, "Rfc", 13),
            ReceptorRfc = Required(receptor, "Rfc", 13),
            ReceptorNombre = Attr(receptor, "Nombre") is { Length: > 0 } rn ? Truncate(rn, 254) : Required(receptor, "Rfc", 13),
            NetoPagado = ParseDecimal(root, "Total", required: true),
            CreatedAt = DateTime.UtcNow
        };

        // Datos sensibles: se cifran antes de salir del parser.
        var curp = Attr(nomReceptor, "Curp");
        var nss = Attr(nomReceptor, "NumSeguridadSocial");
        entity.EncryptedReceptorCurp = string.IsNullOrWhiteSpace(curp) ? null : encryption.Encrypt(curp.Trim().ToUpperInvariant());
        entity.EncryptedReceptorNss = string.IsNullOrWhiteSpace(nss) ? null : encryption.Encrypt(nss.Trim());

        // Partidas
        foreach (var p in nomina.Element(nom + "Percepciones")?.Elements(nom + "Percepcion") ?? [])
        {
            entity.Partidas.Add(NewPartida(TipoMovimientoNomina.Percepcion, p, "TipoPercepcion",
                ParseDecimal(p, "ImporteGravado", required: false),
                ParseDecimal(p, "ImporteExento", required: false)));
        }

        foreach (var d in nomina.Element(nom + "Deducciones")?.Elements(nom + "Deduccion") ?? [])
        {
            entity.Partidas.Add(NewPartida(TipoMovimientoNomina.Deduccion, d, "TipoDeduccion",
                ParseDecimal(d, "Importe", required: true), 0m));
        }

        foreach (var o in nomina.Element(nom + "OtrosPagos")?.Elements(nom + "OtroPago") ?? [])
        {
            entity.Partidas.Add(NewPartida(TipoMovimientoNomina.OtroPago, o, "TipoOtroPago",
                ParseDecimal(o, "Importe", required: true), 0m));
        }

        entity.TotalPercepciones = Total(nomina, "TotalPercepciones", entity, TipoMovimientoNomina.Percepcion);
        entity.TotalDeducciones = Total(nomina, "TotalDeducciones", entity, TipoMovimientoNomina.Deduccion);
        entity.TotalOtrosPagos = Total(nomina, "TotalOtrosPagos", entity, TipoMovimientoNomina.OtroPago);

        return entity;
    }

    // ------------------------------------------------------------------ helpers

    private static CfdiNominaPartida NewPartida(TipoMovimientoNomina tipo, XElement e, string claveSatAttr,
        decimal gravado, decimal exento) => new()
    {
        Id = Guid.NewGuid(),
        TipoMovimiento = tipo,
        ClaveSat = Required(e, claveSatAttr, 10),
        ClaveInterna = Required(e, "Clave", 20),
        Concepto = Truncate(Required(e, "Concepto"), 250),
        ImporteGravado = gravado,
        ImporteExento = exento
    };

    private static decimal Total(XElement nomina, string attr, CfdiNomina entity, TipoMovimientoNomina tipo) =>
        Attr(nomina, attr) is { Length: > 0 }
            ? ParseDecimal(nomina, attr, required: true)
            : entity.Partidas.Where(p => p.TipoMovimiento == tipo).Sum(p => p.TotalImporte);

    private static string? Attr(XElement? e, string name) => e?.Attribute(name)?.Value;

    private static string Required(XElement e, string name, int? maxLength = null)
    {
        var v = Attr(e, name)?.Trim();
        if (string.IsNullOrEmpty(v))
            throw new CfdiValidationException($"Falta el atributo obligatorio \"{name}\" en {e.Name.LocalName}.");
        if (maxLength is { } max && v.Length > max)
            throw new CfdiValidationException($"El atributo \"{name}\" excede {max} caracteres.");
        return v;
    }

    private static string? Optional(XElement e, string name, int maxLength)
    {
        var v = Attr(e, name)?.Trim();
        if (string.IsNullOrEmpty(v)) return null;
        if (v.Length > maxLength)
            throw new CfdiValidationException($"El atributo \"{name}\" excede {maxLength} caracteres.");
        return v;
    }

    private static decimal ParseDecimal(XElement e, string name, bool required)
    {
        var v = Attr(e, name);
        if (string.IsNullOrWhiteSpace(v))
        {
            if (required)
                throw new CfdiValidationException($"Falta el atributo obligatorio \"{name}\" en {e.Name.LocalName}.");
            return 0m;
        }

        if (!decimal.TryParse(v, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign,
                CultureInfo.InvariantCulture, out var d))
            throw new CfdiValidationException($"Valor numérico inválido en \"{name}\".");
        return d;
    }

    private static DateOnly ParseDate(XElement e, string name) =>
        DateOnly.TryParseExact(Required(e, name), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
            ? d
            : throw new CfdiValidationException($"Fecha inválida en \"{name}\" (se espera yyyy-MM-dd).");

    /// <summary>Las fechas del CFDI no traen zona horaria; se almacenan tal cual con Kind=Utc.</summary>
    private static DateTime ParseDateTime(XElement e, string name) =>
        DateTime.TryParseExact(Required(e, name), "yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var d)
            ? d
            : throw new CfdiValidationException($"Fecha/hora inválida en \"{name}\" (se espera yyyy-MM-ddTHH:mm:ss).");

    private static string Truncate(string s, int max) => s.Length <= max ? s : s[..max];
}
