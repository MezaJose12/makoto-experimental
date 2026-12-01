using Makoto.Api.Models;

namespace Makoto.Api.Contracts;

// ── Lo que ve el Administrador en el Dashboard ──

public sealed record CondicionResponse(
    int Id, string Codigo, GeneroVocal Genero, NivelFrecuencia Nivel,
    decimal F0ObjetivoHz, decimal? F0MedidoHz, bool Certificada);

public sealed record CuotaResponse(
    string Codigo, GeneroVocal Genero, NivelFrecuencia Nivel, int Completadas, int EnCurso);

// ── T2-10 · Telemetría para el Dashboard y la revisión REV-TEC 05 ──

/// <summary>Resumen por sesión: ¿escuchó completas las voces? ¿intentó adelantar? ¿salió de la página?</summary>
public sealed record TelemetriaSesionResponse(
    Guid SesionId, string CodigoParticipante, EstadoSesion Estado, DateTime InicioUtc,
    int TotalPistas, int PistasEscuchadas, int PistasVerificadas, int Eventos,
    int IntentosAdelantar, int IntentosVelocidad, int Pausas, int SalidasDePagina, int Cortes,
    double? LatenciaInicioMediaMs);

/// <summary>Un evento tal como se guardó (para revisar una sesión concreta).</summary>
public sealed record EventoResponse(
    long Id, TipoEvento Tipo, int? Pista, decimal? PosicionSeg, int? LatenciaMs,
    DateTime OcurridoUtc, DateTime? ClienteUtc, string? Metadatos);
