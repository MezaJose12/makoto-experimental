// D-26 · Cuestionario al terminar la conversación con el agente: PETS (10 ítems, 0–100, orden aleatorio,
// Schmidmaier et al., 2024) y un chequeo de manipulación de la voz adaptativa (1–7). Mismo formato que el
// estudio para poder comparar, pero es un registro aparte (CSV del agente).
import { useRef, useState } from 'react'
import { Deslizador, Opciones } from './Escalas.jsx'
import { LIKERT_7 } from './opcionesTest.js'
import { irAPrimeraPendiente } from './formulario.js'

const PETS = [
  ['PETS_E1', 'tuvo en cuenta mi estado mental.'],
  ['PETS_E2', 'parecía emocionalmente inteligente.'],
  ['PETS_E3', 'expresó emociones.'],
  ['PETS_E4', 'se solidarizó conmigo.'],
  ['PETS_E5', 'mostró interés en mí.'],
  ['PETS_E6', 'me apoyó para afrontar una situación emocional.'],
  ['PETS_U1', 'entendió mis objetivos.'],
  ['PETS_U2', 'entendió mis necesidades.'],
  ['PETS_U3', null],                                   // «Confié en …»
  ['PETS_U4', 'entendió mis intenciones.'],
]
const CHEQUEO = 'CHK_ADAPTA'

export default function EvaluacionAgente({ nombre, enviar }) {
  // Orden aleatorio una sola vez, como en la escala original
  const [orden] = useState(() => [...PETS].sort(() => Math.random() - 0.5))
  const [valores, setValores] = useState({})
  const [marcar, setMarcar] = useState(false)
  const [estado, setEstado] = useState(null)   // null · enviando · listo · error
  const [error, setError] = useState(null)
  const formRef = useRef(null)

  const fijar = (codigo) => (v) => setValores((x) => ({ ...x, [codigo]: v }))
  const faltan = [...PETS.map(([c]) => c), CHEQUEO].filter((c) => valores[c] == null).length

  async function onEnviar(e) {
    e.preventDefault()
    if (faltan) { setMarcar(true); irAPrimeraPendiente(formRef.current); return }
    setEstado('enviando'); setError(null)
    try { await enviar(valores); setEstado('listo') } catch (err) { setEstado('error'); setError(err?.message ?? 'No se pudo enviar.') }
  }

  if (estado === 'listo') return <p className="ok" role="status">¡Gracias! Tus respuestas sobre {nombre} se guardaron.</p>

  return (
    <form ref={formRef} className="evaluacion-agente" onSubmit={onEnviar} noValidate aria-labelledby="eval-agente-titulo">
      <h3 id="eval-agente-titulo">Antes de irte: ¿cómo fue conversar con {nombre}?</h3>
      <p className="nota">Son 11 preguntas rápidas. Mueve cada barra según qué tan de acuerdo estás.</p>
      {orden.map(([codigo, texto]) => (
        <Deslizador key={codigo} id={`ag-${codigo}`} valor={valores[codigo]} onCambio={fijar(codigo)} marcar={marcar}
          texto={texto ? `${nombre} ${texto}` : `Confié en ${nombre}.`} />
      ))}
      <Opciones nombre="ag-chequeo" opciones={LIKERT_7} valor={valores[CHEQUEO]} onCambio={fijar(CHEQUEO)} marcar={marcar} compacto
        texto={`La forma de hablar de ${nombre} (su tono de voz) se ajustó a cómo me sentía.`}
        anclas={['Totalmente en desacuerdo', 'Totalmente de acuerdo']} />
      {error && <p className="error" role="alert">{error}</p>}
      <div className="fila">
        <span className="nota" aria-live="polite">{faltan ? `Faltan ${faltan}` : 'Todo respondido'}</span>
        <button className="principal" disabled={estado === 'enviando'}>{estado === 'enviando' ? 'Enviando…' : 'Enviar'}</button>
      </div>
    </form>
  )
}
