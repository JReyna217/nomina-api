using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NominaApi.Application.Abstractions;
using NominaApi.Application.DTOs.Cfdi;
using NominaApi.Application.DTOs.Dashboard;
using NominaApi.Application.Exceptions;
using NominaApi.Application.Parsing;
using NominaApi.Application.Services;
using NominaApi.Application.Settings;
using NominaApi.Domain.Entities;
using NominaApi.Domain.Enums;
using NominaApi.Infrastructure.Security;

namespace NominaApi.Tests;

internal static class CfdiSamples
{
    public static string Build(string version, string uuid = "6B1A2C3D-1111-2222-3333-444455556666",
        string tipoNomina = "O", string fechaPago = "2026-03-15", bool withNomina = true, string? extra = null)
    {
        var ns = version == "4.0" ? "http://www.sat.gob.mx/cfd/4" : "http://www.sat.gob.mx/cfd/3";
        var nomina = withNomina ? $"""
          <nomina12:Nomina Version="1.2" TipoNomina="{tipoNomina}" FechaPago="{fechaPago}" FechaInicialPago="2026-03-01" FechaFinalPago="2026-03-15" NumDiasPagados="15" TotalPercepciones="10500.00" TotalDeducciones="1500.50" TotalOtrosPagos="200.00">
            <nomina12:Receptor Curp="XEXX010101HNEXXXA4" NumSeguridadSocial="12345678901" />
            <nomina12:Percepciones TotalSueldos="10500.00" TotalGravado="10000.00" TotalExento="500.00">
              <nomina12:Percepcion TipoPercepcion="001" Clave="P01" Concepto="Sueldos" ImporteGravado="10000.00" ImporteExento="0.00" />
              <nomina12:Percepcion TipoPercepcion="038" Clave="P02" Concepto="Vales" ImporteGravado="0.00" ImporteExento="500.00" />
            </nomina12:Percepciones>
            <nomina12:Deducciones TotalOtrasDeducciones="500.50" TotalImpuestosRetenidos="1000.00">
              <nomina12:Deduccion TipoDeduccion="002" Clave="D01" Concepto="ISR" Importe="1000.00" />
              <nomina12:Deduccion TipoDeduccion="001" Clave="D02" Concepto="IMSS" Importe="500.50" />
            </nomina12:Deducciones>
            <nomina12:OtrosPagos>
              <nomina12:OtroPago TipoOtroPago="002" Clave="O01" Concepto="Subsidio al empleo" Importe="200.00" />
            </nomina12:OtrosPagos>
          </nomina12:Nomina>
        """ : "";

        return $"""
        <?xml version="1.0" encoding="utf-8"?>
        {extra}<cfdi:Comprobante xmlns:cfdi="{ns}" xmlns:nomina12="http://www.sat.gob.mx/nomina12" xmlns:tfd="http://www.sat.gob.mx/TimbreFiscalDigital" Version="{version}" Serie="A" Folio="123" Fecha="2026-03-15T10:30:00" TipoDeComprobante="N" Total="9200.00">
          <cfdi:Emisor Rfc="EKU9003173C9" Nombre="Empresa Demo SA de CV" />
          <cfdi:Receptor Rfc="XAXX010101000" Nombre="Juan Perez" />
          <cfdi:Complemento>
        {nomina}
            <tfd:TimbreFiscalDigital Version="1.1" UUID="{uuid}" FechaTimbrado="2026-03-15T11:00:00" />
          </cfdi:Complemento>
        </cfdi:Comprobante>
        """;
    }

    public static byte[] Bytes(string xml) => Encoding.UTF8.GetBytes(xml);
}

public class CfdiParserTests
{
    private static readonly AesEncryptionService Enc = new(new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        { ["SecuritySettings:EncryptionMasterKey"] = Convert.ToBase64String(new byte[32]) }).Build());

    private static CfdiNominaParserFactory Factory() =>
        new([new Cfdi33NominaParser(Enc), new Cfdi40NominaParser(Enc)]);

    [Theory]
    [InlineData("3.3", CfdiVersion.V33)]
    [InlineData("4.0", CfdiVersion.V40)]
    public void Factory_PicksStrategyByVersion_AndParses(string version, CfdiVersion expected)
    {
        var xml = CfdiSamples.Bytes(CfdiSamples.Build(version));
        var parser = Factory().Create(xml);
        Assert.Equal(expected, parser.Version);

        var c = parser.Parse(xml);
        Assert.Equal(expected, c.Version);
        Assert.Equal("6B1A2C3D-1111-2222-3333-444455556666", c.Uuid);
        Assert.Equal(TipoNomina.Ordinaria, c.TipoNomina);
        Assert.Equal("A", c.Serie);
        Assert.Equal(new DateOnly(2026, 3, 15), c.FechaPago);
        Assert.Equal(new DateOnly(2026, 3, 1), c.FechaInicialPago);
        Assert.Equal(15m, c.NumDiasPagados);
        Assert.Equal("EKU9003173C9", c.EmisorRfc);
        Assert.Equal("Juan Perez", c.ReceptorNombre);
        Assert.Equal(9200m, c.NetoPagado);
        Assert.Equal(10500m, c.TotalPercepciones);
        Assert.Equal(1500.50m, c.TotalDeducciones);
        Assert.Equal(200m, c.TotalOtrosPagos);
        Assert.Equal(new DateTime(2026, 3, 15, 11, 0, 0, DateTimeKind.Utc), c.FechaTimbrado);

        Assert.Equal(5, c.Partidas.Count);
        var vales = c.Partidas.Single(p => p.ClaveSat == "038");
        Assert.Equal(TipoMovimientoNomina.Percepcion, vales.TipoMovimiento);
        Assert.Equal(0m, vales.ImporteGravado);
        Assert.Equal(500m, vales.ImporteExento);
        Assert.Equal(500m, vales.TotalImporte);
        var isr = c.Partidas.Single(p => p.ClaveSat == "002" && p.TipoMovimiento == TipoMovimientoNomina.Deduccion);
        Assert.Equal(1000m, isr.ImporteGravado); // Importe de deducción en ImporteGravado
        Assert.Equal(0m, isr.ImporteExento);
        Assert.Single(c.Partidas, p => p.TipoMovimiento == TipoMovimientoNomina.OtroPago);

        // CURP/NSS cifrados y recuperables
        Assert.NotEqual("XEXX010101HNEXXXA4", c.EncryptedReceptorCurp);
        Assert.Equal("XEXX010101HNEXXXA4", Enc.Decrypt(c.EncryptedReceptorCurp!));
        Assert.Equal("12345678901", Enc.Decrypt(c.EncryptedReceptorNss!));
    }

    [Fact]
    public void Parses_ExtraordinaryPayroll()
    {
        var xml = CfdiSamples.Bytes(CfdiSamples.Build("4.0", tipoNomina: "E"));
        Assert.Equal(TipoNomina.Extraordinaria, Factory().Create(xml).Parse(xml).TipoNomina);
    }

    [Fact]
    public void Rejects_Xxe_DtdAndExternalEntities()
    {
        var evil = CfdiSamples.Build("4.0", extra: "<!DOCTYPE foo [<!ENTITY xxe SYSTEM \"file:///etc/passwd\">]>\n")
            .Replace("Nombre=\"Juan Perez\"", "Nombre=\"&xxe;\"");
        var bytes = CfdiSamples.Bytes(evil);
        Assert.Throws<CfdiValidationException>(() => Factory().Create(bytes));
        Assert.Throws<CfdiValidationException>(() => new Cfdi40NominaParser(Enc).Parse(bytes));
    }

    [Fact]
    public void Rejects_BillionLaughs()
    {
        var bomb = """
        <?xml version="1.0"?><!DOCTYPE lolz [<!ENTITY a "aaaaaaaaaa"><!ENTITY b "&a;&a;&a;&a;&a;&a;&a;&a;">]><lolz>&b;</lolz>
        """;
        Assert.Throws<CfdiValidationException>(() => Factory().Create(CfdiSamples.Bytes(bomb)));
    }

    [Fact]
    public void Rejects_UnsupportedVersion_WrongNamespace_MissingNomina_NotXml()
    {
        Assert.Throws<CfdiValidationException>(() =>
            Factory().Create(CfdiSamples.Bytes(CfdiSamples.Build("4.0").Replace("Version=\"4.0\"", "Version=\"3.2\""))));

        // Versión 4.0 pero namespace de 3.x
        var wrongNs = CfdiSamples.Bytes(CfdiSamples.Build("4.0").Replace("cfd/4", "cfd/3"));
        Assert.Throws<CfdiValidationException>(() => Factory().Create(wrongNs).Parse(wrongNs));

        var noNomina = CfdiSamples.Bytes(CfdiSamples.Build("3.3", withNomina: false));
        Assert.Throws<CfdiValidationException>(() => Factory().Create(noNomina).Parse(noNomina));

        Assert.Throws<CfdiValidationException>(() => Factory().Create(CfdiSamples.Bytes("esto no es xml")));
    }
}

public class CfdiBatchProcessorTests
{
    private sealed class FakeRepo : ICfdiNominaRepository
    {
        public List<CfdiNomina> Saved { get; } = [];
        public Func<CfdiNomina, bool>? Fail { get; set; }

        public Task<bool> TryAddAsync(CfdiNomina c, CancellationToken ct = default)
        {
            if (Fail?.Invoke(c) == true) throw new InvalidOperationException("boom");
            if (Saved.Any(s => s.UserId == c.UserId && s.Uuid == c.Uuid)) return Task.FromResult(false);
            Saved.Add(c);
            return Task.FromResult(true);
        }

        public Task<(IReadOnlyList<CfdiNomina>, int)> ListAsync(Guid u, int? y, string? r, int p, int ps, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<CfdiNomina?> GetByIdAsync(Guid u, Guid id, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<DashboardFilters> GetFiltersAsync(Guid u, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<IReadOnlyList<MonthlyTotals>> GetMonthlyTotalsAsync(Guid u, int y, string? r, CancellationToken ct = default) => throw new NotImplementedException();
    }

    private static (CfdiBatchProcessorService svc, FakeRepo repo) Create(int maxKb = 512, int maxFiles = 5)
    {
        var enc = new AesEncryptionService(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            { ["SecuritySettings:EncryptionMasterKey"] = Convert.ToBase64String(new byte[32]) }).Build());
        var factory = new CfdiNominaParserFactory([new Cfdi33NominaParser(enc), new Cfdi40NominaParser(enc)]);
        var repo = new FakeRepo();
        var svc = new CfdiBatchProcessorService(factory, repo,
            Options.Create(new UploadSettings { MaxFileSizeKb = maxKb, MaxFilesPerBatch = maxFiles }),
            NullLogger<CfdiBatchProcessorService>.Instance);
        return (svc, repo);
    }

    private static CfdiFileInput File(string name, string content) =>
        File(name, Encoding.UTF8.GetBytes(content));

    private static CfdiFileInput File(string name, byte[] bytes) =>
        new(name, bytes.Length, () => new MemoryStream(bytes));

    [Fact]
    public async Task Batch_ReportsSuccessDuplicateAndErrors_WithoutAborting()
    {
        var (svc, repo) = Create(maxKb: 8, maxFiles: 10);
        var user = Guid.NewGuid();
        var good = CfdiSamples.Build("4.0");
        var other = CfdiSamples.Build("3.3", uuid: "AAAAAAAA-0000-0000-0000-000000000001");

        var result = await svc.ProcessAsync(user,
        [
            File("ok.xml", good),
            File("dup.xml", good),                    // mismo UUID → duplicado
            File("bad.xml", "<nope/>"),               // XML inválido para CFDI
            File("notxml.txt", good),                 // extensión incorrecta
            File("huge.xml", new string('x', 9 * 1024)), // excede 8 KB
            File("other.xml", other)
        ]);

        Assert.Equal(6, result.Total);
        Assert.Equal(2, result.Processed);
        Assert.Equal(1, result.Duplicates);
        Assert.Equal(3, result.Errors);
        Assert.Equal(UploadStatus.Duplicate, result.Files[1].Status);
        Assert.All(repo.Saved, c => Assert.Equal(user, c.UserId));
        Assert.All(repo.Saved.SelectMany(c => c.Partidas), p => Assert.NotEqual(Guid.Empty, p.CfdiNominaId));
    }

    [Fact]
    public async Task Duplicates_AreScopedPerUser()
    {
        var (svc, repo) = Create();
        var xml = CfdiSamples.Build("4.0");
        var a = await svc.ProcessAsync(Guid.NewGuid(), [File("a.xml", xml)]);
        var b = await svc.ProcessAsync(Guid.NewGuid(), [File("a.xml", xml)]);
        Assert.Equal(1, a.Processed);
        Assert.Equal(1, b.Processed); // otro usuario puede subir el mismo UUID
        Assert.Equal(2, repo.Saved.Count);
    }

    [Fact]
    public async Task UnexpectedFailure_IsReportedPerFile_AndDoesNotLeakDetails()
    {
        var (svc, repo) = Create();
        repo.Fail = c => c.Uuid.StartsWith("AAAA");
        var result = await svc.ProcessAsync(Guid.NewGuid(),
        [
            File("boom.xml", CfdiSamples.Build("4.0", uuid: "AAAAAAAA-0000-0000-0000-000000000009")),
            File("fine.xml", CfdiSamples.Build("4.0"))
        ]);
        Assert.Equal(UploadStatus.Error, result.Files[0].Status);
        Assert.DoesNotContain("boom", result.Files[0].Message);
        Assert.Equal(UploadStatus.Success, result.Files[1].Status);
    }

    [Fact]
    public async Task SanitizesFileNames_AndEnforcesBatchLimits()
    {
        var (svc, _) = Create(maxFiles: 2);
        var r = await svc.ProcessAsync(Guid.NewGuid(), [File("..\\..\\etc\\passwd.txt", "x")]);
        Assert.Equal("passwd.txt", r.Files[0].FileName);

        await Assert.ThrowsAsync<BadRequestException>(() => svc.ProcessAsync(Guid.NewGuid(), []));
        await Assert.ThrowsAsync<BadRequestException>(() => svc.ProcessAsync(Guid.NewGuid(),
            [File("1.xml", "x"), File("2.xml", "x"), File("3.xml", "x")]));
    }
}
