import { useCallback, useEffect, useState } from 'react'
import { Link, useOutletContext } from 'react-router-dom'
import { auth, cuentas } from '../../services/api.js'

// T2-20 (Identity) · «Cuenta y accesos»: cambiar la contraseña propia y, si el rol es Admin,
// crear o eliminar cuentas del panel (Admin o Investigador, p. ej. el tutor) y ver el registro de accesos.
const EVENTOS = {
  LoginOk: 'Inicio de sesión', LoginFallido: 'Contraseña incorrecta', CuentaBloqueada: 'Cuenta bloqueada',
  LoginEnBloqueo: 'Intento durante el bloqueo', Logout: 'Cierre de sesión', ContrasenaCambiada: 'Cambio de contraseña',
  ContrasenaRestablecida: 'Contraseña restablecida', UsuarioCreado: 'Usuario creado', UsuarioEliminado: 'Usuario eliminado',
}
const fecha = (f) => new Date(f).toLocaleString([], { dateStyle: 'short', timeStyle: 'short' })

function CambiarContrasena({ token, renovar }) {
  const [actual, setActual] = useState('')
  const [nueva, setNueva] = useState('')
  const [repetir, setRepetir] = useState('')
  const [estado, setEstado] = useState({ ocupado: false, error: '', ok: '' })
  const coincide = nueva === repetir

  async function cambiar(e) {
    e.preventDefault()
    setEstado({ ocupado: true, error: '', ok: '' })
    try {
      const r = await auth.cambiarContrasena(token, actual, nueva)
      renovar({ token: r.token, expiraUtc: r.expiraUtc, usuario: r.usuario, rol: r.rol })
      setActual(''); setNueva(''); setRepetir('')
      setEstado({ ocupado: false, error: '', ok: 'Contraseña cambiada. Las demás sesiones se cerraron.' })
    } catch (err) {
      setEstado({ ocupado: false, error: err.message, ok: '' })
    }
  }

  return (
    <section className="tarjeta ancha">
      <h2>Cambiar mi contraseña</h2>
      <form onSubmit={cambiar} className="cuenta-form">
        <label className="campo">Contraseña actual
          <input type="password" value={actual} onChange={(e) => setActual(e.target.value)} autoComplete="current-password" required />
        </label>
        <label className="campo">Nueva (mínimo 12 caracteres)
          <input type="password" value={nueva} onChange={(e) => setNueva(e.target.value)} autoComplete="new-password" minLength={12} required />
        </label>
        <label className="campo">Repetir la nueva
          <input type="password" value={repetir} onChange={(e) => setRepetir(e.target.value)} autoComplete="new-password" required />
        </label>
        {!coincide && repetir && <p className="error">Las contraseñas nuevas no coinciden.</p>}
        <button disabled={estado.ocupado || !actual || nueva.length < 12 || !coincide}>Cambiar contraseña</button>
      </form>
      {estado.error && <p role="alert" className="error">{estado.error}</p>}
      {estado.ok && <p role="status" className="ok">{estado.ok}</p>}
    </section>
  )
}

function Usuarios({ token, usuario, alError }) {
  const [lista, setLista] = useState(null)
  const [nuevo, setNuevo] = useState({ usuario: '', contrasena: '', rol: 'Investigador' })
  const [ocupado, setOcupado] = useState(false)
  const [confirmar, setConfirmar] = useState(null)

  const cargar = useCallback(() => cuentas.usuarios(token).then(setLista).catch(alError), [token, alError])
  useEffect(() => {
    let vivo = true
    cuentas.usuarios(token).then((l) => { if (vivo) setLista(l) }).catch((e) => vivo && alError(e))
    return () => { vivo = false }
  }, [token, alError])

  async function crear(e) {
    e.preventDefault()
    setOcupado(true)
    try { await cuentas.crear(token, { ...nuevo, usuario: nuevo.usuario.trim().toLowerCase() }); setNuevo({ usuario: '', contrasena: '', rol: 'Investigador' }); await cargar() }
    catch (err) { alError(err) }
    finally { setOcupado(false) }
  }
  async function eliminar(id) {
    try { await cuentas.eliminar(token, id); setConfirmar(null); await cargar() } catch (err) { alError(err) }
  }

  return (
    <section className="tarjeta ancha">
      <h2>Usuarios del panel</h2>
      <p className="nota">No hay registro público: solo un administrador crea cuentas. «Investigador» es de solo lectura (cuotas, telemetría y CSV).</p>
      {!lista ? <p className="nota">Cargando…</p> : (
        // D-23: tarjetas en celular; la última columna tiene un encabezado para lectores de pantalla
        <table className="tabla-tarjetas">
          <thead><tr><th>Usuario</th><th>Rol</th><th>Creado</th><th>Estado</th><th><span className="vs-oculto">Acciones</span></th></tr></thead>
          <tbody>
            {lista.map((u) => (
              <tr key={u.id}>
                <td data-label="Usuario">{u.usuario}</td><td data-label="Rol">{u.rol}</td><td data-label="Creado">{fecha(u.creadoUtc)}</td>
                <td data-label="Estado">{u.bloqueadoHastaUtc ? `Bloqueado hasta ${fecha(u.bloqueadoHastaUtc)}` : 'Activo'}</td>
                <td data-label="Acciones">
                  {u.usuario === usuario ? <span className="nota">(usted)</span>
                    : confirmar === u.id
                      ? <><button className="chico peligro" onClick={() => eliminar(u.id)}>Sí, eliminar</button> <button className="chico secundario" onClick={() => setConfirmar(null)}>No</button></>
                      : <button className="chico secundario" onClick={() => setConfirmar(u.id)}>Eliminar</button>}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
      <form onSubmit={crear} className="cuenta-form">
        <h3>Crear usuario</h3>
        <label className="campo">Usuario (minúsculas, números, . _ -)
          <input value={nuevo.usuario} onChange={(e) => setNuevo({ ...nuevo, usuario: e.target.value })} pattern="[a-zA-Z0-9._\-]{3,50}" autoCapitalize="none" required />
        </label>
        <label className="campo">Contraseña inicial (mínimo 12)
          <input type="password" value={nuevo.contrasena} onChange={(e) => setNuevo({ ...nuevo, contrasena: e.target.value })} minLength={12} autoComplete="new-password" required />
        </label>
        <label className="campo">Rol
          <select value={nuevo.rol} onChange={(e) => setNuevo({ ...nuevo, rol: e.target.value })}>
            <option value="Investigador">Investigador (solo lectura)</option>
            <option value="Admin">Admin (todo)</option>
          </select>
        </label>
        <button disabled={ocupado || nuevo.usuario.trim().length < 3 || nuevo.contrasena.length < 12}>Crear usuario</button>
      </form>
    </section>
  )
}

function Accesos({ token, alError }) {
  const [lista, setLista] = useState(null)
  useEffect(() => {
    let vivo = true
    cuentas.accesos(token).then((l) => { if (vivo) setLista(l) }).catch((e) => vivo && alError(e))
    return () => { vivo = false }
  }, [token, alError])
  return (
    <section className="tarjeta ancha">
      <h2>Registro de accesos (últimos 100)</h2>
      {!lista ? <p className="nota">Cargando…</p> : lista.length === 0 ? <p className="nota">Sin registros.</p> : (
        <div className="tabla-scroll" tabIndex={0} role="region" aria-label="Registro de accesos (tabla desplazable)">
          <table>
            <thead><tr><th>Fecha</th><th>Usuario</th><th>Evento</th><th>IP</th><th>Detalle</th></tr></thead>
            <tbody>
              {lista.map((a, i) => (
                <tr key={i} className={a.evento === 'LoginOk' || a.evento === 'Logout' ? '' : 'resaltado'}>
                  <td>{fecha(a.fechaUtc)}</td><td>{a.usuario}</td><td>{EVENTOS[a.evento] ?? a.evento}</td>
                  <td>{a.ip ?? '—'}</td><td className="nota">{a.detalle ?? ''}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </section>
  )
}

export default function CuentaView() {
  const { token, usuario, rol, salir, renovar } = useOutletContext()
  const [error, setError] = useState('')
  const alError = useCallback((e) => { if (e?.status === 401) salir(); else setError(e?.message ?? 'Error') }, [salir])
  return (
    <div className="pila vs">
      <header>
        <Link to="/admin" className="nota">← Dashboard</Link>
        <h1>Cuenta y accesos</h1>
      </header>
      {error && <p role="alert" className="error">{error}</p>}
      <CambiarContrasena token={token} renovar={renovar} />
      {rol === 'Admin' && <Usuarios token={token} usuario={usuario} alError={alError} />}
      {rol === 'Admin' && <Accesos token={token} alError={alError} />}
    </div>
  )
}
