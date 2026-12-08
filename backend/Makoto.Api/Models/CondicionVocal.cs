namespace Makoto.Api.Models;

/// <summary>
/// Una voz del experimento y su audio certificado.
/// Al inicio eran las 6 celdas fijas del diseño 2×3 (género × nivel de F0). D-16: las voces son dinámicas:
/// el panel (A2–A4) agrega más (pistas subidas, grabaciones propias, voces de Azure o clonadas) y elige
/// cuáles entran al test y en qué orden base.
/// </summary>
public class CondicionVocal
{
    public int Id { get; set; }
    public string Codigo { get; set; } = "";              // F_GRAVE … M_AGUDA, JOSE_PROPIA…
    public GeneroVocal Genero { get; set; }
    // D-16: null en voces que no pertenecen a un nivel del diseño 2×3 (p. ej. una grabación propia)
    public NivelFrecuencia? Nivel { get; set; }
    // D-16: null = se mantuvo el F0 original de la pista (sin ajuste PSOLA)
    public decimal? F0ObjetivoHz { get; set; }
    public decimal? F0MedidoHz { get; set; }              // lo mide Praat (T2-04) sobre el MP3 final
    public decimal? DuracionSegundos { get; set; }
    public string Archivo { get; set; } = "";             // nombre interno: nunca se envía al participante
    public string? Sha256 { get; set; }                   // huella del audio certificado (null = no certificado)
    public string? VozTts { get; set; }                   // voz, versión y fecha de síntesis

    // ── D-16 · voces dinámicas (pantalla A2) ──
    public string? Nombre { get; set; }                   // descripción para el panel («Voz propia · José»)
    public string Origen { get; set; } = OrigenVoz.Azure; // de dónde salió la pista (OrigenVoz)
    public bool Activa { get; set; }                      // entra al test (solo si está certificada)
    public int Orden { get; set; }                        // orden base del cuadrado latino (fila 1)
    public decimal? IntensidadDb { get; set; }            // intensidad media del MP3 final (Praat)
    public string? Observaciones { get; set; }            // por qué no se certificó (texto para el panel)
    public DateTime? CertificadoUtc { get; set; }

    // ── D-25 · voz del agente conversacional ──
    // Con qué voz de un proveedor de IA habla el agente cuando le toca ESTA voz (la n.º 1 del ranking del
    // participante). Las voces de Azure o grabadas solo existen como el MP3 del guion: el administrador les
    // asigna una voz de ElevenLabs o Gemini parecida. Sin asignación, la voz no participa en el agente.
    public string? AgenteProveedor { get; set; }          // elevenlabs · gemini
    public string? AgenteVozId { get; set; }              // voice_id de ElevenLabs o nombre de la voz de Gemini
    public string? AgenteVozNombre { get; set; }          // para mostrar en el panel
    public bool AgenteEnGrupo { get; set; }               // entra al grupo de voces aleatorias del agente (sin ranking)

    public AudioVoz? Audio { get; set; }
    public ICollection<SesionExperimental> Sesiones { get; set; } = new List<SesionExperimental>();
}

/// <summary>D-16: origen de una voz (columna «Origen» de A2). Texto corto, no enum: se agregarán más.</summary>
public static class OrigenVoz
{
    public const string Azure = "Azure";            // A3 · síntesis con Azure Speech (o las 6 celdas de T2-03)
    public const string Subida = "Subida";          // A2 · pista ya sintetizada que sube el administrador
    public const string Grabacion = "Grabacion";    // A4 · grabación propia (con PSOLA opcional)
    public const string Clonada = "Clonada";        // A5 · Voice Studio (XTTS-v2)
    public const string ElevenLabs = "ElevenLabs";  // D-19 · generada con ElevenLabs desde el panel
    public const string Gemini = "Gemini";          // D-19 · generada con Google AI Studio (Gemini TTS)

    public static readonly IReadOnlySet<string> Todos = new HashSet<string> { Azure, Subida, Grabacion, Clonada, ElevenLabs, Gemini };
}

/// <summary>
/// D-16: el MP3 certificado de una voz, guardado en Neon. El disco de Render se borra en cada despliegue,
/// así que los audios subidos desde el panel no pueden vivir en archivos. Tabla aparte para que listar
/// las voces no cargue los bytes.
/// </summary>
public class AudioVoz
{
    public int CondicionVocalId { get; set; }
    public byte[] Mp3 { get; set; } = [];
    public string Sha256 { get; set; } = "";
    public DateTime CreadoUtc { get; set; }
}
