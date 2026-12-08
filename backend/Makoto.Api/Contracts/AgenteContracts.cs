using System.ComponentModel.DataAnnotations;

namespace Makoto.Api.Contracts;

// ── D-25 · Agente conversacional de apoyo emocional (después de completar el estudio) ──

/// <summary>Si la PWA debe ofrecer el agente en la pantalla de «Gracias».</summary>
public sealed record AgenteEstadoResponse(bool Disponible, string Nombre, bool Iniciada, bool Terminada,
                                          int MaxTurnos, int TurnosUsados, string ContactoAyuda);

/// <summary>El participante acepta el aviso (programa, no profesional; se guarda el texto de forma anónima).</summary>
public sealed record IniciarAgenteRequest(bool AceptaAviso);

public sealed record MensajeAgenteRequest([Required, StringLength(500, MinimumLength = 1)] string Texto);

/// <summary>Un turno del agente. AudioBase64 es null si la voz no se pudo generar (la PWA muestra solo el texto).</summary>
public sealed record TurnoAgenteResponse(string Texto, string? AudioBase64, string? TipoAudio, bool Crisis, bool Terminada,
                                         int TurnosRestantes, string? Transcripcion = null);

// ── Panel ──

public sealed record AgenteVozPanel(int Id, string Codigo, string? Nombre, string Origen, bool Activa, bool Certificada,
                                    string? AgenteProveedor, string? AgenteVozId, string? AgenteVozNombre, bool AgenteEnGrupo);

public sealed record AgenteConfigResponse(bool Activo, string Nombre, int MaxTurnos, string ContactoAyuda,
                                          bool GeminiConfigurado, bool ElevenLabsConfigurado, string ModeloTexto,
                                          IReadOnlyList<AgenteVozPanel> Voces, int Conversaciones, int ConversacionesCrisis);

public sealed record AgenteConfigRequest(
    bool Activo,
    [Required, StringLength(30, MinimumLength = 2)] string Nombre,
    [Range(1, 30)] int MaxTurnos,
    [Required, StringLength(300, MinimumLength = 10)] string ContactoAyuda);

/// <summary>Proveedor null o vacío = la voz deja de hablar como agente.</summary>
public sealed record AgenteVozRequest(
    [RegularExpression("^(elevenlabs|gemini)$")] string? Proveedor,
    [StringLength(100)] string? VozId,
    [StringLength(100)] string? VozNombre,
    bool EnGrupo);

public sealed record ProbarAgenteRequest(
    [Required, RegularExpression("^(elevenlabs|gemini)$")] string Proveedor,
    [Required, StringLength(100)] string VozId,
    [StringLength(300)] string? Texto);

public sealed record ConversacionResumen(int Id, string CodigoParticipante, bool EsPrueba, string? Voz, string MotivoVoz,
                                        DateTime InicioUtc, DateTime? FinUtc, int Turnos, bool Crisis);

public sealed record MensajeAgenteResponse(string Rol, string Texto, string Entrada, bool Riesgo, DateTime CreadoUtc);
