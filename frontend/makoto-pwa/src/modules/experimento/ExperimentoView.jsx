import { useEffect, useState } from 'react'
import { sesiones, telemetria, urlApi, ApiError } from '../../services/api.js'
// D-07: texto definitivo del consentimiento y su versión
import { CONSENTIMIENTO, VERSION_CONSENTIMIENTO } from './consentimiento.js'
// D-05: mensaje del estudiante que se muestra en pantalla
import { ESCENARIO } from './estimulo.js'
import ReproductorBloqueado from './ReproductorBloqueado.jsx'
// T2-08: Test por voz (P4) y comparación final con datos anónimos (P5)
import EvaluacionVoz from './EvaluacionVoz.jsx'
import ComparacionFinal from './ComparacionFinal.jsx'
// D-17: perfil anónimo (edad, sexo, carrera, semestre, experiencia y PSS-4) antes de la primera voz
import PerfilParticipante from './PerfilParticipante.jsx'

// T2-18: el código del estudio llega en el enlace del laboratorio (?codigo=XXXX), nunca en el código de la PWA
const leerCodigoAcceso = () => new URLSearchParams(window.location.search).get('codigo') ?? undefined

// T2-07: si el estudiante recarga la página, continúa en la misma sesión (solo dura lo que la pestaña)
const CLAVE_SESION = 'makoto.sesion'
const guardarSesion = (id) => { try { sessionStorage.setItem(CLAVE_SESION, id) } catch { /* modo privado */ } }
const leerSesion = () => { try { return sessionStorage.getItem(CLAVE_SESION) } catch { return null } }
// T2-08: al terminar, la pestaña queda libre para un nuevo participante
const olvidarSesion = () => { try { sessionStorage.removeItem(CLAVE_SESION) } catch { /* modo privado */ } }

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
  <div className="mensaje">
    <span className="quien">{quien}</span>
    <div className={estudiante ? 'burbuja estudiante' : 'burbuja'}>{children}</div>
  </div>
)

// T2-07: barra de avance (una franja por voz: hecha, actual, pendiente)
// D-21: es una barra de progreso real para los lectores de pantalla (antes, aria-label en un div sin rol)
function Progreso({ pistas, actual, evaluando }) {
  const hechas = actual - 1 + (evaluando ? 0.5 : 0)
  return (
    <div className="progreso" role="progressbar" aria-label="Voces" aria-valuemin={0} aria-valuemax={pistas.length}
      aria-valuenow={hechas} aria-valuetext={`Voz ${actual} de ${pistas.length}, ${evaluando ? 'cuestionario' : 'escucha'}`}>
      {pistas.map((p) => (
        <span key={p.indice} className={p.indice < actual || (p.indice === actual && evaluando) ? 'hecho' : p.indice === actual ? 'actual' : ''} />
      ))}
    </div>
  )
}

// D-21 · Etapas del estudio siempre visibles (heurística de Nielsen: visibilidad del estado del sistema)
const ETAPAS = ['Consentimiento', 'Sobre ti', 'Voces', 'Comparación']
function Etapas({ actual, avance }) {
  return (
    <nav aria-label="Etapas del estudio">
      <ol className="etapas">
        {ETAPAS.map((e, i) => (
          <li key={e} className={i < actual ? 'hecha' : i === actual ? 'actual' : ''} aria-current={i === actual ? 'step' : undefined}
            style={i === actual && avance != null ? { '--avance': `${Math.round(avance * 100)}%` } : undefined}>
            <span>{i + 1}. {e}</span>
          </li>
        ))}
      </ol>
    </nav>
  )
}
const ETAPA_DE = { consentimiento: 0, perfil: 1, preparacion: 2, escucha: 2, evaluacion: 2, fin: 3, gracias: 4 }
const TITULO_DE = { consentimiento: 'Consentimiento', perfil: 'Sobre ti', preparacion: 'Prueba de audio', escucha: 'Escucha', evaluacion: 'Cuestionario', fin: 'Comparación final', gracias: 'Gracias' }

const MensajeError = ({ texto }) => texto ? <p role="alert" className="error">{texto}</p> : null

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
  useEffect(() => {
    if (paso === 'cargando') return
    document.title = `${TITULO_DE[paso] ?? 'Estudio'}${paso === 'escucha' || paso === 'evaluacion' ? ` · Voz ${actual}` : ''} · Makoto`
    window.scrollTo(0, 0)
    const h1 = document.querySelector('main h1')
    if (h1) { h1.setAttribute('tabindex', '-1'); h1.focus({ preventScroll: true }) }
  }, [paso, actual])

  // Retomar una sesión de esta pestaña
  useEffect(() => {
    const id = leerSesion()
    if (!id) return
    sesiones.obtener(id)
      .then((s) => {
        if (s.estado === 'Completada' || s.estado === 'Expirada') { setPaso('consentimiento'); return }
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
    // D-21: al terminar el audio el foco pasa al botón «Evaluar esta voz» (el de reproducir queda deshabilitado)
    requestAnimationFrame(() => document.getElementById('evaluar-voz')?.focus())
    try { await sesiones.finPista(sesion.sesionId, actual) }
    catch (e) { setError(`No se pudo registrar el final del audio: ${e.message}`) }
  }

  function siguiente() {
    setTerminada(false); setError(null)
    if (actual >= sesion.pistas.length) setPaso('fin')
    else { setActual(actual + 1); setPaso('escucha') }
  }

  const total = sesion?.pistas.length ?? 0
  const pista = sesion?.pistas[actual - 1]

  if (paso === 'cargando') return <p className="nota centro" role="status">Cargando…</p>

  // D-21: las etapas encabezan cada pantalla del estudio
  const etapas = <Etapas actual={ETAPA_DE[paso]} avance={paso === 'escucha' || paso === 'evaluacion' ? (actual - 1 + (paso === 'evaluacion' ? 0.5 : 0)) / total : null} />

  // ── P1 · Consentimiento ──
  if (paso === 'consentimiento') return (
    <div className="pila">
      {etapas}
      <section className="tarjeta consentimiento">
        {/* D-21: el título largo del proyecto queda como antetítulo pequeño; el encabezado de la pantalla es el consentimiento */}
        <p className="sobre">Universidad de las Fuerzas Armadas ESPE</p>
        <h1>{CONSENTIMIENTO.titulo}</h1>
        <p className="nota">Efecto del género y la frecuencia vocal en la empatía percibida de un chatbot de apoyo emocional estudiantil · Ingeniería en Tecnologías de la Información</p>
        {/* D-07: qué hará, que es voluntario, que sus datos son anónimos y solo se usan estadísticamente */}
        {CONSENTIMIENTO.secciones.map((s) => (
          <div key={s.titulo}><h2>{s.titulo}</h2><p>{s.texto}</p></div>
        ))}
        <div className="aceptar">
          <label className="check">
            <input type="checkbox" checked={acepta} onChange={(e) => setAcepta(e.target.checked)} />
            <span>{CONSENTIMIENTO.aceptacion}</span>
          </label>
          <button className="principal" disabled={!acepta || ocupado} onClick={aceptar} aria-describedby={acepta ? undefined : 'falta-aceptar'}>
            {ocupado ? 'Conectando…' : 'Aceptar y comenzar'}
          </button>
          {!acepta && <p id="falta-aceptar" className="nota ayuda">Marca la casilla para continuar.</p>}
        </div>
        <MensajeError texto={error} />
      </section>
    </div>
  )

  // ── D-17 · Perfil anónimo al inicio ──
  if (paso === 'perfil') return (
    <div className="pila">
      {etapas}
      {items
        ? <PerfilParticipante sesionId={sesion.sesionId} items={items} onGuardado={() => setPaso('preparacion')} />
        : <p className="nota centro" role="status">Cargando…</p>}
      <MensajeError texto={error} />
    </div>
  )

  // ── P2 · Prueba de audio y situación ──
  if (paso === 'preparacion') return (
    <div className="pila">
      {etapas}
      <section className="tarjeta">
        <h1>Antes de empezar</h1>
        <h2>1. Prueba tu audio</h2>
        <p className="nota">Ponte audífonos o sube el volumen. Reproduce el sonido de prueba y confirma que lo escuchas con claridad.</p>
        <div className="fila">
          <button className="secundario" onClick={tonoDePrueba}><span aria-hidden="true">▶</span> Reproducir sonido de prueba</button>
          <label className="check"><input type="checkbox" checked={oye} onChange={(e) => setOye(e.target.checked)} /> Lo escucho con claridad</label>
        </div>
        <h2>2. La situación</h2>
        <p className="nota">Imagina que eres un estudiante y escribes este mensaje al asistente de apoyo. Luego escucharás {total} respuestas, cada una con una voz distinta. El contenido es el mismo: fíjate en cómo te hace sentir cada voz.</p>
        <Burbuja quien="Tú" estudiante>{ESCENARIO}</Burbuja>
        <button className="principal" disabled={!oye} onClick={() => setPaso('escucha')} aria-describedby={oye ? undefined : 'falta-oye'}>Escuchar la primera voz →</button>
        {!oye && <p id="falta-oye" className="nota ayuda">Primero confirma que escuchas el sonido de prueba.</p>}
      </section>
    </div>
  )

  // ── P3 · Escucha de la voz k ──
  if (paso === 'escucha') return (
    <div className="pila">
      {etapas}
      <section className="tarjeta">
        <div className="voz-encabezado">
          <h1>{pista.etiqueta} <span className="nota">de {total}</span></h1>
        </div>
        <Progreso pistas={sesion.pistas} actual={actual} evaluando={false} />
        <Burbuja quien="Tú" estudiante>{ESCENARIO}</Burbuja>
        <Burbuja quien={`Asistente · ${pista.etiqueta}`}>
          <ReproductorBloqueado key={pista.audioUrl} src={urlApi(pista.audioUrl)} onTerminado={alTerminarAudio}
            onEvento={(tipo, datos) => telemetria.enviar(sesion.sesionId, tipo, { pista: actual, ...datos })} />
        </Burbuja>
        <div className="fila">
          <button id="evaluar-voz" className="principal" disabled={!terminada} onClick={() => setPaso('evaluacion')} aria-describedby={terminada ? undefined : 'falta-audio'}>
            Evaluar esta voz →
          </button>
          {!terminada && <span id="falta-audio" className="nota">Se activa al terminar el audio</span>}
        </div>
        <MensajeError texto={error} />
      </section>
    </div>
  )

  // ── P4 · Evaluación de la voz k (T2-08) ──
  if (paso === 'evaluacion') return (
    <div className="pila">
      {etapas}
      <Progreso pistas={sesion.pistas} actual={actual} evaluando />
      {items
        ? <EvaluacionVoz key={actual} sesionId={sesion.sesionId} pista={pista} total={total} items={items} onEnviada={siguiente}
            conControl={actual === sesion.pistaControlAtencion} />
        : <p className="nota centro" role="status">Cargando el cuestionario…</p>}
      <MensajeError texto={error} />
    </div>
  )

  // ── P5 · Comparación final y pregunta abierta (T2-08, D-17) ──
  if (paso === 'fin') return (
    <div className="pila">
      {etapas}
      <ComparacionFinal sesionId={sesion.sesionId} pistas={sesion.pistas}
        onTerminada={(c) => { olvidarSesion(); setCodigo(c); setPaso('gracias') }} />
    </div>
  )

  // ── P6 · Gracias (T2-08) ──
  return (
    <div className="pila">
      {etapas}
      <section className="tarjeta centro">
        <h1>¡Gracias por participar!</h1>
        <p className="nota">Tus respuestas se guardaron de forma anónima. Tu código de participación es:</p>
        <p className="codigo">{codigo}</p>
        <p className="nota">Ya puedes cerrar esta página.</p>
        <div className="apoyo">
          <strong>Si el estrés académico te está afectando</strong>
          <p className="nota ayuda">El área de Bienestar Estudiantil de tu universidad puede escucharte y orientarte.</p>
        </div>
      </section>
    </div>
  )
}
