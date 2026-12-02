import { useCallback, useState } from 'react'
import { Outlet } from 'react-router-dom'
import AccesoAdmin from './AccesoAdmin.jsx'
import { borrarSesion, guardarSesion, leerSesion } from './sesionAdmin.js'

// T2-20 · Envuelve todas las rutas /admin: sin sesión muestra A0 (login); con sesión, la vista pedida.
// Las vistas reciben { token, usuario, salir } con useOutletContext(). Si una llamada responde 401
// (token vencido o inválido), la vista llama a salir() y vuelve el login.
export default function PanelAdmin() {
  const [sesion, setSesion] = useState(leerSesion)
  const salir = useCallback(() => { borrarSesion(); setSesion(null) }, [])

  if (!sesion) return <AccesoAdmin alEntrar={(s) => { guardarSesion(s); setSesion(s) }} />

  return (
    <>
      <div className="sesion-admin">
        <span className="nota">Sesión: <strong>{sesion.usuario}</strong> · vence a las {new Date(sesion.expiraUtc).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' })}</span>
        <button className="chico secundario" onClick={salir}>Cerrar sesión</button>
      </div>
      <Outlet context={{ token: sesion.token, usuario: sesion.usuario, salir }} />
    </>
  )
}
