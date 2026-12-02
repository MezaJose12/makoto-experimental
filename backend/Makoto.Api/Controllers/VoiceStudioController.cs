using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Makoto.Api.Contracts;
using Makoto.Api.Security;
using Makoto.Api.Services.VoiceStudio;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Makoto.Api.Controllers;

/// <summary>
/// D-15 · Puente entre el panel de Makoto y Voice Studio (Modulo_Extraccion), que corre en Colab o en una PC.
///
/// El navegador del administrador NUNCA habla directo con Colab: llama a Makoto (con su sesión JWT)
/// y Makoto reenvía la solicitud con la clave de Voice Studio, que solo vive en Render → Environment.
/// Así la URL del túnel y la clave no quedan en el JavaScript, y la CSP de la PWA sigue en 'self'.
/// </summary>
[ApiController]
[Route("api/admin/voice-studio")]
[Produces("application/json")]
// T2-20: JWT del administrador (antes la clave temporal X-Admin-Key)
[AdminAutenticado]
// D-15: política propia: el avance de un trabajo se consulta cada 2 s y superaría el límite de 30/min del panel
[EnableRateLimiting("voice-studio")]
public partial class VoiceStudioController(VoiceStudioConexion conexion, IHttpClientFactory clientes,
                                           ILogger<VoiceStudioController> log) : ControllerBase
{
    // Cloudflare (túnel gratuito de Colab) corta las solicitudes de más de 100 MB
    public const long MaxSubidaBytes = 100L * 1024 * 1024;

    [GeneratedRegex("^[0-9a-f]{12}$")]
    private static partial Regex IdValido();

    // ── Conexión ────────────────────────────────────────────────────────────

    /// <summary>URL actual de Voice Studio y si la clave está configurada en el servidor.</summary>
    [HttpGet("conexion")]
    public async Task<VoiceStudioConexionResponse> Conexion(CancellationToken ct)
    {
        var d = await conexion.ObtenerAsync(ct);
        return new VoiceStudioConexionResponse(d.Url, d.Origen, d.ActualizadoUtc, conexion.ApiKey is not null);
    }

    /// <summary>Guarda la URL que imprime el cuaderno de Colab (cambia en cada sesión) y prueba la conexión.</summary>
    [HttpPut("conexion")]
    [ProducesResponseType<VoiceStudioEstadoResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GuardarConexion(VoiceStudioConexionRequest req, CancellationToken ct)
    {
        var url = conexion.Validar(req.Url);
        if (url is null)
            return Problem(title: "URL no válida",
                detail: "Pegue la URL completa que imprime el cuaderno (https://…trycloudflare.com), sin rutas ni parámetros.",
                statusCode: StatusCodes.Status400BadRequest);

        await conexion.GuardarAsync(url, ct);
        log.LogInformation("Voice Studio: URL actualizada desde el panel ({Host})", new Uri(url).Host);
        return Ok(await ProbarAsync(url, ct));
    }

    /// <summary>¿Responde Voice Studio? Lista las voces con un tiempo máximo de 15 s.</summary>
    [HttpGet("estado")]
    public async Task<VoiceStudioEstadoResponse> Estado(CancellationToken ct) =>
        await ProbarAsync((await conexion.ObtenerAsync(ct)).Url, ct);

    private async Task<VoiceStudioEstadoResponse> ProbarAsync(string? url, CancellationToken ct)
    {
        if (url is null)
            return new(false, "Aún no hay URL de Voice Studio. Pegue la que imprime el cuaderno de Colab.", null, null, null);
        if (conexion.ApiKey is null)
            return new(false, "Falta VoiceStudio__ApiKey en el servidor (Render → Environment). Debe ser igual a API_KEY de Colab.", null, null, url);

        using var limite = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limite.CancelAfter(TimeSpan.FromSeconds(15));
        var reloj = Stopwatch.StartNew();
        try
        {
            using var resp = await Cliente().SendAsync(Solicitud(HttpMethod.Get, url, "/api/voices"), limite.Token);
            if (resp.StatusCode == HttpStatusCode.Unauthorized)
                return new(false, "Voice Studio rechazó la clave: VoiceStudio__ApiKey (Render) no es igual a API_KEY (Colab).", null, reloj.ElapsedMilliseconds, url);
            if (!resp.IsSuccessStatusCode)
                return new(false, $"Voice Studio respondió {(int)resp.StatusCode}. ¿La URL es la del túnel actual?", null, reloj.ElapsedMilliseconds, url);
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(limite.Token));
            var voces = doc.RootElement.ValueKind == JsonValueKind.Array ? doc.RootElement.GetArrayLength() : (int?)null;
            return new(true, "Conectado", voces, reloj.ElapsedMilliseconds, url);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException)
        {
            return new(false, "No responde. Ejecute la celda 5 del cuaderno y pegue la URL nueva (cambia en cada sesión).", null, null, url);
        }
    }

    // ── Voces ───────────────────────────────────────────────────────────────

    [HttpGet("voces")]
    public Task<IActionResult> Voces(CancellationToken ct) => ReenviarAsync(HttpMethod.Get, "/api/voices", null, ct);

    /// <summary>
    /// Sube un audio o video y extrae la voz (tramo inicio–duración). Responde 202 con job_id y voice_id;
    /// el avance se consulta en /trabajos/{id}.
    /// </summary>
    [HttpPost("voces")]
    [RequestSizeLimit(MaxSubidaBytes + 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxSubidaBytes + 1024 * 1024)]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status413PayloadTooLarge)]
    public async Task<IActionResult> CrearVoz([FromForm] IFormFile? archivo, [FromForm] string? nombre,
        [FromForm] bool consentimiento, [FromForm] bool aislar = true, [FromForm] string? origen = null,
        [FromForm] double inicio = 0, [FromForm] double duracion = 90, CancellationToken ct = default)
    {
        if (archivo is null || archivo.Length == 0)
            return Problem(title: "Falta el archivo", detail: "Elija un audio o video con la voz.", statusCode: 400);
        if (archivo.Length > MaxSubidaBytes)
            return Problem(title: "Archivo muy grande",
                detail: "El túnel de Colab admite hasta 100 MB. Recorte el video o extraiga solo el audio (MP3/WAV).", statusCode: 413);
        if (!consentimiento)
            return Problem(title: "Consentimiento requerido",
                detail: "Confirme que tiene permiso de la persona para usar su voz.", statusCode: 400);
        if (string.IsNullOrWhiteSpace(nombre))
            return Problem(title: "Falta el nombre", detail: "Escriba un nombre para la voz.", statusCode: 400);

        // Números con punto decimal (la API de Python no entiende «12,5»)
        static StringContent Num(double v) => new(v.ToString(CultureInfo.InvariantCulture));
        var archivoContenido = new StreamContent(archivo.OpenReadStream());
        archivoContenido.Headers.ContentType = MediaTypeHeaderValue.TryParse(archivo.ContentType, out var tipo)
            ? tipo : new MediaTypeHeaderValue("application/octet-stream");
        var form = new MultipartFormDataContent
        {
            { archivoContenido, "file", Path.GetFileName(archivo.FileName) },
            { new StringContent(nombre.Trim()), "name" },
            { new StringContent("true"), "consent" },
            { new StringContent(aislar ? "true" : "false"), "isolate" },
            { new StringContent((origen ?? "").Trim()), "origin" },
            { Num(Math.Max(0, inicio)), "start" },
            { Num(duracion), "duration" },
        };
        return await ReenviarAsync(HttpMethod.Post, "/api/voices", form, ct);
    }

    /// <summary>Muestra limpia de la voz (WAV), para escucharla en el panel.</summary>
    [HttpGet("voces/{id}/muestra")]
    public Task<IActionResult> Muestra(string id, CancellationToken ct) =>
        IdValido().IsMatch(id) ? ReenviarAsync(HttpMethod.Get, $"/api/voices/{id}/sample", null, ct, audio: true)
                               : Task.FromResult(IdNoValido());

    [HttpDelete("voces/{id}")]
    public Task<IActionResult> BorrarVoz(string id, CancellationToken ct) =>
        IdValido().IsMatch(id) ? ReenviarAsync(HttpMethod.Delete, $"/api/voices/{id}", null, ct)
                               : Task.FromResult(IdNoValido());

    // ── Síntesis ────────────────────────────────────────────────────────────

    /// <summary>Genera el audio de un texto con una voz. Responde 202 con job_id.</summary>
    [HttpPost("sintesis")]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    public Task<IActionResult> Sintetizar(VoiceStudioSintesisRequest req, CancellationToken ct) =>
        ReenviarAsync(HttpMethod.Post, "/api/speech", JsonContent.Create(new
        {
            voice_id = req.VozId, text = req.Texto, language = req.Idioma, seed = req.Semilla, speed = req.Velocidad
        }), ct);

    /// <summary>Avance de una extracción o síntesis: status, progress, stage, eta, result, error.</summary>
    [HttpGet("trabajos/{id}")]
    public Task<IActionResult> Trabajo(string id, CancellationToken ct) =>
        IdValido().IsMatch(id) ? ReenviarAsync(HttpMethod.Get, $"/api/jobs/{id}", null, ct)
                               : Task.FromResult(IdNoValido());

    [HttpGet("audios/{id}")]
    public Task<IActionResult> Audio(string id, CancellationToken ct) =>
        IdValido().IsMatch(id) ? ReenviarAsync(HttpMethod.Get, $"/api/audio/{id}", null, ct, audio: true)
                               : Task.FromResult(IdNoValido());

    /// <summary>Metadatos de la pista generada (voz, origen, semilla, velocidad, versiones, SHA-256).</summary>
    [HttpGet("audios/{id}/meta")]
    public Task<IActionResult> AudioMeta(string id, CancellationToken ct) =>
        IdValido().IsMatch(id) ? ReenviarAsync(HttpMethod.Get, $"/api/audio/{id}/meta", null, ct)
                               : Task.FromResult(IdNoValido());

    // ── Reenvío ─────────────────────────────────────────────────────────────

    private HttpClient Cliente() => clientes.CreateClient(VoiceStudioConexion.NombreCliente);

    private HttpRequestMessage Solicitud(HttpMethod metodo, string url, string ruta, HttpContent? cuerpo = null)
    {
        var msg = new HttpRequestMessage(metodo, url + ruta) { Content = cuerpo };
        msg.Headers.Add("X-API-Key", conexion.ApiKey);
        return msg;
    }

    private IActionResult IdNoValido() =>
        Problem(title: "Identificador no válido", detail: "El id de Voice Studio tiene 12 caracteres hexadecimales.", statusCode: 400);

    /// <summary>
    /// Reenvía la solicitud a Voice Studio y devuelve su respuesta tal cual (JSON o WAV).
    /// Los errores se traducen a mensajes para el administrador. Un 401 de Colab se devuelve como 502:
    /// si llegara como 401, el panel pensaría que la clave del administrador es la incorrecta.
    /// </summary>
    private async Task<IActionResult> ReenviarAsync(HttpMethod metodo, string ruta, HttpContent? cuerpo,
                                                    CancellationToken ct, bool audio = false)
    {
        var url = (await conexion.ObtenerAsync(ct)).Url;
        if (url is null)
            return Problem(title: "Voice Studio sin configurar",
                detail: "Pegue en el panel la URL que imprime el cuaderno de Colab.", statusCode: 503);
        if (conexion.ApiKey is null)
            return Problem(title: "Voice Studio sin clave",
                detail: "Falta VoiceStudio__ApiKey en Render → Environment (igual a API_KEY de Colab).", statusCode: 503);

        HttpResponseMessage resp;
        try
        {
            resp = await Cliente().SendAsync(Solicitud(metodo, url, ruta, cuerpo), HttpCompletionOption.ResponseHeadersRead, ct);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            log.LogWarning("Voice Studio no responde en {Ruta}: {Error}", ruta, e.Message);
            return Problem(title: "Voice Studio no responde",
                detail: "Colab está apagado o la URL cambió. Ejecute la celda 5 del cuaderno y pegue la URL nueva.", statusCode: 503);
        }

        if (resp.IsSuccessStatusCode && audio)
        {
            HttpContext.Response.RegisterForDispose(resp);
            return File(await resp.Content.ReadAsStreamAsync(ct), "audio/wav", enableRangeProcessing: false);
        }

        using (resp)
        {
            var texto = await resp.Content.ReadAsStringAsync(ct);
            if (resp.IsSuccessStatusCode)
                return new ContentResult { Content = texto, ContentType = "application/json", StatusCode = (int)resp.StatusCode };

            if (resp.StatusCode == HttpStatusCode.Unauthorized)
                return Problem(title: "Clave de Voice Studio incorrecta",
                    detail: "VoiceStudio__ApiKey (Render) no es igual a API_KEY del cuaderno de Colab.", statusCode: 502);

            // FastAPI responde {"detail": "…"}; se reenvía el mensaje con el mismo código (400, 404, 413, 415, 422…)
            var detalle = ExtraerDetalle(texto) ?? $"Voice Studio respondió {(int)resp.StatusCode}.";
            var codigo = (int)resp.StatusCode >= 500 ? StatusCodes.Status502BadGateway : (int)resp.StatusCode;
            return Problem(title: "Voice Studio rechazó la solicitud", detail: detalle, statusCode: codigo);
        }
    }

    private static string? ExtraerDetalle(string texto)
    {
        try
        {
            using var doc = JsonDocument.Parse(texto);
            if (!doc.RootElement.TryGetProperty("detail", out var d)) return null;
            if (d.ValueKind == JsonValueKind.String) return d.GetString();
            // 422 de validación: lista de errores → «campo: mensaje»
            if (d.ValueKind == JsonValueKind.Array)
                return string.Join("; ", d.EnumerateArray().Select(e =>
                    $"{(e.TryGetProperty("loc", out var loc) ? loc.EnumerateArray().LastOrDefault().ToString() : "")}: " +
                    $"{(e.TryGetProperty("msg", out var m) ? m.GetString() : "")}"));
        }
        catch (JsonException) { }
        return null;
    }
}
