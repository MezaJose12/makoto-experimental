import { useState } from 'react'
import { sesiones, telemetria, ApiError } from '../../services/api.js'
import { Deslizador, Opciones } from './Escalas.jsx'
import { LIKERT_7 } from './opcionesTest.js'

// T2-08 · Cuestionario de UNA voz (Figma P4, docs/instrumentos.md):
// PETS (10 ítems 0–100, orden aleatorio en cada voz) → Calidez (4 ítems 1–7) → Intención de uso (2 ítems 1–7, D-17)
// → chequeos de manipulación (género y tono percibidos, naturalidad, escucha completa) → comentario opcional.
// D-17: en la voz del medio se mezcla con PETS un ítem de control de atención («mueve esta barra hasta 100»).
// Fuera del componente: el linter no admite Date.now() dentro del render
const segundosDesde = (t) => String(Math.round((Date.now() - t) / 1000))

const barajar = (lista) => {
  const copia = [...lista]
  for (let i = copia.length - 1; i > 0; i--) {
    const j = Math.floor(Math.random() * (i + 1));
    [copia[i], copia[j]] = [copia[j], copia[i]]
  }
  return copia
}

export default function EvaluacionVoz({ sesionId, pista, total, items, onEnviada, conControl = false }) {
  // El orden de PETS se baraja una sola vez por voz (como en la escala original) y se informa en la telemetría
  const [pets] = useState(() => barajar(items.filter((i) => i.instrumento === 'PETS' || (conControl && i.instrumento === 'CONTROL'))))
  const calidez = items.filter((i) => i.instrumento === 'CALIDEZ')
  const intencion = items.filter((i) => i.instrumento === 'INTENCION')
  // D-17: solo los ítems de esta voz (el PSS-4 se respondió en el perfil)
  const deEstaVoz = [...pets, ...calidez, ...intencion]
  const [inicio] = useState(() => Date.now())
  const [valores, setValores] = useState({})
  const [chk, setChk] = useState({ generoPercibido: null, tono: null, naturalidad: null, escuchaCompleta: null })
  const [comentario, setComentario] = useState('')
  const [error, setError] = useState(null)
  const [enviando, setEnviando] = useState(false)

  const faltan = deEstaVoz.filter((i) => valores[i.id] == null).length + Object.values(chk).filter((v) => v == null).length
  const fijar = (id) => (v) => setValores((x) => ({ ...x, [id]: v }))
  const fijarChk = (campo) => (v) => setChk((x) => ({ ...x, [campo]: v }))

  async function enviar() {
    if (faltan > 0) { setError(`Faltan ${faltan} respuestas (marcadas en amarillo).`); return }
    setEnviando(true); setError(null)
    try {
      await sesiones.evaluarPista(sesionId, pista.indice, {
        ...chk,
        comentario: comentario.trim() || null,
        respuestas: deEstaVoz.map((i) => ({ itemId: i.id, valor: valores[i.id] })),
      })
      telemetria.enviar(sesionId, 'TestSubmit', {
        pista: pista.indice,
        detalles: { ordenPets: pets.map((i) => i.codigo).join(','), duracionSeg: segundosDesde(inicio) },
      })
      onEnviada()
    } catch (e) {
      setError(e instanceof ApiError && e.status === 409 ? e.message : `No se pudo guardar: ${e.message}`)
    } finally { setEnviando(false) }
  }

  return (
    <section className="tarjeta cuestionario">
      <h1>¿Qué te pareció la {pista.etiqueta}?</h1>
      <p className="nota">Responde pensando solo en la respuesta que acabas de escuchar. No hay respuestas correctas ni incorrectas.</p>

      <h2>Empatía percibida</h2>
      <p className="nota">Mueve cada barra según tu grado de acuerdo (0 a 100).</p>
      {pets.map((i) => <Deslizador key={i.id} id={`it-${i.id}`} texto={i.texto} valor={valores[i.id]} onCambio={fijar(i.id)} />)}

      <h2>La voz del asistente me pareció…</h2>
      <p className="nota">1 = Nada · 7 = Totalmente</p>
      {calidez.map((i) => (
        <Opciones key={i.id} nombre={`it-${i.id}`} texto={i.texto} opciones={LIKERT_7} valor={valores[i.id]} onCambio={fijar(i.id)} compacto />
      ))}

      {/* D-17: intención de uso (Davis, 1989; Venkatesh et al., 2003, adaptados) */}
      <h2>Si tuvieras estrés académico…</h2>
      <p className="nota">1 = Totalmente en desacuerdo · 7 = Totalmente de acuerdo</p>
      {intencion.map((i) => (
        <Opciones key={i.id} nombre={`it-${i.id}`} texto={i.texto} opciones={LIKERT_7} valor={valores[i.id]} onCambio={fijar(i.id)} compacto />
      ))}

      <h2>Sobre la voz</h2>
      <Opciones nombre="genero" texto="La voz que escuchaste era…" valor={chk.generoPercibido} onCambio={fijarChk('generoPercibido')}
        opciones={[['Femenina', 'Femenina'], ['Masculina', 'Masculina'], ['NoSabe', 'No sabría decir']]} />
      <Opciones nombre="tono" texto="Tono de la voz (1 = muy grave · 7 = muy agudo)" opciones={LIKERT_7} valor={chk.tono} onCambio={fijarChk('tono')} compacto />
      <Opciones nombre="naturalidad" texto="¿Qué tan natural sonó? (1 = nada · 7 = totalmente)" opciones={LIKERT_7} valor={chk.naturalidad} onCambio={fijarChk('naturalidad')} compacto />
      <Opciones nombre="escucha" texto="¿Escuchaste el audio completo y con claridad?" valor={chk.escuchaCompleta} onCambio={fijarChk('escuchaCompleta')}
        opciones={[[true, 'Sí'], [false, 'No']]} />

      <label className="item" htmlFor="comentario">Comentario sobre esta voz (opcional)
        <textarea id="comentario" maxLength={1000} rows={3} value={comentario} onChange={(e) => setComentario(e.target.value)}
          placeholder="¿Qué te transmitió? ¿Qué cambiarías?" />
      </label>

      {error && <p role="alert" className="error">{error}</p>}
      <div className="fila">
        <button onClick={enviar} disabled={enviando}>{enviando ? 'Guardando…' : pista.indice >= total ? 'Ir a la comparación final' : 'Siguiente voz'}</button>
        {faltan > 0 && <span className="nota">Faltan {faltan} respuestas</span>}
      </div>
    </section>
  )
}
