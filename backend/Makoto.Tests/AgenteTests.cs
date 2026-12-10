using System.Text.Json.Nodes;
using Makoto.Api.Services.Agente;

namespace Makoto.Tests;

/// <summary>D-25 · Filtro de crisis, lectura de la respuesta de Gemini y limpieza del texto (sin llamar a la API).</summary>
public class AgenteTests
{
    [Theory]
    [InlineData("A veces pienso en suicidarme")]
    [InlineData("ya no quiero vivir")]
    [InlineData("Quiero morirme")]
    [InlineData("me corto las muñecas cuando estoy mal")]
    [InlineData("Ojalá me muera")]
    [InlineData("tengo ganas de hacerme daño")]
    [InlineData("estaría mejor muerto")]
    public void FiltroCrisis_DetectaRiesgo(string texto) => Assert.True(FiltroCrisis.HayRiesgo(texto));

    [Theory]
    [InlineData("estoy cansado de la tesis")]
    [InlineData("mañana me corto el pelo")]
    [InlineData("ese chiste me mata de risa")]
    [InlineData("quiero acabar con todo el trabajo hoy")]
    [InlineData("me siento triste")]
    [InlineData("")]
    public void FiltroCrisis_NoMarcaFrasesComunes(string texto) => Assert.False(FiltroCrisis.HayRiesgo(texto));

    [Fact]
    public void MensajeCrisis_IncluyeContactoY911()
    {
        var m = FiltroCrisis.MensajeCrisis("Bienestar Estudiantil");
        Assert.Contains("Bienestar Estudiantil", m);
        Assert.Contains("911", m);
    }

    [Fact]
    public void LeerTexto_UneLosBloquesDelUltimoModelOutput()
    {
        var json = JsonNode.Parse("""
            {"steps":[{"type":"user_input","content":[{"type":"text","text":"hola"}]},{"type":"thought"},
                      {"type":"model_output","content":[{"type":"text","text":"Hola, "},{"type":"text","text":"¿cómo estás?"}]}]}
            """);
        Assert.Equal("Hola, ¿cómo estás?", GeminiConversacion.LeerTexto(json));
    }

    [Fact]
    public void Cuerpo_EnviaElHistorialSinGuardarloEnGoogle()
    {
        var cuerpo = GeminiConversacion.Cuerpo("gemini-3.8-flash", "sistema",
            [new TurnoConversacion(false, "saludo"), new TurnoConversacion(true, "hola")], 400, "minimal");
        Assert.False(cuerpo["store"]!.GetValue<bool>());
        Assert.Equal("model_output", cuerpo["input"]![0]!["type"]!.GetValue<string>());
        Assert.Equal("user_input", cuerpo["input"]![1]!["type"]!.GetValue<string>());
        Assert.Equal("sistema", cuerpo["system_instruction"]!.GetValue<string>());
    }

    [Fact]
    public void Cuerpo_SinNivelDeRazonamiento_NoEnviaThinkingLevel()
    {
        var cuerpo = GeminiConversacion.Cuerpo("m", "s", [new TurnoConversacion(true, "hola")], 1024, "");
        Assert.False(cuerpo["generation_config"]!.AsObject().ContainsKey("thinking_level"));
        Assert.Equal("low", GeminiConversacion.Cuerpo("m", "s", [], 1024, "low")["generation_config"]!["thinking_level"]!.GetValue<string>());
    }

    [Theory]
    [InlineData("[EMOCION:empatica] Entiendo cómo te sientes.", "empatica", "Entiendo cómo te sientes.")]
    [InlineData("[Emoción: ánimo] ¡Vas muy bien!", "animo", "¡Vas muy bien!")]
    [InlineData("Sin etiqueta.", "calida", "Sin etiqueta.")]
    [InlineData("[EMOCION:furiosa] Hola.", "calida", "Hola.")]
    public void Emociones_ExtraeLaEtiquetaYLaQuitaDelTexto(string entrada, string emocion, string texto)
    {
        var r = Emociones.Extraer(entrada);
        Assert.Equal(emocion, r.Emocion);
        Assert.Equal(texto, r.Texto);
    }

    [Fact]
    public void Limpiar_QuitaMarkdownQueSeLeeriaEnVozAlta() =>
        Assert.Equal("Respira despacio. Haz una pausa.", AgenteApoyo.Limpiar("**Respira** despacio.\n- Haz una _pausa_."));

    [Fact]
    public void InstruccionSistema_PideLaMarcaDeCrisisYElContacto()
    {
        var s = AgenteApoyo.InstruccionSistema("Aru", "Bienestar");
        Assert.Contains(FiltroCrisis.MarcaModelo, s);
        Assert.Contains("Bienestar", s);
        Assert.Contains("Aru", s);
    }

    // ── D-26 · Voz adaptativa ──

    [Theory]
    [InlineData("adaptada", "animado", "", "alegre")]
    [InlineData("adaptada", "bajo", "alegre", "gentil")]
    [InlineData("adaptada", "neutral", "triste", "neutral")]
    [InlineData("adaptada", "sin-datos", "triste", "gentil")]
    [InlineData("adaptada", "sin-datos", "alegre", "alegre")]
    [InlineData("fija", "animado", "alegre", "neutral")]
    [InlineData("fija", "bajo", "triste", "neutral")]
    public void VozAdaptativa_EligeElEstiloSegunCondicionYTono(string condicion, string tono, string autorreporte, string estilo) =>
        Assert.Equal(estilo, VozAdaptativa.Estilo(condicion, tono, autorreporte));

    [Fact]
    public void VozAdaptativa_PuntuaPetsComoElArticulo()
    {
        var r = VozAdaptativa.ItemsEr.ToDictionary(i => i, _ => 80);
        foreach (var i in VozAdaptativa.ItemsUt) r[i] = 30;
        r[VozAdaptativa.Chequeo] = 5;
        Assert.Equal(60.0, VozAdaptativa.PuntuarPets(r));          // 0,6 · 80 + 0,4 · 30
        r.Remove("PETS_U3");
        Assert.Null(VozAdaptativa.PuntuarPets(r));                 // falta un ítem
        r["PETS_U3"] = 101;
        Assert.Null(VozAdaptativa.PuntuarPets(r));                 // fuera de rango
    }

    [Fact]
    public void VozAdaptativa_EstilosDistintosParaElevenLabs()
    {
        Assert.True(VozAdaptativa.AjustesElevenLabs("alegre").Velocidad > VozAdaptativa.AjustesElevenLabs("gentil").Velocidad);
        Assert.True(VozAdaptativa.AjustesElevenLabs("alegre").Estabilidad < VozAdaptativa.AjustesElevenLabs("gentil").Estabilidad);
        Assert.Equal("sin-datos", VozAdaptativa.Normalizar("furioso"));
    }
}
