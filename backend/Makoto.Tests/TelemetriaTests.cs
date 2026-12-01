using Makoto.Api.Models;

namespace Makoto.Tests;

/// <summary>T2-10: reglas de la telemetría que no necesitan base de datos.</summary>
public class TelemetriaTests
{
    [Fact]
    public void TiposDeEvento_CabenEnLaColumnaDe20Caracteres()
    {
        // eventos_telemetria.tipo es varchar(20): un nombre más largo fallaría al guardar
        Assert.All(Enum.GetNames<TipoEvento>(), n => Assert.True(n.Length <= 20, $"{n} tiene {n.Length} caracteres"));
    }

    [Theory]
    [InlineData(TipoEvento.AudioStart)]
    [InlineData(TipoEvento.AudioEnd)]
    [InlineData(TipoEvento.SeekBlocked)]
    [InlineData(TipoEvento.PageHidden)]
    [InlineData(TipoEvento.PistaVerificada)]
    [InlineData(TipoEvento.TestSubmit)]
    public void TiposClave_Existen(TipoEvento tipo) => Assert.True(Enum.IsDefined(tipo));
}
