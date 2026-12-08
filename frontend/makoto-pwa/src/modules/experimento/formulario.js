// D-21 · Utilidades de los formularios del participante (fuera de Escalas.jsx para el refresco rápido de Vite)

/** D-21: lleva el foco y la vista a la primera pregunta sin responder (recuperación de errores). */
export function irAPrimeraPendiente(contenedor) {
  const item = contenedor?.querySelector('[data-pendiente]')
  if (!item) return
  item.scrollIntoView({ behavior: 'smooth', block: 'center' })
  item.querySelector('input, textarea')?.focus({ preventScroll: true })
}
