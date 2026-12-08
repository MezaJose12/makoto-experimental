using Makoto.Api.Contracts;
using Makoto.Api.Data;
using Makoto.Api.Models;
using Makoto.Api.Security;
using Makoto.Api.Services;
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
// D-22: las sesiones de prueba (EsPrueba) no entran en ningún indicador ni en el CSV principal
public class AdminController(MakotoDbContext db, AjustesEstudio ajustes) : ControllerBase
{
    // ── T2-12 · Dashboard A1 ──

    /// <summary>Indicadores del Dashboard: participantes completos, sesiones en curso, voces y meta.</summary>
    [HttpGet("resumen")]
    [ProducesResponseType<ResumenResponse>(StatusCodes.Status200OK)]
    public async Task<ResumenResponse> Resumen(CancellationToken ct)
    {
        var porEstado = await db.Sesiones.AsNoTracking().Where(s => !s.EsPrueba)
            .GroupBy(s => s.Estado).Select(g => new { Estado = g.Key, N = g.Count() }).ToListAsync(ct);
        int Contar(params EstadoSesion[] e) => porEstado.Where(x => e.Contains(x.Estado)).Sum(x => x.N);

        // D-16: activas (entran al test) y certificadas, sobre el total de voces del panel
        var voces = await db.Condiciones.AsNoTracking().Select(c => new { Certificada = c.Sha256 != null, c.Activa }).ToListAsync(ct);
        var tiempos = await db.Sesiones.AsNoTracking()
            .Where(s => s.Estado == EstadoSesion.Completada && s.FinUtc != null && !s.EsPrueba)
            .Select(s => new { s.InicioUtc, Fin = s.FinUtc!.Value }).ToListAsync(ct);
        var ultima = await db.Sesiones.AsNoTracking().Where(s => !s.EsPrueba).MaxAsync(s => (DateTime?)s.InicioUtc, ct);
        // D-17: sesiones completas que fallaron el control de atención (se excluyen del análisis principal)
        var excluidos = await db.Respuestas.AsNoTracking()
            .Where(r => r.Item.Codigo == "ATN_1" && r.Valor < 90 && r.Evaluacion.Sesion.Estado == EstadoSesion.Completada
                        && !r.Evaluacion.Sesion.EsPrueba)
            .Select(r => r.Evaluacion.SesionId).Distinct().CountAsync(ct);

        return new ResumenResponse(
            Contar(EstadoSesion.Completada), Contar(EstadoSesion.Iniciada, EstadoSesion.EnAudio), Contar(EstadoSesion.Expirada),
            voces.Count(v => v.Activa && v.Certificada), voces.Count(v => v.Certificada), voces.Count,
            ajustes.MetaParticipantes, excluidos,   // D-22: la meta se edita desde el panel
            tiempos.Count == 0 ? null : tiempos.Average(t => (t.Fin - t.InicioUtc).TotalMinutes),
            ultima, DateTime.UtcNow,
            await db.Sesiones.AsNoTracking().CountAsync(s => s.EsPrueba, ct));
    }

    /// <summary>
    /// T2-12 · Contrabalanceo en vivo: veces que cada voz se escuchó en cada posición (1.ª, 2.ª…) y
    /// evaluaciones por voz, solo de sesiones completas.
    /// </summary>
    [HttpGet("balance")]
    [ProducesResponseType<BalanceResponse>(StatusCodes.Status200OK)]
    public async Task<BalanceResponse> Balance(CancellationToken ct)
    {
        var ordenes = await db.Sesiones.AsNoTracking().Where(s => s.Estado == EstadoSesion.Completada && !s.EsPrueba)
            .Select(s => s.OrdenCondiciones).ToListAsync(ct);
        // D-16: las voces activas y las que ya escuchó algún participante (no las de prueba sin usar)
        var usadas = ordenes.SelectMany(o => o).ToHashSet();
        var condiciones = (await db.Condiciones.AsNoTracking().OrderBy(c => c.Orden).ThenBy(c => c.Id)
                .Select(c => new { c.Id, c.Codigo, c.Activa }).ToListAsync(ct))
            .Where(c => c.Activa || usadas.Contains(c.Id)).ToList();
        var evaluaciones = await db.Evaluaciones.AsNoTracking().Where(e => e.Sesion.Estado == EstadoSesion.Completada && !e.Sesion.EsPrueba)
            .GroupBy(e => e.CondicionVocalId).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N, ct);

        var posiciones = Math.Max(condiciones.Count, ordenes.Select(o => o.Length).DefaultIfEmpty(0).Max());
        var matriz = condiciones.Select(c => (IReadOnlyList<int>)Enumerable.Range(0, posiciones)
            .Select(p => ordenes.Count(o => p < o.Length && o[p] == c.Id)).ToList()).ToList();
        return new BalanceResponse(condiciones.Select(c => c.Codigo).ToList(), matriz,
            condiciones.Select(c => evaluaciones.GetValueOrDefault(c.Id)).ToList());
    }

    /// <summary>
    /// T2-12 · Dataset anonimizado (CSV, formato largo: una fila por participante y voz) de las sesiones
    /// completas. Incluye puntajes, cada ítem, chequeos, ranking, perfil (D-17) y las banderas para aplicar
    /// los criterios de exclusión: pista_verificada (T2-10) y atencion_ok (D-17). No incluye ids internos,
    /// IP ni horas exactas. Admin e Investigador.
    /// </summary>
    [HttpGet("exportar.csv")]
    [Produces("text/csv")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    // D-22: ?prueba=true exporta SOLO las sesiones de prueba (piloto, demo) en un archivo aparte
    public async Task<IActionResult> ExportarCsv([FromQuery] bool prueba = false, CancellationToken ct = default)
    {
        var items = await db.InstrumentoItems.AsNoTracking().OrderBy(i => i.Orden).ToListAsync(ct);
        var condiciones = await db.Condiciones.AsNoTracking().ToDictionaryAsync(c => c.Id, ct);
        var sesiones = await db.Sesiones.AsNoTracking()
            .Where(s => s.Estado == EstadoSesion.Completada && s.EsPrueba == prueba)
            .Include(s => s.DatosParticipante)
            .Include(s => s.Evaluaciones).ThenInclude(e => e.Respuestas)
            .OrderBy(s => s.InicioUtc)
            .AsSplitQuery()
            .ToListAsync(ct);
        var verificadas = (await db.Eventos.AsNoTracking()
                .Where(e => e.Tipo == TipoEvento.PistaVerificada && e.Valida == true && e.Pista != null)
                .Select(e => new { e.SesionId, Pista = e.Pista!.Value }).ToListAsync(ct))
            .Select(e => (e.SesionId, e.Pista)).ToHashSet();

        var porVoz = items.Where(i => CatalogoInstrumentos.PorVoz.Contains(i.Instrumento) || i.Instrumento == CatalogoInstrumentos.Control).ToList();
        var pss = items.Where(i => i.Instrumento == CatalogoInstrumentos.Pss4).ToList();
        var idAtencion = items.FirstOrDefault(i => i.Codigo == "ATN_1")?.Id;
        var columnas = new List<string>
        {
            "participante", "fecha", "consentimiento", "fila_cuadrado", "posicion", "voz", "genero_voz", "nivel_f0", "f0_medido_hz",
            "pets_er", "pets_ut", "pets_total", "calidez", "intencion",
            "genero_percibido", "tono", "naturalidad", "escucha_completa", "pista_verificada", "puesto_ranking", "comentario",
        };
        columnas.AddRange(porVoz.Select(i => i.Codigo.ToLowerInvariant()));
        columnas.AddRange(["edad", "sexo", "carrera", "semestre", "experiencia_voz"]);
        columnas.AddRange(pss.Select(i => i.Codigo.ToLowerInvariant()));
        columnas.AddRange(["pss_total", "congruencia_genero", "atencion_valor", "atencion_ok", "pregunta_abierta", "observaciones", "duracion_min"]);

        static double? Media(IEnumerable<short> v) => v.Any() ? v.Average(x => (double)x) : null;
        var filas = new List<ExportadorCsv.Fila>();
        foreach (var s in sesiones)
        {
            var d = s.DatosParticipante;
            var atencion = s.Evaluaciones.SelectMany(e => e.Respuestas).FirstOrDefault(r => r.ItemId == idAtencion)?.Valor;
            foreach (var e in s.Evaluaciones.OrderBy(e => e.Pista))
            {
                var c = condiciones[e.CondicionVocalId];
                var r = e.Respuestas.ToDictionary(x => x.ItemId, x => x.Valor);
                short[] De(string instrumento, string? factor = null) =>
                    items.Where(i => i.Instrumento == instrumento && (factor == null || i.Factor == factor) && r.ContainsKey(i.Id))
                         .Select(i => r[i.Id]).ToArray();
                var er = Media(De(CatalogoInstrumentos.Pets, "ER"));
                var ut = Media(De(CatalogoInstrumentos.Pets, "UT"));
                var v = new Dictionary<string, object?>
                {
                    ["participante"] = s.CodigoParticipante, ["fecha"] = s.InicioUtc, ["consentimiento"] = s.ConsentimientoVersion,
                    ["fila_cuadrado"] = s.FilaOrden + 1, ["posicion"] = e.Pista, ["voz"] = c.Codigo,
                    ["genero_voz"] = c.Genero.ToString(), ["nivel_f0"] = c.Nivel?.ToString(), ["f0_medido_hz"] = c.F0MedidoHz,
                    ["pets_er"] = er, ["pets_ut"] = ut, ["pets_total"] = er is null || ut is null ? null : 0.6 * er + 0.4 * ut,
                    ["calidez"] = Media(De(CatalogoInstrumentos.Calidez)), ["intencion"] = Media(De(CatalogoInstrumentos.Intencion)),
                    ["genero_percibido"] = e.GeneroPercibido, ["tono"] = e.Tono, ["naturalidad"] = e.Naturalidad,
                    ["escucha_completa"] = e.EscuchaCompleta, ["pista_verificada"] = verificadas.Contains((s.Id, e.Pista)),
                    ["puesto_ranking"] = s.RankingCondiciones is { } rk && Array.IndexOf(rk, c.Id) is var i0 and >= 0 ? i0 + 1 : null,
                    ["comentario"] = e.Comentario,
                    ["edad"] = d?.Edad, ["sexo"] = d?.Genero, ["carrera"] = d?.Carrera, ["semestre"] = d?.Semestre,
                    ["experiencia_voz"] = d?.ExperienciaVoz, ["pss_total"] = d?.PssTotal,
                    // D-17: voz y participante del mismo sexo (vacío si prefirió no decir)
                    ["congruencia_genero"] = d?.Genero is "Femenino" or "Masculino" ? d.Genero == c.Genero.ToString() : null,
                    ["atencion_valor"] = atencion, ["atencion_ok"] = atencion is null ? null : atencion >= 90,
                    ["pregunta_abierta"] = d?.PreguntaAbierta, ["observaciones"] = d?.Observaciones,
                    ["duracion_min"] = s.FinUtc is { } fin ? (fin - s.InicioUtc).TotalMinutes : null,
                };
                foreach (var it in porVoz) v[it.Codigo.ToLowerInvariant()] = r.TryGetValue(it.Id, out var x) ? x : null;
                for (var k = 0; k < pss.Count; k++) v[pss[k].Codigo.ToLowerInvariant()] = d?.Pss is { } p && k < p.Length ? p[k] : null;
                filas.Add(new ExportadorCsv.Fila(v));
            }
        }

        var nombre = $"makoto-{(prueba ? "prueba" : "resultados")}-{DateTime.UtcNow:yyyyMMdd-HHmm}.csv";
        return File(ExportadorCsv.ComoBytes(ExportadorCsv.Generar(columnas, filas)), "text/csv; charset=utf-8", nombre);
    }

    /// <summary>Catálogo de las 6 condiciones 2×3 y si su audio ya está certificado.</summary>
    [HttpGet("condiciones")]
    [ProducesResponseType<IReadOnlyList<CondicionResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IReadOnlyList<CondicionResponse>> Condiciones(CancellationToken ct) =>
        await db.Condiciones.AsNoTracking()
            .OrderBy(c => c.Orden).ThenBy(c => c.Id)   // D-16: orden base de A2
            .Select(c => new CondicionResponse(c.Id, c.Codigo, c.Genero, c.Nivel,
                                               c.F0ObjetivoHz, c.F0MedidoHz, c.Sha256 != null, c.Activa, c.Origen))
            .ToListAsync(ct);

    /// <summary>Sesiones completadas y en curso por celda: muestra si el balanceo funciona.</summary>
    [HttpGet("cuotas")]
    [ProducesResponseType<IReadOnlyList<CuotaResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    // T2-07: con el diseño intra-sujeto cuenta las sesiones por la voz que escucharon PRIMERO
    // (CondicionVocalId = primera del orden). Con el cuadrado latino deben quedar iguales.
    public async Task<IReadOnlyList<CuotaResponse>> Cuotas(CancellationToken ct) =>
        await db.Condiciones.AsNoTracking()
            .Where(c => c.Activa || c.Sesiones.Any())   // D-16: sin las voces de prueba que nadie escuchó
            .OrderBy(c => c.Orden).ThenBy(c => c.Id)
            .Select(c => new CuotaResponse(c.Codigo, c.Genero, c.Nivel,
                c.Sesiones.Count(s => s.Estado == EstadoSesion.Completada && !s.EsPrueba),
                c.Sesiones.Count(s => (s.Estado == EstadoSesion.Iniciada || s.Estado == EstadoSesion.EnAudio) && !s.EsPrueba)))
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
                s.Eventos.Where(e => e.Tipo == TipoEvento.AudioStart && e.LatenciaMs != null).Average(e => (double?)e.LatenciaMs),
                s.EsPrueba))   // D-22: el Dashboard marca las sesiones de prueba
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
