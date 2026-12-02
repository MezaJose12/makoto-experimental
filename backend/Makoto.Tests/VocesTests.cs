using Makoto.Api.Controllers;
using Makoto.Api.Models;
using Makoto.Api.Services.Audios;

namespace Makoto.Tests;

/// <summary>D-16 · Reglas de la pantalla A2 que no necesitan base de datos ni Python.</summary>
public class VocesTests
{
    private static readonly ParametrosPipeline P = new();

    private static CondicionVocal Voz(decimal? duracion, string? sha = "abc", bool activa = true) => new()
    {
        Id = 7, Codigo = "JOSE_PROPIA", Genero = GeneroVocal.Masculino, Origen = OrigenVoz.Grabacion,
        DuracionSegundos = duracion, Sha256 = sha, Activa = activa, Orden = 7,
    };

    [Theory]
    [InlineData(150, true)]    // dentro de la banda
    [InlineData(141, true)]    // 141 + 5 toca 145
    [InlineData(139, false)]
    [InlineData(170, true)]    // 170 − 5 toca 165
    [InlineData(171, false)]
    public void BandaAmbigua_ConsideraLaTolerancia(decimal f0, bool toca) =>
        Assert.Equal(toca, P.TocaBandaAmbigua(f0));

    [Fact]
    public void Estado_Certificada_SiLaDuracionEstaCercaDeLasActivas() =>
        Assert.Equal("Certificada", VocesController.ARespuesta(Voz(35.2m), true, 0, 34.7m, P).Estado);

    [Fact]
    public void Estado_DuracionFueraDeRango_ComoEnFigmaA2()
    {
        var r = VocesController.ARespuesta(Voz(36.1m, activa: false), true, 0, 34.7m, P);

        Assert.True(r.Certificada);
        Assert.Equal("Duración fuera de rango", r.Estado);
    }

    [Fact]
    public void Estado_NoCertificada_SinHuella() =>
        Assert.Equal("No certificada", VocesController.ARespuesta(Voz(35m, sha: null), true, 0, 35m, P).Estado);

    [Fact]
    public void Estado_SinAudio_ParaLasCeldasPendientesDeT204() =>
        Assert.Equal("Sin audio", VocesController.ARespuesta(Voz(null, sha: null), false, 0, null, P).Estado);
}
