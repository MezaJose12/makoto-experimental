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
    public DateTime CreadoUtc { get; set; }

    public ConversacionAgente Conversacion { get; set; } = null!;
}
