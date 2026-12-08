import { useEffect, useRef, useState } from 'react'
import { admin } from '../../services/api.js'

// D-23 · Detalle de una sesión en el Dashboard: la línea de tiempo de su telemetría (T2-10), para revisar
// qué pasó en una sesión concreta (cortes de red, intentos de adelantar, salidas de la página, verificación
// de cada voz) sin entrar a la base de datos. Se abre en un <dialog> nativo: atrapa el foco y se cierra con Esc.
const TIPOS = {
  AudioStart: 'Empezó la voz', AudioEnd: 'Terminó la voz', AudioPause: 'Pausa', AudioResume: 'Reanudó',
  SeekBlocked: 'Intentó adelantar (bloqueado)', RateBlocked: 'Intentó cambiar la velocidad (bloqueado)',
  Buffering: 'Esperando datos (red lenta)', AudioError: 'Error de audio', PageHidden: 'Salió de la página',
  PageVisible: 'Volvió a la página', PistaVerificada: 'Servidor: escucha verificada', TestStart: 'Abrió el cuestionario',
  TestSubmit: 'Envió el cuestionario', Replay: 'Repetición',
}
// Eventos que conviene mirar: se resaltan con texto, no solo con color
const ALERTA = new Set(['SeekBlocked', 'RateBlocked', 'Buffering', 'AudioError', 'PageHidden'])
const hora = (f) => new Date(f).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit', second: '2-digit' })

function detalles(e) {
  let m = null
  try { m = e.metadatos ? JSON.parse(e.metadatos) : null } catch { return e.metadatos }
  if (!m) return ''
  if (e.tipo === 'PistaVerificada') return m.valida === false || (m.escuchaSeg != null && m.duracionSeg != null && m.escuchaSeg < m.duracionSeg - 1)
    ? `No válida: ${m.escuchaSeg ?? '—'} s de ${m.duracionSeg ?? '—'} s` : `${m.escuchaSeg} s de ${m.duracionSeg} s`
  return Object.entries(m).map(([k, v]) => `${k}: ${v}`).join(' · ')
}

export default function DetalleSesion({ token, sesion, onCerrar, alFallar }) {
  const dialogo = useRef(null)
  const [eventos, setEventos] = useState(null)

  useEffect(() => {
    const d = dialogo.current
    d?.showModal()
    let vivo = true
    admin.eventos(token, sesion.sesionId).then((l) => vivo && setEventos(l)).catch((e) => { if (vivo) { alFallar(e); onCerrar() } })
    return () => { vivo = false; if (d?.open) d.close() }
  }, [token, sesion.sesionId, alFallar, onCerrar])

  const alertas = eventos?.filter((e) => ALERTA.has(e.tipo)).length ?? 0
  return (
    <dialog ref={dialogo} className="dialogo dialogo-ancho" aria-labelledby="detalle-titulo" onClose={onCerrar}>
      <div className="vs-cabecera">
        <h2 id="detalle-titulo">Sesión {sesion.codigoParticipante}{sesion.esPrueba && <span className="etiqueta-prueba">prueba</span>}</h2>
        <button type="button" className="secundario chico" onClick={() => dialogo.current?.close()}>Cerrar</button>
      </div>
      <p className="nota">
        Inicio {new Date(sesion.inicioUtc).toLocaleString()} · voces verificadas {sesion.pistasVerificadas}/{sesion.totalPistas}
        {eventos && ` · ${eventos.length} eventos · ${alertas} para revisar`}
      </p>
      {!eventos ? <p className="nota" role="status">Cargando…</p> : eventos.length === 0 ? <p className="nota">Sin eventos.</p> : (
        <div className="tabla-scroll" tabIndex={0} role="region" aria-label="Eventos de la sesión (tabla desplazable)">
          <table>
            <thead><tr><th>Hora</th><th>Voz</th><th>Evento</th><th>Posición</th><th>Latencia</th><th>Detalle</th></tr></thead>
            <tbody>
              {eventos.map((e) => (
                <tr key={e.id} className={ALERTA.has(e.tipo) ? 'resaltado' : ''}>
                  <td>{hora(e.ocurridoUtc)}</td>
                  <td>{e.pista ?? '—'}</td>
                  <td>{ALERTA.has(e.tipo) && <span aria-hidden="true">⚠ </span>}{TIPOS[e.tipo] ?? e.tipo}</td>
                  <td>{e.posicionSeg != null ? `${Number(e.posicionSeg).toFixed(1)} s` : '—'}</td>
                  <td>{e.latenciaMs != null ? `${e.latenciaMs} ms` : '—'}</td>
                  <td className="nota">{detalles(e)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </dialog>
  )
}
