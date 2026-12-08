import { useRef, useState } from 'react'
import { sesiones, urlApi } from '../../services/api.js'

// T2-08 · Comparación final (Figma P5). El ranking se ordena con ↑ ↓ (funciona igual con teclado, mouse y
// pantalla táctil) y cada voz se puede volver a oír 5 segundos para recordarla.
// D-17: los datos del participante se piden al inicio (perfil); aquí se agrega una pregunta abierta.
export default function ComparacionFinal({ sesionId, pistas, onTerminada }) {
  const [orden, setOrden] = useState(() => pistas.map((p) => p.indice))
  const [preguntaAbierta, setPreguntaAbierta] = useState('')
  const [observaciones, setObservaciones] = useState('')
  const [error, setError] = useState(null)
  const [enviando, setEnviando] = useState(false)
  const sonando = useRef(null)
  // D-21: anuncia cada cambio de puesto a los lectores de pantalla y conserva el foco en el botón pulsado
  const [anuncio, setAnuncio] = useState('')

  const mover = (pos, delta) => {
    const destino = pos + delta
    if (destino < 0 || destino >= orden.length) return
    const n = [...orden];
    [n[pos], n[destino]] = [n[destino], n[pos]]
    setOrden(n)
    setAnuncio(`${pistas[n[destino] - 1].etiqueta} ahora en el puesto ${destino + 1} de ${n.length}`)
  }

  function oir5s(indice) {
    sonando.current?.pause()
    const a = new Audio(urlApi(pistas[indice - 1].audioUrl))
    sonando.current = a
    a.play().catch(() => {})
    setTimeout(() => a.pause(), 5000)
  }

  async function enviar() {
    setEnviando(true); setError(null)
    try {
      const r = await sesiones.finalizar(sesionId, {
        ranking: orden, preguntaAbierta: preguntaAbierta.trim() || null, observaciones: observaciones.trim() || null,
      })
      sonando.current?.pause()
      onTerminada(r.codigoParticipante)
    } catch (e) { setError(`No se pudo enviar: ${e.message}`) } finally { setEnviando(false) }
  }

  return (
    <div className="pila">
      <section className="tarjeta cuestionario">
        <h1>Compara las voces</h1>
        <p className="nota">Ordena las voces de la que más empatía te transmitió (1) a la que menos ({pistas.length}). Puedes volver a escuchar 5 segundos de cada una.</p>
        <ol className="ranking">
          {orden.map((indice, pos) => (
            <li key={indice} className={pos === 0 ? 'primero' : ''}>
              <span className="puesto">{pos + 1}</span>
              <span className="nombre">{pistas[indice - 1].etiqueta}</span>
              <button className="secundario chico" onClick={() => oir5s(indice)} aria-label={`Escuchar 5 segundos de la ${pistas[indice - 1].etiqueta}`}><span aria-hidden="true">▶</span> 5 s</button>
              <button className="secundario chico" onClick={() => mover(pos, -1)} disabled={pos === 0} aria-label={`Subir la ${pistas[indice - 1].etiqueta}`}>↑</button>
              <button className="secundario chico" onClick={() => mover(pos, 1)} disabled={pos === orden.length - 1} aria-label={`Bajar la ${pistas[indice - 1].etiqueta}`}>↓</button>
            </li>
          ))}
        </ol>
        <p className="solo-lector" role="status" aria-live="polite">{anuncio}</p>
        {/* D-17: pregunta abierta para el análisis cualitativo */}
        <label className="item" htmlFor="abierta">¿Qué hizo que una voz te pareciera más empática que otra? <span className="nota">(opcional)</span>
          <textarea id="abierta" maxLength={1000} rows={4} value={preguntaAbierta} onChange={(e) => setPreguntaAbierta(e.target.value)}
            placeholder="El tono, la calidez, la velocidad, si sonaba natural…" />
        </label>
        <label className="item" htmlFor="obs">Observaciones generales <span className="nota">(opcional)</span>
          <textarea id="obs" maxLength={2000} rows={3} value={observaciones} onChange={(e) => setObservaciones(e.target.value)}
            placeholder="Algo más que quieras contarnos sobre el estudio…" />
        </label>
        {error && <p role="alert" className="error">{error}</p>}
        <div className="acciones-fijas">
          <span className="contador">Último paso</span>
          <button className="principal" onClick={enviar} disabled={enviando}>{enviando ? 'Enviando…' : 'Enviar respuestas'}</button>
        </div>
      </section>
    </div>
  )
}
