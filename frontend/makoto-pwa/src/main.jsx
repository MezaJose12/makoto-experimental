import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { BrowserRouter } from 'react-router-dom'
// D-27: Mantine (componentes accesibles) + tipografía Atkinson Hyperlegible Next empaquetada con la app
import { MantineProvider } from '@mantine/core'
import '@mantine/core/styles.css'
import '@fontsource-variable/atkinson-hyperlegible-next'
import { tema, variablesCss } from './ui/tema.js'
import './index.css'
import App from './App.jsx'

createRoot(document.getElementById('root')).render(
  <StrictMode>
    {/* D-27: modo claro siempre (más legible y igual en todos los equipos del laboratorio) */}
    <MantineProvider theme={tema} forceColorScheme="light" cssVariablesResolver={variablesCss}>
      <BrowserRouter>
        <App />
      </BrowserRouter>
    </MantineProvider>
  </StrictMode>,
)
