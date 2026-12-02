import { useEffect, useState } from 'react'
import { Link, useOutletContext } from 'react-router-dom'
import { admin } from '../../services/api.js'

// Lee cuotas y condiciones reales desde PostgreSQL: prueba la cadena PWA → API → base de datos.
// T2-20: llega con la sesión iniciada (PanelAdmin); el token va en Authorization: Bearer.
// Se rehace con las 4 tarjetas del Figma (A1) en T2-12.
export default function DashboardView() {
  const { token, rol, salir } = useOutletContext()
  const [datos, setDatos] = useState(null)
  const [error, setError] = useState('')

  useEffect(() => {
    let vivo = true
    Promise.all([admin.condiciones(token), admin.cuotas(token)])
      .then(([condiciones, cuotas]) => { if (vivo) setDatos({ condiciones, cuotas }) })
      .catch((err) => {
        if (!vivo) return
        if (err.status === 401) salir()
        else setError(`No se pudo cargar: ${err.message}`)
      })
    return () => { vivo = false }
  }, [token, salir])

  return (
    <section className="tarjeta ancha">
      <h1>Dashboard</h1>
      {error && <p role="alert" className="error">{error}</p>}
      {/* D-15: acceso a la pantalla A5 (Voice Studio en Colab) */}
      {rol === 'Admin' && <p><Link to="/admin/voz-desde-audio">Voz a partir de un audio (Voice Studio) →</Link></p>}
      {!datos && !error && <p className="nota">Cargando cuotas…</p>}
      {datos && (
        <table>
          <caption>Cuotas del diseño 2×3</caption>
          <thead>
            <tr><th>Celda</th><th>Género</th><th>Nivel</th><th>F0 objetivo (Hz)</th><th>Audio</th><th>Completadas</th><th>En curso</th></tr>
          </thead>
          <tbody>
            {datos.cuotas.map((c) => {
              const cond = datos.condiciones.find((x) => x.codigo === c.codigo)
              return (
                <tr key={c.codigo}>
                  <td>{c.codigo}</td><td>{c.genero}</td><td>{c.nivel}</td>
                  <td>{cond?.f0ObjetivoHz}</td><td>{cond?.certificada ? 'Certificado' : 'Pendiente'}</td>
                  <td>{c.completadas}</td><td>{c.enCurso}</td>
                </tr>
              )
            })}
          </tbody>
        </table>
      )}
    </section>
  )
}
