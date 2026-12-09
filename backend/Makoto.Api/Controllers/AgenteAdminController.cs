using Makoto.Api.Contracts;
using Makoto.Api.Data;
using Makoto.Api.Security;
using Makoto.Api.Services.Agente;
using Makoto.Api.Services.VocesIA;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace Makoto.Api.Controllers;

/// <summary>
/// D-25 · Pestaña «Agente» del panel: encender o apagar el agente, su nombre, el límite de turnos, el contacto de
/// ayuda, la voz de agente de cada voz del estudio (ElevenLabs o Gemini) y el grupo de voces aleatorias.
/// Ver la configuración: Admin e Investigador. Cambiar, probar voces y leer conversaciones: solo Admin.
/// </summary>
[ApiController]
[Route("api/admin/agente")]
[Produces("application/json")]
[AdminAutenticado(Roles = Roles.Lectura)]
[EnableRateLimiting("admin")]
public class AgenteAdminController(MakotoDbContext db, AjustesAgente ajustes, IEnumerable<IProveedorVoz> proveedores,
                                   IModeloConversacion modelo, AgenteApoyo agente, ITranscriptor transcriptor,
                                   ILogger<AgenteAdminController> log) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<AgenteConfigResponse>(StatusCodes.Status200OK)]
    public async Task<AgenteConfigResponse> Obtener(CancellationToken ct)
    {
        var voces = await db.Condiciones.AsNoTracking().OrderBy(c => c.Orden)
            .Select(c => new AgenteVozPanel(c.Id, c.Codigo, c.Nombre, c.Origen, c.Activa, c.Sha256 != null,
                c.AgenteProveedor, c.AgenteVozId, c.AgenteVozNombre, c.AgenteEnGrupo))
            .ToListAsync(ct);
        var total = await db.Conversaciones.CountAsync(ct);
        var crisis = await db.Conversaciones.CountAsync(c => c.Crisis, ct);
        return new AgenteConfigResponse(ajustes.Activo, ajustes.Nombre, ajustes.MaxTurnos, ajustes.ContactoAyuda,
            modelo.Configurado, proveedores.Any(p => p.Id == "elevenlabs" && p.Configurado),
            (modelo as GeminiConversacion) is { } g ? string.Join(" → ", g.Modelos) : "—", voces, total, crisis);
    }

    [HttpPut]
    [AdminAutenticado(Roles = Roles.Admin)]
    [ProducesResponseType<AgenteConfigResponse>(StatusCodes.Status200OK)]
    public async Task<AgenteConfigResponse> Guardar(AgenteConfigRequest r, CancellationToken ct)
    {
        await ajustes.GuardarAsync(db, r.Activo, r.Nombre.Trim(), r.MaxTurnos, r.ContactoAyuda.Trim(), ct);
        return await Obtener(ct);
    }

    /// <summary>Voz de agente de una voz del estudio. Proveedor vacío = quitarla.</summary>
    [HttpPut("voces/{id:int}")]
    [AdminAutenticado(Roles = Roles.Admin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> AsignarVoz(int id, AgenteVozRequest r, CancellationToken ct)
    {
        var voz = await db.Condiciones.SingleOrDefaultAsync(c => c.Id == id, ct);
        if (voz is null) return NotFound();
        var quitar = string.IsNullOrWhiteSpace(r.Proveedor) || string.IsNullOrWhiteSpace(r.VozId);
        voz.AgenteProveedor = quitar ? null : r.Proveedor;
        voz.AgenteVozId = quitar ? null : r.VozId!.Trim();
        voz.AgenteVozNombre = quitar ? null : (string.IsNullOrWhiteSpace(r.VozNombre) ? r.VozId!.Trim() : r.VozNombre.Trim());
        voz.AgenteEnGrupo = !quitar && r.EnGrupo;
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    /// <summary>Escuchar cómo suena el saludo (o un texto) con una voz de agente antes de asignarla.</summary>
    [HttpPost("probar")]
    [AdminAutenticado(Roles = Roles.Admin)]
    [EnableRateLimiting("voice-studio")]
    public async Task<IActionResult> Probar(ProbarAgenteRequest r, CancellationToken ct)
    {
        var texto = string.IsNullOrWhiteSpace(r.Texto) ? AgenteApoyo.Saludo : r.Texto.Trim();
        var (audio, tipo) = await agente.SintetizarAsync(r.Proveedor, r.VozId.Trim(), texto, ct);
        return audio is null
            ? Problem(title: "No se pudo generar la voz", detail: "Revise la clave del proveedor y el id de la voz.", statusCode: StatusCodes.Status502BadGateway)
            : File(audio, tipo ?? "audio/mpeg");
    }

    /// <summary>Conversaciones (sin texto). Solo Admin: el contenido es sensible aunque sea anónimo.</summary>
    [HttpGet("conversaciones")]
    [AdminAutenticado(Roles = Roles.Admin)]
    public async Task<IReadOnlyList<ConversacionResumen>> Conversaciones(CancellationToken ct) =>
        await db.Conversaciones.AsNoTracking().OrderByDescending(c => c.InicioUtc).Take(200)
            .Select(c => new ConversacionResumen(c.Id, c.Sesion.CodigoParticipante, c.Sesion.EsPrueba,
                c.CondicionVocal != null ? c.CondicionVocal.Codigo : null, c.MotivoVoz, c.InicioUtc, c.FinUtc, c.Turnos, c.Crisis))
            .ToListAsync(ct);

    [HttpGet("conversaciones/{id:int}")]
    [AdminAutenticado(Roles = Roles.Admin)]
    public async Task<IActionResult> Mensajes(int id, CancellationToken ct)
    {
        if (!await db.Conversaciones.AnyAsync(c => c.Id == id, ct)) return NotFound();
        return Ok(await db.MensajesAgente.AsNoTracking().Where(m => m.ConversacionId == id).OrderBy(m => m.CreadoUtc).ThenBy(m => m.Id)
            .Select(m => new MensajeAgenteResponse(m.Rol, m.Texto, m.Entrada, m.Riesgo, m.CreadoUtc)).ToListAsync(ct));
    }

    // ── D-25 · Ensayo provisional: el Admin conversa con el agente tal como lo verá el participante ──
    // Funciona aunque el agente esté apagado. No crea sesión ni guarda la conversación (el historial viaja en
    // cada solicitud). Sí gasta créditos de Gemini y ElevenLabs.

    [HttpPost("ensayo")]
    [AdminAutenticado(Roles = Roles.Admin)]
    [EnableRateLimiting("voice-studio")]
    [ProducesResponseType<TurnoAgenteResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Ensayo(EnsayoAgenteRequest r, CancellationToken ct)
    {
        var configuradas = proveedores.Where(p => p.Configurado).Select(p => p.Id).ToList();
        var voces = await db.Condiciones.AsNoTracking()
            .Where(c => c.AgenteVozId != null && c.AgenteProveedor != null)
            .Select(c => new { c.Id, c.AgenteProveedor, c.AgenteVozId, c.Genero }).ToListAsync(ct);
        var voz = voces.FirstOrDefault(v => v.Id == r.CondicionId) ?? voces.FirstOrDefault(v => configuradas.Contains(v.AgenteProveedor!));

        string texto; bool crisis = false; var emocion = Emociones.Calida;
        if (string.IsNullOrWhiteSpace(r.Mensaje))
            texto = AgenteApoyo.Saludo;
        else
        {
            if (!modelo.Configurado)
                return Problem(title: "Falta GoogleAI__ApiKey", detail: "Agréguela en Render → Environment para que el agente responda.",
                    statusCode: StatusCodes.Status503ServiceUnavailable);
            var historial = (r.Historial ?? []).Select(t => new TurnoConversacion(t.Rol == RolMensaje.Participante, t.Texto)).ToList();
            try { (texto, crisis, _, emocion) = await agente.ResponderAsync(historial, r.Mensaje.Trim(), ct); }
            catch (ProveedorVozException e)
            {
                log.LogWarning("Ensayo del agente: Gemini falló: {Error}", e.Message);
                return Problem(title: "Gemini no respondió", detail: e.Message, statusCode: StatusCodes.Status502BadGateway);
            }
        }
        var usados = string.IsNullOrWhiteSpace(r.Mensaje) ? r.TurnosUsados : r.TurnosUsados + 1;
        var fin = crisis || usados >= ajustes.MaxTurnos;
        if (fin && !crisis)
            texto += " Hemos llegado al final de nuestra conversación. Gracias por compartir conmigo; cuídate mucho.";

        byte[]? audio = null; string? tipo = null;
        if (voz is not null) (audio, tipo) = await agente.SintetizarAsync(voz.AgenteProveedor!, voz.AgenteVozId!, texto, ct, emocion);
        return Ok(new TurnoAgenteResponse(texto, audio is null ? null : Convert.ToBase64String(audio), tipo, crisis, fin,
            Math.Max(0, ajustes.MaxTurnos - usados), null, emocion, voz is null ? Avatares.Chica : Avatares.DeGenero(voz.Genero)));
    }

    /// <summary>Transcribe un mensaje hablado del ensayo (ElevenLabs Scribe). El audio no se guarda.</summary>
    [HttpPost("ensayo/voz")]
    [AdminAutenticado(Roles = Roles.Admin)]
    [EnableRateLimiting("voice-studio")]
    [RequestSizeLimit(6L * 1024 * 1024)]
    public async Task<IActionResult> EnsayoVoz(IFormFile? audio, CancellationToken ct)
    {
        if (audio is null || audio.Length == 0 || audio.Length > 5L * 1024 * 1024)
            return Problem(title: "Audio inválido", detail: "Grabe un mensaje de menos de un minuto.", statusCode: StatusCodes.Status400BadRequest);
        try
        {
            using var ms = new MemoryStream();
            await audio.CopyToAsync(ms, ct);
            return Ok(new TranscripcionResponse(await transcriptor.TranscribirAsync(ms.ToArray(), audio.ContentType ?? "audio/webm", ct)));
        }
        catch (ProveedorVozException e)
        {
            return Problem(title: "No se pudo transcribir", detail: e.Message, statusCode: e.Estado);
        }
    }
}
