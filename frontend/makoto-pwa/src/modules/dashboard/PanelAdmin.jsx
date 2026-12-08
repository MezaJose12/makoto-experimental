import { useCallback, useState } from 'react'
import { NavLink, Outlet, useNavigate } from 'react-router-dom'
import { auth } from '../../services/api.js'
import AccesoAdmin from './AccesoAdmin.jsx'
import { borrarSesion, guardarSesion, leerSesion } from './sesionAdmin.js'

// T2-20 · Envuelve todas las rutas /admin: sin sesión muestra A0 (login); con sesión, la vista pedida.
// Las vistas reciben { token, usuario, rol, salir, renovar } con useOutletContext().
// · salir(): cierra la sesión en el servidor (Identity revoca el token) y vuelve el login. Las vistas
//   también la llaman si una solicitud responde 401 (sesión vencida o revocada).
// · renovar(sesion): guarda el token nuevo que devuelve el cambio de contraseña.
export default function PanelAdmin() {
  const [sesion, setSesion] = useState(leerSesion)
  const navegar = useNavigate()

  const salir = useCallback(() => {
    const actual = leerSesion()
    if (actual?.token) auth.logout(actual.token).catch(() => { /* ya vencida o revocada: basta con olvidarla */ })
    borrarSesion()
    setSesion(null)
  }, [])
  const renovar = useCallback((nueva) => { guardarSesion(nueva); setSesion(nueva) }, [])

  if (!sesion) return <AccesoAdmin alEntrar={renovar} />

  return (
    <>
      {/* D-23: navegación del panel en pestañas (se desplazan de lado en celular) y la sesión en una línea aparte */}
      <div className="panel-cabecera">
        <nav className="pestanas" aria-label="Panel">
          <NavLink to="/admin" end>Dashboard</NavLink>
          <NavLink to="/admin/voces">Voces</NavLink>
          <NavLink to="/admin/estudio">Estudio</NavLink>
          {/* D-25 */}
          <NavLink to="/admin/agente">Agente</NavLink>
          <NavLink to="/admin/cuenta">Cuenta</NavLink>
        </nav>
        <div className="sesion-admin">
          <span className="nota">
            <strong>{sesion.usuario}</strong>{sesion.rol === 'Investigador' ? ' · solo lectura' : ''} · vence {' '}
            {new Date(sesion.expiraUtc).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' })}
          </span>
          <button className="chico secundario" onClick={() => { salir(); navegar('/admin') }}>Cerrar sesión</button>
        </div>
      </div>
      <Outlet context={{ token: sesion.token, usuario: sesion.usuario, rol: sesion.rol ?? 'Admin', salir, renovar }} />
    </>
  )
}
