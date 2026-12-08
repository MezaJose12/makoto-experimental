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
import EstudioView from './modules/dashboard/EstudioView.jsx'
import GenerarVozView from './modules/dashboard/GenerarVozView.jsx'
import AgenteView from './modules/dashboard/AgenteView.jsx'   // D-25

export default function App() {
  return (
    <>
      {/* D-21: enlace para saltar al contenido (teclado y lectores de pantalla) */}
      <a className="saltar" href="#contenido">Saltar al contenido</a>
      {/* T2-07: el participante no ve enlaces al Test ni al Dashboard (Figma P1–P6). El panel se abre en /admin. */}
      <header className="barra">
        <strong className="marca">Makoto</strong>
        {/* D-21: subtítulo neutro; no anticipa qué se mide (empatía) para no sesgar las respuestas */}
        <span className="nota">Estudio académico · ESPE</span>
      </header>
      <main className="contenido" id="contenido" tabIndex={-1}>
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
            {/* D-22: códigos del estudio y de prueba, meta y QR */}
            <Route path="estudio" element={<EstudioView />} />
            {/* D-19: voces con ElevenLabs y Google AI Studio (Tarjeta 2) */}
            <Route path="generar-voz" element={<GenerarVozView />} />
            {/* D-25: agente de apoyo emocional (configuración y voces) */}
            <Route path="agente" element={<AgenteView />} />
          </Route>
          {/* D-21: página 404 con salida (heurística: ayudar a recuperarse) */}
          <Route path="*" element={
            <section className="tarjeta vacio"><h1>Página no encontrada</h1>
              <p className="nota">Revisa el enlace que te entregaron o vuelve al inicio.</p><a className="boton" href="/">Ir al inicio</a></section>} />
        </Routes>
      </main>
    </>
  )
}
