import { useEffect, useRef, useState } from 'react'
import { ActionIcon, Alert, Group, Progress, Text } from '@mantine/core'
import { IconoCandado, IconoCheck, IconoPausa, IconoPlay } from '../../ui/Iconos.jsx'

// T2-07 · Reproductor bloqueado (Figma P3). Garantiza que cada voz se escuche completa y a velocidad normal:
//  · sin controles nativos (no hay barra para adelantar ni menú de velocidad);
//  · si algo intenta adelantar (teclado, pantalla de bloqueo, extensiones), vuelve al punto máximo escuchado;
//  · si algo cambia la velocidad, la devuelve a 1×;
//  · se puede pausar y continuar; «onTerminado» se llama solo al llegar al final.
// T2-10: cada acción se informa con onEvento(tipo, datos) para la telemetría (inicio con latencia, pausas,
// intentos de adelantar o de cambiar la velocidad, cortes por red y errores).
const seg = (n) => (Number.isFinite(n) ? Math.round(n * 1000) / 1000 : undefined)
const formato = (s) => (Number.isFinite(s) ? `${Math.floor(s / 60)}:${String(Math.floor(s % 60)).padStart(2, '0')}` : '0:00')

// D-28: «yaEscuchado» = la voz se escuchó antes de recargar la página: se muestra completa y sin reproducir
export default function ReproductorBloqueado({ src, onTerminado, onEvento, yaEscuchado = false }) {
  const audio = useRef(null)
  const maximo = useRef(0)
  const clicPlay = useRef(null)   // T2-10: instante del clic en ▶ para medir la latencia hasta el sonido
  const empezo = useRef(false)    // T2-10: distingue el primer inicio (AudioStart) de las reanudaciones
  const devolviendo = useRef(false) // T2-10: el propio reproductor está devolviendo un salto: no es corte ni reanudación
  const avisar = (tipo, datos) => onEvento?.(tipo, datos)
  const [estado, setEstado] = useState(yaEscuchado ? 'terminado' : 'listo') // listo · reproduciendo · pausado · terminado · error
  const [tiempo, setTiempo] = useState({ actual: 0, total: 0 })

  // Cada voz monta un reproductor nuevo (key={audioUrl} en el padre): el estado empieza de cero.

  // Quita «adelantar/retroceder/siguiente» de la pantalla de bloqueo del celular (Media Session)
  useEffect(() => {
    const ms = navigator.mediaSession
    if (!ms) return
    for (const accion of ['seekforward', 'seekbackward', 'seekto', 'nexttrack', 'previoustrack']) {
      try { ms.setActionHandler(accion, null) } catch { /* el navegador no admite esa acción */ }
    }
  }, [])

  async function alternar() {
    const a = audio.current
    if (!a || estado === 'terminado') return
    if (a.paused) {
      clicPlay.current = performance.now()
      try { await a.play() } catch (e) {
        setEstado('error')
        avisar('AudioError', { posicionSeg: seg(a.currentTime), detalles: { motivo: String(e?.name || e).slice(0, 200) } })
      }
    } else {
      a.pause()
    }
  }

  const eventos = {
    onPlay: () => setEstado('reproduciendo'),
    // T2-10: «playing» = el sonido empezó de verdad (después de cargar). Ahí se mide la latencia.
    onPlaying: (e) => {
      // El navegador emite «playing» al terminar de devolver el salto: no es una reanudación del participante
      if (devolviendo.current) { devolviendo.current = false; return }
      const latenciaMs = clicPlay.current == null ? undefined : Math.round(performance.now() - clicPlay.current)
      clicPlay.current = null
      if (!empezo.current) { empezo.current = true; avisar('AudioStart', { latenciaMs, posicionSeg: seg(e.currentTarget.currentTime) }) }
      else avisar('AudioResume', { latenciaMs, posicionSeg: seg(e.currentTarget.currentTime) })
    },
    onPause: (e) => {
      if (e.currentTarget.ended) return
      setEstado('pausado')
      avisar('AudioPause', { posicionSeg: seg(e.currentTarget.currentTime) })
    },
    // T2-10: el audio se detuvo esperando datos (red lenta); solo después de haber empezado
    onWaiting: (e) => { if (empezo.current && !devolviendo.current) avisar('Buffering', { posicionSeg: seg(e.currentTarget.currentTime) }) },
    // T2-10: si estaba en pausa no llegará «playing»: se limpia aquí para no ocultar la próxima reanudación
    onSeeked: (e) => { if (e.currentTarget.paused) devolviendo.current = false },
    onLoadedMetadata: (e) => setTiempo((t) => ({ ...t, total: e.currentTarget.duration })),
    onTimeUpdate: (e) => {
      const a = e.currentTarget
      if (!a.seeking) maximo.current = Math.max(maximo.current, a.currentTime)
      setTiempo({ actual: a.currentTime, total: a.duration })
    },
    // Intento de adelantar: vuelve a lo ya escuchado (retroceder sí se permite)
    onSeeking: (e) => {
      const a = e.currentTarget
      if (a.currentTime > maximo.current + 0.5) {
        const intento = a.currentTime
        devolviendo.current = true
        a.currentTime = maximo.current
        avisar('SeekBlocked', { posicionSeg: seg(maximo.current), detalles: { intentoSeg: String(seg(intento)) } })
      }
    },
    onRateChange: (e) => {
      const a = e.currentTarget
      if (a.playbackRate !== 1) {
        const intento = a.playbackRate
        a.playbackRate = 1
        avisar('RateBlocked', { posicionSeg: seg(a.currentTime), detalles: { intento: String(intento) } })
      }
    },
    onEnded: (e) => { setEstado('terminado'); avisar('AudioEnd', { posicionSeg: seg(e.currentTarget.duration) }); onTerminado?.() },
    onError: (e) => {
      setEstado('error')
      avisar('AudioError', { posicionSeg: seg(e.currentTarget.currentTime), detalles: { codigo: String(e.currentTarget.error?.code ?? '') } })
    },
  }

  const avance = yaEscuchado ? 100 : tiempo.total ? Math.min(100, (tiempo.actual / tiempo.total) * 100) : 0
  const sonando = estado === 'reproduciendo'

  return (
    <div className="reproductor">
      <audio ref={audio} src={yaEscuchado ? undefined : src} preload="auto" controlsList="nodownload noplaybackrate" disableRemotePlayback {...eventos} />
      {/* D-27: botón grande (56 px) y barra de avance de Mantine; el estado también se dice con texto */}
      <Group gap="md" wrap="nowrap" className="controles">
        <ActionIcon size={56} radius="xl" onClick={alternar} disabled={estado === 'terminado' || estado === 'error'}
          variant={estado === 'terminado' ? 'light' : 'filled'}
          aria-label={estado === 'terminado' ? 'Audio terminado' : sonando ? 'Pausar' : 'Reproducir'}>
          {estado === 'terminado' ? <IconoCheck size={26} /> : sonando ? <IconoPausa size={24} /> : <IconoPlay size={26} />}
        </ActionIcon>
        <Progress value={avance} size="lg" radius="xl" className="avance" aria-label="Avance del audio" style={{ flex: 1 }} />
        <Text size="sm" c="dimmed" className="tiempo">{formato(tiempo.actual)} / {formato(tiempo.total)}</Text>
      </Group>
      {estado === 'error'
        ? <Alert color="red" variant="light" role="alert" mt="sm">No se pudo reproducir el audio. Revisa la conexión y recarga la página.</Alert>
        : <Group gap={6} mt="sm" wrap="nowrap" c="dimmed"><IconoCandado size={16} /><Text size="sm" c="dimmed">{estado === 'terminado'
            ? 'Audio completo. Ya puedes evaluar esta voz.'
            : 'No se puede adelantar ni cambiar la velocidad. Escucha hasta el final para continuar.'}</Text></Group>}
    </div>
  )
}
