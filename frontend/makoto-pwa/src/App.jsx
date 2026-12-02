import { Route, Routes } from 'react-router-dom'
import BienvenidaView from './modules/experimento/BienvenidaView.jsx'
import ExperimentoView from './modules/experimento/ExperimentoView.jsx'
import TestView from './modules/test/TestView.jsx'
import DashboardView from './modules/dashboard/DashboardView.jsx'
import VozDesdeAudioView from './modules/dashboard/VozDesdeAudioView.jsx'
import PanelAdmin from './modules/dashboard/PanelAdmin.jsx'
import CuentaView from './modules/dashboard/CuentaView.jsx'
import VocesView from './modules/dashboard/VocesView.jsx'
import VocesPersonalizadasView from './modules/dashboard/VocesPersonalizadasView.jsx'

export default function App() {
  return (
    <>
      {/* T2-07: el participante no ve enlaces al Test ni al Dashboard (Figma P1–P6). El panel se abre en /admin. */}
      <header className="barra">
        <strong className="marca">Makoto</strong>
        <span className="nota">Estudio de voz y empatía</span>
      </header>
      <main className="contenido">
        <Routes>
          {/* D-17: la raíz presenta el estudio; el flujo del participante está en /estudio (conserva ?codigo=) */}
          <Route path="/" element={<BienvenidaView />} />
          <Route path="/estudio" element={<ExperimentoView />} />
          <Route path="/test" element={<TestView />} />
          {/* T2-20: todas las rutas del panel exigen sesión (A0 · login con JWT) */}
          <Route path="/admin" element={<PanelAdmin />}>
            <Route index element={<DashboardView />} />
            {/* D-16: pantalla A2 · voces del experimento (subir, activar, ordenar) */}
            <Route path="voces" element={<VocesView />} />
            {/* D-16 fase 2: pantalla A4 · grabación propia con PSOLA */}
            <Route path="voces-personalizadas" element={<VocesPersonalizadasView />} />
            {/* D-15: pantalla A5 · Voice Studio en Colab a través de Makoto */}
            <Route path="voz-desde-audio" element={<VozDesdeAudioView />} />
            {/* T2-20 (Identity): contraseña, usuarios y registro de accesos */}
            <Route path="cuenta" element={<CuentaView />} />
          </Route>
          <Route path="*" element={<p>Página no encontrada.</p>} />
        </Routes>
      </main>
    </>
  )
}
