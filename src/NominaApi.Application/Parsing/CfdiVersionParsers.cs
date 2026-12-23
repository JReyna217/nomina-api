using NominaApi.Application.Abstractions;
using NominaApi.Domain.Enums;

namespace NominaApi.Application.Parsing;

public sealed class Cfdi33NominaParser(IEncryptionService encryption) : CfdiNominaParserBase(encryption)
{
    public override CfdiVersion Version => CfdiVersion.V33;
    protected override string CfdiNamespace => "http://www.sat.gob.mx/cfd/3";
    protected override string VersionText => "3.3";
}

public sealed class Cfdi40NominaParser(IEncryptionService encryption) : CfdiNominaParserBase(encryption)
{
    public override CfdiVersion Version => CfdiVersion.V40;
    protected override string CfdiNamespace => "http://www.sat.gob.mx/cfd/4";
    protected override string VersionText => "4.0";
}
