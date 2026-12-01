using System.ComponentModel.DataAnnotations;

namespace Makoto.Api.Contracts;

// ── D-15 · Voice Studio (Tarjeta 4, pantalla A5 «Generar voz desde audio») ──

/// <summary>Dónde está Voice Studio. La clave nunca se devuelve: solo si está configurada.</summary>
public sealed record VoiceStudioConexionResponse(
    string? Url, string Origen, DateTime? ActualizadoUtc, bool ClaveConfigurada);

public sealed record VoiceStudioConexionRequest([Required, MaxLength(300)] string Url);

/// <summary>Resultado de probar la conexión (lista las voces con un tiempo máximo corto).</summary>
public sealed record VoiceStudioEstadoResponse(
    bool Conectado, string Mensaje, int? Voces, long? LatenciaMs, string? Url);

/// <summary>Texto que se sintetiza con una voz clonada. Mismos límites que la API de Voice Studio.</summary>
public sealed record VoiceStudioSintesisRequest(
    [Required, RegularExpression("^[0-9a-f]{12}$")] string VozId,
    [Required, StringLength(5000, MinimumLength = 1)] string Texto,
    [RegularExpression("^[a-z]{2}(-[a-z]{2})?$")] string Idioma = "es",
    [Range(0, int.MaxValue)] int Semilla = 42,
    [Range(0.5, 2.0)] double Velocidad = 1.0);
