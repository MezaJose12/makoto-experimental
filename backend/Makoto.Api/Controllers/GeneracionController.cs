using Makoto.Api.Contracts;
using Makoto.Api.Security;
using Makoto.Api.Services.VocesIA;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Makoto.Api.Controllers;

/// <summary>
/// D-19 · Pantalla «Generar voz con IA» (solo Admin): elegir proveedor, voz y modelo, generar tomas del guion
/// para escucharlas y compararlas. Nada se guarda aquí; la toma elegida se certifica con POST /api/admin/voces.
/// </summary>
[ApiController]
[Route("api/admin/generacion")]
[Produces("application/json")]
[AdminAutenticado]
[EnableRateLimiting("voice-studio")]
public class GeneracionController(IEnumerable<IProveedorVoz> proveedores, ILogger<GeneracionController> log) : ControllerBase
{
    private IProveedorVoz? Buscar(string id) => proveedores.FirstOrDefault(p => p.Id == id);

    [HttpGet]
    public IReadOnlyList<ProveedorVozResponse> Proveedores() =>
        proveedores.Select(p => new ProveedorVozResponse(p.Id, p.Nombre, p.Configurado)).ToList();

    /// <summary>Voces de la cuenta. ?coleccion=id de una colección · ?idioma=es (ISO 639-1).</summary>
    [HttpGet("{proveedor}/voces")]
    [ProducesResponseType<IReadOnlyList<VozIA>>(StatusCodes.Status200OK)]
    public Task<IActionResult> Voces(string proveedor, [FromQuery] string? coleccion, [FromQuery] string? idioma, CancellationToken ct) =>
        Ejecutar(proveedor, async p => Ok(await p.VocesAsync(Limpiar(coleccion, 64), Limpiar(idioma, 8), ct)));

    /// <summary>D-19: plan de la cuenta del proveedor (ElevenLabs: «free», «starter»…), para avisar qué voces funcionan.</summary>
    [HttpGet("{proveedor}/plan")]
    [ProducesResponseType<PlanProveedorResponse>(StatusCodes.Status200OK)]
    public Task<IActionResult> Plan(string proveedor, CancellationToken ct) =>
        Ejecutar(proveedor, async p => Ok(new PlanProveedorResponse(await p.PlanAsync(ct))));

    [HttpGet("{proveedor}/colecciones")]
    [ProducesResponseType<IReadOnlyList<ColeccionIA>>(StatusCodes.Status200OK)]
    public Task<IActionResult> Colecciones(string proveedor, CancellationToken ct) =>
        Ejecutar(proveedor, async p => Ok(await p.ColeccionesAsync(ct)));

    // Solo letras, números, guion y guion bajo: el valor viaja en la URL del proveedor
    private static string? Limpiar(string? valor, int max) =>
        string.IsNullOrWhiteSpace(valor) || valor.Length > max || !valor.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_') ? null : valor;

    [HttpGet("{proveedor}/modelos")]
    [ProducesResponseType<IReadOnlyList<ModeloIA>>(StatusCodes.Status200OK)]
    public Task<IActionResult> Modelos(string proveedor, CancellationToken ct) =>
        Ejecutar(proveedor, async p => Ok(await p.ModelosAsync(ct)));

    /// <summary>Genera una toma y la devuelve como audio (MP3 de ElevenLabs o WAV de Gemini). Gasta saldo del proveedor.</summary>
    [HttpPost("{proveedor}/generar")]
    [Produces("audio/mpeg", "audio/wav", "application/problem+json")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public Task<IActionResult> Generar(string proveedor, GenerarVozRequest req, CancellationToken ct) =>
        Ejecutar(proveedor, async p =>
        {
            var audio = await p.GenerarAsync(new SolicitudVozIA(req.VozId, req.Texto.Trim(), req.Modelo, req.Estilo,
                req.Estabilidad, req.Similitud, req.Velocidad, req.Semilla), ct);
            log.LogInformation("Toma generada con {Proveedor} ({Modelo}, voz {Voz}, {Bytes} bytes) por {Usuario}.",
                p.Nombre, audio.Modelo, req.VozId, audio.Datos.Length, User.Identity?.Name ?? "admin");
            Response.Headers["X-Modelo"] = audio.Modelo;
            return File(audio.Datos, audio.TipoContenido, $"toma-{p.Id}-{DateTime.UtcNow:HHmmss}.{audio.Extension}");
        });

    private async Task<IActionResult> Ejecutar(string id, Func<IProveedorVoz, Task<IActionResult>> accion)
    {
        var p = Buscar(id);
        if (p is null) return NotFound();
        if (!p.Configurado)
            return Problem(title: "Proveedor sin configurar",
                detail: $"Agregue la clave de {p.Nombre} en Render → Environment ({(p.Id == "gemini" ? "GoogleAI__ApiKey" : "ElevenLabs__ApiKey")}) y vuelva a desplegar.",
                statusCode: StatusCodes.Status503ServiceUnavailable);
        try { return await accion(p); }
        catch (ProveedorVozException e) { return Problem(title: $"Error de {p.Nombre}", detail: e.Message, statusCode: e.Estado); }
        catch (TaskCanceledException) when (!HttpContext.RequestAborted.IsCancellationRequested)
        {
            return Problem(title: $"{p.Nombre} tardó demasiado", detail: "Intente de nuevo o con un texto más corto.",
                statusCode: StatusCodes.Status504GatewayTimeout);
        }
        catch (HttpRequestException e)
        {
            log.LogWarning(e, "Sin conexión con {Proveedor}.", p.Nombre);
            return Problem(title: $"Sin conexión con {p.Nombre}", detail: "Revise la conexión de Render e intente de nuevo.",
                statusCode: StatusCodes.Status502BadGateway);
        }
    }
}
