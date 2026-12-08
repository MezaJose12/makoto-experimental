import { useEffect, useRef, useState } from 'react'
import { Link, useOutletContext } from 'react-router-dom'
import { generacion } from '../../services/api.js'
import { GUION } from '../experimento/estimulo.js'
import CertificarPista from './CertificarPista.jsx'

// D-19 · Pantalla «Generar voz con IA» (Tarjeta 2, solo Admin).
//  1. Proveedor: ElevenLabs o Google AI Studio (Gemini TTS). Las claves viven en Render, nunca aquí.
//  2. Voz, modelo y ajustes. El texto es el guion del estudio (todas las voces dicen lo mismo, D-05).
//  3. «Generar toma»: el audio vuelve al panel para escucharlo; se pueden generar varias y compararlas.
//  4. «Usar esta toma»: pasa al mismo formulario de certificación de A4 (Praat, PSOLA al F0 de la celda,
//     70 dB, SHA-256). La voz queda INACTIVA en «Voces» hasta activarla. Nada entra al estudio sin certificar.

const ESTILO_GEMINI = 'Habla en español latinoamericano neutro, con tono cálido, calmado y empático, a un ritmo pausado.'
const MAX_TOMAS = 8
// D-19: idiomas para filtrar las voces de ElevenLabs (código ISO 639-1 que entiende su API)
const IDIOMAS = [['es', 'Español'], ['', 'Todos los idiomas'], ['en', 'Inglés'], ['pt', 'Portugués']]
// D-19: con el plan gratuito de ElevenLabs solo las voces predeterminadas («premade») se pueden usar por la API;
// las de la biblioteca exigen un plan de pago. El filtro no borra nada: solo oculta las que fallarían.
const DISPONIBILIDAD = [['todas', 'Todas mis voces'], ['gratis', 'Solo las que funcionan con el plan gratuito']]
const esPredeterminada = (v) => v.categoria === 'premade'
const GENERO = { female: 'Femenino', male: 'Masculino', femenino: 'Femenino', masculino: 'Masculino' }
const mensaje = (e) => {
  if (e?.status === 401) return 'La sesión venció. Vuelva a iniciar sesión.'
  const errores = e?.problem?.errors && Object.values(e.problem.errors).flat()
  return errores?.length ? errores[0] : e?.message || 'Error desconocido'
}

function Deslizador({ id, etiqueta, ayuda, min, max, paso, valor, onCambio, formato = (v) => v.toFixed(2) }) {
  return (
    <label className="vs-bloque" htmlFor={id}>
      {etiqueta} <output htmlFor={id}>{formato(valor)}</output>
      <input id={id} type="range" min={min} max={max} step={paso} value={valor} onChange={(e) => onCambio(Number(e.target.value))}
        aria-describedby={`${id}-ayuda`} className="vs-recorrido" />
      <span id={`${id}-ayuda`} className="nota">{ayuda}</span>
    </label>
  )
}

export default function GenerarVozView() {
  const { token, salir } = useOutletContext()
  const [proveedores, setProveedores] = useState(null)
  const [proveedor, setProveedor] = useState('elevenlabs')
  const [catalogo, setCatalogo] = useState({})          // proveedor → { modelos, colecciones } (una vez)
  const [voces, setVoces] = useState(null)
  const [coleccion, setColeccion] = useState('')
  const [idioma, setIdioma] = useState('es')
  const [disponibilidad, setDisponibilidad] = useState(null)   // null = según el plan de la cuenta
  const [vozId, setVozId] = useState('')
  const [modelo, setModelo] = useState('')
  const [texto, setTexto] = useState(GUION)
  const [estabilidad, setEstabilidad] = useState(0.5)
  const [similitud, setSimilitud] = useState(0.75)
  const [velocidad, setVelocidad] = useState(1)
  const [semilla, setSemilla] = useState('')
  const [estilo, setEstilo] = useState(ESTILO_GEMINI)
  const [filtro, setFiltro] = useState('')
  const [tomas, setTomas] = useState([])
  const [elegida, setElegida] = useState(null)
  const [generando, setGenerando] = useState(false)
  const [error, setError] = useState('')
  const tomasRef = useRef(tomas)
  useEffect(() => { tomasRef.current = tomas }, [tomas])

  const fallar = (e) => (e?.status === 401 ? salir() : setError(mensaje(e)))

  useEffect(() => {
    generacion.proveedores(token).then(setProveedores).catch((e) => (e?.status === 401 ? salir() : setError(mensaje(e))))
  }, [token, salir])
  // Las URL de las tomas se liberan al salir de la pantalla
  useEffect(() => () => tomasRef.current.forEach((t) => URL.revokeObjectURL(t.url)), [])

  const actual = proveedores?.find((p) => p.id === proveedor)
  const cargado = Boolean(catalogo[proveedor])
  // Modelos y colecciones del proveedor elegido (una sola vez por proveedor)
  useEffect(() => {
    if (!actual?.configurado || cargado) return
    let vivo = true
    Promise.all([generacion.modelos(token, proveedor), generacion.colecciones(token, proveedor).catch(() => []),
      generacion.plan(token, proveedor).catch(() => ({ plan: null }))])
      .then(([m, c, p]) => vivo && setCatalogo((x) => ({ ...x, [proveedor]: { modelos: m, colecciones: c, plan: p.plan } })))
      .catch((e) => vivo && (e?.status === 401 ? salir() : setError(mensaje(e))))
    return () => { vivo = false }
  }, [token, proveedor, actual?.configurado, cargado, salir])

  // Voces: se vuelven a pedir al cambiar de proveedor, colección o idioma
  const filtros = proveedor === 'elevenlabs' ? { coleccion, idioma } : {}
  const claveFiltros = `${proveedor}|${filtros.coleccion ?? ''}|${filtros.idioma ?? ''}`
  useEffect(() => {
    if (!actual?.configurado) return
    let vivo = true
    const [p, c, i] = claveFiltros.split('|')
    generacion.voces(token, p, { coleccion: c, idioma: i })
      .then((v) => vivo && setVoces(v))
      .catch((e) => vivo && (e?.status === 401 ? salir() : setError(mensaje(e))))
    return () => { vivo = false }
  }, [token, claveFiltros, actual?.configurado, salir])

  const modelos = catalogo[proveedor]?.modelos ?? []
  const colecciones = catalogo[proveedor]?.colecciones ?? []
  const plan = catalogo[proveedor]?.plan ?? null
  // Por defecto: con plan gratuito se muestran solo las que funcionan; con plan de pago (o desconocido), todas
  const filtroDisponibilidad = disponibilidad ?? (plan === 'free' ? 'gratis' : 'todas')
  const modeloElegido = modelos.some((m) => m.id === modelo) ? modelo : (modelos[0]?.id ?? '')
  function elegirProveedor(id) { setProveedor(id); setVoces(null); setVozId(''); setModelo(''); setColeccion(''); setError('') }
  function cambiarFiltro(set) { return (e) => { set(e.target.value); setVoces(null); setVozId('') } }

  const voz = voces?.find((v) => v.id === vozId)
  const visibles = voces?.filter((v) => proveedor !== 'elevenlabs' || filtroDisponibilidad === 'todas' || esPredeterminada(v))
    .filter((v) => !filtro || `${v.nombre} ${v.descripcion ?? ''} ${v.genero ?? ''} ${(v.idiomas ?? []).join(' ')}`
    .toLowerCase().includes(filtro.toLowerCase())) ?? []

  async function generar(e) {
    e.preventDefault()
    if (!vozId) { setError('Elija una voz.'); return }
    setGenerando(true); setError('')
    const datos = proveedor === 'elevenlabs'
      ? { vozId, texto, modelo: modeloElegido, estabilidad, similitud, velocidad, semilla: semilla === '' ? null : Number(semilla) }
      : { vozId, texto, modelo: modeloElegido, estilo }
    try {
      const { blob, modelo: usado } = await generacion.generar(token, proveedor, datos)
      const toma = {
        id: crypto.randomUUID(), url: URL.createObjectURL(blob), blob, proveedor, proveedorNombre: actual.nombre,
        voz: voz.nombre, vozId, genero: GENERO[voz.genero?.toLowerCase()] ?? '', modelo: usado || modeloElegido,
        ajustes: proveedor === 'elevenlabs'
          ? `estabilidad ${estabilidad.toFixed(2)} · similitud ${similitud.toFixed(2)} · velocidad ${velocidad.toFixed(2)}${semilla !== '' ? ` · semilla ${semilla}` : ''}`
          : `estilo: «${estilo}»`,
        extension: blob.type.includes('wav') ? 'wav' : 'mp3',
      }
      setTomas((t) => {
        const nuevas = [toma, ...t]
        nuevas.slice(MAX_TOMAS).forEach((x) => URL.revokeObjectURL(x.url))
        return nuevas.slice(0, MAX_TOMAS)
      })
    } catch (err) { fallar(err) } finally { setGenerando(false) }
  }

  function descartar(toma) {
    URL.revokeObjectURL(toma.url)
    setTomas((t) => t.filter((x) => x.id !== toma.id))
    if (elegida?.id === toma.id) setElegida(null)
  }

  const archivoDe = (t) => new File([t.blob], `${t.proveedor}-${t.voz}.${t.extension}`.replace(/[^\w.-]+/g, '_'), { type: t.blob.type })

  return (
    <div className="pila vs">
      <header className="tarjeta ancha">
        <p className="nota"><Link to="/admin">← Dashboard</Link></p>
        <h1>Generar voz con IA</h1>
        <p className="nota">Genera el guion del estudio con ElevenLabs o Google AI Studio, compara las tomas y certifica la que elijas.
          Toda voz pasa por Praat (F0 de la celda con PSOLA, 70 dB) y queda inactiva en <Link to="/admin/voces">Voces</Link> hasta que la actives.</p>
      </header>

      <section className="tarjeta ancha" aria-labelledby="paso-proveedor">
        <h2 id="paso-proveedor">1 · Proveedor</h2>
        {!proveedores ? <p className="nota" role="status">Cargando…</p> : (
          <div className="opciones" role="radiogroup" aria-label="Proveedor">
            {proveedores.map((p) => (
              <label key={p.id} className={proveedor === p.id ? 'opcion elegida' : 'opcion'}>
                <input type="radio" name="proveedor" checked={proveedor === p.id} onChange={() => elegirProveedor(p.id)} />
                {p.nombre}{!p.configurado && ' · sin clave'}
              </label>
            ))}
          </div>
        )}
        {actual && !actual.configurado && (
          <p className="aviso-texto" role="note">Falta la clave en Render → Environment:{' '}
            <code>{proveedor === 'gemini' ? 'GoogleAI__ApiKey' : 'ElevenLabs__ApiKey'}</code>. Agréguela y vuelva a desplegar.</p>
        )}
      </section>

      {actual?.configurado && (
        <form className="tarjeta ancha" onSubmit={generar} aria-labelledby="paso-voz">
          <h2 id="paso-voz">2 · Voz y ajustes</h2>
          {proveedor === 'elevenlabs' ? (
            <div className="vs-rejilla">
              {colecciones.length > 0 && (
                <label className="vs-bloque" htmlFor="coleccion">Colección
                  <select id="coleccion" className="vs-campo" value={coleccion} onChange={cambiarFiltro(setColeccion)}>
                    <option value="">Todas mis voces</option>
                    {colecciones.map((c) => <option key={c.id} value={c.id}>{c.nombre}</option>)}
                  </select>
                </label>
              )}
              <label className="vs-bloque" htmlFor="disponibilidad">Voces que se pueden usar
                <select id="disponibilidad" className="vs-campo" value={filtroDisponibilidad}
                  onChange={(e) => { setDisponibilidad(e.target.value); setVozId('') }} aria-describedby="plan-ayuda">
                  {DISPONIBILIDAD.map(([v, e]) => <option key={v} value={v}>{e}</option>)}
                </select>
                <span id="plan-ayuda" className="nota">
                  {plan ? `Plan de la cuenta: ${plan}. ` : ''}Con el plan gratuito solo funcionan las predeterminadas de ElevenLabs; las de la biblioteca necesitan un plan de pago.
                </span>
              </label>
              <label className="vs-bloque" htmlFor="idioma">Idioma
                <select id="idioma" className="vs-campo" value={idioma} onChange={cambiarFiltro(setIdioma)}>
                  {IDIOMAS.map(([v, e]) => <option key={v || 'todos'} value={v}>{e}</option>)}
                </select>
              </label>
            </div>
          ) : (
            <p className="nota">Las 30 voces de Google AI Studio son multilingües: todas leen el guion en español. Puede escucharlas en
              aistudio.google.com → <strong>Generate speech</strong>.</p>
          )}
          <div className="vs-rejilla">
            <label className="vs-bloque" htmlFor="filtro">Buscar voz
              <input id="filtro" type="search" className="vs-campo" value={filtro} onChange={(e) => setFiltro(e.target.value)}
                placeholder={proveedor === 'gemini' ? 'Ej.: cálida, suave' : 'Ej.: female, latin'} />
            </label>
            <label className="vs-bloque" htmlFor="voz">Voz ({visibles.length})
              <select id="voz" className="vs-campo" value={vozId} onChange={(e) => setVozId(e.target.value)} required>
                <option value="">{!voces ? 'Cargando…' : visibles.length ? 'Elija una voz…' : 'Sin voces con este filtro'}</option>
                {visibles.map((v) => (
                  <option key={v.id} value={v.id}>
                    {v.nombre}{proveedor === 'elevenlabs' ? (esPredeterminada(v) ? ' · predeterminada' : ' · biblioteca (plan de pago)') : ''}{v.genero ? ` · ${v.genero}` : ''}{v.idiomas?.length ? ` · ${v.idiomas.join(', ')}` : ''}{v.descripcion ? ` · ${v.descripcion}` : ''}
                  </option>
                ))}
              </select>
              {voces && visibles.length === 0 && (
                <span className="nota" role="status">Ninguna voz cumple los filtros. Las predeterminadas suelen no estar verificadas en español: pruebe con «Todos los idiomas».</span>
              )}
            </label>
            <label className="vs-bloque" htmlFor="modelo">Modelo
              <select id="modelo" className="vs-campo" value={modeloElegido} onChange={(e) => setModelo(e.target.value)}>
                {modelos.map((m) => <option key={m.id} value={m.id}>{m.nombre}</option>)}
              </select>
            </label>
          </div>

          {proveedor === 'elevenlabs' ? (
            <div className="vs-rejilla">
              <Deslizador id="estabilidad" etiqueta="Estabilidad" min={0} max={1} paso={0.05} valor={estabilidad} onCambio={setEstabilidad}
                ayuda="Más alta: más constante y neutra. Más baja: más expresiva." />
              <Deslizador id="similitud" etiqueta="Similitud" min={0} max={1} paso={0.05} valor={similitud} onCambio={setSimilitud}
                ayuda="Cuánto se parece a la voz original." />
              <Deslizador id="velocidad" etiqueta="Velocidad" min={0.7} max={1.2} paso={0.01} valor={velocidad} onCambio={setVelocidad}
                ayuda="1,00 = normal. Las duraciones de las voces activas deben diferir menos de 1 s." />
              <label className="vs-bloque" htmlFor="semilla">Semilla (opcional)
                <input id="semilla" type="number" inputMode="numeric" min="0" max="4294967295" className="vs-campo" value={semilla}
                  onChange={(e) => setSemilla(e.target.value)} placeholder="Para repetir la misma toma" />
              </label>
            </div>
          ) : (
            <label className="vs-bloque vs-ancho" htmlFor="estilo">Estilo de la lectura
              <textarea id="estilo" rows={2} className="vs-campo" maxLength={300} value={estilo} onChange={(e) => setEstilo(e.target.value)} />
              <span className="nota">Use el mismo estilo para todas las voces del estudio: si cambia, cambia el estímulo.</span>
            </label>
          )}

          <label className="vs-bloque vs-ancho" htmlFor="guion">Guion ({texto.length} caracteres)
            <textarea id="guion" rows={6} className="vs-campo" maxLength={2500} value={texto} onChange={(e) => setTexto(e.target.value)} />
            <span className="nota">Es el guion del estudio (D-05). Si lo modifica, la voz ya no será comparable con las demás.
              {texto !== GUION && <> <button type="button" className="enlace" onClick={() => setTexto(GUION)}>Restaurar el guion</button></>}</span>
          </label>

          {error && <p role="alert" className="error">{error}</p>}
          <div className="fila">
            <button className="principal" disabled={generando || !vozId}>{generando ? 'Generando…' : 'Generar toma'}</button>
            <span className="nota">Cada toma consume saldo de {actual.nombre} (≈ {texto.length} caracteres).</span>
          </div>
        </form>
      )}

      {tomas.length > 0 && (
        <section className="tarjeta ancha" aria-labelledby="paso-tomas">
          <h2 id="paso-tomas">3 · Tomas ({tomas.length})</h2>
          <p className="nota">Escúchalas y elige una. Se pierden al salir de esta pantalla.</p>
          <ul className="tomas">
            {tomas.map((t) => (
              <li key={t.id} className={elegida?.id === t.id ? 'toma elegida' : 'toma'}>
                <div>
                  <strong>{t.proveedorNombre} · {t.voz}</strong>
                  <p className="nota">{t.modelo} · {t.ajustes}</p>
                </div>
                <audio controls preload="metadata" src={t.url} aria-label={`Toma ${t.voz}`} />
                <div className="vs-acciones">
                  <button type="button" className="chico" onClick={() => setElegida(t)} disabled={elegida?.id === t.id}>
                    {elegida?.id === t.id ? 'Elegida ✓' : 'Usar esta toma'}
                  </button>
                  <a className="boton chico secundario" href={t.url} download={`toma-${t.voz}.${t.extension}`}>Descargar</a>
                  <button type="button" className="chico secundario" onClick={() => descartar(t)}>Descartar</button>
                </div>
              </li>
            ))}
          </ul>
        </section>
      )}

      {elegida && (
        <section className="tarjeta ancha" aria-labelledby="paso-certificar">
          <h2 id="paso-certificar">4 · Certificar y agregar al estudio</h2>
          <CertificarPista key={elegida.id} token={token} archivo={archivoDe(elegida)}
            origen={elegida.proveedor === 'gemini' ? 'Gemini' : 'ElevenLabs'}
            nombreInicial={`${elegida.proveedorNombre} · ${elegida.voz}`}
            vozTts={`${elegida.modelo} · ${elegida.voz}`.slice(0, 100)} generoInicial={elegida.genero}
            // D-25: la misma voz del proveedor queda como voz del agente conversacional
            agente={{ proveedor: elegida.proveedor, vozId: elegida.vozId, vozNombre: elegida.voz }} />
        </section>
      )}
    </div>
  )
}
