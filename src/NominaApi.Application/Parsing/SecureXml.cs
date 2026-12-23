using System.Xml;

namespace NominaApi.Application.Parsing;

internal static class SecureXml
{
    public const int MaxCharactersInDocument = 20_000_000;

    /// <summary>Anti-XXE: DTD prohibido y sin resolver de entidades externas.</summary>
    public static XmlReaderSettings CreateSettings() => new()
    {
        DtdProcessing = DtdProcessing.Prohibit,
        XmlResolver = null,
        MaxCharactersFromEntities = 0,
        MaxCharactersInDocument = MaxCharactersInDocument,
        IgnoreComments = true,
        IgnoreProcessingInstructions = true,
        CloseInput = false
    };

    public static XmlReader CreateReader(byte[] xml) =>
        XmlReader.Create(new MemoryStream(xml, writable: false), CreateSettings());
}
