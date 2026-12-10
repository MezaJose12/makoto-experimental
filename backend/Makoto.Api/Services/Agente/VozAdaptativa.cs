using Makoto.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Makoto.Api.Services.Agente;

/// <summary>
/// D-26 · Voz adaptativa del agente según el tono de voz del participante (experimento dentro del agente posterior;
/// el estudio principal no cambia).
///
///  · El navegador mide en la grabación (sin guardarla ni enviarla) la variación del F0, el ritmo y la variación de
///    energía, y la clasifica como «animado», «neutral» o «bajo» (activación). Aquí solo llega la categoría.
///  · Cada conversación se sortea a «adaptada» (el estilo de la voz sigue ese tono) o «fija» (siempre «neutral»),
///    equilibrando ambos grupos. El texto que escribe Gemini es el mismo en las dos: solo cambia cómo suena.
///  · El autorreporte («¿cómo te sientes?») sirve para comprobar qué tan bien acierta el detector y, si no hubo
///    micrófono, para elegir el estilo en la condición adaptada.
/// </summary>
public static class VozAdaptativa
{
    public const string Adaptada = "adaptada", Fija = "fija";
    public const string Animado = "animado", Neutral = "neutral", Bajo = "bajo", SinDatos = "sin-datos";
    public static readonly string[] Tonos = [Animado, Neutral, Bajo, SinDatos];
    public static readonly string[] Autorreportes = ["alegre", "tranquilo", "triste", "estresado"];

    // Estilos con que habla el agente
    public const string Alegre = "alegre", Gentil = "gentil", EstiloNeutral = "neutral";

    public static string Normalizar(string? tono) => Tonos.Contains(tono) ? tono! : SinDatos;

    /// <summary>Estilo para un turno: en «fija» siempre neutral; en «adaptada», según el último tono detectado
    /// (o el autorreporte si no hubo voz).</summary>
    public static string Estilo(string condicion, string tono, string autorreporte)
    {
        if (condicion != Adaptada) return EstiloNeutral;
        return tono switch
        {
            Animado => Alegre,
            Bajo => Gentil,
            Neutral => EstiloNeutral,
            _ => autorreporte switch { "alegre" => Alegre, "triste" or "estresado" => Gentil, _ => EstiloNeutral },
        };
    }

    /// <summary>Indicación de lectura para Gemini TTS.</summary>
    public static string EstiloGemini(string estilo) => estilo switch
    {
        Alegre => "Habla con alegría y energía, con una sonrisa en la voz y un ritmo ágil.",
        Gentil => "Habla muy suave, gentil y amable, despacio y con calma, como quien acompaña a alguien que está triste.",
        _ => "Habla con calidez y calma, a ritmo pausado.",
    };

    /// <summary>Ajustes de ElevenLabs: menos estabilidad = más expresiva; velocidad 0,7–1,2.</summary>
    public static (double Estabilidad, double Velocidad) AjustesElevenLabs(string estilo) => estilo switch
    {
        Alegre => (0.30, 1.08),
        Gentil => (0.70, 0.90),
        _ => (0.50, 1.00),
    };

    /// <summary>Sorteo equilibrado: la condición con menos conversaciones reales; empate al azar. Las de prueba, al azar.</summary>
    public static async Task<string> SortearAsync(MakotoDbContext db, bool esPrueba, CancellationToken ct)
    {
        if (esPrueba) return Random.Shared.Next(2) == 0 ? Adaptada : Fija;
        var conteo = await db.Conversaciones.AsNoTracking()
            .Where(c => !c.Sesion.EsPrueba && c.CondicionAdaptacion != "")
            .GroupBy(c => c.CondicionAdaptacion).Select(g => new { g.Key, N = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.N, ct);
        var a = conteo.GetValueOrDefault(Adaptada);
        var f = conteo.GetValueOrDefault(Fija);
        return a < f ? Adaptada : f < a ? Fija : (Random.Shared.Next(2) == 0 ? Adaptada : Fija);
    }

    // ── Cuestionario final: PETS (10 ítems, 0–100) + chequeo de manipulación (1–7) ──
    public static readonly string[] ItemsEr = ["PETS_E1", "PETS_E2", "PETS_E3", "PETS_E4", "PETS_E5", "PETS_E6"];
    public static readonly string[] ItemsUt = ["PETS_U1", "PETS_U2", "PETS_U3", "PETS_U4"];
    public const string Chequeo = "CHK_ADAPTA";   // «La forma de hablar del asistente se ajustó a cómo me sentía» (1–7)

    /// <summary>Valida las respuestas y calcula PETS = 0,6 · ER + 0,4 · UT (Schmidmaier et al., 2024). null = inválidas.</summary>
    public static double? PuntuarPets(IReadOnlyDictionary<string, int> r)
    {
        if (ItemsEr.Concat(ItemsUt).Any(i => !r.TryGetValue(i, out var v) || v is < 0 or > 100)) return null;
        if (!r.TryGetValue(Chequeo, out var c) || c is < 1 or > 7) return null;
        if (r.Keys.Any(k => !ItemsEr.Contains(k) && !ItemsUt.Contains(k) && k != Chequeo)) return null;
        var er = ItemsEr.Average(i => r[i]);
        var ut = ItemsUt.Average(i => r[i]);
        return Math.Round(0.6 * er + 0.4 * ut, 2);
    }
}
