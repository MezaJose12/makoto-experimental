namespace Makoto.Api.Models;

/// <summary>
/// T2-08 (D-02 intra-sujeto): cuestionario de UNA voz. Cada sesión tiene una evaluación por pista
/// (antes era una por sesión). Guarda los chequeos de manipulación; las respuestas de PETS y Calidez
/// van en RespuestaItem.
/// </summary>
public class Evaluacion
{
    public Guid Id { get; set; }
    public Guid SesionId { get; set; }
    public int Pista { get; set; }                         // T2-08: posición de la voz en el orden de la sesión (1..n)
    public int CondicionVocalId { get; set; }              // T2-08: voz evaluada; la resuelve el servidor (nunca el navegador)
    public string GeneroPercibido { get; set; } = "";      // Femenina · Masculina · NoSabe
    public short Tono { get; set; }                        // T2-08: 1 = muy grave … 7 = muy agudo (antes texto)
    public short Naturalidad { get; set; }                 // 1 = nada natural … 7 = totalmente natural
    public bool EscuchaCompleta { get; set; }              // T2-08: «¿escuchaste el audio completo y con claridad?»
    public string? Comentario { get; set; }                // T2-08: comentario libre opcional sobre esta voz
    public DateTime EnviadaUtc { get; set; }

    public SesionExperimental Sesion { get; set; } = null!;
    public ICollection<RespuestaItem> Respuestas { get; set; } = new List<RespuestaItem>();
}
