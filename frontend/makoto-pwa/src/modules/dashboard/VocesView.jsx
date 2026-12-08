import { useCallback, useEffect, useRef, useState } from 'react'
import { Link, useOutletContext } from 'react-router-dom'
import { voces as api } from '../../services/api.js'

// D-16 · Pantalla A2 «Voces del experimento» (Figma, Tarjeta 1).
//  · Subir pistas ya sintetizadas: el servidor las mide con Praat (F0, duración, intensidad), las iguala a 70 dB,
//    las pasa a MP3 y las certifica con los criterios de T2-04. Quedan INACTIVAS hasta que el administrador las active.
//  · Elegir qué voces escuchan los participantes y su orden base (fila 1 del cuadrado latino de Williams).
//  · Si ya hay participantes, cambiar el conjunto pide confirmación: cada sesión conserva sus voces y su orden.
// El rol Investigador ve la lista y escucha las voces, pero no puede cambiar nada.

const MAX_SUBIDA = 50 * 1024 * 1024
// D-19: ElevenLabs y Gemini (Google AI Studio) generadas desde el panel
const ORIGENES = { Azure: 'Azure', Subida: 'Pista subida', Grabacion: 'Grabación', Clonada: 'Clonada (XTTS)', ElevenLabs: 'ElevenLabs', Gemini: 'Google AI Studio' }
const NIVELES = { Grave: 'Grave', Neutra: 'Neutra', Aguda: 'Aguda' }

const num = (v, dec = 1) => (v == null ? '—' : Number(v).toLocaleString('es', { minimumFractionDigits: dec, maximumFractionDigits: dec }))
/* «es-EC-AndreaNeural» → «Azure · Andrea» (como en Figma A2) */
const origen = (v) => {
  const voz = v.vozTts?.match(/^[a-z]{2}-[A-Z]{2}-(.+?)Neural$/)?.[1]
  return v.origen === 'Azure' && voz ? `Azure · ${voz}` : (ORIGENES[v.origen] ?? v.origen)
}
/* Errores de validación de ASP.NET (400) traen «errors»: se muestra el primero, que es el útil */
const mensaje = (e) => {
  if (e?.status === 401) return 'La sesión venció. Vuelva a iniciar sesión.'
  const errores = e?.problem?.errors && Object.values(e.problem.errors).flat()
  return errores?.length ? errores[0] : e?.message || 'Error desconocido'
}
/* Código sugerido a partir del nombre del archivo: «voz propia josé.wav» → «VOZ_PROPIA_JOSE» */
const codigoDesde = (nombre) => nombre.replace(/\.[^.]+$/, '').normalize('NFD').replace(/[̀-ͯ]/g, '')
  .toUpperCase().replace(/[^A-Z0-9]+/g, '_').replace(/^_+|_+$/g, '').slice(0, 20)

function Estado({ voz }) {
  const ok = voz.estado === 'Certificada'
  return (
    <span className={`estado ${ok ? 'ok' : 'mal'}`} title={voz.observaciones ?? undefined}>
      {voz.estado}
    </span>
  )
}

/** Formulario de subida (solo Admin). Al terminar llama a alSubir(resultado). */
function Subir({ token, alSubir, deshabilitado }) {
  const [archivo, setArchivo] = useState(null)
  const [arrastrando, setArrastrando] = useState(false)
  const [codigo, setCodigo] = useState('')
  const [nombre, setNombre] = useState('')
  const [genero, setGenero] = useState('')
  const [nivel, setNivel] = useState('')
  const [f0, setF0] = useState('')
  const [avance, setAvance] = useState(null)       // null | 0–100 (subida) | 'praat'
  const [error, setError] = useState('')
  const vivo = useRef(true)
  useEffect(() => () => { vivo.current = false }, [])

  function elegir(f) {
    if (!f) return
    setError('')
    if (f.size > MAX_SUBIDA) { setError('El archivo supera los 50 MB.'); return }
    setArchivo(f)
    setCodigo((c) => c || codigoDesde(f.name))
  }

  async function enviar(e) {
    e.preventDefault()
    setError('')
    const datos = new FormData()
    datos.append('archivo', archivo)
    datos.append('codigo', codigo.trim())
    if (nombre.trim()) datos.append('nombre', nombre.trim())
    datos.append('genero', genero)
    if (nivel) datos.append('nivel', nivel)
    if (f0) datos.append('f0ObjetivoHz', f0)
    datos.append('origen', 'Subida')
    setAvance(0)
    try {
      const r = await api.subir(token, datos, (p) => vivo.current && setAvance(p >= 100 ? 'praat' : p))
      if (!vivo.current) return
      setArchivo(null); setCodigo(''); setNombre(''); setNivel(''); setF0('')
      alSubir(r)
    } catch (err) {
      if (vivo.current) setError(mensaje(err))
    } finally {
      if (vivo.current) setAvance(null)
    }
  }

  const ocupado = avance !== null
  return (
    <form onSubmit={enviar}>
      <label
        className={`vs-zona${arrastrando ? ' activa' : ''}`}
        onDragOver={(e) => { e.preventDefault(); setArrastrando(true) }}
        onDragLeave={() => setArrastrando(false)}
        onDrop={(e) => { e.preventDefault(); setArrastrando(false); elegir(e.dataTransfer.files?.[0]) }}
      >
        <input type="file" accept="audio/*,.mp3,.wav,.m4a,.ogg,.flac,.webm" disabled={deshabilitado || ocupado}
               onChange={(e) => { elegir(e.target.files?.[0]); e.target.value = '' }} />
        <strong>{archivo ? archivo.name : 'Arrastra aquí archivos MP3 o WAV, o haz clic para elegirlos'}</strong>
        <span className="nota">
          {archivo ? `${(archivo.size / 1048576).toFixed(1)} MB`
            : 'Cada archivo se mide con Praat (F0, duración, intensidad) y se normaliza a 70 dB antes de activarse.'}
        </span>
      </label>

      {archivo && (
        <>
          <div className="vs-rejilla">
            <label>Código
              <input className="vs-campo" value={codigo} onChange={(e) => setCodigo(e.target.value.toUpperCase())}
                     required pattern="[A-Z0-9_]{2,20}" title="De 2 a 20 mayúsculas, números o «_»" maxLength={20} />
            </label>
            <label>Nombre (opcional)
              <input className="vs-campo" value={nombre} onChange={(e) => setNombre(e.target.value)} maxLength={80}
                     placeholder="Voz propia · José" />
            </label>
            <label>Género de la voz
              <select className="vs-campo" value={genero} onChange={(e) => setGenero(e.target.value)} required>
                <option value="">Elegir…</option>
                <option value="Femenino">Femenino</option>
                <option value="Masculino">Masculino</option>
              </select>
            </label>
            <label>Nivel de F0 (opcional)
              <select className="vs-campo" value={nivel} onChange={(e) => setNivel(e.target.value)}>
                <option value="">Fuera del diseño 2×3</option>
                {Object.entries(NIVELES).map(([k, t]) => <option key={k} value={k}>{t}</option>)}
              </select>
            </label>
            <label>F0 objetivo (Hz, opcional)
              <input className="vs-campo" type="number" min="60" max="400" step="0.5" value={f0}
                     onChange={(e) => setF0(e.target.value)} placeholder="Solo comprueba la tolerancia" />
            </label>
          </div>
          <p className="nota">
            La pista no se modifica en tono: si indicas un F0 objetivo, solo se comprueba que el F0 medido quede dentro de la
            tolerancia. Para llevar una grabación a un F0 concreto usa <Link to="/admin/voces-personalizadas">Voces personalizadas</Link>.
          </p>
          <div className="vs-acciones">
            <button type="submit" disabled={deshabilitado || ocupado || !genero}>
              {avance === 'praat' ? 'Midiendo con Praat…' : ocupado ? `Subiendo ${avance} %` : 'Subir y certificar'}
            </button>
            <button type="button" className="secundario" disabled={ocupado} onClick={() => { setArchivo(null); setCodigo('') }}>
              Cancelar
            </button>
          </div>
          {typeof avance === 'number' && <div className="barra-avance vs-avance"><i style={{ width: `${avance}%` }} /></div>}
        </>
      )}
      {error && <p role="alert" className="error">{error}</p>}
    </form>
  )
}

/** Reproduce el MP3 certificado de una voz (se descarga con la sesión del panel, como blob). */
function Escuchar({ token, voz }) {
  const [url, setUrl] = useState(null)
  const [cargando, setCargando] = useState(false)
  useEffect(() => () => { if (url) URL.revokeObjectURL(url) }, [url])

  async function cargar() {
    setCargando(true)
    try { setUrl(URL.createObjectURL(await api.audio(token, voz.id))) } catch { setUrl(null) } finally { setCargando(false) }
  }

  if (!voz.tieneAudio) return null
  return url
    ? <audio src={url} controls autoPlay preload="auto" className="voz-audio" />
    : <button className="chico secundario" onClick={cargar} disabled={cargando} aria-label={`Escuchar ${voz.codigo}`}>
        {cargando ? '…' : '▶'}
      </button>
}

export default function VocesView() {
  const { token, rol, salir } = useOutletContext()
  const esAdmin = rol === 'Admin'
  const [datos, setDatos] = useState(null)      // respuesta del servidor
  const [orden, setOrden] = useState([])        // ids en el orden que se está editando
  const [activas, setActivas] = useState(() => new Set())
  const [error, setError] = useState('')
  const [aviso, setAviso] = useState('')
  const [confirmar, setConfirmar] = useState(null)   // problema 409 con requiereConfirmacion
  const [guardando, setGuardando] = useState(false)
  const [ultimo, setUltimo] = useState(null)         // resultado de la última subida

  const aplicar = useCallback((d) => {
    setDatos(d)
    setOrden(d.voces.map((v) => v.id))
    setActivas(new Set(d.voces.filter((v) => v.activa).map((v) => v.id)))
  }, [])

  const alFallar = useCallback((e) => {
    if (e.status === 401) salir()
    else setError(mensaje(e))
  }, [salir])

  useEffect(() => {
    let vivo = true
    api.listar(token).then((d) => vivo && aplicar(d)).catch((e) => vivo && alFallar(e))
    return () => { vivo = false }
  }, [token, aplicar, alFallar])

  if (!datos) {
    return (
      <div className="pila panel">
        <section className="tarjeta ancha"><p className="nota">{error || 'Cargando voces…'}</p></section>
      </div>
    )
  }

  const porId = new Map(datos.voces.map((v) => [v.id, v]))
  const lista = orden.map((id) => porId.get(id)).filter(Boolean)
  const cambios = orden.join() !== datos.voces.map((v) => v.id).join()
    || datos.voces.some((v) => v.activa !== activas.has(v.id))
  const duraciones = lista.filter((v) => activas.has(v.id)).map((v) => v.duracionSegundos ?? 0)
  const diferencia = duraciones.length > 1 ? Math.max(...duraciones) - Math.min(...duraciones) : 0
  const p = datos.parametros
  // «Voz 1…n»: posición de cada voz activa en el orden base (lo que verá el participante en la fila 1)
  const etiquetas = new Map(orden.filter((id) => activas.has(id)).map((id, k) => [id, `Voz ${k + 1}`]))

  function mover(i, delta) {
    const j = i + delta
    if (j < 0 || j >= orden.length) return
    const nuevo = [...orden]
    ;[nuevo[i], nuevo[j]] = [nuevo[j], nuevo[i]]
    setOrden(nuevo)
  }

  function alternar(id) {
    const nuevo = new Set(activas)
    if (nuevo.has(id)) nuevo.delete(id)
    else nuevo.add(id)
    setActivas(nuevo)
  }

  async function guardar(confirmado = false) {
    setGuardando(true); setError(''); setAviso('')
    try {
      const d = await api.guardarConjunto(token, orden, orden.filter((id) => activas.has(id)), confirmado)
      aplicar(d); setConfirmar(null)
      setAviso('Cambios guardados. Los próximos participantes escucharán estas voces en este orden base.')
    } catch (e) {
      if (e.status === 409 && e.problem?.requiereConfirmacion) setConfirmar(e.problem)
      else alFallar(e)
    } finally { setGuardando(false) }
  }

  async function eliminar(v) {
    setError(''); setAviso('')
    try {
      await api.eliminar(token, v.id)
      aplicar(await api.listar(token))
      setAviso(`Se eliminó ${v.codigo}.`)
    } catch (e) { alFallar(e) }
  }

  async function alSubir(r) {
    setUltimo(r)
    try { aplicar(await api.listar(token)) } catch (e) { alFallar(e) }
  }

  return (
    <div className="pila panel">
      <section className="tarjeta ancha">
        <Link to="/admin" className="nota">← Dashboard</Link>
        <h1>Voces del experimento</h1>
        <p className="nota">
          Las voces activas se reproducen a cada participante en orden contrabalanceado (cuadrado latino). El orden de
          esta lista es el orden base: muévelo con ↑ ↓.
        </p>
        {!datos.procesadorDisponible && (
          <p className="aviso-texto">
            El procesador de audio (Python + Praat) no está instalado en este servidor: puedes ver y activar voces, pero no subir nuevas.
          </p>
        )}
      </section>

      {esAdmin && (
        <section className="tarjeta ancha">
          <h2>Subir pistas</h2>
          <Subir token={token} alSubir={alSubir} deshabilitado={!datos.procesadorDisponible} />
          {ultimo && (
            <div className="vs-resultado" role="status">
              <strong>{ultimo.voz.codigo}: {ultimo.voz.estado}</strong>
              <p className="nota">
                Original: F0 {num(ultimo.original.f0MedioHz)} Hz · {num(ultimo.original.duracionS)} s · {num(ultimo.original.intensidadDb)} dB.
                {' '}MP3 final: F0 {num(ultimo.final.f0MedioHz)} Hz · {num(ultimo.final.duracionS)} s · {num(ultimo.final.intensidadDb)} dB.
              </p>
              {ultimo.voz.observaciones && <p className="error">{ultimo.voz.observaciones}</p>}
              <p className="nota">Quedó inactiva al final de la lista: actívala y guarda para usarla en el test.</p>
            </div>
          )}
        </section>
      )}

      <section className="tarjeta ancha">
        <div className="vs-cabecera">
          <h2>Voces ({activas.size} activas de {lista.length})</h2>
          {(datos.sesionesCompletas > 0 || datos.sesionesEnCurso > 0) && (
            <span className="nota">{datos.sesionesCompletas} sesiones completas · {datos.sesionesEnCurso} en curso</span>
          )}
        </div>
        <div className="tabla-scroll" tabIndex={0} role="region" aria-label="Voces del experimento (tabla desplazable)">
          {/* D-23: en celular cada fila se muestra como tarjeta (data-label = encabezado de la columna) */}
          <table className="tabla-voces tabla-tarjetas">
            <thead>
              <tr>
                <th>Etiqueta</th><th>Código</th><th>Origen</th><th>F0 medido</th><th>Duración</th>
                <th>Certificación</th><th>Activa</th><th><span className="vs-oculto">Acciones</span></th>
              </tr>
            </thead>
            <tbody>
              {lista.map((v, i) => {
                const activa = activas.has(v.id)
                return (
                  <tr key={v.id} className={activa ? '' : 'inactiva'}>
                    <td data-label="Etiqueta">{etiquetas.get(v.id) ?? '—'}</td>
                    <td data-label="Código">
                      <strong>{v.codigo}</strong>
                      {v.nombre && <><br /><small className="nota">{v.nombre}</small></>}
                    </td>
                    <td data-label="Origen">{origen(v)}</td>
                    <td data-label="F0 medido" title={v.f0ObjetivoHz ? `Objetivo ${num(v.f0ObjetivoHz, 0)} Hz` : undefined}>
                      {v.f0MedidoHz != null ? `${num(v.f0MedidoHz)} Hz` : '—'}
                    </td>
                    <td data-label="Duración">{v.duracionSegundos != null ? `${num(v.duracionSegundos)} s` : '—'}</td>
                    <td data-label="Certificación"><Estado voz={v} /></td>
                    <td data-label="Activa">
                      <label className="interruptor" title={v.certificada ? '' : 'Solo se activan voces certificadas'}>
                        <input type="checkbox" checked={activa} onChange={() => alternar(v.id)}
                               disabled={!esAdmin || (!v.certificada && !activa)} aria-label={`Activar ${v.codigo}`} />
                        <span />
                      </label>
                    </td>
                    <td data-label="Acciones">
                      <div className="vs-acciones">
                        <Escuchar token={token} voz={v} />
                        {esAdmin && (
                          <>
                            <button className="chico secundario" onClick={() => mover(i, -1)} disabled={i === 0} aria-label={`Subir ${v.codigo}`}>↑</button>
                            <button className="chico secundario" onClick={() => mover(i, 1)} disabled={i === lista.length - 1} aria-label={`Bajar ${v.codigo}`}>↓</button>
                            {!v.activa && v.sesiones === 0 && (
                              <button className="chico peligro" onClick={() => eliminar(v)} aria-label={`Eliminar ${v.codigo}`}>✕</button>
                            )}
                          </>
                        )}
                      </div>
                    </td>
                  </tr>
                )
              })}
            </tbody>
          </table>
        </div>

        <p className="nota">
          Criterios: F0 a ±{num(p.toleranciaHz, 0)} Hz del objetivo y fuera de {num(p.bandaAmbiguaMinHz, 0)}–{num(p.bandaAmbiguaMaxHz, 0)} Hz;
          intensidad {num(p.intensidadDb, 0)} dB; duraciones de las activas con menos de {num(p.maxDiferenciaDuracionS)} s de diferencia
          {duraciones.length > 1 && ` (ahora ${num(diferencia, 2)} s)`}.
        </p>
        {diferencia > p.maxDiferenciaDuracionS && (
          <p className="error">Las voces activas difieren {num(diferencia, 2)} s en duración: desactiva la más larga o la más corta.</p>
        )}
        {error && <p role="alert" className="error">{error}</p>}
        {aviso && <p className="ok" role="status">{aviso}</p>}

        {confirmar && (
          <div className="vs-resultado" role="alertdialog" aria-labelledby="titulo-confirmar">
            <strong id="titulo-confirmar">{confirmar.title}</strong>
            <p>{confirmar.detail}</p>
            <div className="vs-acciones">
              <button className="peligro" onClick={() => guardar(true)} disabled={guardando}>Sí, cambiar el conjunto</button>
              <button className="secundario" onClick={() => setConfirmar(null)} disabled={guardando}>Cancelar</button>
            </div>
          </div>
        )}

        {esAdmin && (
          <div className="vs-acciones">
            <button className="secundario" onClick={() => aplicar(datos)} disabled={!cambios || guardando}>Descartar cambios</button>
            <button onClick={() => guardar(false)} disabled={!cambios || guardando || activas.size === 0}>
              {guardando ? 'Guardando…' : 'Guardar voces activas'}
            </button>
          </div>
        )}
      </section>
    </div>
  )
}
