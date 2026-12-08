using System.ComponentModel.DataAnnotations;
using Makoto.Api.Models;

namespace Makoto.Api.Contracts;

// ── D-16 · Pantalla A2 «Voces del experimento» (y A4/A5, que crean voces por la misma vía) ──

/// <summary>Una voz tal como la ve el panel. Estado: «Certificada», «Duración fuera de rango» u observaciones.</summary>
public sealed record VozResponse(
    int Id, int Orden, string Codigo, string? Nombre, GeneroVocal Genero, NivelFrecuencia? Nivel, string Origen,
    decimal? F0ObjetivoHz, decimal? F0MedidoHz, decimal? DuracionSegundos, decimal? IntensidadDb,
    bool Certificada, bool Activa, string Estado, string? Observaciones, string? VozTts,
    int Sesiones, bool TieneAudio, DateTime? CertificadoUtc);

/// <summary>Lista de A2 con lo necesario para decidir: criterios vigentes y si ya hay participantes.</summary>
public sealed record VocesResponse(
    IReadOnlyList<VozResponse> Voces,
    ParametrosResponse Parametros,
    int SesionesCompletas, int SesionesEnCurso,
    decimal? DiferenciaDuracionActivasS,
    bool ProcesadorDisponible);

public sealed record ParametrosResponse(
    decimal ToleranciaHz, decimal BandaAmbiguaMinHz, decimal BandaAmbiguaMaxHz, decimal IntensidadDb,
    decimal MaxDiferenciaDuracionS, int Mp3Kbps, int MaxIntentos, decimal PrecisionHz);

/// <summary>
/// Orden base (todas las voces, de la 1.ª a la última) y cuáles entran al test.
/// Confirmar: el administrador aceptó el aviso de que ya hay participantes con otro conjunto de voces.
/// </summary>
public sealed record ConjuntoVocesRequest(
    [Required, MaxLength(100)] int[] Orden,
    [Required, MaxLength(100)] int[] Activas,
    bool Confirmar = false);

/// <summary>
/// Subida de una pista (multipart). F0ObjetivoHz + AjustarF0 = llevarla al objetivo con PSOLA (A4).
/// Sin AjustarF0 el objetivo solo se usa para comprobar la tolerancia (pista ya calibrada).
/// </summary>
public sealed class SubirVozForm
{
    [Required] public IFormFile? Archivo { get; set; }

    [Required, RegularExpression("^[A-Z0-9_]{2,20}$", ErrorMessage = "El código usa de 2 a 20 mayúsculas, números o «_».")]
    public string Codigo { get; set; } = "";

    [MaxLength(80)] public string? Nombre { get; set; }

    [Required] public GeneroVocal? Genero { get; set; }

    public NivelFrecuencia? Nivel { get; set; }

    [Range(60, 400)] public decimal? F0ObjetivoHz { get; set; }

    public bool AjustarF0 { get; set; }

    [RegularExpression("^(Subida|Grabacion|Clonada|ElevenLabs|Gemini)$")]   // D-19: voces generadas con IA
    public string Origen { get; set; } = OrigenVoz.Subida;

    [MaxLength(100)] public string? VozTts { get; set; }   // A5: voz clonada de origen · D-19: «modelo · voz» del proveedor de IA

    // D-25: si la toma salió de ElevenLabs o Gemini, la misma voz del proveedor queda como voz del agente
    [RegularExpression("^(elevenlabs|gemini)$")] public string? AgenteProveedor { get; set; }
    [MaxLength(100)] public string? AgenteVozId { get; set; }
    [MaxLength(100)] public string? AgenteVozNombre { get; set; }
}

/// <summary>Resultado de subir y certificar una pista: la voz creada y lo que midió Praat.</summary>
public sealed record SubirVozResponse(VozResponse Voz, MedicionResponse Original, MedicionResponse Final, bool Psola);

public sealed record MedicionResponse(decimal F0MedioHz, decimal F0DesviacionHz, decimal DuracionS, decimal IntensidadDb);

/// <summary>D-16 fase 2 (A4): pista que se analiza con Praat antes de certificarla. No se guarda nada.</summary>
public sealed class AnalizarVozForm
{
    [Required] public IFormFile? Archivo { get; set; }
    [Required] public GeneroVocal? Genero { get; set; }
}

/// <summary>
/// Resultado del análisis (Figma A4): lo que midió Praat y cuánto se aleja la duración de la mediana de las voces
/// activas. Si la diferencia supera MaxDiferenciaDuracionS, la voz no podrá activarse: conviene volver a grabar.
/// </summary>
public sealed record AnalisisVozResponse(
    MedicionResponse Original, decimal? DuracionReferenciaS, decimal? DiferenciaDuracionS, ParametrosResponse Parametros);


// ── D-19 · Generación de voces con IA ──

public sealed record ProveedorVozResponse(string Id, string Nombre, bool Configurado);

/// <summary>Plan de la cuenta del proveedor; null si no se pudo leer.</summary>
public sealed record PlanProveedorResponse(string? Plan);

/// <summary>Una toma del guion. Estabilidad, similitud, velocidad y semilla: ElevenLabs. Estilo: Gemini.</summary>
public sealed record GenerarVozRequest(
    [Required, StringLength(100, MinimumLength = 1)] string VozId,
    [Required, StringLength(2500, MinimumLength = 10, ErrorMessage = "El texto debe tener de 10 a 2500 caracteres.")] string Texto,
    [StringLength(80)] string? Modelo,
    [StringLength(300)] string? Estilo,
    [Range(0.0, 1.0)] double? Estabilidad,
    [Range(0.0, 1.0)] double? Similitud,
    [Range(0.7, 1.2)] double? Velocidad,
    [Range(0L, 4294967295L)] long? Semilla);
