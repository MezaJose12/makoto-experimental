using Makoto.Api.Contracts;
using Makoto.Api.Data;
using Makoto.Api.Models;
using Makoto.Api.Services.Agente;
using Makoto.Api.Services.VocesIA;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace Makoto.Api.Controllers;

/// <summary>
/// D-25 · Agente de apoyo emocional en la pantalla de «Gracias» (PWA del participante).
/// Solo existe para sesiones COMPLETADAS, dentro de unas horas tras terminar (Agente__VentanaHoras, por defecto 3),
/// con el agente encendido en el panel y después de que la persona acepta el aviso.
/// Política «agente»: límite por sesión (no por IP: el laboratorio comparte IP).
/// </summary>
[ApiController]
[Route("api/sesiones/{id:guid}/agente")]
[Produces("application/json")]
[EnableRateLimiting("agente")]
public class AgenteController(MakotoDbContext db, AgenteApoyo agente, AjustesAgente ajustes, IModeloConversacion modelo,
                              ITranscriptor transcriptor, IConfiguration config, ILogger<AgenteController> log) : ControllerBase
{
    private const long MaxAudioBytes = 5L * 1024 * 1024;

    private async Task<(SesionExperimental? Sesion, string? Motivo)> SesionHabilitadaAsync(Guid id, CancellationToken ct)
    {
        var sesion = await db.Sesiones.AsNoTracking().SingleOrDefaultAsync(s => s.Id == id, ct);
        if (sesion is null) return (null, "no-existe");
        if (!ajustes.Activo) return (sesion, "apagado");
        if (!modelo.Configurado) return (sesion, "sin-gemini");
        if (sesion.Estado != EstadoSesion.Completada) return (sesion, "incompleta");
        var ventana = TimeSpan.FromHours(config.GetValue("Agente:VentanaHoras", 3.0));
        if (sesion.FinUtc is { } fin && DateTime.UtcNow - fin > ventana) return (sesion, "vencida");
        return (sesion, null);
    }

    private Task<ConversacionAgente?> ConversacionAsync(Guid id, CancellationToken ct) =>
        db.Conversaciones.Include(c => c.Mensajes).SingleOrDefaultAsync(c => c.SesionId == id, ct);

    private TurnoAgenteResponse Turno(string texto, (byte[]? Audio, string? Tipo, string Avatar) voz, ConversacionAgente c,
                                      string emocion, string? transcripcion = null) =>
        new(texto, voz.Audio is null ? null : Convert.ToBase64String(voz.Audio), voz.Tipo, c.Crisis, c.FinUtc is not null,
            Math.Max(0, ajustes.MaxTurnos - c.Turnos), transcripcion, emocion, voz.Avatar);

    /// <summary>¿Se ofrece el agente a esta sesión?</summary>
    [HttpGet]
    [ProducesResponseType<AgenteEstadoResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Estado(Guid id, CancellationToken ct)
    {
        var (sesion, motivo) = await SesionHabilitadaAsync(id, ct);
        if (sesion is null) return NotFound();
        var c = await db.Conversaciones.AsNoTracking().SingleOrDefaultAsync(x => x.SesionId == id, ct);
        var voz = motivo is null ? await agente.ElegirVozAsync(sesion, ct) : null;
        if (motivo is null && voz is null) motivo = "sin-voz";
        if (motivo is null && c?.FinUtc is not null) motivo = "terminada";
        // D-25: el motivo solo se muestra en sesiones de prueba (diagnóstico para el investigador)
        return Ok(new AgenteEstadoResponse(motivo is null, ajustes.Nombre, c is not null,
            c?.FinUtc is not null, ajustes.MaxTurnos, c?.Turnos ?? 0, ajustes.ContactoAyuda,
            sesion.EsPrueba ? motivo : null, sesion.EsPrueba, voz?.Avatar,
            // D-26: si terminó sin crisis y conversó, se pide el cuestionario (también tras recargar la página)
            c is { FinUtc: not null, Crisis: false, EvaluadaUtc: null, Turnos: > 0 }));
    }

    /// <summary>Empieza (o retoma) la conversación: elige la voz y devuelve el saludo hablado.</summary>
    [HttpPost("iniciar")]
    [ProducesResponseType<TurnoAgenteResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Iniciar(Guid id, IniciarAgenteRequest request, CancellationToken ct)
    {
        if (!request.AceptaAviso)
            return Problem(title: "Aviso requerido", detail: "Para conversar debe aceptar el aviso.", statusCode: StatusCodes.Status400BadRequest);
        var (sesion, motivo) = await SesionHabilitadaAsync(id, ct);
        if (sesion is null) return NotFound();
        if (motivo is not null) return NoDisponible(motivo);

        var c = await ConversacionAsync(id, ct);
        if (c?.FinUtc is not null) return Terminada();
        if (c is null)
        {
            var voz = await agente.ElegirVozAsync(sesion, ct);
            if (voz is null) return NoDisponible("sin-voz");
            var tono = VozAdaptativa.Normalizar(request.Tono);
            c = new ConversacionAgente
            {
                SesionId = id, CondicionVocalId = voz.CondicionId, Proveedor = voz.Proveedor, MotivoVoz = voz.Motivo,
                InicioUtc = DateTime.UtcNow,
                // D-26: condición sorteada (equilibrada) y tono de la frase de calibración
                CondicionAdaptacion = await VozAdaptativa.SortearAsync(db, sesion.EsPrueba, ct),
                TonoInicial = tono, TonoActual = tono, Autorreporte = request.Autorreporte ?? "",
            };
            c.Mensajes.Add(new MensajeAgente
            {
                Rol = RolMensaje.Agente, Texto = AgenteApoyo.Saludo, CreadoUtc = DateTime.UtcNow,
                EstiloVoz = VozAdaptativa.Estilo(c.CondicionAdaptacion, c.TonoActual, c.Autorreporte),
            });
            db.Conversaciones.Add(c);
            try { await db.SaveChangesAsync(ct); }
            catch (DbUpdateException) { c = await ConversacionAsync(id, ct); }   // doble clic: ya se creó
            if (c is null) return Terminada();
        }
        // Retomar: se repite el último mensaje del agente
        var ultimo = c.Mensajes.Where(m => m.Rol == RolMensaje.Agente).OrderBy(m => m.Id).LastOrDefault()?.Texto ?? AgenteApoyo.Saludo;
        var estilo = VozAdaptativa.Estilo(c.CondicionAdaptacion, c.TonoActual, c.Autorreporte);
        return Ok(Turno(ultimo, await VozAsync(c, ultimo, estilo, ct), c, Emociones.Calida));
    }

    /// <summary>Mensaje escrito.</summary>
    [HttpPost("mensaje")]
    [ProducesResponseType<TurnoAgenteResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Mensaje(Guid id, MensajeAgenteRequest request, CancellationToken ct) =>
        await ProcesarAsync(id, request.Texto, "texto", null, null, ct);

    /// <summary>Mensaje hablado (multipart «audio»): ElevenLabs Scribe lo transcribe y sigue como un mensaje escrito.</summary>
    [HttpPost("voz")]
    [RequestSizeLimit(MaxAudioBytes + 64 * 1024)]
    [ProducesResponseType<TurnoAgenteResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Voz(Guid id, IFormFile? audio, [FromForm] string? tono, CancellationToken ct)
    {
        if (audio is null || audio.Length == 0 || audio.Length > MaxAudioBytes)
            return Problem(title: "Audio inválido", detail: "Grabe un mensaje de menos de un minuto.", statusCode: StatusCodes.Status400BadRequest);
        if (!transcriptor.Configurado)
            return Problem(title: "Voz no disponible", detail: "Escriba su mensaje.", statusCode: StatusCodes.Status503ServiceUnavailable);
        var (sesion, motivo) = await SesionHabilitadaAsync(id, ct);
        if (sesion is null) return NotFound();
        if (motivo is not null) return NoDisponible(motivo);

        string texto;
        try
        {
            using var ms = new MemoryStream();
            await audio.CopyToAsync(ms, ct);
            texto = await transcriptor.TranscribirAsync(ms.ToArray(), audio.ContentType ?? "audio/webm", ct);
        }
        catch (ProveedorVozException e)
        {
            log.LogWarning("Transcripción fallida: {Error}", e.Message);
            return Problem(title: "No se pudo entender el audio", detail: "Intente de nuevo o escriba su mensaje.", statusCode: StatusCodes.Status502BadGateway);
        }
        if (string.IsNullOrWhiteSpace(texto))
            return Problem(title: "No se escuchó nada", detail: "Hable un poco más cerca del micrófono o escriba su mensaje.",
                statusCode: StatusCodes.Status422UnprocessableEntity);
        if (texto.Length > AgenteApoyo.MaxCaracteres) texto = texto[..AgenteApoyo.MaxCaracteres];
        // D-26: «tono» = categoría que midió el navegador en este mismo mensaje (el audio solo se usa para transcribir)
        return await ProcesarAsync(id, texto, "voz", texto, VozAdaptativa.Tonos.Contains(tono) ? tono : null, ct);
    }

    /// <summary>La persona cierra la conversación.</summary>
    [HttpPost("terminar")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Terminar(Guid id, CancellationToken ct)
    {
        var c = await db.Conversaciones.SingleOrDefaultAsync(x => x.SesionId == id, ct);
        if (c is null) return NotFound();
        if (c.FinUtc is null) { c.FinUtc = DateTime.UtcNow; await db.SaveChangesAsync(ct); }
        return NoContent();
    }

    /// <summary>D-26 · Cuestionario al terminar (PETS + chequeo). Solo una vez y solo si conversó sin crisis.</summary>
    [HttpPost("evaluar")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Evaluar(Guid id, EvaluarAgenteRequest request, CancellationToken ct)
    {
        var c = await db.Conversaciones.SingleOrDefaultAsync(x => x.SesionId == id, ct);
        if (c is null) return NotFound();
        if (c.FinUtc is null || c.Crisis || c.EvaluadaUtc is not null)
            return Problem(title: "Cuestionario no disponible", detail: "Este cuestionario ya se respondió o no corresponde.", statusCode: StatusCodes.Status409Conflict);
        var pets = VozAdaptativa.PuntuarPets(request.Respuestas);
        if (pets is null)
            return Problem(title: "Respuestas incompletas", detail: "Responda todas las preguntas.", statusCode: StatusCodes.Status400BadRequest);
        c.Evaluacion = System.Text.Json.JsonSerializer.Serialize(request.Respuestas);
        c.PetsTotal = pets;
        c.EvaluadaUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    private async Task<IActionResult> ProcesarAsync(Guid id, string mensaje, string entrada, string? transcripcion, string? tono,
                                                    CancellationToken ct)
    {
        mensaje = mensaje.Trim();
        var (sesion, motivo) = await SesionHabilitadaAsync(id, ct);
        if (sesion is null) return NotFound();
        if (motivo is not null) return NoDisponible(motivo);
        var c = await ConversacionAsync(id, ct);
        if (c is null)
            return Problem(title: "Conversación no iniciada", detail: "Pulse «Conversar» primero.", statusCode: StatusCodes.Status409Conflict);
        if (c.FinUtc is not null || c.Turnos >= ajustes.MaxTurnos) return Terminada();

        string texto; bool crisis; bool riesgo; string emocion;
        try
        {
            (texto, crisis, riesgo, emocion) = await agente.ResponderAsync(c, mensaje, ct);
        }
        catch (ProveedorVozException e)
        {
            log.LogWarning("Gemini no respondió al agente: {Error}", e.Message);
            return Problem(title: "El asistente no pudo responder", detail: "Intente de nuevo en unos segundos.", statusCode: StatusCodes.Status502BadGateway);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            return Problem(title: "El asistente tardó demasiado", detail: "Intente de nuevo en unos segundos.", statusCode: StatusCodes.Status504GatewayTimeout);
        }

        var ahora = DateTime.UtcNow;
        c.Turnos++;
        if (tono is not null) c.TonoActual = tono;                 // D-26: el estilo sigue el último tono de voz
        var estilo = VozAdaptativa.Estilo(c.CondicionAdaptacion, c.TonoActual, c.Autorreporte);
        if (!crisis && c.Turnos >= ajustes.MaxTurnos)
            texto += " Hemos llegado al final de nuestra conversación. Gracias por compartir conmigo; cuídate mucho.";
        c.Mensajes.Add(new MensajeAgente { Rol = RolMensaje.Participante, Texto = mensaje, Entrada = entrada, Riesgo = riesgo, CreadoUtc = ahora, Tono = tono });
        c.Mensajes.Add(new MensajeAgente { Rol = RolMensaje.Agente, Texto = texto, Riesgo = crisis, CreadoUtc = ahora.AddTicks(1), EstiloVoz = estilo });
        if (crisis) { c.Crisis = true; log.LogWarning("Agente: señal de riesgo en la conversación {Conversacion}.", c.Id); }
        if (crisis || c.Turnos >= ajustes.MaxTurnos) c.FinUtc = ahora;
        await db.SaveChangesAsync(ct);

        return Ok(Turno(texto, await VozAsync(c, texto, estilo, ct), c, emocion, transcripcion));
    }

    private async Task<(byte[]?, string?, string)> VozAsync(ConversacionAgente c, string texto, string estilo, CancellationToken ct)
    {
        var voz = c.CondicionVocalId is { } cid
            ? await db.Condiciones.AsNoTracking().Where(x => x.Id == cid).Select(x => new { x.AgenteVozId, x.Genero }).SingleOrDefaultAsync(ct)
            : null;
        var avatar = voz is null ? Avatares.Chica : Avatares.DeGenero(voz.Genero);
        if (voz?.AgenteVozId is null) return (null, null, avatar);
        var (audio, tipo) = await agente.SintetizarAsync(c.Proveedor, voz.AgenteVozId, texto, ct, estilo);
        return (audio, tipo, avatar);
    }

    private ObjectResult NoDisponible(string motivo) => Problem(title: "Asistente no disponible",
        detail: motivo switch
        {
            "incompleta" => "El asistente se habilita al terminar el estudio.",
            "vencida" => "El tiempo para conversar con el asistente ya terminó.",
            _ => "El asistente no está disponible en este momento.",
        }, statusCode: StatusCodes.Status409Conflict);

    private ObjectResult Terminada() => Problem(title: "Conversación terminada",
        detail: "Esta conversación ya terminó. Gracias por participar.", statusCode: StatusCodes.Status409Conflict);
}
