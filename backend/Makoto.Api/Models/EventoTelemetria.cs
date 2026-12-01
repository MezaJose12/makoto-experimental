namespace Makoto.Api.Models;

/// <summary>Prueba de que el participante escuchó el audio (inicio, fin, repeticiones).</summary>
public class EventoTelemetria
{
    public long Id { get; set; }
    public Guid SesionId { get; set; }
    public TipoEvento Tipo { get; set; }
    public DateTime OcurridoUtc { get; set; }             // reloj del servidor (fuente confiable)
    // T2-10: posición de la pista en el orden de la sesión (1..n); null en eventos que no son de audio
    public int? Pista { get; set; }
    // T2-10: segundo del audio en que ocurrió (p. ej. dónde pausó o hasta dónde intentó adelantar)
    public decimal? PosicionSeg { get; set; }
    // T2-10: reloj del navegador; junto con OcurridoUtc permite estimar la demora de la red
    public DateTime? ClienteUtc { get; set; }
    // T2-10: solo en PistaVerificada: true si el tiempo real de escucha cubrió la duración del audio
    // (columna propia y no dentro del JSON, para poder contarla y filtrarla en SQL)
    public bool? Valida { get; set; }
    public int? LatenciaMs { get; set; }
    public string? Metadatos { get; set; }                // JSON (jsonb)

    public SesionExperimental Sesion { get; set; } = null!;
}
