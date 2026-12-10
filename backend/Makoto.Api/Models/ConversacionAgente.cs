namespace Makoto.Api.Models;

/// <summary>
/// D-25 · Conversación con el agente de apoyo emocional, DESPUÉS de completar el estudio (no entra en el
/// análisis principal). Una por sesión. Solo se guarda si el participante aceptó el aviso del agente.
/// </summary>
public class ConversacionAgente
{
    public int Id { get; set; }
    public Guid SesionId { get; set; }
    public int? CondicionVocalId { get; set; }            // voz con la que habló el agente
    public string MotivoVoz { get; set; } = "";           // «ranking» (su voz n.º 1) o «aleatoria» (del grupo del agente)
    public string Proveedor { get; set; } = "";           // elevenlabs · gemini
    public DateTime InicioUtc { get; set; }
    public DateTime? FinUtc { get; set; }
    public bool Crisis { get; set; }                      // se detectó riesgo: la conversación se cerró con recursos de ayuda
    public int Turnos { get; set; }                       // mensajes del participante

    // ── D-26 · Voz adaptativa (experimento dentro del agente; no toca el estudio principal) ──
    // Se sortea por conversación: «adaptada» (el estilo de la voz sigue el tono de voz del participante) o «fija»
    // (siempre el mismo estilo). El texto que escribe Gemini es igual en ambas: solo cambia cómo suena la voz.
    // No se guarda audio ni medidas acústicas: solo las categorías.
    public string CondicionAdaptacion { get; set; } = "";  // adaptada · fija
    public string TonoInicial { get; set; } = "";          // animado · neutral · bajo · sin-datos (frase de calibración)
    public string Autorreporte { get; set; } = "";         // alegre · tranquilo · triste · estresado
    public string TonoActual { get; set; } = "";           // último tono detectado (se actualiza con cada mensaje de voz)
    public string? Evaluacion { get; set; }                // JSON {codigo: valor} del cuestionario final (PETS + chequeo)
    public double? PetsTotal { get; set; }                 // 0,6 · ER + 0,4 · UT (0–100)
    public DateTime? EvaluadaUtc { get; set; }

    public SesionExperimental Sesion { get; set; } = null!;
    public CondicionVocal? CondicionVocal { get; set; }
    public ICollection<MensajeAgente> Mensajes { get; set; } = new List<MensajeAgente>();
}

/// <summary>D-25 · Un mensaje de la conversación (solo texto; el audio no se guarda).</summary>
public class MensajeAgente
{
    public long Id { get; set; }
    public int ConversacionId { get; set; }
    public string Rol { get; set; } = "";                 // participante · agente
    public string Texto { get; set; } = "";
    public string Entrada { get; set; } = "texto";        // texto · voz (cómo lo envió el participante)
    public bool Riesgo { get; set; }                      // el filtro de crisis marcó este mensaje
    public string? Tono { get; set; }                     // D-26: tono detectado en ese mensaje de voz (participante)
    public string? EstiloVoz { get; set; }                // D-26: estilo con que habló el agente (alegre · gentil · neutral)
    public DateTime CreadoUtc { get; set; }

    public ConversacionAgente Conversacion { get; set; } = null!;
}
