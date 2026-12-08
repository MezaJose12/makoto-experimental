using System.Text.Json.Nodes;
using Makoto.Api.Services.VocesIA;

namespace Makoto.Tests;

/// <summary>D-19 · Lectura de la respuesta de Gemini TTS y conversión de PCM a WAV (sin llamar a la API).</summary>
public class ProveedoresVozTests
{
    [Fact]
    public void BuscarAudio_EncuentraElAudioEnLaRespuestaDeInteractions()
    {
        var json = JsonNode.Parse("""
            {"id":"x","steps":[{"type":"thinking"},{"type":"model_output","content":[{"type":"text","text":"ok"},{"type":"audio","data":"UklGRg=="}]}]}
            """);
        Assert.Equal("UklGRg==", GeminiProveedor.BuscarAudio(json));
    }

    [Fact]
    public void BuscarAudio_AceptaLaFormaAntiguaDeGenerateContent()
    {
        var json = JsonNode.Parse("""{"candidates":[{"content":{"parts":[{"inlineData":{"mimeType":"audio/L16","data":"AAA="}}]}}]}""");
        Assert.Equal("AAA=", GeminiProveedor.BuscarAudio(json));
    }

    [Fact]
    public void BuscarAudio_SinAudio_DevuelveNull() =>
        Assert.Null(GeminiProveedor.BuscarAudio(JsonNode.Parse("""{"steps":[{"type":"model_output","content":[]}]}""")));

    [Fact]
    public void PcmAWav_AgregaCabeceraRiffDe44Bytes()
    {
        var pcm = new byte[480];   // 10 ms a 24 kHz, 16 bits
        var wav = GeminiProveedor.PcmAWav(pcm, 24000);
        Assert.Equal(44 + pcm.Length, wav.Length);
        Assert.True(GeminiProveedor.EsWav(wav));
        Assert.False(GeminiProveedor.EsWav(pcm));
        Assert.Equal(24000, BitConverter.ToInt32(wav, 24));   // frecuencia de muestreo
    }
}
