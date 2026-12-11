// D-25 · Agente conversacional de apoyo emocional en la pantalla de «Gracias».
// · Solo aparece si el servidor lo ofrece (agente encendido en el panel, sesión completa y voz disponible).
// · Habla con la voz n.º 1 del ranking del participante (o una al azar del grupo), tal cual, sin PSOLA.
// · No forma parte del estudio: la conversación es opcional y se guarda solo como texto anónimo.
import { useCallback, useEffect, useMemo, useRef, useState } from 'react'
// D-27: controles de Mantine
import { Alert, Button, Checkbox, Group, Textarea } from '@mantine/core'
import { agente } from '../../services/api.js'
// D-26: tono de voz del participante (medido en el navegador) y cuestionario final
import CalibracionTono from './CalibracionTono.jsx'
import EvaluacionAgente from './EvaluacionAgente.jsx'
import { analizarGrabacion } from './vozTono.js'

const MAX_GRABACION_S = 60

// Audio base64 → URL blob: (la CSP admite media-src blob:)
const urlDeAudio = (base64, tipo) => {
  const binario = atob(base64)
  const bytes = new Uint8Array(binario.length)
  for (let i = 0; i < binario.length; i++) bytes[i] = binario.charCodeAt(i)
  return URL.createObjectURL(new Blob([bytes], { type: tipo || 'audio/mpeg' }))
}

const tipoGrabacion = () => {
  if (typeof MediaRecorder === 'undefined') return null
  return ['audio/webm;codecs=opus', 'audio/webm', 'audio/ogg;codecs=opus', 'audio/mp4'].find((t) => MediaRecorder.isTypeSupported?.(t)) ?? ''
}

const reducirMovimiento = () => window.matchMedia?.('(prefers-reduced-motion: reduce)').matches ?? false

// ── D-25 · Avatar ilustrado (personaje original, estilo animación 3D) ──
// Dos personajes del mismo estilo: «chica» o «chico» según el género de la voz que habla, para que cara y voz
// coincidan. 9 cuadros por personaje (tools/avatar): la emoción que marca Gemini elige la expresión y la
// amplitud del audio elige la boca (cerrada · media · abierta). Parpadea de vez en cuando cuando no habla.
const IMAGENES = Object.fromEntries(Object.entries(
  import.meta.glob('../../assets/avatar/*.webp', { eager: true, import: 'default' }),
).map(([ruta, url]) => [ruta.split('/').pop().replace('.webp', ''), url]))

// Capas: una BASE por emoción (boca cerrada) y, encima, solo la zona de la BOCA o de los OJOS de otros cuadros
// (máscara CSS). Así el resto de la cara nunca cambia y no hay parpadeo de imagen al hablar.
const BASES = ['neutral', 'sonrisa', 'empatia']
const BOCAS = ['neutral-e', 'neutral-a', 'sonrisa-habla', 'empatia-habla', 'animo']
// Por emoción: base y bocas [media, abierta]
const CUADROS = {
  neutral: { base: 'neutral', bocas: ['neutral-e', 'neutral-a'] },
  calida: { base: 'sonrisa', bocas: ['sonrisa-habla', 'sonrisa-habla'] },
  empatica: { base: 'empatia', bocas: ['empatia-habla', 'empatia-habla'] },
  animo: { base: 'sonrisa', bocas: ['sonrisa-habla', 'animo'] },
}
const cuadrosDe = (emocion) => CUADROS[emocion] ?? CUADROS.calida
// Centro de la boca y de los ojos en cada personaje (% del cuadro; medidos con tools/avatar/recortar.py)
const ROSTRO = {
  chica: { '--boca-x': '51%', '--boca-y': '63%', '--ojos-x': '52%', '--ojos-y': '41%' },
  chico: { '--boca-x': '51%', '--boca-y': '70%', '--ojos-x': '51%', '--ojos-y': '44%' },
}

function Avatar({ personaje = 'chica', emocion = 'calida', estado, mandoRef }) {
  const cajaRef = useRef(null)
  const bocaRef = useRef(null)
  const emocionRef = useRef(emocion)

  const capa = (nombre) => cajaRef.current?.querySelector(`img[data-c="${nombre}"]`)

  // Boca: 0 cerrada (solo la base) · 1 media · 2 abierta
  const boca = useCallback((n) => {
    const nombre = n === 0 ? null : cuadrosDe(emocionRef.current).bocas[n - 1]
    const img = nombre ? cajaRef.current?.querySelector(`img[data-c="${nombre}"]`) : null
    if (img === bocaRef.current) return
    img?.classList.add('visible')
    bocaRef.current?.classList.remove('visible')
    bocaRef.current = img ?? null
  }, [])

  // Cambio de emoción o de personaje: la base nueva aparece con un fundido suave
  useEffect(() => {
    emocionRef.current = emocion
    const base = cuadrosDe(emocion).base
    for (const b of BASES) capa(b)?.classList.toggle('visible', b === base)
    boca(0)
  }, [emocion, personaje, boca])

  useEffect(() => {
    if (mandoRef) mandoRef.current = { boca }
  }, [mandoRef, boca])

  // Parpadeo cada 3–6 s mientras no habla (no con movimiento reducido ni con cara de preocupación)
  useEffect(() => {
    if (estado === 'hablando' || reducirMovimiento()) return
    let espera, vuelta
    const programar = () => {
      espera = setTimeout(() => {
        if (emocionRef.current !== 'empatica') {
          capa('parpadeo')?.classList.add('visible')
          vuelta = setTimeout(() => capa('parpadeo')?.classList.remove('visible'), 150)
        }
        programar()
      }, 3000 + Math.random() * 3000)
    }
    programar()
    return () => { clearTimeout(espera); clearTimeout(vuelta); capa('parpadeo')?.classList.remove('visible') }
  }, [estado])

  const src = (n) => IMAGENES[`${personaje}-${n}`]
  return (
    <div className={`avatar avatar-ilustrado avatar-${estado}`} aria-hidden="true">
      <div ref={cajaRef} className="avatar-cabeza" style={ROSTRO[personaje] ?? ROSTRO.chica}>
        {BASES.map((n) => <img key={`${personaje}-${n}`} data-c={n} className="capa-base" src={src(n)} alt="" draggable="false" />)}
        {BOCAS.map((n) => <img key={`${personaje}-${n}`} data-c={n} className="capa-boca" src={src(n)} alt="" draggable="false" />)}
        <img key={`${personaje}-parpadeo`} data-c="parpadeo" className="capa-ojos" src={src('parpadeo')} alt="" draggable="false" />
      </div>
    </div>
  )
}

// cliente: { estado, iniciar, mensaje(texto), voz(blob), terminar }. Por defecto, el de la sesión del participante;
// el panel pasa uno de ensayo (D-25 provisional) que no usa sesión ni guarda nada.
export default function AgenteApoyo({ sesionId, cliente: clienteExterno, ensayo = false }) {
  const cliente = useMemo(() => clienteExterno ?? (sesionId ? {
    estado: () => agente.estado(sesionId),
    iniciar: (calibracion) => agente.iniciar(sesionId, calibracion),
    mensaje: (t) => agente.mensaje(sesionId, t),
    voz: (b, tono) => agente.voz(sesionId, b, tono),
    terminar: () => agente.terminar(sesionId),
    evaluar: (respuestas) => agente.evaluar(sesionId, respuestas),
  } : null), [clienteExterno, sesionId])
  const [info, setInfo] = useState(null)            // estado del servidor (disponible, nombre, contacto…)
  const [acepta, setAcepta] = useState(false)
  const [abierto, setAbierto] = useState(false)
  const [mensajes, setMensajes] = useState([])      // { rol: 'agente'|'yo', texto }
  const [texto, setTexto] = useState('')
  const [estado, setEstado] = useState('quieto')    // quieto · pensando · hablando · escuchando
  const [error, setError] = useState(null)
  const [crisis, setCrisis] = useState(false)
  const [terminada, setTerminada] = useState(false)
  const [restantes, setRestantes] = useState(null)
  const [conVoz, setConVoz] = useState(true)
  const [segundos, setSegundos] = useState(0)
  const [emocion, setEmocion] = useState('calida')   // D-25: expresión del avatar
  const [personaje, setPersonaje] = useState(null)  // D-25: «chica» o «chico» según la voz
  const [calibracion, setCalibracion] = useState(null)  // D-26: { tono, autorreporte } antes de conversar

  const audioRef = useRef(null)
  const ctxRef = useRef(null)
  const analizadorRef = useRef(null)
  const mandoRef = useRef(null)                     // D-25: boca del avatar ilustrado
  const urlRef = useRef(null)
  const grabadorRef = useRef(null)
  const flujoRef = useRef(null)
  const relojRef = useRef(null)
  const finRef = useRef(null)
  const conVozRef = useRef(true)

  useEffect(() => {
    if (!cliente) return
    cliente.estado().then(setInfo).catch(() => setInfo(null))
  }, [cliente])

  // Limpieza: detener audio, micrófono y contexto al salir
  useEffect(() => () => {
    audioRef.current?.pause()
    if (urlRef.current) URL.revokeObjectURL(urlRef.current)
    flujoRef.current?.getTracks().forEach((t) => t.stop())
    clearInterval(relojRef.current)
    ctxRef.current?.close().catch(() => {})
  }, [])

  useEffect(() => { finRef.current?.scrollIntoView({ block: 'nearest', behavior: reducirMovimiento() ? 'auto' : 'smooth' }) }, [mensajes, estado])

  // Prepara el <audio> y el analizador (debe hacerse dentro de un clic del usuario por la política de autoplay)
  const prepararAudio = () => {
    if (audioRef.current) return
    const audio = new Audio()
    audio.preload = 'auto'
    audioRef.current = audio
    const Contexto = window.AudioContext || window.webkitAudioContext
    if (!Contexto) return
    try {
      const ctx = new Contexto()
      const fuente = ctx.createMediaElementSource(audio)
      const analizador = ctx.createAnalyser()
      analizador.fftSize = 512
      fuente.connect(analizador).connect(ctx.destination)
      ctxRef.current = ctx
      analizadorRef.current = analizador
    } catch { /* sin Web Audio: la boca se anima con un vaivén simple */ }
  }

  // Boca: amplitud RMS del audio → cuadro de boca cerrada, media o abierta (sin re-renderizar React)
  const animarBoca = useCallback(() => {
    const boca = mandoRef.current
    const analizador = analizadorRef.current
    const datos = analizador ? new Uint8Array(analizador.fftSize) : null
    const quieta = reducirMovimiento()
    let cuadro
    let ultimo = 0
    const paso = (t) => {
      let nivel
      if (datos) {
        analizador.getByteTimeDomainData(datos)
        let suma = 0
        for (const v of datos) { const x = (v - 128) / 128; suma += x * x }
        nivel = Math.min(1, Math.sqrt(suma / datos.length) * 4)
      } else nivel = 0.35 + 0.3 * Math.sin(t / 90)
      if (quieta) nivel = nivel > 0.08 ? 0.5 : 0
      if (t - ultimo > 80) { boca?.boca(nivel < 0.12 ? 0 : nivel < 0.45 ? 1 : 2); ultimo = t }   // ~12 cambios/s, como un dibujo animado
      if (!audioRef.current?.paused) cuadro = requestAnimationFrame(paso)
      else boca?.boca(0)
    }
    cuadro = requestAnimationFrame(paso)
    return () => cancelAnimationFrame(cuadro)
  }, [])

  const hablar = useCallback(async (turno) => {
    if (!turno.audioBase64 || !conVozRef.current || !audioRef.current) { setEstado('quieto'); return }
    const audio = audioRef.current
    if (urlRef.current) URL.revokeObjectURL(urlRef.current)
    urlRef.current = urlDeAudio(turno.audioBase64, turno.tipoAudio)
    audio.src = urlRef.current
    audio.onended = () => setEstado('quieto')
    audio.onpause = () => setEstado('quieto')
    try {
      await ctxRef.current?.resume()
      await audio.play()
      setEstado('hablando')
      animarBoca()
    } catch { setEstado('quieto') }
  }, [animarBoca])

  const aplicarTurno = (turno, propio) => {
    setMensajes((m) => [...m, ...(propio ? [{ rol: 'yo', texto: propio }] : []), { rol: 'agente', texto: turno.texto, estilo: turno.estilo }])
    setCrisis((c) => c || turno.crisis)
    setTerminada(turno.terminada)
    setRestantes(turno.turnosRestantes)
    // D-25: expresión y personaje que manda el servidor
    setEmocion(turno.emocion ?? 'calida')
    if (turno.avatar) setPersonaje(turno.avatar)
    hablar(turno)
  }

  const fallo = (e) => {
    setEstado('quieto')
    if (e?.status === 409) { setTerminada(true); setError(e.message) }
    else if (e?.status === 429) setError('Vas muy rápido. Espera unos segundos y vuelve a intentarlo.')
    else setError(e?.message || 'No se pudo conectar. Intenta de nuevo.')
  }

  const empezar = async () => {
    prepararAudio()
    setAbierto(true); setEstado('pensando'); setError(null)
    try { aplicarTurno(await cliente.iniciar(calibracion ?? {})) } catch (e) { fallo(e) }
  }

  const enviar = async (e) => {
    e?.preventDefault()
    const propio = texto.trim()
    if (!propio || estado === 'pensando' || terminada) return
    audioRef.current?.pause()
    setTexto(''); setEstado('pensando'); setError(null)
    try { aplicarTurno(await cliente.mensaje(propio), propio) } catch (err) { setTexto(propio); fallo(err) }
  }

  // Micrófono: un clic empieza a grabar y otro clic envía (máx. 60 s)
  const detenerGrabacion = () => {
    clearInterval(relojRef.current)
    if (grabadorRef.current?.state === 'recording') grabadorRef.current.stop()
  }

  const grabar = async () => {
    if (estado === 'escuchando') { detenerGrabacion(); return }
    audioRef.current?.pause()
    setError(null)
    let flujo
    try { flujo = await navigator.mediaDevices.getUserMedia({ audio: { echoCancellation: true, noiseSuppression: true } }) }
    catch { setError('No se pudo usar el micrófono. Revisa el permiso del navegador o escribe tu mensaje.'); return }
    flujoRef.current = flujo
    const tipo = tipoGrabacion()
    const grabador = new MediaRecorder(flujo, tipo ? { mimeType: tipo } : undefined)
    const partes = []
    grabador.ondataavailable = (ev) => { if (ev.data.size) partes.push(ev.data) }
    grabador.onstop = async () => {
      flujo.getTracks().forEach((t) => t.stop())
      const blob = new Blob(partes, { type: grabador.mimeType || 'audio/webm' })
      if (blob.size < 1500) { setEstado('quieto'); setError('No se escuchó nada. Intenta de nuevo.'); return }
      setEstado('pensando')
      try {
        // D-26: el tono se mide aquí (≈ 0,1 s); al servidor solo llega la categoría junto con el audio a transcribir
        const { tono } = await analizarGrabacion(blob)
        const turno = await cliente.voz(blob, tono)
        aplicarTurno(turno, turno.transcripcion || '(mensaje de voz)')
      } catch (err) { fallo(err) }
    }
    grabadorRef.current = grabador
    grabador.start()
    setSegundos(0); setEstado('escuchando')
    const inicio = Date.now()
    relojRef.current = setInterval(() => {
      const s = Math.floor((Date.now() - inicio) / 1000)
      setSegundos(s)
      if (s >= MAX_GRABACION_S) detenerGrabacion()
    }, 250)
  }

  const terminar = async () => {
    audioRef.current?.pause()
    detenerGrabacion()
    setTerminada(true)
    await cliente.terminar().catch(() => {})
  }

  const alternarVoz = () => {
    conVozRef.current = !conVoz
    if (conVoz) audioRef.current?.pause()
    setConVoz(!conVoz)
  }

  // D-26: si recargó la página después de terminar, aún puede responder el cuestionario
  if (!abierto && info?.pideEvaluacion) return (
    <section className="tarjeta agente" aria-label={`Cuestionario sobre ${info.nombre}`}>
      <EvaluacionAgente nombre={info.nombre} enviar={cliente.evaluar} />
    </section>
  )
  if (!info?.disponible && !abierto) {
    // D-25: en sesiones de prueba se explica por qué no aparece (los participantes reales no ven nada)
    const motivos = { apagado: 'el agente está apagado en el panel (pestaña «Agente»)', 'sin-gemini': 'falta GoogleAI__ApiKey en Render',
      'sin-voz': 'ninguna voz tiene una voz de agente con un proveedor configurado', incompleta: 'la sesión no está completa',
      vencida: 'pasaron más de 3 h desde que terminó la sesión', terminada: 'esta conversación ya terminó' }
    return info?.esPrueba && info.motivo
      ? <p className="aviso-prueba">Sesión de prueba · el agente no aparece porque {motivos[info.motivo] ?? info.motivo}.</p>
      : null
  }
  const nombre = info?.nombre ?? 'el asistente'
  const contacto = info?.contactoAyuda

  // ── Oferta con aviso (antes de cualquier dato) ──
  if (!abierto) return (
    <section className="tarjeta agente-oferta" aria-labelledby="agente-titulo">
      {ensayo && <p className="aviso-prueba">Ensayo del panel: no se guarda nada (sí gasta créditos de Gemini y ElevenLabs)</p>}
      <div className="agente-cabeza">
        <Avatar estado="quieto" personaje={personaje ?? info?.avatar ?? 'chica'} emocion="calida" mandoRef={mandoRef} />
        <div>
          <h2 id="agente-titulo">¿Quieres conversar un momento con {nombre}?</h2>
          <p className="nota">Es opcional y no forma parte del estudio. Puedes escribir o hablar; {nombre} te responde con voz y texto.</p>
        </div>
      </div>
      <div className="aviso-agente">
        <p><strong>Antes de empezar:</strong></p>
        <ul>
          <li>{nombre} es un programa de inteligencia artificial, no una persona ni un profesional de salud mental.</li>
          <li>Se guardan de forma anónima solo el texto, cómo dices que te sientes, el tono de tu voz como una categoría (por ejemplo, «animado») y tus respuestas finales. Tu voz no se guarda.</li>
          <li>Para responder, tus mensajes se procesan con servicios de Google (Gemini) y ElevenLabs.</li>
          <li>Si necesitas ayuda ahora: {contacto}.</li>
        </ul>
      </div>
      <Checkbox my="md" checked={acepta} onChange={(e) => setAcepta(e.currentTarget.checked)} label="Entiendo el aviso y quiero conversar." />
      {/* D-26: frase hablada (tono medido en el dispositivo) y autorreporte antes de empezar */}
      {acepta && <CalibracionTono nombre={nombre} onCambio={setCalibracion} mostrarMedidas={ensayo} />}
      <div className="fila">
        <Button size="lg" disabled={!acepta || !calibracion} onClick={empezar} className="boton-ancho-movil">Conversar con {nombre}</Button>
      </div>
    </section>
  )

  const textoEstado = { pensando: `${nombre} está pensando…`, hablando: `${nombre} está hablando`, escuchando: `Te escucho… ${segundos} s (pulsa de nuevo para enviar)`, quieto: '' }[estado]

  return (
    <section className="tarjeta agente" aria-labelledby="agente-titulo">
      {ensayo && <p className="aviso-prueba">Ensayo del panel: no se guarda nada (sí gasta créditos de Gemini y ElevenLabs)</p>}
      <div className="agente-cabeza">
        <Avatar estado={estado} personaje={personaje ?? info?.avatar ?? 'chica'} emocion={emocion} mandoRef={mandoRef} />
        <div>
          <h2 id="agente-titulo">{nombre}</h2>
          <p className="nota" role="status" aria-live="polite">{textoEstado || (terminada ? 'Conversación terminada' : 'Escribe o pulsa el micrófono para hablar')}</p>
        </div>
      </div>

      {/* role="log": los lectores de pantalla anuncian cada mensaje nuevo; tabIndex permite desplazarlo con el teclado */}
      <div className="agente-mensajes" role="log" aria-live="polite" aria-label={`Conversación con ${nombre}`} tabIndex={0}>
        {mensajes.map((m, i) => (
          <p key={i} className={`burbuja ${m.rol === 'yo' ? 'burbuja-yo' : 'burbuja-agente'}`}>
            <span className="solo-lector">{m.rol === 'yo' ? 'Tú: ' : `${nombre}: `}</span>{m.texto}
            {ensayo && m.estilo && <span className="nota estilo-voz"> · voz {m.estilo}{m.tono ? ` (tono ${m.tono})` : ''}</span>}
          </p>
        ))}
        {estado === 'pensando' && <div className="burbuja burbuja-agente escribiendo" aria-hidden="true"><span /><span /><span /></div>}
        <div ref={finRef} aria-hidden="true" className="agente-fin" />
      </div>

      {crisis && (
        <div className="agente-crisis" role="alert">
          <strong>Busca apoyo ahora</strong>
          <p>{contacto}</p>
          <Group gap="sm" mt="sm"><Button component="a" href="tel:911" color="red">Llamar al 911</Button><Button component="a" href="tel:171" variant="outline" color="red">Llamar al 171</Button></Group>
          <p className="nota">También puedes avisar a la persona que coordina esta sesión.</p>
        </div>
      )}

      {!terminada && (
        <form className="agente-entrada" onSubmit={enviar}>
          <label htmlFor="agente-texto" className="solo-lector">Tu mensaje</label>
          <Textarea id="agente-texto" minRows={2} maxRows={6} maxLength={500} value={texto} placeholder="Escribe tu mensaje…"
            disabled={estado === 'escuchando'}
            onChange={(e) => setTexto(e.currentTarget.value)}
            onKeyDown={(e) => { if (e.key === 'Enter' && !e.shiftKey) enviar(e) }} />
          <div className="fila">
            {tipoGrabacion() !== null && navigator.mediaDevices?.getUserMedia && (
<Button variant={estado === 'escuchando' ? 'filled' : 'light'} color={estado === 'escuchando' ? 'red' : undefined} onClick={grabar}
                disabled={estado === 'pensando'} aria-pressed={estado === 'escuchando'}>
                {estado === 'escuchando' ? 'Enviar audio' : 'Hablar'}
              </Button>
            )}
            <Button type="submit" disabled={!texto.trim() || estado === 'pensando' || estado === 'escuchando'}>Enviar</Button>
          </div>
        </form>
      )}

      {error && <Alert color="red" variant="light" role="alert" mt="sm">{error}</Alert>}

      <div className="fila agente-pie">
        <Button variant="subtle" size="sm" onClick={alternarVoz} aria-pressed={!conVoz}>{conVoz ? 'Silenciar la voz' : 'Activar la voz'}</Button>
        {restantes !== null && !terminada && <span className="nota">Quedan {restantes} mensajes</span>}
        {!terminada
          ? <Button variant="default" onClick={terminar}>Terminar conversación</Button>
          : (crisis || !mensajes.some((m) => m.rol === 'yo')) && <p className="nota">Gracias por conversar. Ya puedes cerrar esta página.</p>}
      </div>

      {/* D-26: cuestionario al terminar (no tras una crisis ni si no llegó a escribir) */}
      {terminada && !crisis && mensajes.some((m) => m.rol === 'yo') && <EvaluacionAgente nombre={nombre} enviar={cliente.evaluar} />}
    </section>
  )
}
