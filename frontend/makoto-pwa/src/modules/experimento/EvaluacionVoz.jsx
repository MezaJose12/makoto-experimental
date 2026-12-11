import { useEffect, useRef, useState } from 'react'
import { Alert, Paper, Text, Textarea, Title } from '@mantine/core'
import BarraAcciones from '../../ui/BarraAcciones.jsx'
import { sesiones, telemetria, ApiError } from '../../services/api.js'
import { Deslizador, Opciones } from './Escalas.jsx'
import { irAPrimeraPendiente } from './formulario.js'
import { leerBorrador, guardarBorrador, borrarBorrador } from './borrador.js'
import { LIKERT_7 } from './opcionesTest.js'

// T2-08 · Cuestionario de UNA voz (Figma P4, docs/instrumentos.md):
// PETS (10 ítems 0–100, orden aleatorio en cada voz) → Calidez (4 ítems 1–7) → Intención de uso (2 ítems 1–7, D-17)
// → chequeos de manipulación (género y tono percibidos, naturalidad, escucha completa) → comentario opcional.
// D-17: en la voz del medio se mezcla con PETS un ítem de control de atención («mueve esta barra hasta 100»).
// Fuera del componente: el linter no admite Date.now() dentro del render
const segundosDesde = (t) => { const ahora = Date.now(); return String(Math.round((ahora - (t ?? ahora)) / 1000)) }

const barajar = (lista) => {
  const copia = [...lista]
  for (let i = copia.length - 1; i > 0; i--) {
    const j = Math.floor(Math.random() * (i + 1));
    [copia[i], copia[j]] = [copia[j], copia[i]]
  }
  return copia
}

// D-28: «bloqueado» = el audio aún no termina (el cuestionario se ve pero no se puede responder);
// en la pantalla única el título es h2 porque el h1 es «Voz k de n».
export default function EvaluacionVoz({ sesionId, pista, total, items, onEnviada, conControl = false, bloqueado = false }) {
  // D-22: si hay un borrador de esta voz (recargó la página), se recuperan sus respuestas y el mismo orden de PETS
  const parte = `voz-${pista.indice}`
  const [borrador] = useState(() => leerBorrador(sesionId, parte))
  // El orden de PETS se baraja una sola vez por voz (como en la escala original) y se informa en la telemetría
  const [pets] = useState(() => {
    const disponibles = items.filter((i) => i.instrumento === 'PETS' || (conControl && i.instrumento === 'CONTROL'))
    const guardado = borrador?.ordenPets?.map((id) => disponibles.find((i) => i.id === id)).filter(Boolean)
    return guardado?.length === disponibles.length ? guardado : barajar(disponibles)
  })
  const calidez = items.filter((i) => i.instrumento === 'CALIDEZ')
  const intencion = items.filter((i) => i.instrumento === 'INTENCION')
  // D-17: solo los ítems de esta voz (el PSS-4 se respondió en el perfil)
  const deEstaVoz = [...pets, ...calidez, ...intencion]
  const inicio = useRef(borrador?.inicio ?? null)
  // D-28: el tiempo del cuestionario empieza cuando se desbloquea (no cuenta la escucha)
  useEffect(() => { if (!bloqueado && inicio.current == null) inicio.current = Date.now() }, [bloqueado])
  const [valores, setValores] = useState(() => borrador?.valores ?? {})
  const [chk, setChk] = useState(() => borrador?.chk ?? { generoPercibido: null, tono: null, naturalidad: null, escuchaCompleta: null })
  const [comentario, setComentario] = useState(() => borrador?.comentario ?? '')

  // D-22: cada cambio se guarda como borrador de esta pestaña
  useEffect(() => {
    guardarBorrador(sesionId, parte, { ordenPets: pets.map((i) => i.id), inicio: inicio.current, valores, chk, comentario })
  }, [sesionId, parte, pets, valores, chk, comentario])
  const [error, setError] = useState(null)
  const [enviando, setEnviando] = useState(false)
  // D-21: las pendientes se marcan solo después del primer intento de envío
  const [marcar, setMarcar] = useState(false)
  const formulario = useRef(null)

  const faltan = deEstaVoz.filter((i) => valores[i.id] == null).length + Object.values(chk).filter((v) => v == null).length
  const fijar = (id) => (v) => setValores((x) => ({ ...x, [id]: v }))
  const fijarChk = (campo) => (v) => setChk((x) => ({ ...x, [campo]: v }))

  async function enviar() {
    if (faltan > 0) {
      setMarcar(true)
      setError(`Faltan ${faltan} ${faltan === 1 ? 'respuesta' : 'respuestas'}. Te llevamos a la primera que está «Sin responder».`)
      requestAnimationFrame(() => irAPrimeraPendiente(formulario.current))
      return
    }
    setEnviando(true); setError(null)
    try {
      await sesiones.evaluarPista(sesionId, pista.indice, {
        ...chk,
        comentario: comentario.trim() || null,
        respuestas: deEstaVoz.map((i) => ({ itemId: i.id, valor: valores[i.id] })),
      })
      telemetria.enviar(sesionId, 'TestSubmit', {
        pista: pista.indice,
        detalles: { ordenPets: pets.map((i) => i.codigo).join(','), duracionSeg: segundosDesde(inicio.current) },
      })
      borrarBorrador(sesionId, parte)
      onEnviada()
    } catch (e) {
      setError(e instanceof ApiError && e.status === 409 ? e.message : `No se pudo guardar: ${e.message}`)
    } finally { setEnviando(false) }
  }

  return (
    <>
    <Paper p={{ base: 'lg', sm: 'xl' }} shadow="sm" className="cuestionario" ref={formulario}>
      <Title order={2} size="h2" mb={4} id="titulo-cuestionario">¿Qué te pareció la {pista.etiqueta}?</Title>
      <Text c="dimmed" mb="lg">Responde pensando solo en la respuesta que acabas de escuchar. No hay respuestas correctas ni incorrectas.</Text>
      {bloqueado && (
        <Alert variant="light" color="ambar" mb="lg" title="Primero escucha el audio completo">
          Las preguntas se activan cuando termine la {pista.etiqueta}.
        </Alert>
      )}
      {/* D-28: mientras suena el audio, todo el cuestionario queda deshabilitado */}
      <fieldset disabled={bloqueado} className="cuestionario-campos">

      <Title order={2} mt="lg" mb={4}>Empatía percibida</Title>
      <Text c="dimmed" size="sm" mb="sm">Toca o arrastra cada barra según tu grado de acuerdo (0 a 100).</Text>
      {pets.map((i) => <Deslizador key={i.id} id={`it-${i.id}`} texto={i.texto} valor={valores[i.id]} onCambio={fijar(i.id)} marcar={marcar} />)}

      <Title order={2} mt="xl" mb={4}>La voz del asistente me pareció…</Title>
      <Text c="dimmed" size="sm" mb="sm">1 = Nada · 7 = Totalmente</Text>
      {calidez.map((i) => (
        <Opciones key={i.id} nombre={`it-${i.id}`} texto={i.texto} opciones={LIKERT_7} valor={valores[i.id]} onCambio={fijar(i.id)} compacto marcar={marcar}
          anclas={['Nada', 'Totalmente']} />
      ))}

      {/* D-17: intención de uso (Davis, 1989; Venkatesh et al., 2003, adaptados) */}
      <Title order={2} mt="xl" mb={4}>Si tuvieras estrés académico…</Title>
      <Text c="dimmed" size="sm" mb="sm">1 = Totalmente en desacuerdo · 7 = Totalmente de acuerdo</Text>
      {intencion.map((i) => (
        <Opciones key={i.id} nombre={`it-${i.id}`} texto={i.texto} opciones={LIKERT_7} valor={valores[i.id]} onCambio={fijar(i.id)} compacto marcar={marcar}
          anclas={['En desacuerdo', 'De acuerdo']} />
      ))}

      <Title order={2} mt="xl" mb="sm">Sobre la voz</Title>
      <Opciones nombre="genero" texto="La voz que escuchaste era…" valor={chk.generoPercibido} onCambio={fijarChk('generoPercibido')} marcar={marcar}
        opciones={[['Femenina', 'Femenina'], ['Masculina', 'Masculina'], ['NoSabe', 'No sabría decir']]} />
      <Opciones nombre="tono" texto="Tono de la voz (1 = muy grave · 7 = muy agudo)" opciones={LIKERT_7} valor={chk.tono} onCambio={fijarChk('tono')} compacto marcar={marcar}
        anclas={['Muy grave', 'Muy agudo']} />
      <Opciones nombre="naturalidad" texto="¿Qué tan natural sonó? (1 = nada · 7 = totalmente)" opciones={LIKERT_7} valor={chk.naturalidad} onCambio={fijarChk('naturalidad')} compacto marcar={marcar}
        anclas={['Nada natural', 'Totalmente']} />
      <Opciones nombre="escucha" texto="¿Escuchaste el audio completo y con claridad?" valor={chk.escuchaCompleta} onCambio={fijarChk('escuchaCompleta')} marcar={marcar}
        opciones={[[true, 'Sí'], [false, 'No']]} />

      <div className="item">
        <Textarea id="comentario" label={<>Comentario sobre esta voz <Text span c="dimmed" size="sm">(opcional)</Text></>} maxLength={1000}
          value={comentario} onChange={(e) => setComentario(e.currentTarget.value)} placeholder="¿Qué te transmitió? ¿Qué cambiarías?" />
      </div>

      </fieldset>
      {error && <Alert color="red" variant="light" role="alert" mt="md">{error}</Alert>}
    </Paper>
    {/* D-21/D-27: barra fija abajo con el contador de pendientes y el botón (visible sin bajar hasta el final) */}
    <BarraAcciones estado={bloqueado ? 'Escucha el audio completo para responder' : faltan > 0 ? `Faltan ${faltan} de ${deEstaVoz.length + 4}` : 'Todo respondido ✓'}
      principal={{ texto: enviando ? 'Guardando…' : pista.indice >= total ? 'Ir a la comparación final' : 'Siguiente voz', onClick: enviar, cargando: enviando, disabled: bloqueado }} />
    </>
  )
}
