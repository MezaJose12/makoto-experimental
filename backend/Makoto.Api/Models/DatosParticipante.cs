namespace Makoto.Api.Models;

/// <summary>
/// Covariables del participante y cierre del estudio (1:1 con la sesión). Sin datos identificativos.
/// T2-08: edad y experiencia numéricas (para el análisis) y observaciones generales de la comparación final.
/// </summary>
public class DatosParticipante
{
    public Guid SesionId { get; set; }
    public short Edad { get; set; }                        // 18–99
    public string Genero { get; set; } = "";               // Femenino · Masculino · Otro · PrefieroNoDecir
    public short ExperienciaVoz { get; set; }              // 1 = nunca … 5 = a diario (asistentes de voz)
    public string? Observaciones { get; set; }             // comentario final opcional (pantalla P5)

    public SesionExperimental Sesion { get; set; } = null!;
}
