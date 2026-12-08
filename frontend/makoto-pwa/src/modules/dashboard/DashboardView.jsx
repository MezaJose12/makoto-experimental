import { useCallback, useEffect, useState } from 'react'
import { Link, useOutletContext } from 'react-router-dom'
import { admin } from '../../services/api.js'
import DetalleSesion from './DetalleSesion.jsx'

// T2-12 · Dashboard A1 (Figma): indicadores, «Descargar resultados (CSV)», las tarjetas de acción (3 desde T2-32),
// cuotas en vivo por voz, contrabalanceo voz × posición y sesiones recientes. Se actualiza cada 30 s.
// No muestra puntajes de PETS por voz mientras se recogen datos: así el equipo no ve resultados parciales.
const CADA_MS = 30_000
const hora = (f) => (f ? new Date(f).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' }) : '—')
const fecha = (f) => new Date(f).toLocaleString([], { dateStyle: 'short', timeStyle: 'short' })
const ESTADOS = { Iniciada: 'Iniciada', EnAudio: 'Escuchando', Completada: 'Completada', Expirada: 'Expirada' }

// T2-32 (03/12): se retiró la tarjeta «Parámetros y generación» (A3). Los 6 estímulos se generaron con el
// pipeline offline (tools/audio-pipeline) y el panel solo certifica (A2 y A4).
const TARJETAS = [
  { n: 1, titulo: 'Voces del experimento', texto: 'Sube pistas ya sintetizadas, elige cuáles escucharán los participantes y en qué orden.', boton: 'Gestionar voces', ruta: '/admin/voces' },  // D-16: A2
  // D-19: generación con IA (ElevenLabs y Google AI Studio); la toma elegida se certifica como en A4
  { n: 2, titulo: 'Generar voz con IA', texto: 'Genera el guion con ElevenLabs o Google AI Studio, compara tomas y certifica la elegida con Praat.', boton: 'Generar', ruta: '/admin/generar-voz', soloAdmin: true },
  { n: 3, titulo: 'Voces personalizadas', texto: 'Sube una grabación propia; se ajusta al F0 objetivo y se normaliza para usarla en el test.', boton: 'Subir voz', ruta: '/admin/voces-personalizadas', soloAdmin: true },  // D-16 fase 2: A4
  { n: 4, titulo: 'Voz a partir de un audio', texto: 'Genera una voz nueva a partir de un audio o video de referencia (clonación con Voice Studio).', boton: 'Abrir', ruta: '/admin/voz-desde-audio', soloAdmin: true },
]

async function cargarTodo(token) {
  const [resumen, cuotas, condiciones, balance, telemetria] = await Promise.all([
    admin.resumen(token), admin.cuotas(token), admin.condiciones(token), admin.balance(token), admin.telemetria(token),
  ])
  return { resumen, cuotas, condiciones, balance, telemetria: telemetria.slice(0, 10) }
}

function Indicador({ valor, texto, detalle }) {
  return (
    <div className="indicador">
      <strong>{valor}</strong>
      <span>{texto}</span>
      {detalle && <small>{detalle}</small>}
    </div>
  )
}

function Barra({ valor, meta }) {
  if (!meta) return <span className="nota">{valor}</span>
  const pct = Math.min(100, Math.round((100 * valor) / meta))
  return (
    <span className="barra-meta" title={`${valor} de ${meta}`}>
      <span className="barra-avance"><i style={{ width: `${pct}%` }} /></span>
      <span className="nota">{valor}/{meta}</span>
    </span>
  )
}

export default function DashboardView() {
  const { token, rol, salir } = useOutletContext()
  const [datos, setDatos] = useState(null)
  const [error, setError] = useState('')
  const [descargando, setDescargando] = useState(null)
  const [detalle, setDetalle] = useState(null)   // D-23: sesión abierta en el detalle de telemetría
  const cerrarDetalle = useCallback(() => setDetalle(null), [])   // D-22: 'estudio' | 'prueba' | null

  const alFallar = useCallback((err) => {
    if (err.status === 401) salir()
    else setError(`No se pudo cargar: ${err.message}`)
  }, [salir])

  // Carga inicial y actualización cada 30 s («cuotas en vivo»); se pausa si la pestaña no está visible
  useEffect(() => {
    let vivo = true
    const cargar = () => {
      if (document.visibilityState === 'hidden') return
      cargarTodo(token).then((d) => { if (vivo) { setDatos(d); setError('') } }).catch((e) => vivo && alFallar(e))
    }
    cargar()
    const t = setInterval(cargar, CADA_MS)
    return () => { vivo = false; clearInterval(t) }
  }, [token, alFallar])

  async function descargarCsv(prueba = false) {
    setDescargando(prueba ? 'prueba' : 'estudio')
    try {
      const blob = await admin.csv(token, prueba)
      const url = URL.createObjectURL(blob)
      const a = Object.assign(document.createElement('a'), { href: url, download: `makoto-${prueba ? 'prueba' : 'resultados'}-${new Date().toISOString().slice(0, 10)}.csv` })
      a.click()
      setTimeout(() => URL.revokeObjectURL(url), 1000)
    } catch (e) { alFallar(e) } finally { setDescargando(null) }
  }

  const r = datos?.resumen
  const meta = r?.metaParticipantes || 0
  return (
    <div className="pila panel">
      <section className="tarjeta ancha">
        <div className="vs-cabecera">
          <h1>Dashboard</h1>
          <div className="vs-acciones">
            <Link className="boton chico" to="/admin/estudio">Enlace y QR</Link>
            <button className="secundario" onClick={() => descargarCsv(false)} disabled={Boolean(descargando) || !r}>
              {descargando === 'estudio' ? 'Preparando…' : 'Descargar resultados (CSV)'}
            </button>
          </div>
        </div>
        {error && <p role="alert" className="error">{error}</p>}
        <div className="indicadores">
          <Indicador valor={r ? r.participantesCompletos : '—'} texto="Participantes completos" detalle={meta ? `meta ${meta}` : null} />
          <Indicador valor={r ? r.sesionesEnCurso : '—'} texto="Sesiones en curso" detalle={r?.sesionesExpiradas ? `${r.sesionesExpiradas} expiradas` : null} />
          <Indicador valor={r ? r.vocesActivas : '—'} texto="Voces activas en el test" />
          {/* D-16: certificadas sobre el total de voces del panel (activas o no) */}
          <Indicador valor={r ? `${r.vocesCertificadas} de ${r.vocesTotales}` : '—'} texto="Voces certificadas" />
        </div>
        {r && (
          <p className="nota">
            Actualizado {hora(r.generadoUtc)} · se actualiza cada 30 s
            {r.duracionMediaMin != null && ` · duración media ${r.duracionMediaMin.toFixed(1)} min`}
            {` · excluidos por control de atención: ${r.excluidosAtencion}`}
            {r.ultimaSesionUtc && ` · última sesión ${fecha(r.ultimaSesionUtc)}`}
          </p>
        )}
        {/* D-22: las sesiones de prueba (demo, piloto) no cuentan en ningún indicador; se descargan aparte */}
        {r?.sesionesPrueba > 0 && (
          <p className="nota">
            Sesiones de prueba (no cuentan arriba): <strong>{r.sesionesPrueba}</strong> ·{' '}
            <button type="button" className="enlace" onClick={() => descargarCsv(true)} disabled={Boolean(descargando)}>
              {descargando === 'prueba' ? 'Preparando…' : 'Descargar su CSV'}
            </button>
          </p>
        )}
      </section>

      <div className="tarjetas-accion">
        {TARJETAS.map((t) => {
          const activa = t.ruta && (!t.soloAdmin || rol === 'Admin')
          return (
            <section key={t.n} className="tarjeta accion">
              <small className="etiqueta">Tarjeta {t.n}</small>
              <h2>{t.titulo}</h2>
              <p className="nota">{t.texto}</p>
              {activa ? <Link className="boton" to={t.ruta}>{t.boton}</Link>
                : <button disabled>{t.ruta ? 'Solo administrador' : 'Próximamente'}</button>}
            </section>
          )
        })}
      </div>

      {datos && (
        <section className="tarjeta ancha">
          <h2>Cuotas en vivo</h2>
          <p className="nota">
            Cada participante escucha todas las voces (D-02). «Evaluaciones» cuenta las de sesiones completas; «Primera voz»,
            cuántas sesiones empezaron por esa voz. {meta ? `Meta: ${meta} por voz.` : 'Defina la meta con Estudio__MetaParticipantes en Render.'}
          </p>
          <div className="tabla-scroll" tabIndex={0} role="region" aria-label="Cuotas en vivo (tabla desplazable)">
            <table>
              <thead><tr><th>Voz</th><th>Género</th><th>Nivel</th><th>F0 obj. (Hz)</th><th>Audio</th><th>Evaluaciones</th><th>Primera voz</th><th>En curso</th></tr></thead>
              <tbody>
                {datos.cuotas.map((c) => {
                  const cond = datos.condiciones.find((x) => x.codigo === c.codigo)
                  const i = datos.balance.voces.indexOf(c.codigo)
                  return (
                    <tr key={c.codigo}>
                      <td><strong>{c.codigo}</strong></td><td>{c.genero}</td><td>{c.nivel}</td>
                      <td>{cond?.f0ObjetivoHz}</td><td>{cond?.certificada ? 'Certificado' : <span className="aviso-texto">Pendiente</span>}</td>
                      <td><Barra valor={i >= 0 ? datos.balance.evaluacionesPorVoz[i] : 0} meta={meta} /></td>
                      <td>{c.completadas}</td><td>{c.enCurso}</td>
                    </tr>
                  )
                })}
              </tbody>
            </table>
          </div>
        </section>
      )}

      {datos && (
        <section className="tarjeta ancha">
          <h2>Contrabalanceo: voz × posición</h2>
          <p className="nota">Veces que cada voz se escuchó en 1.º, 2.º… lugar (sesiones completas). Con el cuadrado latino las filas deben quedar parejas.</p>
          <div className="tabla-scroll" tabIndex={0} role="region" aria-label="Contrabalanceo voz por posición (tabla desplazable)">
            <table className="matriz">
              <thead><tr><th>Voz</th>{datos.balance.porPosicion[0]?.map((_, p) => <th key={p}>{p + 1}.º</th>)}</tr></thead>
              <tbody>
                {datos.balance.voces.map((v, i) => {
                  const fila = datos.balance.porPosicion[i]
                  const max = Math.max(1, ...datos.balance.porPosicion.flat())
                  return (
                    <tr key={v}>
                      <td><strong>{v}</strong></td>
                      {fila.map((n, p) => <td key={p} style={{ '--intensidad': n / max }} className="celda-matriz">{n}</td>)}
                    </tr>
                  )
                })}
              </tbody>
            </table>
          </div>
        </section>
      )}

      {datos && (
        <section className="tarjeta ancha">
          <h2>Sesiones recientes</h2>
          <p className="nota">Toca el código de una sesión para ver su línea de tiempo (pausas, cortes, salidas de la página y verificación de cada voz).</p>
          {datos.telemetria.length === 0 ? <p className="nota">Aún no hay sesiones.</p> : (
            <div className="tabla-scroll" tabIndex={0} role="region" aria-label="Sesiones recientes (tabla desplazable)">
              <table>
                <thead><tr><th>Participante</th><th>Estado</th><th>Inicio</th><th>Voces verificadas</th><th>Intentos de adelantar</th><th>Salidas de la página</th><th>Latencia</th></tr></thead>
                <tbody>
                  {datos.telemetria.map((t) => (
                    <tr key={t.sesionId} className={t.esPrueba ? 'fila-prueba' : ''}>
                      <td>
                        {/* D-23: abre la línea de tiempo de la sesión */}
                        <button type="button" className="enlace" onClick={() => setDetalle(t)} aria-label={`Ver eventos de la sesión ${t.codigoParticipante}`}>
                          {t.codigoParticipante}
                        </button>
                        {t.esPrueba && <span className="etiqueta-prueba">prueba</span>}
                      </td><td>{ESTADOS[t.estado] ?? t.estado}</td><td>{fecha(t.inicioUtc)}</td>
                      <td>{t.pistasVerificadas}/{t.totalPistas}</td><td>{t.intentosAdelantar}</td><td>{t.salidasDePagina}</td>
                      <td>{t.latenciaInicioMediaMs != null ? `${Math.round(t.latenciaInicioMediaMs)} ms` : '—'}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </section>
      )}
      {detalle && <DetalleSesion token={token} sesion={detalle} onCerrar={cerrarDetalle} alFallar={alFallar} />}
    </div>
  )
}
