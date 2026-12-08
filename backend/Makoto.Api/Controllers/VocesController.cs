using Makoto.Api.Contracts;
using Makoto.Api.Data;
using Makoto.Api.Models;
using Makoto.Api.Security;
using Makoto.Api.Services.Audios;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace Makoto.Api.Controllers;

/// <summary>
/// D-16 · Pantalla A2 «Voces del experimento» (Tarjeta 1). Las voces dejan de ser 6 celdas fijas:
///  · se suben pistas (MP3, WAV, M4A…); el servidor las mide con Praat, las iguala a 70 dB, las pasa a MP3
///    y las certifica con los mismos criterios de T2-04 (procesar.py);
///  · el administrador elige cuáles entran al test y su orden base (fila 1 del cuadrado latino);
///  · si ya hay participantes, cambiar el conjunto exige confirmar (cada sesión conserva su propio orden).
/// Lectura: Admin e Investigador. Cambios: solo Admin.
/// </summary>
[ApiController]
[Route("api/admin/voces")]
[Produces("application/json")]
[AdminAutenticado(Roles = Roles.Lectura)]
[EnableRateLimiting("admin")]
public class VocesController(MakotoDbContext db, IConfiguration config, ProcesadorAudio procesador,
                             AlmacenAudios almacen, ILogger<VocesController> log) : ControllerBase
{
    public const long MaxSubidaBytes = 50L * 1024 * 1024;
    private static readonly string[] Extensiones = [".mp3", ".wav", ".m4a", ".ogg", ".oga", ".webm", ".flac", ".aac"];

    // ── Lectura ─────────────────────────────────────────────────────────────

    /// <summary>Todas las voces con su estado de certificación, los criterios vigentes y las sesiones existentes.</summary>
    [HttpGet]
    [ProducesResponseType<VocesResponse>(StatusCodes.Status200OK)]
    public async Task<VocesResponse> Listar(CancellationToken ct)
    {
        var p = await ParametrosPipeline.CargarAsync(db, config, ct);
        var voces = await db.Condiciones.AsNoTracking().OrderBy(c => c.Orden).ThenBy(c => c.Id).ToListAsync(ct);
        var conAudio = (await db.AudiosVoz.AsNoTracking().Select(a => a.CondicionVocalId).ToListAsync(ct)).ToHashSet();
        var ordenes = await db.Sesiones.AsNoTracking().Select(s => s.OrdenCondiciones).ToListAsync(ct);
        var completas = await db.Sesiones.CountAsync(s => s.Estado == EstadoSesion.Completada, ct);
        var enCurso = await db.Sesiones.CountAsync(s => s.Estado == EstadoSesion.Iniciada || s.Estado == EstadoSesion.EnAudio, ct);

        var duracionesActivas = voces.Where(v => v.Activa && v.Sha256 != null && v.DuracionSegundos != null)
                                     .Select(v => v.DuracionSegundos!.Value).ToList();
        var referencia = Mediana(duracionesActivas);

        var lista = voces.Select(v => ARespuesta(v, conAudio.Contains(v.Id), ordenes.Count(o => o.Contains(v.Id)), referencia, p)).ToList();
        return new VocesResponse(lista, AParametros(p), completas, enCurso,
            duracionesActivas.Count > 1 ? duracionesActivas.Max() - duracionesActivas.Min() : null,
            procesador.Disponible);
    }

    /// <summary>El MP3 certificado de una voz, para escucharlo en el panel (aunque no esté activa).</summary>
    [HttpGet("{id:int}/audio")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Audio(int id, CancellationToken ct)
    {
        var audio = await almacen.ObtenerAsync(id, ct);
        if (audio is null)
            return NotFound();
        Response.Headers.CacheControl = "no-store";
        return File(audio.Mp3, "audio/mpeg", enableRangeProcessing: true);
    }

    // ── Cambios (solo Admin) ────────────────────────────────────────────────

    /// <summary>
    /// Sube una pista, la certifica con Praat (procesar.py) y la agrega como voz INACTIVA al final de la lista.
    /// Si no cumple los criterios queda guardada con sus observaciones, para revisarla o volver a subirla.
    /// </summary>
    [HttpPost]
    [AdminAutenticado(Roles = Roles.Admin)]
    [RequestSizeLimit(MaxSubidaBytes + 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxSubidaBytes + 1024 * 1024)]
    [ProducesResponseType<SubirVozResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Subir([FromForm] SubirVozForm form, CancellationToken ct)
    {
        if (ArchivoNoValido(form.Archivo!) is { } invalido)
            return invalido;
        if (form.AjustarF0 && form.F0ObjetivoHz is null)
            return Problem(title: "Falta el F0 objetivo", detail: "Para ajustar el tono con PSOLA indique el F0 objetivo.",
                statusCode: StatusCodes.Status400BadRequest);
        if (await db.Condiciones.AnyAsync(c => c.Codigo == form.Codigo, ct))
            return Problem(title: "Código repetido", detail: $"Ya existe una voz con el código {form.Codigo}.",
                statusCode: StatusCodes.Status409Conflict);

        var p = await ParametrosPipeline.CargarAsync(db, config, ct);
        var genero = form.Genero!.Value;
        var carpeta = Directory.CreateTempSubdirectory("makoto-voz-");
        try
        {
            var entrada = await GuardarTemporalAsync(form.Archivo!, carpeta, ct);
            var salida = Path.Combine(carpeta.FullName, "salida.mp3");

            ProcesadorAudio.Resultado r;
            try
            {
                r = await procesador.CertificarAsync(entrada, salida, genero, form.AjustarF0 ? form.F0ObjetivoHz : null, p, ct);
            }
            catch (AudioInvalidoException e)
            {
                return Problem(title: "No se pudo procesar el audio", detail: e.Message, statusCode: StatusCodes.Status422UnprocessableEntity);
            }
            catch (ProcesadorNoDisponibleException e)
            {
                return Problem(title: "Procesador no disponible", detail: e.Message, statusCode: StatusCodes.Status503ServiceUnavailable);
            }

            var final = r.Final!;
            var observaciones = new List<string>(r.Observaciones ?? []);
            if (form.F0ObjetivoHz is { } objetivo && Math.Abs(final.F0MedioHz - objetivo) > p.ToleranciaHz)
                observaciones.Add($"F0 {final.F0MedioHz:0.0} Hz fuera de ±{p.ToleranciaHz:0.#} Hz del objetivo ({objetivo:0.#} Hz).");
            if (p.TocaBandaAmbigua(final.F0MedioHz))
                observaciones.Add($"F0 {final.F0MedioHz:0.0} Hz dentro de la banda ambigua {p.BandaAmbiguaMinHz:0}–{p.BandaAmbiguaMaxHz:0} Hz.");
            var certificada = observaciones.Count == 0;

            var mp3 = await System.IO.File.ReadAllBytesAsync(salida, ct);
            var ahora = DateTime.UtcNow;
            var voz = new CondicionVocal
            {
                Id = (await db.Condiciones.MaxAsync(c => (int?)c.Id, ct) ?? 0) + 1,
                Codigo = form.Codigo,
                Nombre = string.IsNullOrWhiteSpace(form.Nombre) ? null : form.Nombre.Trim(),
                Genero = genero,
                Nivel = form.Nivel,
                F0ObjetivoHz = form.F0ObjetivoHz,
                F0MedidoHz = Math.Round(final.F0MedioHz, 1),
                DuracionSegundos = Math.Round(final.DuracionS, 2),
                IntensidadDb = Math.Round(final.IntensidadDb, 2),
                Archivo = $"{form.Codigo.ToLowerInvariant()}.mp3",
                Sha256 = certificada ? r.Sha256 : null,
                VozTts = string.IsNullOrWhiteSpace(form.VozTts) ? null : form.VozTts.Trim(),
                Origen = form.Origen,
                // D-25: voz del agente heredada del proveedor de IA (se puede cambiar en la pestaña «Agente»)
                AgenteProveedor = string.IsNullOrWhiteSpace(form.AgenteVozId) ? null : form.AgenteProveedor,
                AgenteVozId = string.IsNullOrWhiteSpace(form.AgenteProveedor) || string.IsNullOrWhiteSpace(form.AgenteVozId) ? null : form.AgenteVozId.Trim(),
                AgenteVozNombre = string.IsNullOrWhiteSpace(form.AgenteVozId) ? null : form.AgenteVozNombre?.Trim(),
                Activa = false,                 // nunca entra al test sin que el administrador la active
                Orden = (await db.Condiciones.MaxAsync(c => (int?)c.Orden, ct) ?? 0) + 1,
                Observaciones = certificada ? null : string.Join(" ", observaciones),
                CertificadoUtc = certificada ? ahora : null,
                Audio = new AudioVoz { Mp3 = mp3, Sha256 = r.Sha256!, CreadoUtc = ahora },
            };
            db.Condiciones.Add(voz);
            await db.SaveChangesAsync(ct);
            log.LogInformation("Voz {Codigo} subida ({Origen}, certificada: {Certificada}, PSOLA: {Psola}).",
                voz.Codigo, voz.Origen, certificada, r.Psola);

            var respuesta = new SubirVozResponse(
                ARespuesta(voz, true, 0, null, p), AMedicion(r.Original!), AMedicion(final), r.Psola);
            return StatusCode(StatusCodes.Status201Created, respuesta);
        }
        finally
        {
            try { carpeta.Delete(recursive: true); } catch (IOException) { /* el sistema la limpiará */ }
        }
    }

    /// <summary>
    /// D-16 fase 2 (A4): mide una grabación con Praat SIN guardarla, para decidir antes de certificar
    /// (F0 original, duración frente a las voces activas, intensidad que se igualará a 70 dB).
    /// </summary>
    [HttpPost("analizar")]
    [AdminAutenticado(Roles = Roles.Admin)]
    [RequestSizeLimit(MaxSubidaBytes + 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxSubidaBytes + 1024 * 1024)]
    [ProducesResponseType<AnalisisVozResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Analizar([FromForm] AnalizarVozForm form, CancellationToken ct)
    {
        if (ArchivoNoValido(form.Archivo!) is { } problema)
            return problema;

        var carpeta = Directory.CreateTempSubdirectory("makoto-voz-");
        try
        {
            var entrada = await GuardarTemporalAsync(form.Archivo!, carpeta, ct);
            ProcesadorAudio.Medicion m;
            try { m = await procesador.AnalizarAsync(entrada, form.Genero!.Value, ct); }
            catch (AudioInvalidoException e)
            {
                return Problem(title: "No se pudo analizar el audio", detail: e.Message, statusCode: StatusCodes.Status422UnprocessableEntity);
            }
            catch (ProcesadorNoDisponibleException e)
            {
                return Problem(title: "Procesador no disponible", detail: e.Message, statusCode: StatusCodes.Status503ServiceUnavailable);
            }

            var p = await ParametrosPipeline.CargarAsync(db, config, ct);
            var activas = await db.Condiciones.AsNoTracking()
                .Where(c => c.Activa && c.Sha256 != null && c.DuracionSegundos != null)
                .Select(c => c.DuracionSegundos!.Value).ToListAsync(ct);
            var referencia = Mediana(activas);
            return Ok(new AnalisisVozResponse(AMedicion(m), referencia,
                referencia is { } r ? Math.Round(m.DuracionS - r, 2) : null, AParametros(p)));
        }
        finally
        {
            try { carpeta.Delete(recursive: true); } catch (IOException) { /* el sistema la limpiará */ }
        }
    }

    /// <summary>
    /// Guarda el orden base y las voces activas. Reglas:
    ///  · solo se activan voces certificadas, y al menos una;
    ///  · las duraciones de las activas no pueden diferir más que MaxDiferenciaDuracionS;
    ///  · si ya hay sesiones (completas o en curso) y el conjunto u orden activo cambia, se pide confirmar.
    /// </summary>
    [HttpPut("conjunto")]
    [AdminAutenticado(Roles = Roles.Admin)]
    [ProducesResponseType<VocesResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> GuardarConjunto(ConjuntoVocesRequest req, CancellationToken ct)
    {
        var voces = await db.Condiciones.ToListAsync(ct);
        if (req.Orden.Length != voces.Count || req.Orden.Distinct().Count() != voces.Count
            || !voces.All(v => req.Orden.Contains(v.Id)) || req.Activas.Distinct().Count() != req.Activas.Length
            || !req.Activas.All(req.Orden.Contains))
            return Problem(title: "Lista desactualizada", detail: "Las voces cambiaron mientras editaba. Recargue la página.",
                statusCode: StatusCodes.Status400BadRequest);
        if (req.Activas.Length == 0)
            return Problem(title: "Sin voces activas", detail: "Active al menos una voz certificada.",
                statusCode: StatusCodes.Status422UnprocessableEntity);

        var porId = voces.ToDictionary(v => v.Id);
        var noCertificadas = req.Activas.Where(id => porId[id].Sha256 is null).Select(id => porId[id].Codigo).ToList();
        if (noCertificadas.Count > 0)
            return Problem(title: "Voces sin certificar", detail: $"Solo se activan voces certificadas: {string.Join(", ", noCertificadas)}.",
                statusCode: StatusCodes.Status422UnprocessableEntity);

        var p = await ParametrosPipeline.CargarAsync(db, config, ct);
        var duraciones = req.Activas.Select(id => porId[id].DuracionSegundos ?? 0m).ToList();
        var diferencia = duraciones.Max() - duraciones.Min();
        if (diferencia > p.MaxDiferenciaDuracionS)
            return Problem(title: "Duraciones distintas",
                detail: $"Las voces activas difieren {diferencia:0.00} s en duración (máximo {p.MaxDiferenciaDuracionS:0.##} s). " +
                        "Desactive la más larga o la más corta, o vuelva a generarla con otra velocidad.",
                statusCode: StatusCodes.Status422UnprocessableEntity);

        // Activas en su orden base, antes y después: si nada cambia no hace falta confirmar (p. ej. reordenar inactivas)
        var antes = voces.Where(v => v.Activa).OrderBy(v => v.Orden).ThenBy(v => v.Id).Select(v => v.Id).ToArray();
        var despues = req.Orden.Where(req.Activas.Contains).ToArray();
        if (!antes.SequenceEqual(despues) && !req.Confirmar)
        {
            var completas = await db.Sesiones.CountAsync(s => s.Estado == EstadoSesion.Completada, ct);
            var enCurso = await db.Sesiones.CountAsync(s => s.Estado == EstadoSesion.Iniciada || s.Estado == EstadoSesion.EnAudio, ct);
            if (completas + enCurso > 0)
            {
                var problema = ProblemDetailsFactory.CreateProblemDetails(HttpContext, StatusCodes.Status409Conflict,
                    "Ya hay participantes",
                    detail: $"Hay {completas} sesiones completas y {enCurso} en curso con el conjunto actual. Cada una conserva " +
                            "sus voces y su orden, pero el análisis deberá separar los dos conjuntos. ¿Desea continuar?");
                problema.Extensions["requiereConfirmacion"] = true;
                problema.Extensions["sesionesCompletas"] = completas;
                problema.Extensions["sesionesEnCurso"] = enCurso;
                return Conflict(problema);
            }
        }

        for (var i = 0; i < req.Orden.Length; i++)
        {
            var v = porId[req.Orden[i]];
            v.Orden = i + 1;
            v.Activa = req.Activas.Contains(v.Id);
        }
        await db.SaveChangesAsync(ct);
        log.LogWarning("Conjunto de voces activo: {Voces} (antes: {Antes}).",
            string.Join(",", despues.Select(id => porId[id].Codigo)), string.Join(",", antes.Select(id => porId[id].Codigo)));
        return Ok(await Listar(ct));
    }

    /// <summary>Elimina una voz que nunca se usó. Si algún participante la escuchó, solo puede desactivarse.</summary>
    [HttpDelete("{id:int}")]
    [AdminAutenticado(Roles = Roles.Admin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Eliminar(int id, CancellationToken ct)
    {
        var voz = await db.Condiciones.SingleOrDefaultAsync(c => c.Id == id, ct);
        if (voz is null)
            return NotFound();
        if (voz.Activa)
            return Problem(title: "Voz activa", detail: "Desactívela y guarde antes de eliminarla.", statusCode: StatusCodes.Status409Conflict);
        var usos = await db.Sesiones.CountAsync(s => s.OrdenCondiciones.Contains(id) || s.CondicionVocalId == id, ct);
        if (usos > 0)
            return Problem(title: "Voz en uso",
                detail: $"La escucharon {usos} sesiones: se conserva para el análisis. Puede dejarla inactiva.",
                statusCode: StatusCodes.Status409Conflict);

        db.Condiciones.Remove(voz);   // el audio se borra en cascada
        await db.SaveChangesAsync(ct);
        log.LogWarning("Voz {Codigo} eliminada.", voz.Codigo);
        return NoContent();
    }

    // ── Auxiliares ──────────────────────────────────────────────────────────

    private IActionResult? ArchivoNoValido(IFormFile archivo)
    {
        var extension = Path.GetExtension(archivo.FileName).ToLowerInvariant();
        return archivo.Length == 0 || archivo.Length > MaxSubidaBytes || !Extensiones.Contains(extension)
            ? Problem(title: "Archivo no válido",
                detail: $"Suba un audio MP3, WAV, M4A, OGG, WEBM o FLAC de hasta {MaxSubidaBytes / 1024 / 1024} MB.",
                statusCode: StatusCodes.Status400BadRequest)
            : null;
    }

    /// <summary>Nombre propio en una carpeta propia: el nombre que envía el navegador nunca toca el disco.</summary>
    private static async Task<string> GuardarTemporalAsync(IFormFile archivo, DirectoryInfo carpeta, CancellationToken ct)
    {
        var entrada = Path.Combine(carpeta.FullName, "entrada" + Path.GetExtension(archivo.FileName).ToLowerInvariant());
        await using var destino = System.IO.File.Create(entrada);
        await archivo.CopyToAsync(destino, ct);
        return entrada;
    }

    private static decimal? Mediana(IReadOnlyList<decimal> valores)
    {
        if (valores.Count == 0) return null;
        var o = valores.Order().ToArray();
        return o.Length % 2 == 1 ? o[o.Length / 2] : (o[o.Length / 2 - 1] + o[o.Length / 2]) / 2;
    }

    /// <summary>
    /// Estado para la columna «Certificación» de A2. Una voz certificada cuya duración se aleja de la mediana de
    /// las activas más que MaxDiferenciaDuracionS se marca «Duración fuera de rango» (no podría activarse).
    /// </summary>
    public static VozResponse ARespuesta(CondicionVocal v, bool tieneAudio, int sesiones, decimal? referenciaDuracion,
                                           ParametrosPipeline p)
    {
        var certificada = v.Sha256 is not null;
        var estado = !tieneAudio && !certificada ? "Sin audio"
            : !certificada ? "No certificada"
            : referenciaDuracion is { } r && v.DuracionSegundos is { } d && Math.Abs(d - r) > p.MaxDiferenciaDuracionS
                ? "Duración fuera de rango"
                : "Certificada";
        return new VozResponse(v.Id, v.Orden, v.Codigo, v.Nombre, v.Genero, v.Nivel, v.Origen,
            v.F0ObjetivoHz, v.F0MedidoHz, v.DuracionSegundos, v.IntensidadDb,
            certificada, v.Activa, estado, v.Observaciones, v.VozTts, sesiones, tieneAudio, v.CertificadoUtc);
    }

    public static ParametrosResponse AParametros(ParametrosPipeline p) => new(p.ToleranciaHz, p.BandaAmbiguaMinHz,
        p.BandaAmbiguaMaxHz, p.IntensidadDb, p.MaxDiferenciaDuracionS, p.Mp3Kbps, p.MaxIntentos, p.PrecisionHz);

    private static MedicionResponse AMedicion(ProcesadorAudio.Medicion m) =>
        new(m.F0MedioHz, m.F0DesviacionHz, m.DuracionS, m.IntensidadDb);
}
