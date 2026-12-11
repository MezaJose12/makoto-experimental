// D-27 · Tema de Mantine para Makoto (rediseño HCI/UX del 10/12/2026).
// Decisiones:
//  · Modo claro siempre: el laboratorio y los celulares de los participantes muestran lo mismo, con colores
//    claros y botones de alto contraste (el modo oscuro automático hacía la interfaz pesada).
//  · Color principal «pino» (verde azulado): neutro respecto al género, para no sesgar la percepción de las voces.
//  · Tipografía Atkinson Hyperlegible Next (Braille Institute), diseñada para lectura con baja visión; se
//    empaqueta con la app (la CSP no admite fuentes externas).
//  · Botones grandes (≥ 44 px), radios moderados y foco siempre visible.
import { createTheme } from '@mantine/core'

// Escalas de 10 tonos (0 = más claro). El tono 7 es el de los botones: 5,0:1 con texto blanco.
const pino = ['#e7f5f0', '#cfebe2', '#a1d7c6', '#70c2a8', '#47af8f', '#2c9f7f', '#188f72', '#0e7c66', '#0a6957', '#075646']
const ambar = ['#fff8e6', '#ffefc2', '#fde08a', '#fbcd4f', '#f5b82a', '#e3a012', '#c2840a', '#9a6608', '#7a4f00', '#5c3b00']
const tinta = ['#f3f6f8', '#e6ecf0', '#cfd8df', '#b0bec8', '#8a9aa7', '#66788a', '#4b5b6b', '#344352', '#22303e', '#142029']

export const tema = createTheme({
  primaryColor: 'pino',
  primaryShade: 7,
  colors: { pino, ambar, tinta },
  black: '#142029',
  white: '#ffffff',
  fontFamily: "'Atkinson Hyperlegible Next Variable', system-ui, -apple-system, 'Segoe UI', Roboto, sans-serif",
  headings: {
    fontFamily: "'Atkinson Hyperlegible Next Variable', system-ui, sans-serif",
    fontWeight: '700',
    sizes: {
      h1: { fontSize: 'clamp(1.5rem, 1.2rem + 1.4vw, 2rem)', lineHeight: '1.2' },
      h2: { fontSize: '1.25rem', lineHeight: '1.3' },
      h3: { fontSize: '1.1rem', lineHeight: '1.35' },
    },
  },
  fontSizes: { xs: '0.8125rem', sm: '0.9375rem', md: '1.0625rem', lg: '1.1875rem', xl: '1.375rem' },
  lineHeights: { md: '1.6' },
  radius: { xs: '6px', sm: '8px', md: '12px', lg: '16px', xl: '24px' },
  defaultRadius: 'md',
  cursorType: 'pointer',
  focusRing: 'auto',
  shadows: {
    xs: '0 1px 2px rgb(20 32 41 / .06)',
    sm: '0 1px 2px rgb(20 32 41 / .06), 0 2px 8px rgb(20 32 41 / .05)',
    md: '0 2px 4px rgb(20 32 41 / .05), 0 8px 24px rgb(20 32 41 / .08)',
  },
  components: {
    Button: { defaultProps: { size: 'md' }, styles: { root: { minHeight: 44, fontWeight: 650 } } },
    Paper: { defaultProps: { radius: 'lg', withBorder: true } },
    Checkbox: { defaultProps: { size: 'md' } },
    Radio: { defaultProps: { size: 'md' } },
    TextInput: { defaultProps: { size: 'md' } },
    Textarea: { defaultProps: { size: 'md', autosize: true, minRows: 3 } },
    NumberInput: { defaultProps: { size: 'md' } },
    Modal: { defaultProps: { radius: 'lg', centered: true, overlayProps: { backgroundOpacity: 0.45, blur: 2 } } },
    Alert: { defaultProps: { radius: 'md' } },
  },
})

// Variables propias que usan las hojas de estilo (index.css) para combinar con Mantine
export const variablesCss = () => ({
  variables: {},
  light: {
    // «dimmed» de Mantine (gris 6) da 3,3:1; se oscurece a 7:1 para textos secundarios (WCAG 1.4.3)
    '--mantine-color-dimmed': '#4b5b6b',
    '--mantine-color-placeholder': '#66788a',
  },
  dark: {},
})
