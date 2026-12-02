// T2-20 · Sesión del administrador: el JWT y su vencimiento se guardan solo en esta pestaña (sessionStorage).
// Al cerrar la pestaña o el navegador, hay que volver a iniciar sesión. El token dura 2 horas.
const CLAVE = 'makoto-admin-sesion'

export function leerSesion() {
  try {
    const s = JSON.parse(sessionStorage.getItem(CLAVE) ?? 'null')
    // Un minuto de margen: si está por vencer, se pide iniciar sesión otra vez
    return s?.token && new Date(s.expiraUtc).getTime() - Date.now() > 60_000 ? s : null
  } catch { return null }
}

export function guardarSesion(sesion) {
  try { sessionStorage.setItem(CLAVE, JSON.stringify(sesion)) } catch { /* sin almacenamiento: vale para esta vista */ }
  // La clave temporal anterior (X-Admin-Key) ya no sirve: se borra si quedó guardada
  try { sessionStorage.removeItem('makoto-admin') } catch { /* nada */ }
}

export function borrarSesion() {
  try { sessionStorage.removeItem(CLAVE) } catch { /* nada */ }
}
