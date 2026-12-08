// D-22 · Borradores de los cuestionarios en sessionStorage: si el participante recarga la página o se le
// cierra el navegador a mitad de un cuestionario, al volver encuentra sus respuestas. Solo vive en esta
// pestaña (no se comparte ni se envía) y se borra al enviar el cuestionario o al terminar o salir del estudio.
const PREFIJO = 'makoto.borrador.'
const clave = (sesionId, parte) => `${PREFIJO}${sesionId}.${parte}`

export function leerBorrador(sesionId, parte) {
  try { return JSON.parse(sessionStorage.getItem(clave(sesionId, parte)) ?? 'null') } catch { return null }
}

export function guardarBorrador(sesionId, parte, datos) {
  try { sessionStorage.setItem(clave(sesionId, parte), JSON.stringify(datos)) } catch { /* modo privado o sin espacio */ }
}

export function borrarBorrador(sesionId, parte) {
  try { sessionStorage.removeItem(clave(sesionId, parte)) } catch { /* modo privado */ }
}

/** Borra todos los borradores (al terminar o salir del estudio). */
export function borrarBorradores() {
  try {
    Object.keys(sessionStorage).filter((k) => k.startsWith(PREFIJO)).forEach((k) => sessionStorage.removeItem(k))
  } catch { /* modo privado */ }
}
