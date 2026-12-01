import { useRef, useState } from 'react'
import { sesiones, urlApi } from '../../services/api.js'
import { Opciones } from './Escalas.jsx'

// T2-08 · Comparación final y datos anónimos (Figma P5). El ranking se ordena con ↑ ↓ (funciona igual con
// teclado, mouse y pantalla táctil) y cada voz se puede volver a oír 5 segundos para recordarla.
export default function ComparacionFinal({ sesionId, pistas, onTerminada }) {
  const [orden, setOrden] = useState(() => pistas.map((p) => p.indice))
  const [edad, setEdad] = useState('')
  const [genero, setGenero] = useState(null)
  const [experiencia, setExperiencia] = useState(null)
  const [observaciones, setObservaciones] = useState('')
  const [error, setError] = useState(null)
  const [enviando, setEnviando] = useState(false)
  const sonando = useRef(null)

  const mover = (pos, delta) => setOrden((o) => {
    const n = [...o]; const destino = pos + delta
    if (destino < 0 || destino >= n.length) return o;
    [n[pos], n[destino]] = [n[destino], n[pos]]
    return n
  })

  function oir5s(indice) {
    sonando.current?.pause()
    const a = new Audio(urlApi(pistas[indice - 1].audioUrl))
    sonando.current = a
    a.play().catch(() => {})
    setTimeout(() => a.pause(), 5000)
  }

  const edadNum = Number(edad)
  const edadValida = Number.isInteger(edadNum) && edadNum >= 18 && edadNum <= 99

  async function enviar() {
    if (!edadValida || genero == null || experiencia == null) { setError('Completa tu edad (18 a 99), género y experiencia con asistentes de voz.'); return }
    setEnviando(true); setError(null)
    try {
      const r = await sesiones.finalizar(sesionId, { ranking: orden, edad: edadNum, genero, experienciaVoz: experiencia, observaciones: observaciones.trim() || null })
      sonando.current?.pause()
      onTerminada(r.codigoParticipante)
    } catch (e) { setError(`No se pudo enviar: ${e.message}`) } finally { setEnviando(false) }
  }

  return (
    <div className="pila">
      <section className="tarjeta">
        <h1>Compara las voces</h1>
        <p className="nota">Ordena las voces de la que más empatía te transmitió (1) a la que menos ({pistas.length}). Puedes volver a escuchar 5 segundos de cada una.</p>
        <ol className="ranking">
          {orden.map((indice, pos) => (
            <li key={indice} className={pos === 0 ? 'primero' : ''}>
              <span className="puesto">{pos + 1}</span>
              <span className="nombre">{pistas[indice - 1].etiqueta}</span>
              <button className="secundario chico" onClick={() => oir5s(indice)} aria-label={`Escuchar 5 segundos de la ${pistas[indice - 1].etiqueta}`}>▶ 5 s</button>
              <button className="secundario chico" onClick={() => mover(pos, -1)} disabled={pos === 0} aria-label={`Subir la ${pistas[indice - 1].etiqueta}`}>↑</button>
              <button className="secundario chico" onClick={() => mover(pos, 1)} disabled={pos === orden.length - 1} aria-label={`Bajar la ${pistas[indice - 1].etiqueta}`}>↓</button>
            </li>
          ))}
        </ol>
        <label className="item" htmlFor="obs">Observaciones generales (opcional)
          <textarea id="obs" maxLength={2000} rows={3} value={observaciones} onChange={(e) => setObservaciones(e.target.value)}
            placeholder="Diferencias que notaste entre las voces, cuál preferirías y por qué…" />
        </label>
      </section>

      <section className="tarjeta">
        <h1>Sobre ti</h1>
        <p className="nota">Datos anónimos, solo para el análisis estadístico.</p>
        <label className={edadValida ? 'item' : 'item pendiente'} htmlFor="edad">Edad
          <input id="edad" type="number" inputMode="numeric" min="18" max="99" value={edad} onChange={(e) => setEdad(e.target.value)} className="corto" />
        </label>
        <Opciones nombre="genero-p" texto="Género" valor={genero} onCambio={setGenero}
          opciones={[['Femenino', 'Femenino'], ['Masculino', 'Masculino'], ['Otro', 'Otro'], ['PrefieroNoDecir', 'Prefiero no decir']]} />
        <Opciones nombre="exp" texto="¿Con qué frecuencia usas asistentes de voz (Siri, Alexa, Google)?" valor={experiencia} onCambio={setExperiencia}
          opciones={[[1, 'Nunca'], [2, 'Rara vez'], [3, 'A veces'], [4, 'A menudo'], [5, 'A diario']]} />
        {error && <p role="alert" className="error">{error}</p>}
        <button onClick={enviar} disabled={enviando}>{enviando ? 'Enviando…' : 'Enviar respuestas'}</button>
      </section>
    </div>
  )
}
