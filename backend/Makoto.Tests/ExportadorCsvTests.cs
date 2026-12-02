using Makoto.Api.Services;

namespace Makoto.Tests;

/// <summary>T2-12 · Formato del CSV anonimizado (sin base de datos).</summary>
public class ExportadorCsvTests
{
    [Theory]
    [InlineData("=1+1", "'=1+1")]                 // inyección de fórmulas (OWASP)
    [InlineData("+57 999", "'+57 999")]
    [InlineData("-2", "'-2")]
    [InlineData("@SUMA(A1)", "'@SUMA(A1)")]
    [InlineData("hola, qué tal", "\"hola, qué tal\"")]
    [InlineData("dijo \"bien\"", "\"dijo \"\"bien\"\"\"")]
    [InlineData("línea 1\nlínea 2", "\"línea 1\nlínea 2\"")]
    [InlineData("normal", "normal")]
    public void Texto_SeEscapa(string entrada, string esperado) => Assert.Equal(esperado, ExportadorCsv.Campo(entrada));

    [Fact]
    public void Numeros_ConPuntoDecimal_YBooleanosComo01()
    {
        Assert.Equal("72.333", ExportadorCsv.Campo(72.33333));
        Assert.Equal("-3", ExportadorCsv.Campo(-3));                 // los números negativos no se tocan
        Assert.Equal("1", ExportadorCsv.Campo(true));
        Assert.Equal("", ExportadorCsv.Campo(null));
        Assert.Equal("2026-12-03", ExportadorCsv.Campo(new DateTime(2026, 12, 3, 15, 4, 5)));   // solo la fecha
    }

    [Fact]
    public void Generar_RespetaElOrdenDeColumnas_YDejaVaciosLosFaltantes()
    {
        var csv = ExportadorCsv.Generar(["participante", "pets_total", "comentario"],
        [
            new(new Dictionary<string, object?> { ["participante"] = "MK-1", ["pets_total"] = 80.5 }),
            new(new Dictionary<string, object?> { ["comentario"] = "=MAL()", ["participante"] = "MK-2" }),
        ]);

        Assert.Equal("participante,pets_total,comentario\r\nMK-1,80.5,\r\nMK-2,,'=MAL()\r\n", csv);
    }

    [Fact]
    public void Bytes_EmpiezanConBomUtf8() =>
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, ExportadorCsv.ComoBytes("a")[..3]);
}
