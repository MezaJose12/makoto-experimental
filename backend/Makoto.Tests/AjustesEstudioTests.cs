using Makoto.Api.Services;
using Microsoft.Extensions.Configuration;

namespace Makoto.Tests;

/// <summary>D-22 · Validación de los códigos del estudio y de prueba (sin base de datos).</summary>
public class AjustesEstudioTests
{
    private static AjustesEstudio Con(string? estudio, string? prueba) =>
        new(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Estudio:CodigoAcceso"] = estudio,
            ["Estudio:CodigoPrueba"] = prueba,
        }).Build());

    [Theory]
    [InlineData("ESPE2026", TipoAcceso.Estudio)]
    [InlineData("PRUEBA-1", TipoAcceso.Prueba)]
    [InlineData("otro", TipoAcceso.Invalido)]
    [InlineData(null, TipoAcceso.Invalido)]
    [InlineData("espe2026", TipoAcceso.Invalido)]   // distingue mayúsculas
    public void Validar_DistingueEstudioPruebaEInvalido(string? recibido, TipoAcceso esperado) =>
        Assert.Equal(esperado, Con("ESPE2026", "PRUEBA-1").Validar(recibido));

    [Fact]
    public void SinCodigoDelEstudio_CualquieraEntraComoEstudio_YElDePruebaSigueMarcando()
    {
        var ajustes = Con(null, "PRUEBA-1");
        Assert.Equal(TipoAcceso.Estudio, ajustes.Validar(null));
        Assert.Equal(TipoAcceso.Prueba, ajustes.Validar("PRUEBA-1"));
    }

    [Fact]
    public void SinCodigoDePrueba_NadieEntraComoPrueba()
    {
        var ajustes = Con("ESPE2026", "");
        Assert.Equal(TipoAcceso.Invalido, ajustes.Validar(""));
        Assert.Equal(TipoAcceso.Estudio, ajustes.Validar("ESPE2026"));
        Assert.False(ajustes.DesdePanel);
    }
}
