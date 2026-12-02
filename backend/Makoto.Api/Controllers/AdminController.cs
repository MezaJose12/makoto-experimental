using Makoto.Api.Contracts;
using Makoto.Api.Data;
using Makoto.Api.Models;
using Makoto.Api.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace Makoto.Api.Controllers;

/// <summary>Endpoints del Dashboard. Protegidos con el JWT del administrador (T2-20).</summary>
[ApiController]
[Route("api/admin")]
[Produces("application/json")]
// T2-20: JWT del panel (Identity). Lectura: Admin e Investigador (el tutor puede ver cuotas y telemetría)
[AdminAutenticado(Roles = Roles.Lectura)]
// T2-18: máximo de solicitudes por minuto y por IP (Program.cs, política "admin") contra la fuerza bruta
[EnableRateLimiting("admin")]
public class AdminController(MakotoDbContext db) : ControllerBase
{
    /// <summary>Catálogo de las 6 condiciones 2×3 y si su audio ya está certificado.</summary>
    [HttpGet("condiciones")]
    [ProducesResponseType<IReadOnlyList<CondicionResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IReadOnlyList<CondicionResponse>> Condiciones(CancellationToken ct) =>
        await db.Condiciones.AsNoTracking()
            .OrderBy(c => c.Id)
            .Select(c => new CondicionResponse(c.Id, c.Codigo, c.Genero, c.Nivel,
                                               c.F0ObjetivoHz, c.F0MedidoHz, c.Sha256 != null))
            .ToListAsync(ct);

    /// <summary>Sesiones completadas y en curso por celda: muestra si el balanceo funciona.</summary>
    [HttpGet("cuotas")]
    [ProducesResponseType<IReadOnlyList<CuotaResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    // T2-07: con el diseño intra-sujeto cuenta las sesiones por la voz que escucharon PRIMERO
    // (CondicionVocalId = primera del orden). Con el cuadrado latino deben quedar iguales.
    public async Task<IReadOnlyList<CuotaResponse>> Cuotas(CancellationToken ct) =>
        await db.Condiciones.AsNoTracking()
            .OrderBy(c => c.Id)
            .Select(c => new CuotaResponse(c.Codigo, c.Genero, c.Nivel,
                c.Sesiones.Count(s => s.Estado == EstadoSesion.Completada),
                c.Sesiones.Count(s => s.Estado == EstadoSesion.Iniciada || s.Estado == EstadoSesion.EnAudio)))
            .ToListAsync(ct);

    /// <summary>
    /// T2-10 · Resumen de telemetría por sesión (las 200 más recientes): pistas escuchadas y verificadas
    /// por el servidor, intentos de adelantar o cambiar la velocidad, pausas, salidas de la página y cortes.
    /// </summary>
    [HttpGet("telemetria")]
    [ProducesResponseType<IReadOnlyList<TelemetriaSesionResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IReadOnlyList<TelemetriaSesionResponse>> Telemetria(CancellationToken ct) =>
        await db.Sesiones.AsNoTracking()
            .OrderByDescending(s => s.InicioUtc)
            .Take(200)
            .Select(s => new TelemetriaSesionResponse(
                s.Id, s.CodigoParticipante, s.Estado, s.InicioUtc,
                s.OrdenCondiciones.Length, s.PistasEscuchadas,
                s.Eventos.Count(e => e.Tipo == TipoEvento.PistaVerificada && e.Valida == true),
                s.Eventos.Count(),
                s.Eventos.Count(e => e.Tipo == TipoEvento.SeekBlocked),
                s.Eventos.Count(e => e.Tipo == TipoEvento.RateBlocked),
                s.Eventos.Count(e => e.Tipo == TipoEvento.AudioPause),
                s.Eventos.Count(e => e.Tipo == TipoEvento.PageHidden),
                s.Eventos.Count(e => e.Tipo == TipoEvento.Buffering),
                s.Eventos.Where(e => e.Tipo == TipoEvento.AudioStart && e.LatenciaMs != null).Average(e => (double?)e.LatenciaMs)))
            .ToListAsync(ct);

    /// <summary>T2-10 · Todos los eventos de una sesión, en orden.</summary>
    [HttpGet("telemetria/{sesionId:guid}")]
    [ProducesResponseType<IReadOnlyList<EventoResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IReadOnlyList<EventoResponse>> EventosDeSesion(Guid sesionId, CancellationToken ct) =>
        await db.Eventos.AsNoTracking()
            .Where(e => e.SesionId == sesionId)
            .OrderBy(e => e.OcurridoUtc).ThenBy(e => e.Id)
            .Select(e => new EventoResponse(e.Id, e.Tipo, e.Pista, e.PosicionSeg, e.LatenciaMs,
                                            e.OcurridoUtc, e.ClienteUtc, e.Metadatos))
            .ToListAsync(ct);
}
