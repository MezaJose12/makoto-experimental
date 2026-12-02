namespace Makoto.Api.Models;

/// <summary>
/// Covariables del participante y cierre del estudio (1:1 con la sesión). Sin datos identificativos.
/// T2-08: edad y experiencia numéricas (para el análisis) y observaciones generales de la comparación final.
/// D-17 (02/12): es el PERFIL ANÓNIMO que se llena al inicio (antes de la primera voz), sin cuenta ni correo.
/// Agrega carrera, semestre y la escala PSS-4; al final se completan las observaciones y la pregunta abierta.
/// </summary>
public class DatosParticipante
{
    public Guid SesionId { get; set; }
    public short Edad { get; set; }                        // 18–99
    public string Genero { get; set; } = "";               // D-17: sexo del participante: Femenino · Masculino · PrefieroNoDecir (antes también «Otro»)
    public short ExperienciaVoz { get; set; }              // 1 = nunca … 5 = a diario (asistentes de voz)
    public string? Carrera { get; set; }                   // D-17: carrera (texto libre, opcional)
    public short? Semestre { get; set; }                   // D-17: 1–12 (opcional)
    public short[]? Pss { get; set; }                      // D-17: respuestas PSS-4 (0–4) en el orden del catálogo, sin invertir
    public short? PssTotal { get; set; }                   // D-17: 0–16 con los ítems 2 y 3 invertidos (más alto = más estrés)
    public DateTime? PerfilUtc { get; set; }               // D-17: cuándo se completó el perfil
    public string? Observaciones { get; set; }             // comentario final opcional (pantalla P5)
    public string? PreguntaAbierta { get; set; }           // D-17: «¿Qué hizo que una voz te pareciera más empática?»

    public SesionExperimental Sesion { get; set; } = null!;
}
