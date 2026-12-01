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
}
