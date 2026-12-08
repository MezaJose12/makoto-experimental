using Makoto.Api.Models;

namespace Makoto.Api.Contracts;

// ── Lo que ve el Administrador en el Dashboard ──

// D-16: Nivel y F0 objetivo pueden faltar (voces fuera del diseño 2×3); Activa y Origen vienen de A2
public sealed record CondicionResponse(
    int Id, string Codigo, GeneroVocal Genero, NivelFrecuencia? Nivel,
    decimal? F0ObjetivoHz, decimal? F0MedidoHz, bool Certificada, bool Activa, string Origen);

public sealed record CuotaResponse(
    string Codigo, GeneroVocal Genero, NivelFrecuencia? Nivel, int Completadas, int EnCurso);

// ── T2-10 · Telemetría para el Dashboard y la revisión REV-TEC 05 ──

/// <summary>Resumen por sesión: ¿escuchó completas las voces? ¿intentó adelantar? ¿salió de la página?</summary>
public sealed record TelemetriaSesionResponse(
    Guid SesionId, string CodigoParticipante, EstadoSesion Estado, DateTime InicioUtc,
    int TotalPistas, int PistasEscuchadas, int PistasVerificadas, int Eventos,
    int IntentosAdelantar, int IntentosVelocidad, int Pausas, int SalidasDePagina, int Cortes,
    double? LatenciaInicioMediaMs,
    bool EsPrueba = false);   // D-22

/// <summary>Un evento tal como se guardó (para revisar una sesión concreta).</summary>
public sealed record EventoResponse(
    long Id, TipoEvento Tipo, int? Pista, decimal? PosicionSeg, int? LatenciaMs,
    DateTime OcurridoUtc, DateTime? ClienteUtc, string? Metadatos);

// ── T2-12 · Dashboard A1 (indicadores, cuotas en vivo, balance) ──

/// <summary>Indicadores de la cabecera del Dashboard (Figma A1) y avance hacia la meta de participantes.</summary>
public sealed record ResumenResponse(
    int ParticipantesCompletos, int SesionesEnCurso, int SesionesExpiradas,
    int VocesActivas, int VocesCertificadas,
    int VocesTotales,                      // D-16: todas las voces del panel (activas o no)
    int MetaParticipantes,                 // Estudio:MetaParticipantes (0 = sin meta definida)
    int ExcluidosAtencion,                 // D-17: sesiones completas con ATN_1 < 90
    double? DuracionMediaMin,              // de las sesiones completas
    DateTime? UltimaSesionUtc, DateTime GeneradoUtc,
    int SesionesPrueba = 0);               // D-22: sesiones con el código de prueba (no cuentan arriba)

// ── D-22 · Ajustes del estudio (pantalla «Estudio» del panel) ──

/// <summary>Códigos y meta vigentes. DesdePanel = false: todavía valen los de Render.</summary>
public sealed record EstudioResponse(string CodigoAcceso, string CodigoPrueba, int MetaParticipantes, bool DesdePanel);

/// <summary>Solo Admin. Códigos de 4 a 40 letras, números, guion o guion bajo; el de prueba distinto del de estudio.</summary>
public sealed record EstudioRequest(
    [System.ComponentModel.DataAnnotations.Required,
     System.ComponentModel.DataAnnotations.RegularExpression("^[A-Za-z0-9_-]{4,40}$",
        ErrorMessage = "El código del estudio debe tener de 4 a 40 letras, números, guion o guion bajo.")] string CodigoAcceso,
    [System.ComponentModel.DataAnnotations.RegularExpression("^([A-Za-z0-9_-]{4,40})?$",
        ErrorMessage = "El código de prueba debe tener de 4 a 40 letras, números, guion o guion bajo (o quedar vacío).")] string? CodigoPrueba,
    [System.ComponentModel.DataAnnotations.Range(0, 10000)] int MetaParticipantes);

/// <summary>
/// T2-12 · Cuántas veces se escuchó cada voz en cada posición (sesiones completas). Con el cuadrado
/// latino de Williams las filas deben quedar parejas: así se comprueba el contrabalanceo.
/// </summary>
public sealed record BalanceResponse(IReadOnlyList<string> Voces, IReadOnlyList<IReadOnlyList<int>> PorPosicion,
                                     IReadOnlyList<int> EvaluacionesPorVoz);
