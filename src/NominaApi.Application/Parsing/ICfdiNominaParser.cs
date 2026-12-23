using NominaApi.Domain.Entities;
using NominaApi.Domain.Enums;

namespace NominaApi.Application.Parsing;

/// <summary>Strategy: un parser por versión de CFDI.</summary>
public interface ICfdiNominaParser
{
    CfdiVersion Version { get; }

    /// <summary>Parsea el XML y devuelve la entidad (sin UserId). CURP y NSS salen cifrados.</summary>
    /// <exception cref="CfdiValidationException">El XML no es un CFDI de nómina válido.</exception>
    CfdiNomina Parse(byte[] xml);
}

/// <summary>Factory: inspecciona el atributo Version de cfdi:Comprobante y elige la estrategia.</summary>
public interface ICfdiNominaParserFactory
{
    /// <exception cref="CfdiValidationException">Versión no soportada o XML inválido.</exception>
    ICfdiNominaParser Create(byte[] xml);
}

/// <summary>Error de validación de un archivo CFDI; el mensaje es seguro para el cliente.</summary>
public sealed class CfdiValidationException(string message) : Exception(message);
