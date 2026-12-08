using Makoto.Api.Data;
using Makoto.Api.Models;
using Makoto.Api.Services.VocesIA;
using Microsoft.EntityFrameworkCore;

namespace Makoto.Api.Services.Agente;

/// <summary>Voz elegida para el agente: la voz del estudio, el proveedor y por qué se eligió.</summary>
public sealed record VozAgente(int CondicionId, string Proveedor, string VozId, string Motivo);

/// <summary>Respuesta de un turno: texto (subtítulo), audio (puede faltar si falló el TTS) y estado.</summary>
public sealed record RespuestaAgente(string Texto, byte[]? Audio, string? TipoAudio, bool Crisis, bool Terminada);

/// <summary>
/// D-25 · Agente conversacional de apoyo emocional que aparece DESPUÉS de completar el estudio.
///
///  1. Voz: la n.º 1 del ranking del participante (su «resultado»), si el administrador le asignó una voz de
///     ElevenLabs o Gemini; si no, una al azar del grupo del agente. Se habla con la voz tal cual (sin PSOLA).
///  2. Cada mensaje pasa por FiltroCrisis antes del modelo. Con riesgo: mensaje fijo con recursos y fin.
///  3. Gemini responde con el prompt del sistema (breve, cálido, sin diagnósticos, deriva a Bienestar).
///  4. La respuesta se sintetiza con el proveedor de la voz. Si el TTS falla, se devuelve solo el texto.
///
/// No forma parte del análisis (D-05: el estímulo del estudio es el mismo guion para todas las voces).
/// </summary>
public sealed class AgenteApoyo(MakotoDbContext db, AjustesAgente ajustes, IModeloConversacion modelo,
                                IEnumerable<IProveedorVoz> proveedores, ILogger<AgenteApoyo> log)
{
    public const int MaxCaracteres = 500;

    public static string InstruccionSistema(string nombre, string contacto) => $"""
        Eres {nombre}, un acompañante virtual de apoyo emocional para estudiantes universitarios de la ESPE (Ecuador).
        La persona acaba de terminar un estudio sobre voces sintéticas y aceptó conversar contigo unos minutos.

        Cómo hablas:
        - En español neutro y cercano, tuteando, con calidez y sin juzgar.
        - Tus respuestas se convierten en voz: frases cortas, como máximo 3 oraciones y 70 palabras.
        - Nunca uses listas, viñetas, markdown, emojis, enlaces ni símbolos.
        - Escucha primero: refleja lo que la persona siente y haz como mucho una pregunta abierta por respuesta.
        - Puedes sugerir ideas sencillas de autocuidado (respirar despacio, pausas, hablar con alguien de confianza, dormir y comer bien).

        Límites:
        - Eres un programa, no una persona ni un profesional de salud mental. Si te preguntan, dilo con naturalidad.
        - No diagnostiques, no recomiendes medicamentos ni sustituyas una terapia.
        - Si la persona necesita más apoyo, recomiéndale: {contacto}.
        - No hables del estudio, de sus hipótesis ni de qué voz eligió; si pregunta, di que eso lo explica la persona que coordina.
        - No pidas nombres, teléfonos, correos ni otros datos personales.
        - Si notas cualquier señal de riesgo de suicidio, autolesión, violencia o peligro inmediato, responde con calma,
          anima a buscar ayuda ahora ({contacto}; emergencias 911) y termina tu respuesta con la marca {FiltroCrisis.MarcaModelo}.
        """;

    public const string Saludo =
        "Hola, gracias por participar. Si quieres, podemos conversar un momento sobre cómo te sientes hoy, " +
        "con la universidad o con lo que tengas en mente. ¿Cómo estás?";

    /// <summary>Voz del ranking (n.º 1 con voz de agente asignada) o, si no hay, una al azar del grupo.</summary>
    public async Task<VozAgente?> ElegirVozAsync(SesionExperimental sesion, CancellationToken ct)
    {
        var configuradas = proveedores.Where(p => p.Configurado).Select(p => p.Id).ToList();
        var mapeadas = await db.Condiciones.AsNoTracking()
            .Where(c => c.AgenteVozId != null && c.AgenteProveedor != null && configuradas.Contains(c.AgenteProveedor))
            .Select(c => new { c.Id, c.AgenteProveedor, c.AgenteVozId, c.AgenteEnGrupo })
            .ToListAsync(ct);
        if (mapeadas.Count == 0) return null;

        // El resultado del participante: su primera voz del ranking final
        var primera = sesion.RankingCondiciones is { Length: > 0 } r ? r[0] : (int?)null;
        var delRanking = mapeadas.FirstOrDefault(m => m.Id == primera);
        if (delRanking is not null)
            return new VozAgente(delRanking.Id, delRanking.AgenteProveedor!, delRanking.AgenteVozId!, "ranking");

        var grupo = mapeadas.Where(m => m.AgenteEnGrupo).ToList();
        if (grupo.Count == 0) grupo = mapeadas;
        var azar = grupo[Random.Shared.Next(grupo.Count)];
        return new VozAgente(azar.Id, azar.AgenteProveedor!, azar.AgenteVozId!, "aleatoria");
    }

    /// <summary>Sintetiza el texto con la voz del agente. Si falla, devuelve null y la PWA muestra solo el subtítulo.</summary>
    public async Task<(byte[]? Audio, string? Tipo)> SintetizarAsync(string proveedorId, string vozId, string texto, CancellationToken ct)
    {
        var p = proveedores.FirstOrDefault(x => x.Id == proveedorId);
        if (p is null || !p.Configurado) return (null, null);
        try
        {
            var audio = await p.GenerarAsync(new SolicitudVozIA(vozId, texto, null,
                p.Id == "gemini" ? "Habla con calidez, calma y cercanía, a ritmo pausado." : null,
                null, null, null, null), ct);
            return (audio.Datos, audio.TipoContenido);
        }
        catch (Exception e) when (e is ProveedorVozException or HttpRequestException or TaskCanceledException)
        {
            log.LogWarning("El agente no pudo sintetizar con {Proveedor}: {Error}", proveedorId, e.Message);
            return (null, null);
        }
    }

    /// <summary>Un turno: filtra, pregunta a Gemini (con el historial guardado) y prepara el texto de respuesta.</summary>
    public Task<(string Texto, bool Crisis, bool RiesgoEntrada)> ResponderAsync(ConversacionAgente c, string mensaje, CancellationToken ct) =>
        ResponderAsync(c.Mensajes.OrderBy(m => m.CreadoUtc).ThenBy(m => m.Id)
            .Select(m => new TurnoConversacion(m.Rol == RolMensaje.Participante, m.Texto)).ToList(), mensaje, ct);

    /// <summary>D-25 · Mismo turno con el historial en memoria (lo usa el ensayo del panel, que no guarda nada).</summary>
    public async Task<(string Texto, bool Crisis, bool RiesgoEntrada)> ResponderAsync(IReadOnlyList<TurnoConversacion> anteriores, string mensaje, CancellationToken ct)
    {
        if (FiltroCrisis.HayRiesgo(mensaje))
            return (FiltroCrisis.MensajeCrisis(ajustes.ContactoAyuda), true, true);

        var historial = anteriores.Append(new TurnoConversacion(true, mensaje)).ToList();
        var texto = await modelo.ResponderAsync(InstruccionSistema(ajustes.Nombre, ajustes.ContactoAyuda), historial, ct);
        var crisis = texto.Contains(FiltroCrisis.MarcaModelo, StringComparison.OrdinalIgnoreCase);
        texto = Limpiar(texto.Replace(FiltroCrisis.MarcaModelo, "", StringComparison.OrdinalIgnoreCase));
        if (crisis)
            texto = $"{texto} {FiltroCrisis.MensajeCrisis(ajustes.ContactoAyuda)}".Trim();
        return (texto, crisis, false);
    }

    /// <summary>Quita restos de markdown que el TTS leería en voz alta (asteriscos, almohadillas, viñetas).</summary>
    public static string Limpiar(string texto)
    {
        var s = System.Text.RegularExpressions.Regex.Replace(texto, @"[*_#`>~]|^\s*[-•]\s+", "",
            System.Text.RegularExpressions.RegexOptions.Multiline);
        s = System.Text.RegularExpressions.Regex.Replace(s, @"\s+", " ").Trim();
        return s.Length > 1200 ? s[..1200] : s;
    }
}

/// <summary>D-25 · Roles y entradas de los mensajes guardados.</summary>
public static class RolMensaje
{
    public const string Participante = "participante";
    public const string Agente = "agente";
}
