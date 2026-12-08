import { useEffect, useRef, useState } from 'react'
import { Link } from 'react-router-dom'
import { voces as api } from '../../services/api.js'

// D-16 fase 2 · Formulario común de A4 (grabación propia) y A5 (voz clonada con Voice Studio):
//  1. «Analizar con Praat»: F0, duración e intensidad del audio, comparados con las voces activas (no guarda nada).
//  2. F0 objetivo: «Mantener original» o el de una celda del diseño (o uno propio); si se elige, el servidor
//     lleva el F0 medio al objetivo con PSOLA (Praat, overlap-add) sin cambiar la duración.
//  3. «Certificar y agregar»: igual a 70 dB, MP3, medición del MP3 final y huella. La voz queda INACTIVA en A2.

const num = (v, dec = 1) => (v == null ? '—' : Number(v).toLocaleString('es', { minimumFractionDigits: dec, maximumFractionDigits: dec }))
const mensaje = (e) => {
  if (e?.status === 401) return 'La sesión venció. Vuelva a iniciar sesión.'
  const errores = e?.problem?.errors && Object.values(e.problem.errors).flat()
  return errores?.length ? errores[0] : e?.message || 'Error desconocido'
}
/* «Voz propia · José» → «VOZ_PROPIA_JOSE» */
const codigoDesde = (texto) => texto.replace(/\.[^.]+$/, '').normalize('NFD').replace(/[̀-ͯ]/g, '')
  .toUpperCase().replace(/[^A-Z0-9]+/g, '_').replace(/^_+|_+$/g, '').slice(0, 20)

export default function CertificarPista({ token, archivo, origen, nombreInicial = '', vozTts, generoInicial = '', agente, alTerminar }) {
  const [nombre, setNombre] = useState(nombreInicial)
  const [codigo, setCodigo] = useState(codigoDesde(nombreInicial || archivo.name))
  const [genero, setGenero] = useState(generoInicial)
  const [nivel, setNivel] = useState('')
  const [objetivo, setObjetivo] = useState('')          // '' = mantener original · '175' · 'otro'
  const [otro, setOtro] = useState('')
  const [celdas, setCeldas] = useState([])              // F0 objetivo de las voces del diseño 2×3
  const [analisis, setAnalisis] = useState(null)
  const [avance, setAvance] = useState(null)            // null | 'analizar' | 'certificar' | 0–100
  const [error, setError] = useState('')
  const [resultado, setResultado] = useState(null)
  const vivo = useRef(true)
  useEffect(() => () => { vivo.current = false }, [])

  // Objetivos sugeridos: los F0 de las celdas (voces con nivel y objetivo), por género
  useEffect(() => {
    let activo = true
    api.listar(token).then((d) => activo && setCeldas(d.voces.filter((v) => v.nivel && v.f0ObjetivoHz))).catch(() => {})
    return () => { activo = false }
  }, [token])

  const f0Objetivo = objetivo === 'otro' ? Number(otro) || null : objetivo ? Number(objetivo) : null
  const sugeridos = celdas.filter((c) => c.genero === genero)
  const ocupado = avance !== null

  async function analizar() {
    setError(''); setAnalisis(null); setAvance('analizar')
    const datos = new FormData()
    datos.append('archivo', archivo, archivo.name)
    datos.append('genero', genero)
    try {
      const r = await api.analizar(token, datos)
      if (vivo.current) setAnalisis(r)
    } catch (e) { if (vivo.current) setError(mensaje(e)) } finally { if (vivo.current) setAvance(null) }
  }

  async function certificar(e) {
    e.preventDefault()
    setError(''); setAvance(0)
    const datos = new FormData()
    datos.append('archivo', archivo, archivo.name)
    datos.append('codigo', codigo.trim())
    if (nombre.trim()) datos.append('nombre', nombre.trim())
    datos.append('genero', genero)
    if (nivel) datos.append('nivel', nivel)
    if (f0Objetivo) { datos.append('f0ObjetivoHz', String(f0Objetivo)); datos.append('ajustarF0', 'true') }
    datos.append('origen', origen)
    if (vozTts) datos.append('vozTts', vozTts.slice(0, 100))
    // D-25: voz del agente heredada de la toma (ElevenLabs o Gemini)
    if (agente?.proveedor && agente.vozId) {
      datos.append('agenteProveedor', agente.proveedor)
      datos.append('agenteVozId', agente.vozId.slice(0, 100))
      if (agente.vozNombre) datos.append('agenteVozNombre', agente.vozNombre.slice(0, 100))
    }
    try {
      const r = await api.subir(token, datos, (p) => vivo.current && setAvance(p >= 100 ? 'certificar' : p))
      if (vivo.current) { setResultado(r); alTerminar?.(r) }
    } catch (err) { if (vivo.current) setError(mensaje(err)) } finally { if (vivo.current) setAvance(null) }
  }

  if (resultado) {
    const v = resultado.voz
    return (
      <div className="vs-resultado" role="status">
        <strong>{v.codigo}: {v.estado}</strong>
        <p className="nota">
          Original: F0 {num(resultado.original.f0MedioHz)} Hz · {num(resultado.original.duracionS)} s.
          {' '}MP3 final{resultado.psola ? ' (PSOLA)' : ''}: F0 {num(resultado.final.f0MedioHz)} Hz · {num(resultado.final.duracionS)} s · {num(resultado.final.intensidadDb)} dB.
        </p>
        {v.observaciones && <p className="error">{v.observaciones}</p>}
        <p className="nota">Quedó inactiva en <Link to="/admin/voces">Voces del experimento</Link>: actívala allí para usarla en el test.</p>
      </div>
    )
  }

  const a = analisis
  const p = a?.parametros
  const factor = a && f0Objetivo ? f0Objetivo / a.original.f0MedioHz : null
  return (
    <form onSubmit={certificar}>
      <div className="vs-rejilla">
        <label>Nombre de la voz
          <input className="vs-campo" value={nombre} maxLength={80} placeholder="Voz propia · José"
                 onChange={(e) => { setNombre(e.target.value); setCodigo(codigoDesde(e.target.value)) }} />
        </label>
        <label>Código
          <input className="vs-campo" value={codigo} onChange={(e) => setCodigo(e.target.value.toUpperCase())}
                 required pattern="[A-Z0-9_]{2,20}" title="De 2 a 20 mayúsculas, números o «_»" maxLength={20} />
        </label>
        <label>Género
          <select className="vs-campo" value={genero} required
                  onChange={(e) => { setGenero(e.target.value); setAnalisis(null); setObjetivo('') }}>
            <option value="">Elegir…</option>
            <option value="Femenino">Femenino</option>
            <option value="Masculino">Masculino</option>
          </select>
        </label>
        <label>F0 objetivo (opcional)
          <select className="vs-campo" value={objetivo} onChange={(e) => setObjetivo(e.target.value)} disabled={!genero}>
            <option value="">Mantener original</option>
            {sugeridos.map((c) => <option key={c.id} value={String(c.f0ObjetivoHz)}>{c.codigo} · {num(c.f0ObjetivoHz, 0)} Hz</option>)}
            <option value="otro">Otro…</option>
          </select>
        </label>
        {objetivo === 'otro' && (
          <label>F0 objetivo (Hz)
            <input className="vs-campo" type="number" min="60" max="400" step="0.5" value={otro} onChange={(e) => setOtro(e.target.value)} required />
          </label>
        )}
        <label>Nivel en el diseño (opcional)
          <select className="vs-campo" value={nivel} onChange={(e) => setNivel(e.target.value)}>
            <option value="">Fuera del diseño 2×3</option>
            <option value="Grave">Grave</option><option value="Neutra">Neutra</option><option value="Aguda">Aguda</option>
          </select>
        </label>
      </div>

      {a && (
        <div className="vs-resultado" role="status">
          <p>
            <strong>Análisis con Praat:</strong> F0 medio {num(a.original.f0MedioHz)} Hz · duración {num(a.original.duracionS)} s ·
            intensidad {num(a.original.intensidadDb)} dB
          </p>
          <p className="nota">
            Se normalizará a {num(p.intensidadDb, 0)} dB.
            {a.diferenciaDuracionS == null ? ' Todavía no hay voces activas para comparar la duración.'
              : Math.abs(a.diferenciaDuracionS) > p.maxDiferenciaDuracionS
                ? ` La duración difiere ${num(Math.abs(a.diferenciaDuracionS))} s de las voces activas (máximo ${num(p.maxDiferenciaDuracionS, 0)} s): puedes volver a grabar a otro ritmo o certificarla igual y no activarla.`
                : ` La duración está a ${num(Math.abs(a.diferenciaDuracionS))} s de las voces activas (máximo ${num(p.maxDiferenciaDuracionS, 0)} s).`}
          </p>
          {factor && (
            <p className={factor < 0.75 || factor > 1.33 ? 'error' : 'nota'}>
              El F0 se llevará de {num(a.original.f0MedioHz)} a {num(f0Objetivo)} Hz con PSOLA (×{num(factor, 2)}), sin cambiar la duración.
              {(factor < 0.75 || factor > 1.33) && ' Un cambio tan grande suele sonar artificial: considera otra voz o grabar en un tono más cercano.'}
            </p>
          )}
          {f0Objetivo && f0Objetivo + p.toleranciaHz >= p.bandaAmbiguaMinHz && f0Objetivo - p.toleranciaHz <= p.bandaAmbiguaMaxHz && (
            <p className="error">{num(f0Objetivo, 0)} Hz está en la banda ambigua {num(p.bandaAmbiguaMinHz, 0)}–{num(p.bandaAmbiguaMaxHz, 0)} Hz: no se certificará.</p>
          )}
        </div>
      )}

      <div className="vs-acciones">
        <button type="button" className="secundario" onClick={analizar} disabled={!genero || ocupado}>
          {avance === 'analizar' ? 'Analizando…' : 'Analizar con Praat'}
        </button>
        <button type="submit" disabled={!genero || ocupado || (objetivo === 'otro' && !Number(otro))}>
          {avance === 'certificar' ? (f0Objetivo ? 'Ajustando F0 y certificando…' : 'Certificando…')
            : typeof avance === 'number' ? `Subiendo ${avance} %` : 'Certificar y agregar'}
        </button>
      </div>
      {typeof avance === 'number' && <div className="barra-avance vs-avance"><i style={{ width: `${avance}%` }} /></div>}
      {error && <p role="alert" className="error">{error}</p>}
    </form>
  )
}
