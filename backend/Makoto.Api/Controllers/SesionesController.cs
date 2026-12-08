using System.Text.Json;
using Makoto.Api.Contracts;
using Makoto.Api.Data;
using Makoto.Api.Health;
using Makoto.Api.Models;
using Makoto.Api.Services;
using Makoto.Api.Services.Audios;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Makoto.Api.Controllers;

/// <summary>
/// Endpoints públicos que usa la PWA del estudiante.
/// T2-02 fija el contrato; la lógica llega en T2-05 (Asignador), T2-08 (Test) y T2-10 (Telemetría).
/// T2-05: Iniciar y Audio ya están implementados.
/// T2-07: diseño intra-sujeto (D-02). Cada sesión tiene un orden de voces; el audio se pide por pista
/// (/pistas/{indice}/audio) y solo se desbloquea la siguiente cuando la anterior se escuchó completa
/// (/pistas/{indice}/fin).
/// </summary>
[ApiController]
[Route("api/sesiones")]
[Produces("application/json")]
// T2-05: se inyectan el Asignador y la ruta de los audios para Iniciar y Audio
// D-16: los audios salen de Neon (AlmacenAudios), ya no de la carpeta de la imagen
public class SesionesController(MakotoDbContext db, AsignadorCondiciones asignador, AlmacenAudios almacen) : ControllerBase
{
    // T2-07: pistas de una sesión, identificadas solo por su posición
    private static List<PistaResponse> Pistas(Guid id, int total) =>
        Enumerable.Range(1, total)
            .Select(i => new PistaResponse(i, $"Voz {i}", $"/api/sesiones/{id}/pistas/{i}/audio"))
            .ToList();

    /// <summary>Crea la sesión y asigna un orden contrabalanceado de todas las voces certificadas.</summary>
    [HttpPost]
    [ProducesResponseType<IniciarSesionResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<IniciarSesionResponse>> Iniciar(IniciarSesionRequest request, CancellationToken ct)
    {
        // T2-05: sin consentimiento explícito no se crea ningún registro
        if (request.ConsentimientoAceptado != true)
            return Problem(title: "Consentimiento requerido",
                detail: "Para participar debe aceptar el consentimiento informado.", statusCode: StatusCodes.Status400BadRequest);

        // T2-05: código del estudio (si está configurado) para que personas ajenas no llenen las cuotas
        // D-22: el código de prueba (demo, piloto) crea una sesión marcada que no cuenta en el estudio
        var acceso = asignador.ValidarCodigo(request.CodigoAcceso);
        if (acceso == TipoAcceso.Invalido)
            return Problem(title: "Código de acceso inválido",
                detail: "Solicite el código del estudio a la persona que coordina la sesión.", statusCode: StatusCodes.Status403Forbidden);

        try
        {
            var sesion = await asignador.IniciarAsync(request.ConsentimientoVersion, acceso == TipoAcceso.Prueba, ct);
            // T2-07: la respuesta no revela las condiciones; cada audio se pide por su posición
            var total = sesion.OrdenCondiciones.Length;
            var respuesta = new IniciarSesionResponse(sesion.Id, sesion.Estado, Pistas(sesion.Id, total), sesion.PistasEscuchadas,
                PerfilCompleto: false, PistaControlAtencion: CatalogoInstrumentos.PistaControlAtencion(total), EsPrueba: sesion.EsPrueba);
            return CreatedAtAction(nameof(Obtener), new { id = sesion.Id }, respuesta);
        }
        catch (EstimulosNoDisponiblesException ex)
        {
            return Problem(title: "Estímulos no disponibles", detail: ex.Message, statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }

    /// <summary>Estado de la sesión (para retomar si el estudiante recarga la página).</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<EstadoSesionResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<EstadoSesionResponse>> Obtener(Guid id, CancellationToken ct)
    {
        // T2-07: devuelve también las pistas y cuántas escuchó, para continuar donde quedó
        var sesion = await db.Sesiones.AsNoTracking()
            .Where(s => s.Id == id)
            // T2-08: cuántas voces evaluó (para retomar en la evaluación pendiente o en la comparación final)
            // D-17: y si ya completó el perfil anónimo del inicio
            .Select(s => new { s.Id, s.Estado, Total = s.OrdenCondiciones.Length, s.PistasEscuchadas, Evaluadas = s.Evaluaciones.Count,
                               Perfil = s.DatosParticipante != null, s.EsPrueba })
            .SingleOrDefaultAsync(ct);

        return sesion is null
            ? NotFound()
            : new EstadoSesionResponse(sesion.Id, sesion.Estado, Pistas(sesion.Id, sesion.Total), sesion.PistasEscuchadas, sesion.Evaluadas,
                sesion.Perfil, CatalogoInstrumentos.PistaControlAtencion(sesion.Total), sesion.EsPrueba);
    }

    /// <summary>Entrega el audio de la pista <paramref name="indice"/> (1, 2, …) de esta sesión.</summary>
    [HttpGet("{id:guid}/pistas/{indice:int}/audio")]
    [Produces("audio/mpeg")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Audio(Guid id, int indice, CancellationToken ct)
    {
        // T2-07: reemplaza a /{id}/audio de T2-05. El servidor busca la voz de ESA posición en el orden
        // de ESTA sesión; el participante nunca ve qué condición es.
        var sesion = await db.Sesiones.AsNoTracking()
            .Where(s => s.Id == id)
            .Select(s => new { s.Estado, s.OrdenCondiciones, s.PistasEscuchadas, Evaluadas = s.Evaluaciones.Count,
                               Perfil = s.DatosParticipante != null })
            .SingleOrDefaultAsync(ct);

        if (sesion is null || indice < 1 || indice > sesion.OrdenCondiciones.Length)
            return NotFound();
        if (sesion.Estado is EstadoSesion.Completada or EstadoSesion.Expirada)
            return Problem(title: "Sesión cerrada", detail: "Esta sesión ya terminó o expiró.", statusCode: StatusCodes.Status409Conflict);
        // D-17: primero el perfil anónimo (edad, sexo, PSS-4…), después las voces
        if (!sesion.Perfil)
            return Problem(title: "Perfil pendiente", detail: "Complete sus datos antes de escuchar las voces.", statusCode: StatusCodes.Status409Conflict);
        // T2-07: reproducción en orden estricto: no se puede saltar a una voz posterior
        if (indice > sesion.PistasEscuchadas + 1)
            return Problem(title: "Pista bloqueada", detail: "Termine de escuchar la voz anterior.", statusCode: StatusCodes.Status409Conflict);
        // T2-08: y la voz anterior debe estar evaluada (escuchar → evaluar → siguiente)
        if (indice > sesion.Evaluadas + 1)
            return Problem(title: "Pista bloqueada", detail: "Evalúe la voz anterior antes de escuchar la siguiente.", statusCode: StatusCodes.Status409Conflict);

        var condicionId = sesion.OrdenCondiciones[indice - 1];
        var certificada = await db.Condiciones.AsNoTracking()
            .Where(c => c.Id == condicionId)
            .Select(c => c.Sha256)
            .SingleAsync(ct);

        // T2-05: solo se entrega un audio certificado e intacto.
        // D-16: el MP3 viene de Neon y su huella debe ser la certificada (una voz recertificada no cambia
        // el audio de quien ya la está escuchando: si no coincide, no se entrega).
        var audio = await almacen.ObtenerAsync(condicionId, ct);
        if (certificada is null || audio is null || !string.Equals(audio.Sha256, certificada, StringComparison.OrdinalIgnoreCase))
            return Problem(title: "Audio no disponible", detail: "El audio de esta voz no está certificado.",
                statusCode: StatusCodes.Status503ServiceUnavailable);

        // T2-05: sin caché en el navegador ni en la PWA; con rangos para que el reproductor pueda bufferizar
        Response.Headers.CacheControl = "no-store";
        return File(audio.Mp3, "audio/mpeg", enableRangeProcessing: true);
    }

    // T2-10: tope de eventos por sesión (una sesión normal genera ~30–60). Evita llenar la base con basura.
    private const int MaxEventosPorSesion = 1000;
    // T2-10: margen para dar por buena una escucha (red, redondeo del reloj del servidor)
    private const double ToleranciaEscuchaSeg = 1.0;

    /// <summary>El reproductor avisa que la pista <paramref name="indice"/> terminó: se desbloquea la siguiente.</summary>
    [HttpPost("{id:guid}/pistas/{indice:int}/fin")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> FinPista(Guid id, int indice, CancellationToken ct)
    {
        var sesion = await db.Sesiones.SingleOrDefaultAsync(s => s.Id == id, ct);
        if (sesion is null || indice < 1 || indice > sesion.OrdenCondiciones.Length)
            return NotFound();
        if (sesion.Estado is EstadoSesion.Completada or EstadoSesion.Expirada)
            return Problem(title: "Sesión cerrada", detail: "Esta sesión ya terminó o expiró.", statusCode: StatusCodes.Status409Conflict);
        if (indice > sesion.PistasEscuchadas + 1)
            return Problem(title: "Pista bloqueada", detail: "Termine de escuchar la voz anterior.", statusCode: StatusCodes.Status409Conflict);
        // D-17: sin perfil no se escucha ninguna voz
        if (!await db.DatosParticipantes.AnyAsync(d => d.SesionId == id, ct))
            return Problem(title: "Perfil pendiente", detail: "Complete sus datos antes de escuchar las voces.", statusCode: StatusCodes.Status409Conflict);
        // T2-08: no se puede terminar una voz si la anterior no se evaluó
        if (indice > await db.Evaluaciones.CountAsync(e => e.SesionId == id, ct) + 1)
            return Problem(title: "Pista bloqueada", detail: "Evalúe la voz anterior antes de escuchar la siguiente.", statusCode: StatusCodes.Status409Conflict);

        // Repetir el aviso de una pista ya terminada no cambia nada (el navegador puede reintentar)
        if (indice == sesion.PistasEscuchadas + 1)
        {
            // T2-10: verificación con el reloj del SERVIDOR: desde el primer AudioStart de esta pista hasta ahora
            // debe haber pasado al menos la duración del audio. Si no (p. ej. alguien llamó a /fin sin escuchar),
            // la pista se desbloquea igual, pero queda marcada como no válida para excluirla del análisis.
            var ahora = DateTime.UtcNow;
            var primerInicio = await db.Eventos.AsNoTracking()
                .Where(e => e.SesionId == id && e.Pista == indice && e.Tipo == TipoEvento.AudioStart)
                .OrderBy(e => e.OcurridoUtc)
                .Select(e => (DateTime?)e.OcurridoUtc)
                .FirstOrDefaultAsync(ct);
            var condicionId = sesion.OrdenCondiciones[indice - 1];
            var duracion = await db.Condiciones.AsNoTracking()
                .Where(c => c.Id == condicionId).Select(c => c.DuracionSegundos).SingleAsync(ct);
            var escuchaSeg = primerInicio is null ? (double?)null : Math.Round((ahora - primerInicio.Value).TotalSeconds, 2);
            var valida = escuchaSeg is not null && duracion is not null && escuchaSeg >= (double)duracion - ToleranciaEscuchaSeg;
            db.Eventos.Add(new EventoTelemetria
            {
                SesionId = id, Tipo = TipoEvento.PistaVerificada, Pista = indice, OcurridoUtc = ahora, Valida = valida,
                PosicionSeg = escuchaSeg is null ? null : (decimal)Math.Min(escuchaSeg.Value, 3600),
                Metadatos = JsonSerializer.Serialize(new { escuchaSeg, duracionSeg = duracion }),
            });

            sesion.PistasEscuchadas = indice;
            sesion.Estado = EstadoSesion.EnAudio;
            // T2-07: la sesión dura ~25 min; cada pista terminada renueva la reserva para que no expire a mitad
            var renovada = DateTime.UtcNow.AddMinutes(asignador.ReservaMinutos);
            if (renovada > sesion.ReservadaHastaUtc)
                sesion.ReservadaHastaUtc = renovada;
            await db.SaveChangesAsync(ct);
        }
        return NoContent();
    }

    /// <summary>Registra un evento del reproductor (inicio, fin, repetición).</summary>
    [HttpPost("{id:guid}/eventos")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Eventos(Guid id, EventoRequest request, CancellationToken ct)
    {
        // T2-10: telemetría del reproductor. Solo guarda tiempos y acciones: nada que identifique a la persona.
        var sesion = await db.Sesiones.AsNoTracking()
            .Where(s => s.Id == id)
            .Select(s => new { s.Estado, Total = s.OrdenCondiciones.Length, Eventos = s.Eventos.Count })
            .SingleOrDefaultAsync(ct);
        if (sesion is null)
            return NotFound();
        if (sesion.Estado == EstadoSesion.Expirada)
            return Problem(title: "Sesión cerrada", detail: "Esta sesión expiró.", statusCode: StatusCodes.Status409Conflict);
        if (request.Tipo == TipoEvento.PistaVerificada)
            return Problem(title: "Evento no permitido", detail: "PistaVerificada solo la registra el servidor.",
                statusCode: StatusCodes.Status400BadRequest);
        if (request.Pista > sesion.Total)
            return Problem(title: "Pista inexistente", detail: $"La sesión tiene {sesion.Total} pistas.",
                statusCode: StatusCodes.Status400BadRequest);
        if (request.Detalles is { Count: > 10 } || request.Detalles?.Any(d => d.Key.Length > 40 || d.Value.Length > 200) == true)
            return Problem(title: "Detalles demasiado grandes", detail: "Máximo 10 datos de hasta 200 caracteres.",
                statusCode: StatusCodes.Status400BadRequest);
        if (sesion.Eventos >= MaxEventosPorSesion)
            return Problem(title: "Demasiados eventos", detail: "Esta sesión alcanzó el máximo de eventos.",
                statusCode: StatusCodes.Status429TooManyRequests);

        db.Eventos.Add(new EventoTelemetria
        {
            SesionId = id,
            Tipo = request.Tipo!.Value,
            Pista = request.Pista,
            PosicionSeg = request.PosicionSeg is null ? null : Math.Round(request.PosicionSeg.Value, 3),
            LatenciaMs = request.LatenciaMs,
            ClienteUtc = request.ClienteUtc?.ToUniversalTime(),
            OcurridoUtc = DateTime.UtcNow,
            Metadatos = request.Detalles is { Count: > 0 } ? JsonSerializer.Serialize(request.Detalles) : null,
        });
        await db.SaveChangesAsync(ct);
        return StatusCode(StatusCodes.Status201Created);
    }

    // ── D-17 · Perfil anónimo al inicio ──

    /// <summary>
    /// Guarda el perfil anónimo (edad, sexo, carrera, semestre, experiencia con asistentes de voz y PSS-4)
    /// antes de la primera voz. Una sola vez por sesión; sin nombre, correo ni cédula.
    /// </summary>
    [HttpPost("{id:guid}/perfil")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Perfil(Guid id, PerfilRequest request, CancellationToken ct)
    {
        var sesion = await db.Sesiones.SingleOrDefaultAsync(s => s.Id == id, ct);
        if (sesion is null)
            return NotFound();
        if (sesion.Estado is EstadoSesion.Completada or EstadoSesion.Expirada)
            return Problem(title: "Sesión cerrada", detail: "Esta sesión ya terminó o expiró.", statusCode: StatusCodes.Status409Conflict);
        if (await db.DatosParticipantes.AnyAsync(d => d.SesionId == id, ct))
            return Problem(title: "Perfil ya enviado", detail: "Sus datos ya se guardaron.", statusCode: StatusCodes.Status409Conflict);

        // PSS-4: exactamente un valor 0–4 por cada ítem activo del instrumento
        var pss = await db.InstrumentoItems.AsNoTracking()
            .Where(i => i.Activo && i.Instrumento == CatalogoInstrumentos.Pss4)
            .OrderBy(i => i.Orden)
            .Select(i => new { i.Id, i.EscalaMin, i.EscalaMax, i.Invertido })
            .ToListAsync(ct);
        var valores = request.Pss.GroupBy(r => r.ItemId).ToDictionary(g => g.Key, g => g.First().Valor);
        if (request.Pss.Count != pss.Count || !pss.All(i => valores.ContainsKey(i.Id)))
            return Problem(title: "Respuestas incompletas", detail: $"Responda las {pss.Count} preguntas sobre el último mes.",
                statusCode: StatusCodes.Status400BadRequest);
        if (pss.Any(i => valores[i.Id] < i.EscalaMin || valores[i.Id] > i.EscalaMax))
            return Problem(title: "Valor fuera de escala", detail: "Cada pregunta admite de 0 (Nunca) a 4 (Muy a menudo).",
                statusCode: StatusCodes.Status400BadRequest);

        var respuestas = pss.Select(i => valores[i.Id]).ToArray();
        var total = pss.Sum(i => i.Invertido ? i.EscalaMax + i.EscalaMin - valores[i.Id] : valores[i.Id]);
        db.DatosParticipantes.Add(new DatosParticipante
        {
            SesionId = id,
            Edad = request.Edad,
            Genero = request.Sexo,
            Carrera = string.IsNullOrWhiteSpace(request.Carrera) ? null : request.Carrera.Trim(),
            Semestre = request.Semestre,
            ExperienciaVoz = request.ExperienciaVoz,
            Pss = respuestas,
            PssTotal = (short)total,
            PerfilUtc = DateTime.UtcNow,
        });
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            return Problem(title: "Perfil ya enviado", detail: "Sus datos ya se guardaron.", statusCode: StatusCodes.Status409Conflict);
        }
        return StatusCode(StatusCodes.Status201Created);
    }

    // ── T2-08 · Test (PETS · Calidez) ──

    /// <summary>Ítems activos del Test (PETS y Calidez). La PWA baraja el orden de PETS en cada voz.</summary>
    [HttpGet("instrumento")]
    [ProducesResponseType<IReadOnlyList<InstrumentoItemResponse>>(StatusCodes.Status200OK)]
    public async Task<IReadOnlyList<InstrumentoItemResponse>> Instrumento(CancellationToken ct) =>
        await db.InstrumentoItems.AsNoTracking()
            .Where(i => i.Activo)
            .OrderBy(i => i.Orden)
            .Select(i => new InstrumentoItemResponse(i.Id, i.Codigo, i.Instrumento, i.TextoEs, i.Factor, i.EscalaMin, i.EscalaMax))
            .ToListAsync(ct);

    /// <summary>Guarda el cuestionario de la voz <paramref name="indice"/> (después de escucharla completa).</summary>
    [HttpPost("{id:guid}/pistas/{indice:int}/evaluacion")]
    [ProducesResponseType<EvaluacionPistaResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> EvaluarPista(Guid id, int indice, EvaluacionPistaRequest request, CancellationToken ct)
    {
        var sesion = await db.Sesiones.SingleOrDefaultAsync(s => s.Id == id, ct);
        if (sesion is null || indice < 1 || indice > sesion.OrdenCondiciones.Length)
            return NotFound();
        if (sesion.Estado is EstadoSesion.Completada or EstadoSesion.Expirada)
            return Problem(title: "Sesión cerrada", detail: "Esta sesión ya terminó o expiró.", statusCode: StatusCodes.Status409Conflict);
        // T2-08: solo se evalúa una voz escuchada completa, una sola vez y en orden
        if (indice > sesion.PistasEscuchadas)
            return Problem(title: "Voz sin escuchar", detail: "Escuche la voz completa antes de evaluarla.", statusCode: StatusCodes.Status409Conflict);
        var evaluadas = await db.Evaluaciones.Where(e => e.SesionId == id).Select(e => e.Pista).ToListAsync(ct);
        if (evaluadas.Contains(indice))
            return Problem(title: "Voz ya evaluada", detail: "Esta voz ya tiene su cuestionario.", statusCode: StatusCodes.Status409Conflict);
        if (indice != evaluadas.Count + 1)
            return Problem(title: "Fuera de orden", detail: "Evalúe las voces en el orden en que las escuchó.", statusCode: StatusCodes.Status409Conflict);

        // T2-08: exactamente un valor por cada ítem activo, dentro de su escala (PETS 0–100, Calidez 1–7)
        // D-17: los del cuestionario por voz (PETS, Calidez, Intención) y, solo en la voz del medio, el control de atención.
        //       El PSS-4 no va aquí: se responde una vez en el perfil.
        var conControl = indice == CatalogoInstrumentos.PistaControlAtencion(sesion.OrdenCondiciones.Length);
        var items = (await db.InstrumentoItems.AsNoTracking().Where(i => i.Activo)
                .Select(i => new { i.Id, i.Instrumento, i.EscalaMin, i.EscalaMax }).ToListAsync(ct))
            .Where(i => CatalogoInstrumentos.PorVoz.Contains(i.Instrumento) || (conControl && i.Instrumento == CatalogoInstrumentos.Control))
            .ToDictionary(i => i.Id, i => new { i.EscalaMin, i.EscalaMax });
        var ids = request.Respuestas.Select(r => r.ItemId).ToList();
        if (ids.Count != ids.Distinct().Count() || !ids.ToHashSet().SetEquals(items.Keys))
            return Problem(title: "Respuestas incompletas", detail: $"Responda los {items.Count} ítems del cuestionario, una vez cada uno.",
                statusCode: StatusCodes.Status400BadRequest);
        var fuera = request.Respuestas.FirstOrDefault(r => r.Valor < items[r.ItemId].EscalaMin || r.Valor > items[r.ItemId].EscalaMax);
        if (fuera is not null)
            return Problem(title: "Valor fuera de escala", detail: $"El ítem {fuera.ItemId} admite de {items[fuera.ItemId].EscalaMin} a {items[fuera.ItemId].EscalaMax}.",
                statusCode: StatusCodes.Status400BadRequest);

        var evaluacion = new Evaluacion
        {
            Id = Guid.CreateVersion7(),
            SesionId = id,
            Pista = indice,
            CondicionVocalId = sesion.OrdenCondiciones[indice - 1],   // la voz real la decide el servidor
            GeneroPercibido = request.GeneroPercibido,
            Tono = request.Tono,
            Naturalidad = request.Naturalidad,
            EscuchaCompleta = request.EscuchaCompleta!.Value,
            Comentario = string.IsNullOrWhiteSpace(request.Comentario) ? null : request.Comentario.Trim(),
            EnviadaUtc = DateTime.UtcNow,
        };
        foreach (var r in request.Respuestas)
            evaluacion.Respuestas.Add(new RespuestaItem { ItemId = r.ItemId, Valor = r.Valor });
        db.Evaluaciones.Add(evaluacion);

        // T2-08: el cuestionario también renueva la reserva (la sesión completa dura ~25 min)
        var renovada = DateTime.UtcNow.AddMinutes(asignador.ReservaMinutos);
        if (renovada > sesion.ReservadaHastaUtc)
            sesion.ReservadaHastaUtc = renovada;

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Dos envíos simultáneos de la misma voz: el índice único (sesion_id, pista) deja pasar solo uno
            return Problem(title: "Voz ya evaluada", detail: "Esta voz ya tiene su cuestionario.", statusCode: StatusCodes.Status409Conflict);
        }
        return StatusCode(StatusCodes.Status201Created, new EvaluacionPistaResponse(indice, sesion.OrdenCondiciones.Length));
    }

    /// <summary>Comparación final, pregunta abierta y observaciones: cierra la sesión y devuelve el código del participante.</summary>
    [HttpPost("{id:guid}/finalizar")]
    [ProducesResponseType<FinalizarResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Finalizar(Guid id, FinalizarRequest request, CancellationToken ct)
    {
        var sesion = await db.Sesiones.SingleOrDefaultAsync(s => s.Id == id, ct);
        if (sesion is null)
            return NotFound();
        if (sesion.Estado is EstadoSesion.Completada or EstadoSesion.Expirada)
            return Problem(title: "Sesión cerrada", detail: "Esta sesión ya terminó o expiró.", statusCode: StatusCodes.Status409Conflict);
        var total = sesion.OrdenCondiciones.Length;
        if (await db.Evaluaciones.CountAsync(e => e.SesionId == id, ct) != total)
            return Problem(title: "Faltan voces por evaluar", detail: $"Evalúe las {total} voces antes de la comparación final.",
                statusCode: StatusCodes.Status409Conflict);
        // T2-08: el ranking debe contener cada voz exactamente una vez (permutación de 1..n)
        if (!request.Ranking.Order().SequenceEqual(Enumerable.Range(1, total)))
            return Problem(title: "Ranking inválido", detail: $"Ordene las {total} voces, cada una una sola vez.",
                statusCode: StatusCodes.Status400BadRequest);

        // D-17: el perfil se llenó al inicio; aquí se agregan la pregunta abierta y las observaciones
        var perfil = await db.DatosParticipantes.SingleOrDefaultAsync(d => d.SesionId == id, ct);
        if (perfil is null)
            return Problem(title: "Perfil pendiente", detail: "Faltan sus datos del inicio.", statusCode: StatusCodes.Status409Conflict);
        perfil.PreguntaAbierta = string.IsNullOrWhiteSpace(request.PreguntaAbierta) ? null : request.PreguntaAbierta.Trim();
        perfil.Observaciones = string.IsNullOrWhiteSpace(request.Observaciones) ? null : request.Observaciones.Trim();
        // T2-08: el ranking se guarda con los ids de las voces (no con posiciones), listo para el análisis
        sesion.RankingCondiciones = request.Ranking.Select(k => sesion.OrdenCondiciones[k - 1]).ToArray();
        sesion.Estado = EstadoSesion.Completada;
        sesion.FinUtc = DateTime.UtcNow;
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            return Problem(title: "Sesión cerrada", detail: "Esta sesión ya se finalizó.", statusCode: StatusCodes.Status409Conflict);
        }
        return Ok(new FinalizarResponse(sesion.CodigoParticipante));
    }

    /// <summary>
    /// D-22 · El participante decide salir del estudio («Salir del estudio» en la PWA). La sesión pasa a
    /// Expirada: libera su fila del cuadrado latino y no entra al CSV (solo se exportan las completas).
    /// </summary>
    [HttpPost("{id:guid}/abandonar")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Abandonar(Guid id, CancellationToken ct)
    {
        var sesion = await db.Sesiones.SingleOrDefaultAsync(s => s.Id == id, ct);
        if (sesion is null)
            return NotFound();
        if (sesion.Estado == EstadoSesion.Completada)
            return Problem(title: "Sesión cerrada", detail: "Esta sesión ya se finalizó.", statusCode: StatusCodes.Status409Conflict);
        if (sesion.Estado != EstadoSesion.Expirada)
        {
            sesion.Estado = EstadoSesion.Expirada;
            sesion.FinUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
        }
        return NoContent();
    }
}
