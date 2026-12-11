// D-27 · Íconos de trazo (24 × 24) para acompañar a los textos de los botones. Siempre decorativos:
// el texto del botón es el que nombra la acción (los lectores de pantalla no los leen).
const Base = ({ children, size = 20, ...props }) => (
  <svg width={size} height={size} viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2"
    strokeLinecap="round" strokeLinejoin="round" aria-hidden="true" focusable="false" style={{ flexShrink: 0 }} {...props}>{children}</svg>
)

export const IconoAtras = (p) => <Base {...p}><path d="M15 18l-6-6 6-6" /></Base>
export const IconoSiguiente = (p) => <Base {...p}><path d="M9 18l6-6-6-6" /></Base>
export const IconoPlay = (p) => <Base {...p}><path d="M7 4.5v15l12-7.5z" fill="currentColor" stroke="none" /></Base>
export const IconoPausa = (p) => <Base {...p}><path d="M8 5v14M16 5v14" strokeWidth="3" /></Base>
export const IconoCheck = (p) => <Base {...p}><path d="M5 12.5l4.5 4.5L19 7.5" /></Base>
export const IconoCandado = (p) => <Base {...p}><rect x="5" y="11" width="14" height="9" rx="2" /><path d="M8 11V8a4 4 0 0 1 8 0v3" /></Base>
export const IconoAyuda = (p) => <Base {...p}><circle cx="12" cy="12" r="9" /><path d="M9.6 9.3a2.5 2.5 0 0 1 4.8 1c0 1.7-2.4 2.2-2.4 3.7" /><circle cx="12" cy="17.2" r=".6" fill="currentColor" /></Base>
export const IconoSalir = (p) => <Base {...p}><path d="M14 4h4a2 2 0 0 1 2 2v12a2 2 0 0 1-2 2h-4" /><path d="M10 16l-4-4 4-4M6 12h10" /></Base>
export const IconoAudifonos = (p) => <Base {...p}><path d="M4 15v-3a8 8 0 0 1 16 0v3" /><rect x="3" y="14" width="4" height="6" rx="1.5" /><rect x="17" y="14" width="4" height="6" rx="1.5" /></Base>
export const IconoArriba = (p) => <Base {...p}><path d="M6 15l6-6 6 6" /></Base>
export const IconoAbajo = (p) => <Base {...p}><path d="M6 9l6 6 6-6" /></Base>
export const IconoReloj = (p) => <Base {...p}><circle cx="12" cy="12" r="9" /><path d="M12 7v5l3 2" /></Base>
export const IconoEscudo = (p) => <Base {...p}><path d="M12 3l7 3v6c0 4.5-3 7.5-7 9-4-1.5-7-4.5-7-9V6z" /></Base>
export const IconoMano = (p) => <Base {...p}><path d="M7 11V6.5a1.5 1.5 0 0 1 3 0V11M10 10V5a1.5 1.5 0 0 1 3 0v5M13 10V6a1.5 1.5 0 0 1 3 0v6.5" /><path d="M16 12.5V9.5a1.5 1.5 0 0 1 3 0V14a7 7 0 0 1-7 7h-.5A6.5 6.5 0 0 1 6 17l-2.3-3.4a1.5 1.5 0 0 1 2.4-1.8L7 13" /></Base>
