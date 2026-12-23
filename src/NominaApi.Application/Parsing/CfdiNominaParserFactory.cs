using System.Xml;
using NominaApi.Domain.Enums;

namespace NominaApi.Application.Parsing;

public sealed class CfdiNominaParserFactory(IEnumerable<ICfdiNominaParser> parsers) : ICfdiNominaParserFactory
{
    private readonly Dictionary<CfdiVersion, ICfdiNominaParser> _parsers = parsers.ToDictionary(p => p.Version);

    public ICfdiNominaParser Create(byte[] xml)
    {
        string? version;
        try
        {
            using var reader = SecureXml.CreateReader(xml);
            reader.MoveToContent();
            if (reader.NodeType != XmlNodeType.Element || reader.LocalName != "Comprobante")
                throw new CfdiValidationException("El nodo raíz no es cfdi:Comprobante.");
            version = reader.GetAttribute("Version");
        }
        catch (XmlException)
        {
            throw new CfdiValidationException("El archivo no es un XML válido (o contiene una DTD, lo cual está prohibido).");
        }

        var key = version switch
        {
            "3.3" => CfdiVersion.V33,
            "4.0" => CfdiVersion.V40,
            _ => throw new CfdiValidationException("Versión de CFDI no soportada (solo 3.3 y 4.0).")
        };

        return _parsers.TryGetValue(key, out var parser)
            ? parser
            : throw new CfdiValidationException("Versión de CFDI no soportada.");
    }
}
