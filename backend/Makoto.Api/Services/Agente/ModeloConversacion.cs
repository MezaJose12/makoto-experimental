using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using Makoto.Api.Services.VocesIA;

namespace Makoto.Api.Services.Agente;

/// <summary>D-25 · Un turno del historial que se envía al modelo (sin estado en el proveedor: store=false).</summary>
public sealed record TurnoConversacion(bool EsParticipante, string Texto);

/// <summary>D-25 · Modelo de lenguaje del agente. Interfaz para poder probar el agente sin llamar a Google.</summary>
public interface IModeloConversacion
{
    bool Configurado { get; }
    Task<string> ResponderAsync(string instruccionSistema, IReadOnlyList<TurnoConversacion> historial, CancellationToken ct);
}

/// <summary>
/// D-25 · Gemini por la Interactions API (POST v1beta/interactions), la misma clave GoogleAI__ApiKey de D-19.
///  · store=false: Google no guarda la conversación para reanudarla; Makoto envía el historial completo en cada turno.
///  · Modelos en cascada (gemini-3.8-flash → gemini-3.6-flash → gemini-3.5-flash-lite) por si uno está saturado,
///    thinking_level «low» y respuestas breves (las pide el prompt).
/// </summary>
public sealed class GeminiConversacion(IHttpClientFactory clientes, IConfiguration config, ILogger<GeminiConversacion> logger) : IModeloConversacion
{
    private string? Clave => string.IsNullOrWhiteSpace(config["GoogleAI:ApiKey"]) ? null : config["GoogleAI:ApiKey"];
    public bool Configurado => Clave is not null;
    public string Modelo => Modelos[0];

    /// <summary>
    /// D-25 · Modelos en orden de preferencia. Si uno está saturado (503 «high demand») o sin cuota (429; en el
    /// nivel gratuito la cuota es por modelo), se pasa al siguiente. GoogleAI__ModelosAgente = lista separada por comas.
    /// </summary>
    public IReadOnlyList<string> Modelos =>
        (config["GoogleAI:ModelosAgente"] is { Length: > 0 } lista
            ? lista.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            : [config["GoogleAI:ModeloAgente"] ?? "gemini-3.8-flash", "gemini-3.6-flash", "gemini-3.5-flash-lite"])
        .Distinct().ToArray();

    public async Task<string> ResponderAsync(string instruccionSistema, IReadOnlyList<TurnoConversacion> historial, CancellationToken ct)
    {
        if (Clave is null)
            throw new ProveedorVozException("Falta GoogleAI__ApiKey en Render → Environment.", StatusCodes.Status503ServiceUnavailable);

        string? ultimoError = null;
        var modelos = Modelos;
        for (var m = 0; m < modelos.Count; m++)
        {
            // El primer modelo se reintenta una vez tras 1 s (los picos de demanda suelen durar poco)
            for (var intento = 0; intento < (m == 0 ? 2 : 1); intento++)
            {
                try
                {
                    var texto = LeerTexto(await IntentarAsync(modelos[m], instruccionSistema, historial, ct));
                    if (!string.IsNullOrWhiteSpace(texto)) return texto;
                    ultimoError = $"{modelos[m]} respondió sin texto.";
                }
                catch (ModeloOcupadoException e)
                {
                    ultimoError = e.Message;
                    logger.LogWarning("Agente: {Modelo} ocupado ({Error}); se intenta otro.", modelos[m], e.Message);
                    if (intento == 0 && m == 0) await Task.Delay(1000, ct);
                }
            }
        }
        throw new ProveedorVozException($"Gemini está saturado en este momento. Intenta de nuevo en un minuto. ({ultimoError})",
            StatusCodes.Status503ServiceUnavailable);
    }

    /// <summary>Una solicitud a un modelo. Si rechaza thinking_level, se repite sin él (usa su valor por defecto).</summary>
    private async Task<JsonNode?> IntentarAsync(string modelo, string sistema, IReadOnlyList<TurnoConversacion> historial, CancellationToken ct)
    {
        // «minimal» no lo aceptan todos (gemini-3.8-flash respondió 400); «low» es el valor por defecto
        var nivel = config["Agente:NivelRazonamiento"] ?? "low";
        var tokens = config.GetValue("Agente:MaxTokens", 1024);
        try { return await EnviarAsync(Cuerpo(modelo, sistema, historial, tokens, nivel), ct); }
        catch (ProveedorVozException e) when (e.Message.Contains("thinking", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(nivel))
        {
            return await EnviarAsync(Cuerpo(modelo, sistema, historial, tokens, ""), ct);
        }
    }

    private async Task<JsonNode?> EnviarAsync(JsonObject cuerpo, CancellationToken ct)
    {
        using var solicitud = new HttpRequestMessage(HttpMethod.Post, config["GoogleAI:UrlTts"] ?? "v1beta/interactions")
        {
            Content = JsonContent.Create(cuerpo),
        };
        solicitud.Headers.Add("x-goog-api-key", Clave);
        using var r = await clientes.CreateClient(GeminiProveedor.NombreCliente).SendAsync(solicitud, ct);
        if (!r.IsSuccessStatusCode)
        {
            var error = await ErroresProveedor.DesdeAsync("Google AI Studio", r, ct);
            // Saturación o cuota del modelo: se prueba el siguiente de la lista
            if ((int)r.StatusCode is 429 or 500 or 502 or 503 or 504) throw new ModeloOcupadoException(error.Message);
            throw error;
        }
        return await r.Content.ReadFromJsonAsync<JsonNode>(ct);
    }

    private sealed class ModeloOcupadoException(string mensaje) : Exception(mensaje);

    /// <summary>Cuerpo de la Interactions API: historial como pasos user_input / model_output.</summary>
    public static JsonObject Cuerpo(string modelo, string sistema, IReadOnlyList<TurnoConversacion> historial, int maxTokens, string razonamiento)
    {
        var pasos = new JsonArray();
        foreach (var t in historial)
            pasos.Add(new JsonObject
            {
                ["type"] = t.EsParticipante ? "user_input" : "model_output",
                ["content"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = t.Texto }),
            });
        return new JsonObject
        {
            ["model"] = modelo,
            ["system_instruction"] = sistema,
            ["input"] = pasos,
            ["store"] = false,
            ["generation_config"] = string.IsNullOrEmpty(razonamiento)
                ? new JsonObject { ["max_output_tokens"] = maxTokens }
                : new JsonObject { ["max_output_tokens"] = maxTokens, ["thinking_level"] = razonamiento },
        };
    }

    /// <summary>Texto del último paso model_output (une sus bloques de texto). Acepta también la forma antigua (candidates).</summary>
    public static string? LeerTexto(JsonNode? json)
    {
        if (json?["steps"] is JsonArray pasos)
        {
            for (var i = pasos.Count - 1; i >= 0; i--)
            {
                var paso = pasos[i];
                if (Cadena(paso?["type"]) != "model_output") continue;
                var sb = new StringBuilder();
                foreach (var c in paso?["content"] as JsonArray ?? [])
                    if (Cadena(c?["type"]) == "text") sb.Append(Cadena(c?["text"]));
                if (sb.Length > 0) return sb.ToString().Trim();
            }
        }
        if (Cadena(json?["output_text"]) is { Length: > 0 } salida) return salida.Trim();
        var partes = json?["candidates"]?[0]?["content"]?["parts"] as JsonArray;
        var texto = string.Concat((partes ?? []).Select(p => Cadena(p?["text"])));
        return texto.Length > 0 ? texto.Trim() : null;
    }

    private static string? Cadena(JsonNode? n) => n is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;
}

/// <summary>D-25 · Voz → texto con ElevenLabs Scribe (POST v1/speech-to-text). El audio no se guarda.</summary>
public interface ITranscriptor
{
    bool Configurado { get; }
    Task<string> TranscribirAsync(byte[] audio, string tipoContenido, CancellationToken ct);
}

public sealed class ElevenLabsTranscriptor(IHttpClientFactory clientes, IConfiguration config) : ITranscriptor
{
    private string? Clave => string.IsNullOrWhiteSpace(config["ElevenLabs:ApiKey"]) ? null : config["ElevenLabs:ApiKey"];
    public bool Configurado => Clave is not null;

    public async Task<string> TranscribirAsync(byte[] audio, string tipoContenido, CancellationToken ct)
    {
        if (Clave is null)
            throw new ProveedorVozException("Falta ElevenLabs__ApiKey en Render → Environment.", StatusCodes.Status503ServiceUnavailable);
        using var form = new MultipartFormDataContent
        {
            { new StringContent(config["Agente:ModeloStt"] ?? "scribe_v2"), "model_id" },
            { new StringContent("es"), "language_code" },
            { new StringContent("false"), "tag_audio_events" },
        };
        var archivo = new ByteArrayContent(audio);
        archivo.Headers.ContentType = MediaTypeHeaderValue.TryParse(tipoContenido, out var t) ? t : new MediaTypeHeaderValue("audio/webm");
        form.Add(archivo, "file", "mensaje" + (tipoContenido.Contains("mp4") ? ".m4a" : tipoContenido.Contains("ogg") ? ".ogg" : ".webm"));

        using var solicitud = new HttpRequestMessage(HttpMethod.Post, "v1/speech-to-text") { Content = form };
        solicitud.Headers.Add("xi-api-key", Clave);
        using var r = await clientes.CreateClient(ElevenLabsProveedor.NombreCliente).SendAsync(solicitud, ct);
        if (!r.IsSuccessStatusCode) throw await ErroresProveedor.DesdeAsync("ElevenLabs", r, ct);
        var json = await r.Content.ReadFromJsonAsync<JsonNode>(ct);
        return (json?["text"] is JsonValue v && v.TryGetValue<string>(out var s) ? s : "").Trim();
    }
}
