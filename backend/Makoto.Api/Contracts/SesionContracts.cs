using System.ComponentModel.DataAnnotations;
using Makoto.Api.Models;

namespace Makoto.Api.Contracts;

// ── Lo que la PWA del estudiante envía y recibe. Nunca incluye género, nivel ni nombre del audio. ──

/// <summary>POST /api/sesiones · el estudiante acepta el consentimiento.</summary>
public sealed record IniciarSesionRequest(
    [Required] bool? ConsentimientoAceptado,
    [Required, StringLength(20, MinimumLength = 1)] string ConsentimientoVersion,
    [StringLength(40)] string? CodigoAcceso);

// T2-07: el participante escucha todas las voces (D-02). Cada pista se identifica solo por su posición
// («Voz 1», «Voz 2»…): la respuesta nunca revela género, frecuencia ni nombre del archivo.
public sealed record PistaResponse(int Indice, string Etiqueta, string AudioUrl);

public sealed record IniciarSesionResponse(
    Guid SesionId, EstadoSesion Estado, IReadOnlyList<PistaResponse> Pistas, int PistasEscuchadas);

/// <summary>GET /api/sesiones/{id} · para retomar si el estudiante recarga la página.</summary>
// T2-08: PistasEvaluadas reemplaza a «Evaluada» (ahora hay una evaluación por voz)
public sealed record EstadoSesionResponse(
    Guid SesionId, EstadoSesion Estado, IReadOnlyList<PistaResponse> Pistas, int PistasEscuchadas, int PistasEvaluadas);

/// <summary>POST /api/sesiones/{id}/eventos · telemetría del reproductor (T2-10).</summary>
public sealed record EventoRequest(
    [Required] TipoEvento? Tipo,
    [Range(0, 600_000)] int? LatenciaMs,
    // T2-10: pista (1..n), segundo del audio, reloj del navegador y hasta 10 datos breves (p. ej. «intentoSeg»)
    [Range(1, 50)] int? Pista = null,
    [Range(0.0, 3600.0)] decimal? PosicionSeg = null,
    DateTime? ClienteUtc = null,
    Dictionary<string, string>? Detalles = null);

// ── T2-08 · Test (PETS · Calidez) ──

/// <summary>GET /api/sesiones/instrumento · ítems activos del Test, en su orden base.</summary>
public sealed record InstrumentoItemResponse(
    int Id, string Codigo, string Instrumento, string Texto, string? Factor, short EscalaMin, short EscalaMax);

/// <summary>POST /api/sesiones/{id}/pistas/{indice}/evaluacion · cuestionario de una voz.</summary>
public sealed record EvaluacionPistaRequest(
    [Required, RegularExpression("^(Femenina|Masculina|NoSabe)$")] string GeneroPercibido,
    [Range(1, 7)] short Tono,
    [Range(1, 7)] short Naturalidad,
    [Required] bool? EscuchaCompleta,
    [StringLength(1000)] string? Comentario,
    [Required, MinLength(1), MaxLength(50)] IReadOnlyList<RespuestaRequest> Respuestas);

public sealed record RespuestaRequest(int ItemId, short Valor);

public sealed record EvaluacionPistaResponse(int PistasEvaluadas, int TotalPistas);

/// <summary>POST /api/sesiones/{id}/finalizar · comparación final (P5) y datos anónimos.</summary>
public sealed record FinalizarRequest(
    // Índices de pista (1..n) ordenados de la voz que más empatía transmitió a la que menos
    [Required, MinLength(1), MaxLength(50)] IReadOnlyList<int> Ranking,
    [Range(18, 99)] short Edad,
    [Required, RegularExpression("^(Femenino|Masculino|Otro|PrefieroNoDecir)$")] string Genero,
    [Range(1, 5)] short ExperienciaVoz,
    [StringLength(2000)] string? Observaciones);

/// <summary>Código anónimo que se muestra al participante en la pantalla de agradecimiento (P6).</summary>
public sealed record FinalizarResponse(string CodigoParticipante);
