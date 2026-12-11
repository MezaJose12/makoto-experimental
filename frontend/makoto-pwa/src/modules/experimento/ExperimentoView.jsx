import { useEffect, useState } from 'react'
import { useLocation, useNavigate } from 'react-router-dom'
import { Alert, Button, Checkbox, Code, Group, Modal, Paper, Stack, Text, ThemeIcon, Title } from '@mantine/core'
// D-27: rediseño con Mantine: etapas, barra de navegación fija abajo y diálogos accesibles
import EtapasEstudio from '../../ui/EtapasEstudio.jsx'
import BarraAcciones from '../../ui/BarraAcciones.jsx'
import { IconoCheck, IconoPlay, IconoSalir } from '../../ui/Iconos.jsx'
import { sesiones, telemetria, urlApi, ApiError } from '../../services/api.js'
// D-07: texto definitivo del consentimiento y su versión
import { CONSENTIMIENTO, VERSION_CONSENTIMIENTO } from './consentimiento.js'
// D-05: mensaje del estudiante que se muestra en pantalla
import { ESCENARIO } from './estimulo.js'
import ReproductorBloqueado from './ReproductorBloqueado.jsx'
// T2-08: Test por voz (P4) y comparación final con datos anónimos (P5)
import EvaluacionVoz from './EvaluacionVoz.jsx'
// D-28: columna de voces de la pantalla única de escucha y cuestionario
import ListaVoces from './ListaVoces.jsx'
import ComparacionFinal from './ComparacionFinal.jsx'
// D-17: perfil anónimo (edad, sexo, carrera, semestre, experiencia y PSS-4) antes de la primera voz
import PerfilParticipante from './PerfilParticipante.jsx'
// D-22: borradores de los cuestionarios (se borran al terminar o salir)
import { borrarBorradores } from './borrador.js'
// D-25: agente de apoyo emocional opcional en la pantalla de «Gracias»
import AgenteApoyo from './AgenteApoyo.jsx'

// T2-18: el código del estudio llega en el enlace del laboratorio (?codigo=XXXX), nunca en el código de la PWA
const leerCodigoAcceso = () => new URLSearchParams(window.location.search).get('codigo') ?? undefined

// T2-07: si el estudiante recarga la página, continúa en la misma sesión (solo dura lo que la pestaña)
const CLAVE_SESION = 'makoto.sesion'
const guardarSesion = (id) => { try { sessionStorage.setItem(CLAVE_SESION, id) } catch { /* modo privado */ } }
const leerSesion = () => { try { return sessionStorage.getItem(CLAVE_SESION) } catch { return null } }
// T2-08: al terminar, la pestaña queda libre para un nuevo participante
const olvidarSesion = () => { try { sessionStorage.removeItem(CLAVE_SESION) } catch { /* modo privado */ } borrarBorradores() }

// T2-07: tono de 1 s generado en el navegador para ajustar el volumen (no descarga ningún archivo)
function tonoDePrueba() {
  const Contexto = window.AudioContext || window.webkitAudioContext
  if (!Contexto) return
  const ctx = new Contexto()
  const osc = ctx.createOscillator()
  const vol = ctx.createGain()
  osc.frequency.value = 440
  vol.gain.setValueAtTime(0.0001, ctx.currentTime)
  vol.gain.exponentialRampToValueAtTime(0.3, ctx.currentTime + 0.05)
  vol.gain.exponentialRampToValueAtTime(0.0001, ctx.currentTime + 1.2)
  osc.connect(vol).connect(ctx.destination)
  osc.start()
  osc.stop(ctx.currentTime + 1.25)
  osc.onended = () => ctx.close()
}

const Burbuja = ({ quien, estudiante, children }) => (
  <div className={estudiante ? 'mensaje mensaje-estudiante' : 'mensaje'}>
    <span className="quien">{quien}</span>
    <div className={estudiante ? 'burbuja estudiante' : 'burbuja'}>{children}</div>
  </div>
)

const ETAPA_DE = { consentimiento: 0, perfil: 1, preparacion: 2, escucha: 2, evaluacion: 2, fin: 3, gracias: 4, expirada: 4, salida: 4 }
const TITULO_DE = { consentimiento: 'Consentimiento', perfil: 'Sobre ti', preparacion: 'Prueba de audio', escucha: 'Escucha', evaluacion: 'Cuestionario', fin: 'Comparación final', gracias: 'Gracias', expirada: 'Sesión cerrada', salida: 'Saliste del estudio' }

// D-27: errores con Alert de Mantine (ícono + texto, no solo color)
const Apoyo = () => (
  <Alert variant="light" color="pino" title="Si el estrés académico te está afectando" mt="lg" ta="left">
    El área de Bienestar Estudiantil de tu universidad puede escucharte y orientarte.
  </Alert>
)

const MensajeError = ({ texto }) => texto ? <Alert color="red" variant="light" role="alert" title="Algo salió mal">{texto}</Alert> : null

// T2-07 · Flujo del participante (Figma P1–P3; P4–P6 llegan con T2-08):
// consentimiento → perfil anónimo (D-17) → prueba de audio y situación → [escucha de la voz k → evaluación de la voz k] × n → fin
export default function ExperimentoView() {
  // Sin sesión guardada se empieza directamente en el consentimiento
  const [paso, setPaso] = useState(() => (leerSesion() ? 'cargando' : 'consentimiento'))
  const [sesion, setSesion] = useState(null)    // { sesionId, pistas, pistasEscuchadas }
  const [actual, setActual] = useState(1)       // voz que se escucha o evalúa (1..n)
  const [acepta, setAcepta] = useState(false)
  const [oye, setOye] = useState(false)
  const [terminada, setTerminada] = useState(false)
  const [error, setError] = useState(null)
  const [ocupado, setOcupado] = useState(false)
  const [items, setItems] = useState(null)      // T2-08: ítems del Test (D-17: + intención, control y PSS-4)
  const [codigo, setCodigo] = useState(null)    // T2-08: código anónimo que se muestra al final (P6)
  const [confirmarSalida, setConfirmarSalida] = useState(false)   // D-22: confirmación de «Salir del estudio»
  const navegar = useNavigate()
  const { search } = useLocation()

  // D-22: cualquier respuesta «Sesión cerrada» del servidor lleva a la pantalla que lo explica
  useEffect(() => {
    const alCerrar = () => { olvidarSesion(); setPaso((p) => (p === 'gracias' ? p : 'expirada')) }
    window.addEventListener('makoto:sesion-cerrada', alCerrar)
    return () => window.removeEventListener('makoto:sesion-cerrada', alCerrar)
  }, [])

  // T2-08: el cuestionario se descarga mientras el participante escucha, para no esperar al evaluar
  useEffect(() => {
    if (!sesion || items) return
    sesiones.instrumento().then(setItems).catch((e) => setError(`No se pudo cargar el cuestionario: ${e.message}`))
  }, [sesion, items])

  // T2-08: cada cuestionario abierto queda en la telemetría (TestStart); el envío registra TestSubmit
  useEffect(() => {
    if (paso === 'evaluacion' && sesion) telemetria.enviar(sesion.sesionId, 'TestStart', { pista: actual })
  }, [paso, sesion, actual])

  // T2-10: si el estudiante cambia de pestaña o de app mientras escucha una voz, queda registrado
  useEffect(() => {
    if (paso !== 'escucha' || !sesion) return
    const alCambiar = () => telemetria.enviar(sesion.sesionId,
      document.visibilityState === 'hidden' ? 'PageHidden' : 'PageVisible', { pista: actual })
    document.addEventListener('visibilitychange', alCambiar)
    return () => document.removeEventListener('visibilitychange', alCambiar)
  }, [paso, sesion, actual])

  // D-21: en cada paso la página vuelve arriba, cambia el título de la pestaña y el foco va al encabezado,
  // para que el lector de pantalla anuncie la pantalla nueva (WCAG 2.4.2 y 2.4.3). Antes, al pasar a la
  // siguiente voz en el celular, la página quedaba abajo, al final del cuestionario anterior.
  // D-28: escucha y cuestionario de una voz son la misma pantalla: al terminar el audio no se vuelve arriba
  const pantallaClave = paso === 'escucha' || paso === 'evaluacion' ? `voz-${actual}` : paso
  useEffect(() => {
    if (paso === 'cargando') return
    document.title = `${TITULO_DE[paso] ?? 'Estudio'}${paso === 'escucha' || paso === 'evaluacion' ? ` · Voz ${actual}` : ''} · Makoto`
    window.scrollTo(0, 0)
    const h1 = document.querySelector('main h1')
    if (h1) { h1.setAttribute('tabindex', '-1'); h1.focus({ preventScroll: true }) }
  }, [pantallaClave]) // eslint-disable-line react-hooks/exhaustive-deps

  // Retomar una sesión de esta pestaña
  useEffect(() => {
    const id = leerSesion()
    if (!id) return
    sesiones.obtener(id)
      .then((s) => {
        // D-22: una sesión que expiró se explica; una completa deja la pestaña libre para otra persona
        if (s.estado === 'Expirada') { olvidarSesion(); setPaso('expirada'); return }
        if (s.estado === 'Completada') { olvidarSesion(); setPaso('consentimiento'); return }
        setSesion(s)
        const total = s.pistas.length
        // T2-08: retoma en el punto exacto: evaluación pendiente, siguiente voz o comparación final
        // D-17: si aún no completó el perfil anónimo, vuelve a él
        if (!s.perfilCompleto) { setActual(1); setPaso('perfil') }
        else if (s.pistasEvaluadas >= total) { setActual(total); setPaso('fin') }
        else if (s.pistasEscuchadas > s.pistasEvaluadas) { setActual(s.pistasEvaluadas + 1); setPaso('evaluacion') }
        else { setActual(s.pistasEvaluadas + 1); setPaso(s.pistasEscuchadas === 0 ? 'preparacion' : 'escucha') }
      })
      .catch(() => setPaso('consentimiento'))
  }, [])

  async function aceptar() {
    setOcupado(true); setError(null)
    try {
      const s = await sesiones.iniciar(VERSION_CONSENTIMIENTO, leerCodigoAcceso())
      guardarSesion(s.sesionId)
      setSesion(s); setActual(1); setPaso('perfil')
    } catch (e) {
      setError(e instanceof ApiError && e.status === 403
        ? 'El enlace no tiene un código de estudio válido. Pide el enlace correcto a quien coordina la sesión.'
        : `No se pudo iniciar la sesión: ${e.message}`)
    } finally { setOcupado(false) }
  }

  async function alTerminarAudio() {
    setTerminada(true)
    // D-28: al terminar el audio se desbloquea el cuestionario en la misma pantalla y el foco va a su título
    setPaso('evaluacion')
    requestAnimationFrame(() => {
      const t = document.getElementById('titulo-cuestionario')
      if (t) { t.setAttribute('tabindex', '-1'); t.focus({ preventScroll: true }); t.scrollIntoView({ behavior: 'smooth', block: 'start' }) }
    })
    try { await sesiones.finPista(sesion.sesionId, actual) }
    catch (e) { setError(`No se pudo registrar el final del audio: ${e.message}`) }
  }

  // D-22: salir del estudio cuando el participante quiera (consentimiento: «puedes detenerte en cualquier momento»)
  async function salir() {
    setConfirmarSalida(false)
    if (sesion) await sesiones.abandonar(sesion.sesionId).catch(() => { /* sin red: la reserva vence sola en 30 min */ })
    olvidarSesion()
    setPaso('salida')
  }

  // D-22: si un audio no carga, se comprueba si la sesión sigue abierta
  function alEventoAudio(tipo, datos) {
    telemetria.enviar(sesion.sesionId, tipo, { pista: actual, ...datos })
    if (tipo === 'AudioError')
      sesiones.obtener(sesion.sesionId).then((s) => { if (s.estado === 'Expirada') { olvidarSesion(); setPaso('expirada') } }).catch(() => {})
  }

  function siguiente() {
    setTerminada(false); setError(null)
    if (actual >= sesion.pistas.length) setPaso('fin')
    else { setActual(actual + 1); setPaso('escucha') }
  }

  const total = sesion?.pistas.length ?? 0
  const pista = sesion?.pistas[actual - 1]

  if (paso === 'cargando') return <Text ta="center" c="dimmed" role="status">Cargando…</Text>

  // D-21/D-27: etapas, aviso de prueba y «Salir del estudio» quedan fijos arriba al desplazarse
  const enCurso = sesion && ['perfil', 'preparacion', 'escucha', 'evaluacion', 'fin'].includes(paso)
  const etapas = (
    <div className="cabecera-estudio">
      {/* D-22: aviso visible en las sesiones de prueba (demo, piloto): no cuentan en los resultados */}
      {sesion?.esPrueba && enCurso && <Text className="aviso-prueba" role="note" size="sm" fw={600}>Sesión de prueba · estas respuestas no cuentan en el estudio</Text>}
      <Group justify="space-between" align="center" wrap="nowrap" gap="sm" className="cabecera-estudio-fila">
        <EtapasEstudio actual={ETAPA_DE[paso]}
          voces={null} />
        {enCurso && (
          <Button variant="subtle" color="red" size="sm" leftSection={<IconoSalir size={18} />} onClick={() => setConfirmarSalida(true)}>
            Salir<span className="solo-escritorio">&nbsp;del estudio</span>
          </Button>
        )}
      </Group>
      {/* D-22/D-27: diálogo accesible (atrapa el foco, Esc lo cierra); la opción segura tiene el foco */}
      <Modal opened={confirmarSalida} onClose={() => setConfirmarSalida(false)} title={<Text fw={700} size="lg">¿Quieres salir del estudio?</Text>}>
        <Text mb="lg">Tus respuestas no se incluirán en los resultados y no podrás continuar después. No pasa nada: participar es voluntario.</Text>
        <Group justify="flex-end" gap="sm">
          <Button variant="default" data-autofocus onClick={() => setConfirmarSalida(false)}>Seguir participando</Button>
          <Button color="red" onClick={salir}>Sí, salir</Button>
        </Group>
      </Modal>
    </div>
  )

  // ── D-22 · Sesión cerrada por inactividad o salida voluntaria ──
  if (paso === 'expirada' || paso === 'salida') return (
    <Stack className="pantalla">
      <Paper p={{ base: 'lg', sm: 'xl' }} shadow="sm" ta="center">
        <Title order={1} mb="sm">{paso === 'salida' ? 'Saliste del estudio' : 'Tu sesión se cerró'}</Title>
        <Text c="dimmed" mb="lg">{paso === 'salida'
          ? 'Gracias por tu tiempo. Tus respuestas no se incluirán en los resultados.'
          : 'Pasó demasiado tiempo sin actividad y, para proteger el estudio, la sesión se cerró. Tus respuestas anteriores no se incluirán.'}</Text>
        {paso === 'expirada' && <Button size="lg" onClick={() => { setSesion(null); setAcepta(false); setOye(false); setPaso('consentimiento') }}>Empezar de nuevo</Button>}
        <Apoyo />
      </Paper>
    </Stack>
  )

  // ── P1 · Consentimiento ──
  if (paso === 'consentimiento') return (
    <Stack className="pantalla">
      {etapas}
      <Paper p={{ base: 'lg', sm: 'xl' }} shadow="sm" className="consentimiento">
        {/* D-21: el título largo del proyecto queda como antetítulo pequeño; el encabezado de la pantalla es el consentimiento */}
        <Text size="sm" fw={600} c="pino.8" mb={6}>Universidad de las Fuerzas Armadas ESPE</Text>
        <Title order={1} mb="xs">{CONSENTIMIENTO.titulo}</Title>
        <Text size="sm" c="dimmed" mb="lg">Efecto del género y la frecuencia vocal en la empatía percibida de un chatbot de apoyo emocional estudiantil · Ingeniería en Tecnologías de la Información</Text>
        {/* D-07: qué hará, que es voluntario, que sus datos son anónimos y solo se usan estadísticamente */}
        <Stack gap="md" className="consentimiento-texto">
          {CONSENTIMIENTO.secciones.map((s) => (
            <div key={s.titulo}><Title order={2} size="h3" mb={4}>{s.titulo}</Title><Text>{s.texto}</Text></div>
          ))}
        </Stack>
        <Paper withBorder={false} bg="pino.0" p="md" mt="xl" radius="md">
          <Checkbox checked={acepta} onChange={(e) => setAcepta(e.currentTarget.checked)} label={CONSENTIMIENTO.aceptacion} size="md" />
        </Paper>
        <MensajeError texto={error} />
      </Paper>
      {/* D-27: se puede volver al inicio mientras no se ha empezado */}
      <BarraAcciones atras={{ texto: 'Inicio', onClick: () => navegar(`/${search}`) }}
        estado={acepta ? null : 'Marca la casilla para continuar'}
        principal={{ texto: ocupado ? 'Conectando…' : 'Aceptar y comenzar', onClick: aceptar, disabled: !acepta, cargando: ocupado }} />
    </Stack>
  )

  // ── D-17 · Perfil anónimo al inicio ──
  if (paso === 'perfil') return (
    <Stack className="pantalla">
      {etapas}
      {items
        ? <PerfilParticipante sesionId={sesion.sesionId} items={items} onGuardado={() => setPaso('preparacion')} />
        : <Text ta="center" c="dimmed" role="status">Cargando…</Text>}
      <MensajeError texto={error} />
    </Stack>
  )

  // ── P2 · Prueba de audio y situación ──
  if (paso === 'preparacion') return (
    <Stack className="pantalla">
      {etapas}
      <Paper p={{ base: 'lg', sm: 'xl' }} shadow="sm">
        <Title order={1} mb="lg">Antes de empezar</Title>
        <Stack gap="xl">
          <div className="paso-numerado">
            <span className="paso-numero" aria-hidden="true">1</span>
            <div>
              <Title order={2} mb={4}>Prueba tu audio</Title>
              <Text c="dimmed" mb="md">Ponte audífonos o sube el volumen. Reproduce el sonido de prueba y confirma que lo escuchas con claridad.</Text>
              <Group gap="md">
                <Button variant="light" leftSection={<IconoPlay size={18} />} onClick={tonoDePrueba}>Reproducir sonido de prueba</Button>
                <Checkbox checked={oye} onChange={(e) => setOye(e.currentTarget.checked)} label="Lo escucho con claridad" />
              </Group>
            </div>
          </div>
          <div className="paso-numerado">
            <span className="paso-numero" aria-hidden="true">2</span>
            <div>
              <Title order={2} mb={4}>La situación</Title>
              <Text c="dimmed" mb="md">Imagina que eres un estudiante y escribes este mensaje al asistente de apoyo. Luego escucharás {total} respuestas, cada una con una voz distinta. El contenido es el mismo: fíjate en cómo te hace sentir cada voz.</Text>
              <Burbuja quien="Tú" estudiante>{ESCENARIO}</Burbuja>
            </div>
          </div>
        </Stack>
      </Paper>
      <BarraAcciones estado={oye ? `${total} voces por escuchar` : 'Primero confirma que escuchas el sonido'}
        principal={{ texto: 'Escuchar la primera voz', onClick: () => setPaso('escucha'), disabled: !oye }} />
    </Stack>
  )

  // ── D-28 · P3 + P4 en una sola pantalla: voces a la izquierda; audio y cuestionario a la derecha ──
  if (paso === 'escucha' || paso === 'evaluacion') return (
    <Stack className="pantalla pantalla-ancha">
      {etapas}
      <div className="pantalla-voces">
        <aside className="pantalla-voces-lista">
          <ListaVoces pistas={sesion.pistas} actual={actual} evaluando={paso === 'evaluacion'} />
        </aside>
        <div className="pantalla-voces-contenido">
          <Paper p={{ base: 'lg', sm: 'xl' }} shadow="sm">
            <Title order={1} mb="md">{pista.etiqueta} <Text span c="dimmed" fw={500} inherit>de {total}</Text></Title>
            <Burbuja quien="Tú" estudiante>{ESCENARIO}</Burbuja>
            <Burbuja quien={`Asistente · ${pista.etiqueta}`}>
              {/* Si recargó durante el cuestionario, la voz ya se escuchó: el reproductor queda completo */}
              <ReproductorBloqueado key={pista.audioUrl} src={urlApi(pista.audioUrl)} onTerminado={alTerminarAudio}
                onEvento={alEventoAudio} yaEscuchado={paso === 'evaluacion' && !terminada} />
            </Burbuja>
            <MensajeError texto={error} />
          </Paper>
          {items
            ? <EvaluacionVoz key={actual} sesionId={sesion.sesionId} pista={pista} total={total} items={items} onEnviada={siguiente}
                conControl={actual === sesion.pistaControlAtencion} bloqueado={paso !== 'evaluacion'} />
            : <Text ta="center" c="dimmed" role="status">Cargando el cuestionario…</Text>}
        </div>
      </div>
    </Stack>
  )

  // ── P5 · Comparación final y pregunta abierta (T2-08, D-17) ──
  if (paso === 'fin') return (
    <Stack className="pantalla">
      {etapas}
      <ComparacionFinal sesionId={sesion.sesionId} pistas={sesion.pistas}
        onTerminada={(c) => { olvidarSesion(); setCodigo(c); setPaso('gracias') }} />
    </Stack>
  )

  // ── P6 · Gracias (T2-08) ──
  return (
    <Stack className="pantalla">
      <Paper p={{ base: 'lg', sm: 'xl' }} shadow="sm" ta="center">
        <ThemeIcon size={56} radius="xl" mb="md" aria-hidden="true"><IconoCheck size={30} strokeWidth={2.5} /></ThemeIcon>
        <Title order={1} mb="xs">¡Gracias por participar!</Title>
        <Text c="dimmed">Tus respuestas se guardaron de forma anónima. Tu código de participación es:</Text>
        <Code block className="codigo-participante" my="md">{codigo}</Code>
        <Text c="dimmed" size="sm">Ya puedes cerrar esta página.</Text>
        <Apoyo />
      </Paper>
      {/* D-25: el agente solo aparece si el servidor lo ofrece; la sesión sigue en memoria aunque ya se olvidó de sessionStorage */}
      {sesion?.sesionId && <AgenteApoyo sesionId={sesion.sesionId} />}
    </Stack>
  )
}
