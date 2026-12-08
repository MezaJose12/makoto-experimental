using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Makoto.Api.Services.VocesIA;

// ─────────────────────────────────────────────────────────────────────────────
// D-19 · Generación de voces con IA desde el panel (ElevenLabs y Google AI Studio · Gemini TTS).
//
// · El navegador nunca habla con los proveedores: llama a Makoto (JWT de Admin) y Makoto llama a la API
//   con la clave que solo vive en Render (ElevenLabs__ApiKey, GoogleAI__ApiKey). La CSP sigue en 'self'.
// · Makoto NO guarda nada aquí: devuelve el audio como «toma» para escucharla. Solo la toma que el
//   administrador elige pasa a la certificación de siempre (POST /api/admin/voces, Praat + PSOLA, 70 dB,
//   SHA-256). Ninguna voz generada entra al estudio sin certificar (D-19).
// ─────────────────────────────────────────────────────────────────────────────

/// <summary>Categoria (ElevenLabs): premade = predeterminada (funciona con el plan gratuito); professional, generated,
/// cloned… = biblioteca o propias (la biblioteca exige plan de pago por la API).</summary>
public sealed record VozIA(string Id, string Nombre, string? Genero, string? Descripcion, IReadOnlyList<string>? Idiomas = null,
                           string? Categoria = null);
/// <summary>D-19: colección de voces del proveedor (ElevenLabs → «Colecciones» en Mis Voces).</summary>
public sealed record ColeccionIA(string Id, string Nombre);
public sealed record ModeloIA(string Id, string Nombre);
public sealed record SolicitudVozIA(string VozId, string Texto, string? Modelo, string? Estilo,
                                    double? Estabilidad, double? Similitud, double? Velocidad, long? Semilla);
public sealed record AudioIA(byte[] Datos, string TipoContenido, string Extension, string Modelo);

/// <summary>Error del proveedor ya traducido para el panel. Estado = código HTTP que devuelve Makoto.</summary>
public sealed class ProveedorVozException(string mensaje, int estado) : Exception(mensaje)
{
    public int Estado { get; } = estado;
}

public interface IProveedorVoz
{
    string Id { get; }
    string Nombre { get; }
    bool Configurado { get; }
    /// <summary>Voces de la cuenta. coleccion: id de una colección; idioma: código ISO 639-1 (p. ej. «es»).</summary>
    Task<IReadOnlyList<VozIA>> VocesAsync(string? coleccion, string? idioma, CancellationToken ct);
    Task<IReadOnlyList<ColeccionIA>> ColeccionesAsync(CancellationToken ct);
    /// <summary>Plan de la cuenta («free», «starter»…) o null si el proveedor no lo informa o la clave no puede leerlo.</summary>
    Task<string?> PlanAsync(CancellationToken ct);
    Task<IReadOnlyList<ModeloIA>> ModelosAsync(CancellationToken ct);
    Task<AudioIA> GenerarAsync(SolicitudVozIA solicitud, CancellationToken ct);
}

internal static class ErroresProveedor
{
    /// <summary>401/403 → la clave de Render está mal (502); 402/429 → saldo o cuota (429); resto → 502.</summary>
    public static async Task<ProveedorVozException> DesdeAsync(string proveedor, HttpResponseMessage r, CancellationToken ct)
    {
        var cuerpo = await r.Content.ReadAsStringAsync(ct);
        var detalle = ExtraerMensaje(cuerpo);
        // ElevenLabs: las voces de la biblioteca (Explorar) no se pueden usar por la API con el plan gratuito
        if (detalle.Contains("library voices", StringComparison.OrdinalIgnoreCase))
            return new($"{proveedor}: esta voz es de la biblioteca (Explorar) y el plan gratuito no permite usarla por la API. " +
                       "Elija una voz predeterminada de ElevenLabs (categoría «premade»), use Google AI Studio o pase a un plan de pago.",
                       StatusCodes.Status402PaymentRequired);
        return r.StatusCode switch
        {
            HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden =>
                new($"{proveedor} rechazó la clave. Revise la variable en Render → Environment.", StatusCodes.Status502BadGateway),
            HttpStatusCode.PaymentRequired or HttpStatusCode.TooManyRequests =>
                new($"{proveedor}: sin saldo o se superó la cuota. {detalle}".Trim(), StatusCodes.Status429TooManyRequests),
            HttpStatusCode.BadRequest or HttpStatusCode.UnprocessableEntity =>
                new($"{proveedor} no aceptó la solicitud. {detalle}".Trim(), StatusCodes.Status400BadRequest),
            _ => new($"{proveedor} respondió {(int)r.StatusCode}. {detalle}".Trim(), StatusCodes.Status502BadGateway),
        };
    }

    private static string ExtraerMensaje(string cuerpo)
    {
        try
        {
            var n = JsonNode.Parse(cuerpo);
            var m = n?["detail"]?["message"] ?? n?["detail"] ?? n?["error"]?["message"] ?? n?["message"];
            var texto = m is JsonValue v && v.TryGetValue<string>(out var str) ? str : m?.ToJsonString();
            return string.IsNullOrWhiteSpace(texto) ? "" : texto.Length > 300 ? texto[..300] : texto;
        }
        catch (JsonException) { return ""; }
    }
}

/// <summary>ElevenLabs · https://elevenlabs.io/docs/api-reference/text-to-speech/convert</summary>
public sealed class ElevenLabsProveedor(IHttpClientFactory clientes, IConfiguration config) : IProveedorVoz
{
    public const string NombreCliente = "elevenlabs";
    public string Id => "elevenlabs";
    public string Nombre => "ElevenLabs";
    private string? Clave => string.IsNullOrWhiteSpace(config["ElevenLabs:ApiKey"]) ? null : config["ElevenLabs:ApiKey"];
    public bool Configurado => Clave is not null;

    private HttpClient Cliente()
    {
        var c = clientes.CreateClient(NombreCliente);
        c.DefaultRequestHeaders.Remove("xi-api-key");
        c.DefaultRequestHeaders.Add("xi-api-key", Clave ?? throw new ProveedorVozException(
            "Falta ElevenLabs__ApiKey en Render → Environment.", StatusCodes.Status503ServiceUnavailable));
        return c;
    }

    public async Task<IReadOnlyList<VozIA>> VocesAsync(string? coleccion, string? idioma, CancellationToken ct)
    {
        // «Mis Voces» de la cuenta, filtradas por colección o idioma si se piden (hasta 3 páginas de 100)
        var cliente = Cliente();
        var voces = new List<VozIA>();
        string? pagina = null;
        for (var n = 0; n < 3; n++)
        {
            var url = "v2/voices?page_size=100&include_total_count=false&sort=name&sort_direction=asc"
                      + (string.IsNullOrWhiteSpace(coleccion) ? "" : $"&collection_id={Uri.EscapeDataString(coleccion)}")
                      + (string.IsNullOrWhiteSpace(idioma) ? "" : $"&language={Uri.EscapeDataString(idioma)}")
                      + (pagina is null ? "" : $"&next_page_token={Uri.EscapeDataString(pagina)}");
            using var r = await cliente.GetAsync(url, ct);
            if (!r.IsSuccessStatusCode) throw await ErroresProveedor.DesdeAsync(Nombre, r, ct);
            var json = await r.Content.ReadFromJsonAsync<JsonObject>(ct);
            voces.AddRange((json?["voices"]?.AsArray() ?? []).Select(LeerVoz).Where(v => v.Id.Length > 0));
            pagina = json?["has_more"]?.GetValue<bool>() == true ? Texto(json["next_page_token"]) : null;
            if (pagina is null) break;
        }
        return voces;
    }

    private static string? Texto(JsonNode? n) => n is JsonValue v && v.TryGetValue<string>(out var s) && !string.IsNullOrWhiteSpace(s) ? s : null;

    /// <summary>Nombre, género (labels o sharing.labels), descripción e idiomas verificados («es · Latinoamericano»).</summary>
    private static VozIA LeerVoz(JsonNode? v)
    {
        var etiquetas = v?["labels"];
        var compartidas = v?["sharing"]?["labels"];
        string? Etiqueta(string clave) => Texto(etiquetas?[clave]) ?? Texto(compartidas?[clave]);
        var idiomas = (v?["verified_languages"]?.AsArray() ?? [])
            .Select(l => string.Join(" · ", new[] { Texto(l?["language"]), Texto(l?["accent"]) }.Where(x => x is not null)))
            .Where(x => x.Length > 0).Distinct().ToList();
        if (idiomas.Count == 0 && Etiqueta("language") is { } idioma)
            idiomas.Add(string.Join(" · ", new[] { idioma, Etiqueta("accent") }.Where(x => x is not null)));
        return new VozIA(
            Texto(v?["voice_id"]) ?? "",
            Texto(v?["name"]) ?? "",
            Etiqueta("gender"),
            string.Join(" · ", new[] { Etiqueta("age"), Etiqueta("descriptive") ?? Etiqueta("description") }
                .Where(x => !string.IsNullOrWhiteSpace(x))),
            idiomas,
            Texto(v?["category"]));
    }

    public async Task<string?> PlanAsync(CancellationToken ct)
    {
        // Requiere el permiso «User: read» en la clave; sin él, el panel no adivina el plan
        using var r = await Cliente().GetAsync("v1/user/subscription", ct);
        if (!r.IsSuccessStatusCode) return null;
        var json = await r.Content.ReadFromJsonAsync<JsonObject>(ct);
        return Texto(json?["tier"]);
    }

    public async Task<IReadOnlyList<ColeccionIA>> ColeccionesAsync(CancellationToken ct)
    {
        using var r = await Cliente().GetAsync("v1/voices/collections", ct);
        // Sin permiso o sin colecciones: el panel simplemente no muestra el filtro
        if (!r.IsSuccessStatusCode) return [];
        var json = await r.Content.ReadFromJsonAsync<JsonObject>(ct);
        return (json?["collections"]?.AsArray() ?? [])
            .Select(c => new ColeccionIA(Texto(c?["collection_id"]) ?? "", Texto(c?["title"]) ?? "Sin nombre"))
            .Where(c => c.Id.Length > 0)
            .ToList();
    }

    public async Task<IReadOnlyList<ModeloIA>> ModelosAsync(CancellationToken ct)
    {
        using var r = await Cliente().GetAsync("v1/models", ct);
        // Una clave con permisos limitados puede no leer los modelos: se ofrece el modelo por defecto
        if (!r.IsSuccessStatusCode)
            return [new ModeloIA(config["ElevenLabs:Modelo"] ?? "eleven_multilingual_v2", config["ElevenLabs:Modelo"] ?? "Eleven Multilingual v2")];
        var json = await r.Content.ReadFromJsonAsync<JsonArray>(ct);
        return (json ?? [])
            .Where(m => m?["can_do_text_to_speech"]?.GetValue<bool>() == true)
            .Select(m => new ModeloIA(m!["model_id"]!.GetValue<string>(), m["name"]?.GetValue<string>() ?? m["model_id"]!.GetValue<string>()))
            .ToList();
    }

    public async Task<AudioIA> GenerarAsync(SolicitudVozIA s, CancellationToken ct)
    {
        var modelo = string.IsNullOrWhiteSpace(s.Modelo) ? config["ElevenLabs:Modelo"] ?? "eleven_multilingual_v2" : s.Modelo;
        var cuerpo = new JsonObject
        {
            ["text"] = s.Texto,
            ["model_id"] = modelo,
            ["voice_settings"] = new JsonObject
            {
                ["stability"] = s.Estabilidad ?? 0.5,
                ["similarity_boost"] = s.Similitud ?? 0.75,
                ["style"] = 0,
                ["speed"] = s.Velocidad ?? 1.0,
                ["use_speaker_boost"] = true,
            },
        };
        // La semilla hace repetible la toma (el mismo texto y ajustes dan casi el mismo audio)
        if (s.Semilla is not null) cuerpo["seed"] = s.Semilla;

        using var r = await Cliente().PostAsJsonAsync(
            $"v1/text-to-speech/{Uri.EscapeDataString(s.VozId)}?output_format=mp3_44100_128", cuerpo, ct);
        if (!r.IsSuccessStatusCode) throw await ErroresProveedor.DesdeAsync(Nombre, r, ct);
        return new AudioIA(await r.Content.ReadAsByteArrayAsync(ct), "audio/mpeg", "mp3", modelo);
    }
}

/// <summary>
/// Google AI Studio · Gemini TTS (Interactions API) · https://ai.google.dev/gemini-api/docs/speech-generation
/// Devuelve WAV de 24 kHz, mono, 16 bits. El estilo (tono, ritmo, emoción) se indica en lenguaje natural.
/// </summary>
public sealed class GeminiProveedor(IHttpClientFactory clientes, IConfiguration config) : IProveedorVoz
{
    public const string NombreCliente = "gemini";
    public string Id => "gemini";
    public string Nombre => "Google AI Studio";
    private string? Clave => string.IsNullOrWhiteSpace(config["GoogleAI:ApiKey"]) ? null : config["GoogleAI:ApiKey"];
    public bool Configurado => Clave is not null;

    // Las 30 voces prediseñadas de Gemini TTS, con el rasgo que les asigna Google (traducido)
    private static readonly IReadOnlyList<VozIA> Predisenadas =
    [
        new("Zephyr", "Zephyr", null, "Brillante"), new("Puck", "Puck", null, "Animada"), new("Charon", "Charon", null, "Informativa"),
        new("Kore", "Kore", null, "Firme"), new("Fenrir", "Fenrir", null, "Entusiasta"), new("Leda", "Leda", null, "Juvenil"),
        new("Orus", "Orus", null, "Firme"), new("Aoede", "Aoede", null, "Ligera"), new("Callirrhoe", "Callirrhoe", null, "Tranquila"),
        new("Autonoe", "Autonoe", null, "Brillante"), new("Enceladus", "Enceladus", null, "Susurrante"), new("Iapetus", "Iapetus", null, "Clara"),
        new("Umbriel", "Umbriel", null, "Tranquila"), new("Algieba", "Algieba", null, "Suave"), new("Despina", "Despina", null, "Suave"),
        new("Erinome", "Erinome", null, "Clara"), new("Algenib", "Algenib", null, "Áspera"), new("Rasalgethi", "Rasalgethi", null, "Informativa"),
        new("Laomedeia", "Laomedeia", null, "Animada"), new("Achernar", "Achernar", null, "Suave"), new("Alnilam", "Alnilam", null, "Firme"),
        new("Schedar", "Schedar", null, "Pareja"), new("Gacrux", "Gacrux", null, "Madura"), new("Pulcherrima", "Pulcherrima", null, "Directa"),
        new("Achird", "Achird", null, "Amigable"), new("Zubenelgenubi", "Zubenelgenubi", null, "Casual"), new("Vindemiatrix", "Vindemiatrix", null, "Amable"),
        new("Sadachbia", "Sadachbia", null, "Vivaz"), new("Sadaltager", "Sadaltager", null, "Experta"), new("Sulafat", "Sulafat", null, "Cálida"),
    ];

    // Las voces prediseñadas son multilingües (hablan español); Gemini no tiene colecciones
    public Task<IReadOnlyList<VozIA>> VocesAsync(string? coleccion, string? idioma, CancellationToken ct) => Task.FromResult(Predisenadas);
    public Task<IReadOnlyList<ColeccionIA>> ColeccionesAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<ColeccionIA>>([]);
    public Task<string?> PlanAsync(CancellationToken ct) => Task.FromResult<string?>(null);

    public Task<IReadOnlyList<ModeloIA>> ModelosAsync(CancellationToken ct)
    {
        // Configurable porque Google renombra los modelos con frecuencia (GoogleAI__ModelosTts, separados por coma)
        var lista = (config["GoogleAI:ModelosTts"] ?? "gemini-3.8-flash-tts,gemini-3.8-flash-lite-tts")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return Task.FromResult<IReadOnlyList<ModeloIA>>(lista.Select(m => new ModeloIA(m, m)).ToList());
    }

    public async Task<AudioIA> GenerarAsync(SolicitudVozIA s, CancellationToken ct)
    {
        if (Clave is null)
            throw new ProveedorVozException("Falta GoogleAI__ApiKey en Render → Environment.", StatusCodes.Status503ServiceUnavailable);
        var modelo = string.IsNullOrWhiteSpace(s.Modelo) ? (await ModelosAsync(ct))[0].Id : s.Modelo;

        var contenido = new JsonObject { ["type"] = "text", ["text"] = s.Texto };
        if (!string.IsNullOrWhiteSpace(s.Estilo))
            contenido["annotations"] = new JsonArray(new JsonObject { ["type"] = "speech_metadata", ["style"] = s.Estilo });
        var cuerpo = new JsonObject
        {
            ["model"] = modelo,
            ["input"] = new JsonArray(new JsonObject { ["type"] = "user_input", ["content"] = new JsonArray(contenido) }),
            ["response_format"] = new JsonObject { ["type"] = "audio" },
            ["generation_config"] = new JsonObject { ["speech_config"] = new JsonArray(new JsonObject { ["voice"] = s.VozId }) },
        };

        var cliente = clientes.CreateClient(NombreCliente);
        using var solicitud = new HttpRequestMessage(HttpMethod.Post, config["GoogleAI:UrlTts"] ?? "v1beta/interactions")
        {
            Content = JsonContent.Create(cuerpo),
        };
        solicitud.Headers.Add("x-goog-api-key", Clave);
        using var r = await cliente.SendAsync(solicitud, ct);
        if (!r.IsSuccessStatusCode) throw await ErroresProveedor.DesdeAsync(Nombre, r, ct);

        var json = await r.Content.ReadFromJsonAsync<JsonNode>(ct);
        var datos = BuscarAudio(json) ?? throw new ProveedorVozException(
            "Google AI Studio respondió sin audio. Revise el modelo (GoogleAI__ModelosTts).", StatusCodes.Status502BadGateway);
        var bytes = Convert.FromBase64String(datos);
        return new AudioIA(EsWav(bytes) ? bytes : PcmAWav(bytes, 24000), "audio/wav", "wav", modelo);
    }

    /// <summary>Busca el primer bloque {"type":"audio","data":"…base64…"} en la respuesta (steps[].content[]).</summary>
    public static string? BuscarAudio(JsonNode? n)
    {
        switch (n)
        {
            case JsonObject o:
                if (o["type"] is JsonValue t && t.TryGetValue<string>(out var tipo) && tipo == "audio"
                    && o["data"] is JsonValue d && d.TryGetValue<string>(out var b64)) return b64;
                if (o["inlineData"]?["data"] is JsonValue inline && inline.TryGetValue<string>(out var b64Antiguo)) return b64Antiguo;   // forma antigua (generateContent)
                foreach (var (_, hijo) in o) { var x = BuscarAudio(hijo); if (x is not null) return x; }
                return null;
            case JsonArray a:
                foreach (var hijo in a) { var x = BuscarAudio(hijo); if (x is not null) return x; }
                return null;
            default:
                return null;
        }
    }

    public static bool EsWav(byte[] b) => b.Length > 12 && b[0] == 'R' && b[1] == 'I' && b[2] == 'F' && b[3] == 'F';

    /// <summary>PCM 16 bits mono sin cabecera (audio/l16) → WAV, para que Praat y ffmpeg lo lean.</summary>
    public static byte[] PcmAWav(byte[] pcm, int muestreo)
    {
        using var ms = new MemoryStream(44 + pcm.Length);
        using var w = new BinaryWriter(ms);
        w.Write("RIFF"u8); w.Write(36 + pcm.Length); w.Write("WAVE"u8);
        w.Write("fmt "u8); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(muestreo); w.Write(muestreo * 2); w.Write((short)2); w.Write((short)16);
        w.Write("data"u8); w.Write(pcm.Length); w.Write(pcm);
        w.Flush();
        return ms.ToArray();
    }
}
