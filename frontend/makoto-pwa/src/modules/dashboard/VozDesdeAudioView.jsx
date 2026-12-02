import { useCallback, useEffect, useMemo, useRef, useState } from 'react'
import { Link, useOutletContext } from 'react-router-dom'
import { voiceStudio } from '../../services/api.js'
import CertificarPista from './CertificarPista.jsx'

// D-15 · Pantalla A5 «Voz a partir de un audio» (Figma). Usa Voice Studio (Modulo_Extraccion) en Colab:
//  1. Conexión: el administrador pega la URL que imprime el cuaderno (cambia en cada sesión de Colab).
//  2. Extraer: sube un audio o video, elige el tramo (5–90 s) y Voice Studio limpia la voz con Demucs.
//  3. Voces: escuchar la muestra o borrarla.
//  4. Generar: el guion con esa voz (XTTS-v2), con semilla y velocidad; descarga WAV y metadatos JSON.
// T2-20: llega con la sesión iniciada (PanelAdmin). «clave» es el JWT que va en Authorization: Bearer.

const MAX_MUESTRA = 90                 // = MAX_SAMPLE_SECONDS de Voice Studio
const MAX_SUBIDA = 100 * 1024 * 1024   // el túnel de Colab (Cloudflare) corta a los 100 MB
const ESPERA = (ms) => new Promise((r) => setTimeout(r, ms))

const tiempo = (s) => {
  if (!Number.isFinite(s)) return '—'
  const t = Math.round(s)
  return t >= 60 ? `${Math.floor(t / 60)} min ${String(t % 60).padStart(2, '0')} s` : `${t} s`
}
const mmss = (s) => `${Math.floor(s / 60)}:${String(Math.floor(s % 60)).padStart(2, '0')}`
/* «90», «1:30» o «1:02:03» → segundos (NaN si no es válido) */
const aSegundos = (t) => {
  const p = String(t).trim().split(':').map(Number)
  if (!String(t).trim() || p.length > 3 || p.some((n) => Number.isNaN(n) || n < 0)) return NaN
  return p.reduce((acc, n) => acc * 60 + n, 0)
}
const mensaje = (e) => (e?.status === 401 ? 'La sesión venció. Vuelva a iniciar sesión.' : e?.message || 'Error desconocido')

/** Consulta el avance de un trabajo de Voice Studio cada 2 s hasta que termina. */
async function esperarTrabajo(clave, id, alAvanzar, vivo) {
  for (;;) {
    const t = await voiceStudio.trabajo(clave, id)
    if (!vivo.current) return null
    alAvanzar(t)
    if (t.status === 'done') return t.result
    if (t.status === 'error') throw new Error(t.error || 'El proceso falló en Voice Studio')
    await ESPERA(2000)
  }
}

function Avance({ etiqueta, pct, eta }) {
  return (
    <div className="vs-avance" role="status">
      <div className="barra-avance" role="progressbar" aria-valuenow={pct} aria-valuemin="0" aria-valuemax="100">
        <i style={{ width: `${pct}%` }} />
      </div>
      <p className="nota">{etiqueta} · {pct} %{eta != null ? ` · quedan ~${tiempo(eta)}` : ''}</p>
    </div>
  )
}

/** Audio protegido: se descarga con la clave y se reproduce como blob (la CSP admite media-src blob:). */
function AudioProtegido({ cargar, nombreDescarga }) {
  const [url, setUrl] = useState(null)
  const [error, setError] = useState('')
  useEffect(() => {
    let vivo = true, creada = null
    cargar()
      .then((b) => { if (vivo) { creada = URL.createObjectURL(b); setUrl(creada) } })
      .catch((e) => vivo && setError(mensaje(e)))
    return () => { vivo = false; if (creada) URL.revokeObjectURL(creada) }
  }, [cargar])
  if (error) return <span className="error">{error}</span>
  if (!url) return <span className="nota">Cargando audio…</span>
  return (
    <span className="vs-audio">
      <audio controls src={url} />
      {nombreDescarga && <a href={url} download={nombreDescarga}>Descargar WAV</a>}
    </span>
  )
}

/** Forma de onda del archivo con el tramo elegido resaltado. El padre monta una nueva por archivo (key). */
function FormaDeOnda({ archivo, inicio, duracion, alConocerDuracion }) {
  const lienzo = useRef(null)
  const [picos, setPicos] = useState(null)
  const [total, setTotal] = useState(0)

  useEffect(() => {
    const el = document.createElement(archivo.type.startsWith('video') ? 'video' : 'audio')
    const url = URL.createObjectURL(archivo)
    el.preload = 'metadata'
    el.onloadedmetadata = () => { setTotal(el.duration || 0); alConocerDuracion(el.duration || 0) }
    el.src = url
    return () => URL.revokeObjectURL(url)
  }, [archivo, alConocerDuracion])

  // Solo se decodifica si pesa menos de 40 MB (decodificar un video largo gasta mucha memoria)
  useEffect(() => {
    if (archivo.size > 40e6) return
    let muerto = false
    ;(async () => {
      try {
        const ac = new AudioContext()
        const buf = await ac.decodeAudioData(await archivo.arrayBuffer())
        ac.close()
        if (muerto) return
        const datos = buf.getChannelData(0), barras = 110, paso = Math.floor(datos.length / barras), p = []
        for (let i = 0; i < barras; i++) {
          let pico = 0
          for (let j = 0; j < paso; j += 40) pico = Math.max(pico, Math.abs(datos[i * paso + j] || 0))
          p.push(pico)
        }
        setPicos(p)
      } catch { /* algunos videos no se pueden previsualizar; Voice Studio los procesa igual */ }
    })()
    return () => { muerto = true }
  }, [archivo])

  useEffect(() => {
    const c = lienzo.current
    if (!c) return
    const g = c.getContext('2d')
    g.clearRect(0, 0, c.width, c.height)
    if (!total) return
    const css = getComputedStyle(document.documentElement)
    const si = css.getPropertyValue('--acento').trim(), no = css.getPropertyValue('--borde').trim()
    if (!picos) {
      g.fillStyle = no; g.fillRect(0, 50, c.width, 12)
      g.fillStyle = si; g.fillRect((c.width * inicio) / total, 50, (c.width * Math.min(duracion, total - inicio)) / total, 12)
      return
    }
    const w = c.width / picos.length
    picos.forEach((pk, i) => {
      const t = (i / picos.length) * total
      g.fillStyle = t >= inicio && t < inicio + duracion ? si : no
      const h = Math.max(3, pk * c.height * 0.95)
      g.fillRect(i * w + 1, (c.height - h) / 2, w - 3, h)
    })
  }, [picos, total, inicio, duracion])

  return <canvas ref={lienzo} className="vs-onda" width="880" height="112" aria-hidden="true" />
}

// ── 1 · Conexión con Colab ─────────────────────────────────────────────────
function Conexion({ clave, estado, alCambiar }) {
  const [url, setUrl] = useState('')
  const [ocupado, setOcupado] = useState(false)
  const [error, setError] = useState('')

  async function guardar(e) {
    e.preventDefault()
    setOcupado(true); setError('')
    try { alCambiar(await voiceStudio.guardarConexion(clave, url.trim())); setUrl('') }
    catch (err) { setError(mensaje(err)) }
    finally { setOcupado(false) }
  }
  async function probar() {
    setOcupado(true); setError('')
    try { alCambiar(await voiceStudio.estado(clave)) } catch (err) { setError(mensaje(err)) } finally { setOcupado(false) }
  }

  return (
    <section className="tarjeta ancha">
      <div className="vs-cabecera">
        <h2>Conexión con Voice Studio (Colab)</h2>
        <span className={`estado ${estado?.conectado ? 'ok' : 'mal'}`}>
          {estado == null ? 'Comprobando…' : estado.conectado ? `Conectado · ${estado.voces} voces · ${estado.latenciaMs} ms` : 'Sin conexión'}
        </span>
      </div>
      {estado && !estado.conectado && <p className="aviso">{estado.mensaje}</p>}
      {estado?.url && <p className="nota">URL actual: <code>{estado.url}</code></p>}
      <form onSubmit={guardar} className="fila">
        <label htmlFor="vs-url" className="vs-oculto">URL del túnel</label>
        <input id="vs-url" type="url" className="vs-campo vs-largo" placeholder="https://….trycloudflare.com"
               value={url} onChange={(e) => setUrl(e.target.value)} autoComplete="off" />
        <button disabled={!url.trim() || ocupado}>Guardar y probar</button>
        <button type="button" className="secundario" onClick={probar} disabled={ocupado}>Probar de nuevo</button>
      </form>
      {error && <p role="alert" className="error">{error}</p>}
      <p className="nota">
        En Colab ejecute la celda 5 de <code>VoiceStudio_API.ipynb</code> y pegue aquí la URL que imprime.
        Cambia cada vez que Colab se reinicia. La clave de Voice Studio vive solo en el servidor (Render).
      </p>
    </section>
  )
}

// ── 2 · Extraer la voz de un audio o video ────────────────────────────────
function Extraer({ clave, deshabilitado, alTerminar }) {
  const [archivo, setArchivo] = useState(null)
  const [total, setTotal] = useState(0)
  const [nombre, setNombre] = useState('')
  const [origen, setOrigen] = useState('')
  const [inicioTxt, setInicioTxt] = useState('0:00')
  const [duracion, setDuracion] = useState(30)
  const [aislar, setAislar] = useState(true)
  const [permiso, setPermiso] = useState(false)
  const [arrastrando, setArrastrando] = useState(false)
  const [avance, setAvance] = useState(null)
  const [error, setError] = useState('')
  const vivo = useRef(true)
  useEffect(() => () => { vivo.current = false }, [])

  const inicio = aSegundos(inicioTxt)
  const alConocerDuracion = useCallback((d) => setTotal(d), [])
  const fueraDeRango = total > 0 && Number.isFinite(inicio) && inicio >= total
  const listo = archivo && nombre.trim() && permiso && Number.isFinite(inicio) && !fueraDeRango && !avance && !deshabilitado

  function elegir(f) {
    if (!f) return
    setError('')
    if (f.size > MAX_SUBIDA) { setError('El archivo supera 100 MB (límite del túnel de Colab). Recórtelo o extraiga solo el audio.'); return }
    setArchivo(f); setTotal(0); setInicioTxt('0:00')
    if (!nombre) setNombre(f.name.replace(/\.[^.]+$/, '').slice(0, 80))
  }

  async function extraer(e) {
    e.preventDefault()
    setError('')
    const fd = new FormData()
    fd.append('archivo', archivo)
    fd.append('nombre', nombre.trim())
    fd.append('origen', origen.trim())
    fd.append('consentimiento', 'true')
    fd.append('aislar', aislar ? 'true' : 'false')
    fd.append('inicio', String(inicio))
    fd.append('duracion', String(duracion))
    try {
      setAvance({ etiqueta: 'Subiendo el archivo a Colab', pct: 0 })
      const { job_id: trabajo } = await voiceStudio.subirVoz(clave, fd, (pct) => setAvance({ etiqueta: 'Subiendo el archivo a Colab', pct }))
      const voz = await esperarTrabajo(clave, trabajo,
        (t) => setAvance({ etiqueta: t.stage || 'Procesando', pct: Math.round(t.progress ?? 0), eta: t.eta }), vivo)
      if (!vivo.current) return
      setArchivo(null); setNombre(''); setOrigen(''); setPermiso(false)
      alTerminar(voz)
    } catch (err) {
      if (vivo.current) setError(mensaje(err))
    } finally {
      if (vivo.current) setAvance(null)
    }
  }

  return (
    <section className="tarjeta ancha">
      <h2>1 · Extraer la voz de un audio o video</h2>
      <form onSubmit={extraer}>
        <label
          className={`vs-zona${arrastrando ? ' activa' : ''}`}
          onDragOver={(e) => { e.preventDefault(); setArrastrando(true) }}
          onDragLeave={() => setArrastrando(false)}
          onDrop={(e) => { e.preventDefault(); setArrastrando(false); elegir(e.dataTransfer.files?.[0]) }}
        >
          <input type="file" accept="audio/*,video/*,.mp3,.wav,.m4a,.mp4,.ogg,.flac,.webm,.mov,.mkv"
                 onChange={(e) => elegir(e.target.files?.[0])} />
          <strong>{archivo ? archivo.name : 'Arrastre aquí un audio o video de referencia, o haga clic para elegirlo'}</strong>
          <span className="nota">
            {archivo ? `${(archivo.size / 1048576).toFixed(1)} MB · ${total ? `dura ${mmss(total)}` : 'leyendo duración…'}`
                     : 'Una sola persona hablando, sin música si es posible. Hasta 100 MB.'}
          </span>
        </label>

        {archivo && (
          <>
            <FormaDeOnda key={`${archivo.name}-${archivo.size}-${archivo.lastModified}`} archivo={archivo}
                         inicio={Number.isFinite(inicio) ? inicio : 0} duracion={duracion} alConocerDuracion={alConocerDuracion} />
            <div className="vs-rejilla">
              <label>Inicio del tramo (mm:ss)
                <input className="vs-campo" value={inicioTxt} onChange={(e) => setInicioTxt(e.target.value)} inputMode="numeric" />
              </label>
              <label>Duración del tramo: {duracion} s
                <input type="range" min="5" max={MAX_MUESTRA} step="1" value={duracion} onChange={(e) => setDuracion(Number(e.target.value))} />
              </label>
            </div>
            {total > 0 && (
              <input type="range" className="vs-recorrido" aria-label="Mover el inicio del tramo" min="0" max={Math.max(0, Math.floor(total - 5))}
                     step="1" value={Number.isFinite(inicio) ? Math.min(inicio, total) : 0} onChange={(e) => setInicioTxt(mmss(Number(e.target.value)))} />
            )}
            {!Number.isFinite(inicio) && <p className="error">Escriba el inicio como 90, 1:30 o 1:02:03.</p>}
            {fueraDeRango && <p className="error">El inicio está después del final del archivo ({mmss(total)}).</p>}
            <p className="nota">XTTS usa unos 30 s de referencia: elija un tramo limpio, con una sola voz y sin música.</p>
          </>
        )}

        <div className="vs-rejilla">
          <label>Motor de clonación
            <select className="vs-campo" disabled><option>XTTS-v2 (Coqui) · Voice Studio</option></select>
          </label>
          <label>Nombre de la voz
            <input className="vs-campo" value={nombre} maxLength={80} onChange={(e) => setNombre(e.target.value)} placeholder="Voz clonada 1" />
          </label>
          <label className="vs-ancho">Origen de la muestra (para la metodología)
            <input className="vs-campo" value={origen} maxLength={300} onChange={(e) => setOrigen(e.target.value)}
                   placeholder="Grabación propia, 01/12/2026, micrófono del laboratorio" />
          </label>
        </div>
        <label className="check">
          <input type="checkbox" checked={aislar} onChange={(e) => setAislar(e.target.checked)} />
          <span>Separar la voz del fondo con Demucs (más lento; recomendado si hay música o ruido)</span>
        </label>
        <label className="check">
          <input type="checkbox" checked={permiso} onChange={(e) => setPermiso(e.target.checked)} />
          <span>Tengo permiso de la persona para usar su voz en este estudio.</span>
        </label>
        {avance ? <Avance {...avance} /> : <button disabled={!listo}>Extraer voz</button>}
        {deshabilitado && !avance && <p className="nota">Conecte Voice Studio para continuar.</p>}
        {error && <p role="alert" className="error">{error}</p>}
      </form>
    </section>
  )
}

// ── 3 · Voces disponibles ──────────────────────────────────────────────────
function FilaVoz({ clave, voz, alBorrar }) {
  const [escuchar, setEscuchar] = useState(false)
  const [confirmar, setConfirmar] = useState(false)
  const cargar = useCallback(() => voiceStudio.muestra(clave, voz.id), [clave, voz.id])
  return (
    <tr>
      <td><strong>{voz.name}</strong><br /><span className="nota">{voz.origin || 'Sin origen registrado'}</span></td>
      <td>{tiempo(voz.duration)}</td>
      <td>{voz.segment ? `${mmss(voz.segment.start)} · ${voz.segment.duration} s` : '—'}</td>
      <td>{voz.isolated ? 'Demucs' : 'Solo limpieza'}</td>
      <td className="vs-acciones">
        {escuchar ? <AudioProtegido cargar={cargar} /> : <button className="chico secundario" onClick={() => setEscuchar(true)}>Escuchar</button>}
        {confirmar
          ? <><button className="chico peligro" onClick={() => alBorrar(voz.id)}>Sí, borrar</button>
              <button className="chico secundario" onClick={() => setConfirmar(false)}>No</button></>
          : <button className="chico secundario" onClick={() => setConfirmar(true)}>Borrar</button>}
      </td>
    </tr>
  )
}

// ── 4 · Generar el guion con una voz ──────────────────────────────────────
function Generar({ clave, voces, deshabilitado }) {
  const [vozId, setVozId] = useState('')
  const [texto, setTexto] = useState('')
  const [idioma, setIdioma] = useState('es')
  const [velocidad, setVelocidad] = useState(1)
  const [semilla, setSemilla] = useState(42)
  const [avance, setAvance] = useState(null)
  const [resultado, setResultado] = useState(null)
  const [error, setError] = useState('')
  // D-16 fase 2: el WAV generado pasa a «Voces del experimento» (A2) con análisis, PSOLA opcional y certificación
  const [paraEnviar, setParaEnviar] = useState(null)
  const [preparando, setPreparando] = useState(false)
  const vivo = useRef(true)
  useEffect(() => () => { vivo.current = false }, [])

  // La voz elegida se deriva: si se borra, se usa la primera disponible
  const voz = voces.find((v) => v.id === vozId) ?? voces[0]
  const listo = voz && texto.trim() && !avance && !deshabilitado

  async function generar(e) {
    e.preventDefault()
    setError(''); setResultado(null); setParaEnviar(null)
    try {
      setAvance({ etiqueta: 'En cola', pct: 0 })
      const { job_id: trabajo } = await voiceStudio.sintetizar(clave,
        { vozId: voz.id, texto: texto.trim(), idioma, semilla: Number(semilla), velocidad: Number(velocidad) })
      const r = await esperarTrabajo(clave, trabajo,
        (t) => setAvance({ etiqueta: t.stage || 'Generando', pct: Math.round(t.progress ?? 0), eta: t.eta }), vivo)
      if (!vivo.current) return
      // D-15: los metadatos son opcionales (un main.py antiguo en Colab no tiene /api/audio/{id}/meta)
      const meta = await voiceStudio.metadatos(clave, trabajo).catch(() => null)
      if (vivo.current) setResultado({ trabajo, duracion: r?.duration, meta, voz: voz.name })
    } catch (err) {
      if (vivo.current) setError(mensaje(err))
    } finally {
      if (vivo.current) setAvance(null)
    }
  }

  const cargarAudio = useCallback(() => voiceStudio.audio(clave, resultado?.trabajo), [clave, resultado?.trabajo])
  const urlMeta = useMemo(() => (resultado
    ? URL.createObjectURL(new Blob([JSON.stringify(resultado.meta, null, 2)], { type: 'application/json' }))
    : null), [resultado])
  useEffect(() => () => { if (urlMeta) URL.revokeObjectURL(urlMeta) }, [urlMeta])
  const base = resultado ? `${(resultado.voz || 'voz').replace(/[^\w-]+/g, '_')}_${resultado.trabajo}` : ''

  async function prepararEnvio() {
    setPreparando(true); setError('')
    try {
      const blob = await voiceStudio.audio(clave, resultado.trabajo)
      if (vivo.current) setParaEnviar(new File([blob], `${base}.wav`, { type: blob.type || 'audio/wav' }))
    } catch (err) {
      if (vivo.current) setError(`No se pudo descargar el audio de Colab: ${mensaje(err)}`)
    } finally {
      if (vivo.current) setPreparando(false)
    }
  }

  return (
    <section className="tarjeta ancha">
      <h2>3 · Generar el guion con una voz</h2>
      {voces.length === 0 ? <p className="nota">Primero extraiga una voz.</p> : (
        <form onSubmit={generar}>
          <div className="vs-rejilla">
            <label>Voz
              <select className="vs-campo" value={voz?.id ?? ''} onChange={(e) => setVozId(e.target.value)}>
                {voces.map((v) => <option key={v.id} value={v.id}>{v.name}</option>)}
              </select>
            </label>
            <label>Idioma
              <select className="vs-campo" value={idioma} onChange={(e) => setIdioma(e.target.value)}>
                <option value="es">Español</option><option value="en">English</option><option value="pt">Português</option>
              </select>
            </label>
            <label>Velocidad: {Number(velocidad).toFixed(2)}×
              <input type="range" min="0.5" max="2" step="0.05" value={velocidad} onChange={(e) => setVelocidad(e.target.value)} />
            </label>
            <label>Semilla (mismo valor = mismo audio)
              <input className="vs-campo" type="number" min="0" value={semilla} onChange={(e) => setSemilla(e.target.value)} />
            </label>
          </div>
          <label className="vs-bloque">Guion
            <textarea className="vs-campo" rows="6" maxLength={5000} value={texto} onChange={(e) => setTexto(e.target.value)}
                      placeholder="Pegue aquí el guion del estudio (tools/audio-pipeline/guion.txt)." />
          </label>
          <p className="nota">{texto.trim() ? texto.trim().split(/\s+/).length : 0} palabras · {texto.length}/5000 caracteres. Para igualar la duración con las otras voces (±1 s) ajuste la velocidad.</p>
          {avance ? <Avance {...avance} /> : <button disabled={!listo}>Generar audio</button>}
          {error && <p role="alert" className="error">{error}</p>}
        </form>
      )}
      {resultado && (
        <div className="vs-resultado">
          <p><strong>Listo:</strong> {resultado.voz} · {tiempo(resultado.duracion)} · semilla {resultado.meta?.seed} · velocidad {resultado.meta?.speed}×</p>
          <AudioProtegido cargar={cargarAudio} nombreDescarga={`${base}.wav`} />
          {resultado.meta ? <p className="nota">
            <a href={urlMeta} download={`${base}.json`}>Descargar metadatos (JSON)</a> · SHA-256 {resultado.meta?.audio_sha256?.slice(0, 12)}…
          </p> : <p className="aviso">Sin metadatos: Colab usa un main.py antiguo. Suba el de Modulo_Extraccion del repo.</p>}
          {/* D-16 fase 2: antes de usarla en el test se mide y certifica como las demás voces */}
          {!paraEnviar && (
            <button type="button" className="secundario" onClick={prepararEnvio} disabled={preparando}>
              {preparando ? 'Descargando de Colab…' : 'Enviar a voces del experimento'}
            </button>
          )}
          {paraEnviar && (
            <>
              <h3>Certificar como voz del experimento</h3>
              <CertificarPista token={clave} archivo={paraEnviar} origen="Clonada"
                               nombreInicial={`Clonada · ${resultado.voz ?? ''}`.trim()} vozTts={resultado.voz} />
            </>
          )}
        </div>
      )}
    </section>
  )
}

async function consultar(clave) {
  try {
    const estado = await voiceStudio.estado(clave)
    return { estado, voces: estado.conectado ? await voiceStudio.voces(clave) : [] }
  } catch (error) {
    return { error }
  }
}

export default function VozDesdeAudioView() {
  const { token: clave, salir } = useOutletContext()
  const [estado, setEstado] = useState(null)
  const [voces, setVoces] = useState([])
  const [error, setError] = useState('')

  // Estado de la conexión y voces; el resultado se aplica con «aplicar» (lo usan el efecto y los botones)
  const aplicar = useCallback((r) => {
    if (r.error) {
      if (r.error.status === 401) { salir(); return }
      setError(mensaje(r.error))
      return
    }
    setEstado(r.estado); setVoces(r.voces); setError('')
  }, [salir])
  const recargar = useCallback(async (c) => aplicar(await consultar(c)), [aplicar])

  useEffect(() => {
    let vivo = true
    consultar(clave).then((r) => { if (vivo) aplicar(r) })
    return () => { vivo = false }
  }, [clave, aplicar])

  async function borrar(id) {
    try { await voiceStudio.borrarVoz(clave, id); setVoces((vs) => vs.filter((v) => v.id !== id)) }
    catch (e) { setError(mensaje(e)) }
  }

  const conectado = !!estado?.conectado
  return (
    <div className="pila vs">
      <header>
        <Link to="/admin" className="nota">← Dashboard</Link>
        <h1>Voz a partir de un audio</h1>
        <p className="nota">
          Clonación de voz (D-15): se extrae la voz de un audio o video de referencia y se genera el guion con esa voz.
          Las voces generadas siguen el mismo proceso que las sintéticas (medición de F0, normalización y certificación) antes de usarse en el test.
        </p>
      </header>
      {error && <p role="alert" className="error">{error}</p>}
      <Conexion clave={clave} estado={estado} alCambiar={(est) => { setEstado(est); if (est.conectado) recargar(clave) }} />
      <Extraer clave={clave} deshabilitado={!conectado} alTerminar={() => recargar(clave)} />
      <section className="tarjeta ancha">
        <div className="vs-cabecera">
          <h2>2 · Voces disponibles en Voice Studio</h2>
          <button className="chico secundario" onClick={() => recargar(clave)} disabled={!conectado}>Actualizar</button>
        </div>
        {voces.length === 0 ? <p className="nota">{conectado ? 'Aún no hay voces.' : 'Sin conexión con Voice Studio.'}</p> : (
          <table>
            <thead><tr><th>Voz</th><th>Muestra</th><th>Tramo</th><th>Limpieza</th><th>Acciones</th></tr></thead>
            <tbody>{voces.map((v) => <FilaVoz key={v.id} clave={clave} voz={v} alBorrar={borrar} />)}</tbody>
          </table>
        )}
      </section>
      <Generar clave={clave} voces={voces} deshabilitado={!conectado} />
    </div>
  )
}
