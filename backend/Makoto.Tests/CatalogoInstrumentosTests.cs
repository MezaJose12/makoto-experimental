using Makoto.Api.Data;

namespace Makoto.Tests;

/// <summary>T2-08: el catálogo sembrado coincide con docs/instrumentos.md.</summary>
public class CatalogoInstrumentosTests
{
    [Fact]
    public void Pets_TieneDiezItems_SeisErYCuatroUt_De0a100()
    {
        var pets = CatalogoInstrumentos.Items.Where(i => i.Instrumento == "PETS").ToList();

        Assert.Equal(10, pets.Count);
        Assert.Equal(6, pets.Count(i => i.Factor == "ER"));
        Assert.Equal(4, pets.Count(i => i.Factor == "UT"));
        Assert.All(pets, i => Assert.Equal((0, 100), (i.EscalaMin, i.EscalaMax)));
    }

    [Fact]
    public void Calidez_TieneCuatroAdjetivos_De1a7_ConcordandoConLaVoz()
    {
        var calidez = CatalogoInstrumentos.Items.Where(i => i.Instrumento == "CALIDEZ").ToList();

        Assert.Equal(4, calidez.Count);
        Assert.All(calidez, i => Assert.Equal((1, 7), (i.EscalaMin, i.EscalaMax)));
        // «La voz … me pareció cálida / amigable / bien intencionada / sincera»: concuerda con «la voz»,
        // así el adjetivo no cambia según el género de la voz evaluada (ninguno en masculino «-o»)
        Assert.All(calidez, i => Assert.False(i.TextoEs.EndsWith('o'), i.TextoEs));
    }

    [Fact]
    public void IdsYCodigos_SonUnicos_YLosTextosCabenEnLaColumna()
    {
        var items = CatalogoInstrumentos.Items;

        Assert.Equal(items.Count, items.Select(i => i.Id).Distinct().Count());
        Assert.Equal(items.Count, items.Select(i => i.Codigo).Distinct().Count());
        Assert.All(items, i => Assert.True(i.TextoEs.Length <= 500 && i.Codigo.Length <= 30 && i.Instrumento.Length <= 20));
    }

    // D-17: PSS-4 (Cohen et al., 1983): 4 ítems 0–4, el 2 y el 3 invertidos → total 0–16
    [Fact]
    public void Pss4_TieneCuatroItems_De0a4_ConElSegundoYTerceroInvertidos()
    {
        var pss = CatalogoInstrumentos.Items.Where(i => i.Instrumento == CatalogoInstrumentos.Pss4).OrderBy(i => i.Orden).ToList();

        Assert.Equal(4, pss.Count);
        Assert.All(pss, i => Assert.Equal((0, 4), (i.EscalaMin, i.EscalaMax)));
        Assert.Equal(new[] { false, true, true, false }, pss.Select(i => i.Invertido));
    }

    [Fact]
    public void Intencion_Y_Control_TienenSusEscalas()
    {
        var intencion = CatalogoInstrumentos.Items.Where(i => i.Instrumento == CatalogoInstrumentos.Intencion).ToList();
        var control = CatalogoInstrumentos.Items.Single(i => i.Instrumento == CatalogoInstrumentos.Control);

        Assert.Equal(2, intencion.Count);
        Assert.All(intencion, i => Assert.Equal((1, 7), (i.EscalaMin, i.EscalaMax)));
        Assert.Equal((0, 100), (control.EscalaMin, control.EscalaMax));
        Assert.Contains("100", control.TextoEs);
    }

    // D-17: el control de atención va en la voz del medio (3 de 6) y nunca fuera de rango
    [Theory]
    [InlineData(1, 1)]
    [InlineData(6, 3)]
    [InlineData(7, 4)]
    public void ControlDeAtencion_VaEnLaVozDelMedio(int total, int esperada) =>
        Assert.Equal(esperada, CatalogoInstrumentos.PistaControlAtencion(total));

    // D-05: los ítems nuevos no tienen marcas de género («estresado/a», «seguro/a»)
    [Fact]
    public void ItemsNuevos_NoTienenMarcasDeGenero() =>
        Assert.All(CatalogoInstrumentos.Items.Where(i => i.Id > 14), i => Assert.DoesNotContain("/a", i.TextoEs));
}
