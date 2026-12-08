import { useState } from 'react'
import { auth } from '../../services/api.js'

// T2-20 · Pantalla A0 «Acceso del administrador» (Figma). Tras 5 intentos fallidos la cuenta se bloquea 1 minuto.
export default function AccesoAdmin({ alEntrar }) {
  const [usuario, setUsuario] = useState('')
  const [contrasena, setContrasena] = useState('')
  const [ocupado, setOcupado] = useState(false)
  const [error, setError] = useState('')

  async function entrar(e) {
    e.preventDefault()
    setOcupado(true); setError('')
    try {
      const r = await auth.login(usuario.trim(), contrasena)
      alEntrar({ token: r.token, expiraUtc: r.expiraUtc, usuario: r.usuario, rol: r.rol })
    } catch (err) {
      setContrasena('')
      setError(err.status === 429 ? 'Demasiados intentos desde esta red. Espere un minuto.' : err.message)
    } finally {
      setOcupado(false)
    }
  }

  return (
    <section className="tarjeta acceso">
      <h1>Acceso del administrador</h1>
      <form onSubmit={entrar}>
        <label className="campo">Usuario
          <input value={usuario} onChange={(e) => setUsuario(e.target.value)} autoComplete="username" autoCapitalize="none" required />
        </label>
        <label className="campo">Contraseña
          <input type="password" value={contrasena} onChange={(e) => setContrasena(e.target.value)} autoComplete="current-password" required />
        </label>
        <button className="principal" disabled={ocupado || !usuario.trim() || !contrasena}>{ocupado ? 'Entrando…' : 'Entrar'}</button>
      </form>
      {error && <p role="alert" className="error">{error}</p>}
      <p className="nota ayuda">Tras 5 intentos fallidos se bloquea 1 minuto. Solo un administrador crea cuentas.</p>
    </section>
  )
}
