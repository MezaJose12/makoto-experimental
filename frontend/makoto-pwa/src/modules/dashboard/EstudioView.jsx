import { useEffect, useState } from 'react'
import { Link, useOutletContext } from 'react-router-dom'
import { estudio } from '../../services/api.js'

// D-22 · Pantalla «Estudio» del panel: código de acceso de los participantes, código de las sesiones de prueba
// (demo, piloto, ensayos) y meta de participantes, sin volver a desplegar en Render. Muestra el enlace y el QR
// de cada código para el laboratorio. Investigador: solo ve. Admin: también cambia.
const FORMATO = /^[A-Za-z0-9_-]{4,40}$/

function Enlace({ titulo, descripcion, codigo, prueba }) {
  const url = codigo ? `${window.location.origin}/?codigo=${encodeURIComponent(codigo)}` : null
  const [qr, setQr] = useState(null)
  const [copiado, setCopiado] = useState(false)

  useEffect(() => {
    let vivo = true
    if (!url) return
    // Alto contraste y margen de 2 módulos: se lee bien impreso y desde la pantalla de un proyector
    // La librería se descarga solo en esta pantalla: no pesa en la PWA de los participantes
    import('qrcode').then(({ default: QRCode }) => QRCode.toDataURL(url, { width: 280, margin: 2, errorCorrectionLevel: 'M', color: { dark: '#14202f', light: '#ffffff' } }))
      .then((d) => vivo && setQr(d)).catch(() => vivo && setQr(null))
    return () => { vivo = false }
  }, [url])

  async function copiar() {
    try { await navigator.clipboard.writeText(url); setCopiado(true); setTimeout(() => setCopiado(false), 2000) } catch { /* sin permiso */ }
  }

  return (
    <section className={`tarjeta accion enlace-estudio${prueba ? ' prueba' : ''}`}>
      <small className="etiqueta">{prueba ? 'Solo para ensayos' : 'Para los participantes'}</small>
      <h2>{titulo}</h2>
      <p className="nota">{descripcion}</p>
      {!url ? <p className="aviso-texto">Sin código configurado.</p> : (
        <>
          {qr && <img className="qr" src={qr} width="200" height="200" alt={`Código QR del enlace: ${url}`} />}
          <code className="url">{url}</code>
          <div className="vs-acciones no-imprimir">
            <button type="button" className="secundario chico" onClick={copiar}>{copiado ? 'Copiado ✓' : 'Copiar enlace'}</button>
            {qr && <a className="boton chico" href={qr} download={`makoto-qr-${prueba ? 'prueba' : 'estudio'}.png`}>Descargar QR</a>}
          </div>
          <p className="solo-lector" role="status">{copiado ? 'Enlace copiado' : ''}</p>
        </>
      )}
    </section>
  )
}

export default function EstudioView() {
  const { token, rol, salir } = useOutletContext()
  const esAdmin = rol === 'Admin'
  const [datos, setDatos] = useState(null)
  const [form, setForm] = useState({ codigoAcceso: '', codigoPrueba: '', metaParticipantes: 0 })
  const [mensaje, setMensaje] = useState(null)
  const [error, setError] = useState(null)
  const [guardando, setGuardando] = useState(false)

  useEffect(() => {
    estudio.obtener(token)
      .then((d) => { setDatos(d); setForm({ codigoAcceso: d.codigoAcceso, codigoPrueba: d.codigoPrueba, metaParticipantes: d.metaParticipantes }) })
      .catch((e) => (e.status === 401 ? salir() : setError(`No se pudo cargar: ${e.message}`)))
  }, [token, salir])

  const errores = {
    codigoAcceso: FORMATO.test(form.codigoAcceso) ? null : 'De 4 a 40 letras, números, guion o guion bajo.',
    codigoPrueba: form.codigoPrueba === '' || FORMATO.test(form.codigoPrueba)
      ? (form.codigoPrueba && form.codigoPrueba === form.codigoAcceso ? 'Debe ser distinto del código del estudio.' : null)
      : 'De 4 a 40 letras, números, guion o guion bajo (o vacío).',
    metaParticipantes: Number.isInteger(form.metaParticipantes) && form.metaParticipantes >= 0 && form.metaParticipantes <= 10000
      ? null : 'Un número entero de 0 a 10 000.',
  }
  const valido = !Object.values(errores).some(Boolean)
  const cambiaCodigo = datos && form.codigoAcceso !== datos.codigoAcceso

  async function guardar(e) {
    e.preventDefault()
    if (!valido) return
    setGuardando(true); setError(null); setMensaje(null)
    try {
      const d = await estudio.guardar(token, form)
      setDatos(d); setMensaje('Guardado. Los enlaces y QR de abajo ya usan los códigos nuevos.')
    } catch (err) {
      if (err.status === 401) salir()
      else setError(err.message)
    } finally { setGuardando(false) }
  }

  const campo = (nombre, etiqueta, ayuda, props = {}) => (
    <label className="campo">{etiqueta}
      <input {...props} value={form[nombre]} disabled={!esAdmin}
        aria-invalid={errores[nombre] ? true : undefined} aria-describedby={`${nombre}-ayuda`}
        onChange={(e) => setForm((f) => ({ ...f, [nombre]: props.type === 'number' ? Number(e.target.value) : e.target.value.trim() }))} />
      <span id={`${nombre}-ayuda`} className={errores[nombre] ? 'nota error-campo' : 'nota'}>{errores[nombre] ?? ayuda}</span>
    </label>
  )

  return (
    <div className="pila panel">
      <section className="tarjeta ancha no-imprimir">
        <p className="nota"><Link to="/admin">← Dashboard</Link></p>
        <h1>Estudio</h1>
        <p className="nota">Códigos de acceso y meta. Se aplican al instante, sin volver a desplegar.
          {datos && !datos.desdePanel && ' Por ahora valen los de Render (Estudio__CodigoAcceso, Estudio__MetaParticipantes).'}</p>
        {error && <p role="alert" className="error">{error}</p>}
        {!datos ? <p className="nota" role="status">Cargando…</p> : (
          <form onSubmit={guardar} className="form-estudio" noValidate>
            {campo('codigoAcceso', 'Código del estudio', 'Va en el enlace y el QR de los participantes.', { autoComplete: 'off', spellCheck: false })}
            {campo('codigoPrueba', 'Código de prueba (opcional)', 'Para demos, piloto y ensayos: esas sesiones no cuentan en el Dashboard, el balance ni el CSV principal.', { autoComplete: 'off', spellCheck: false })}
            {campo('metaParticipantes', 'Meta de participantes', 'Múltiplo de 6 para que el cuadrado latino quede parejo (0 = sin meta).', { type: 'number', min: 0, max: 10000, inputMode: 'numeric' })}
            {cambiaCodigo && <p className="aviso-texto" role="note">Al cambiar el código del estudio, los enlaces y QR ya impresos dejarán de funcionar.</p>}
            {esAdmin
              ? <button className="principal" disabled={!valido || guardando}>{guardando ? 'Guardando…' : 'Guardar'}</button>
              : <p className="nota">Solo un administrador puede cambiar estos ajustes.</p>}
            {mensaje && <p className="ok" role="status">{mensaje}</p>}
          </form>
        )}
      </section>

      {datos && (
        <>
          <div className="tarjetas-accion">
            <Enlace titulo="Enlace del estudio" codigo={datos.codigoAcceso}
              descripcion="Imprímelo o proyéctalo en el laboratorio. Cada persona lo abre en su celular." />
            <Enlace titulo="Enlace de prueba" codigo={datos.codigoPrueba} prueba
              descripcion="Para la demo, el piloto o ensayar. Muestra «Sesión de prueba» y no cuenta en los resultados." />
          </div>
          <p className="nota centro no-imprimir"><button type="button" className="secundario" onClick={() => window.print()}>Imprimir los QR</button></p>
        </>
      )}
    </div>
  )
}
