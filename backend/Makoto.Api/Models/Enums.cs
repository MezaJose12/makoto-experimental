namespace Makoto.Api.Models;

public enum GeneroVocal { Femenino, Masculino }

public enum NivelFrecuencia { Grave, Neutra, Aguda }

/// <summary>Ciclo de vida de una sesión: Iniciada → EnAudio → Completada. Expirada si se abandona.</summary>
public enum EstadoSesion { Iniciada, EnAudio, Completada, Expirada }

/// <summary>
/// T2-10 · eventos de telemetría (máx. 20 caracteres: columna varchar(20)).
/// Los envía el reproductor salvo PistaVerificada, que la registra el servidor al recibir el fin de una pista.
/// TestStart y TestSubmit los usará el Test (T2-08).
/// </summary>
public enum TipoEvento
{
    AudioStart,       // primera reproducción de la pista (LatenciaMs = clic → sonido)
    AudioEnd,         // el audio llegó al final
    Replay,           // (T2-02) se conserva por compatibilidad
    AudioPause,       // pausa del participante o del sistema (llamada, otra app)
    AudioResume,      // continúa después de una pausa
    SeekBlocked,      // intento de adelantar bloqueado por el reproductor
    RateBlocked,      // intento de cambiar la velocidad bloqueado
    Buffering,        // el audio se detuvo esperando datos (red lenta)
    AudioError,       // el navegador no pudo reproducir
    PageHidden,       // el participante cambió de pestaña o de app durante la escucha
    PageVisible,      // volvió a la página
    PistaVerificada,  // servidor: tiempo real entre el primer AudioStart y el fin, comparado con la duración
    TestStart,        // T2-08: abre el cuestionario de una voz
    TestSubmit        // T2-08: envía el cuestionario de una voz
}
