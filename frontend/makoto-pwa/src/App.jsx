import { lazy, Suspense } from 'react'
import { Link, Route, Routes, useLocation } from 'react-router-dom'
import { Button, Group, Loader, Paper, Text, Title } from '@mantine/core'
// D-27: ayuda del participante en la cabecera
import AyudaEstudio from './ui/AyudaEstudio.jsx'
import BienvenidaView from './modules/experimento/BienvenidaView.jsx'
import ExperimentoView from './modules/experimento/ExperimentoView.jsx'
import TestView from './modules/test/TestView.jsx'
const DashboardView = lazy(() => import('./modules/dashboard/DashboardView.jsx'))
const VozDesdeAudioView = lazy(() => import('./modules/dashboard/VozDesdeAudioView.jsx'))
// D-27: el panel se carga aparte (el participante no descarga su código)
const PanelAdmin = lazy(() => import('./modules/dashboard/PanelAdmin.jsx'))
const CuentaView = lazy(() => import('./modules/dashboard/CuentaView.jsx'))
const VocesView = lazy(() => import('./modules/dashboard/VocesView.jsx'))
const VocesPersonalizadasView = lazy(() => import('./modules/dashboard/VocesPersonalizadasView.jsx'))
const EstudioView = lazy(() => import('./modules/dashboard/EstudioView.jsx'))
const GenerarVozView = lazy(() => import('./modules/dashboard/GenerarVozView.jsx'))
const AgenteView = lazy(() => import('./modules/dashboard/AgenteView.jsx'))

export default function App() {
  const { pathname } = useLocation()
  const enPanel = pathname.startsWith('/admin')
  return (
    <>
      {/* D-21: enlace para saltar al contenido (teclado y lectores de pantalla) */}
      <a className="saltar" href="#contenido">Saltar al contenido</a>
      {/* T2-07: el participante no ve enlaces al Test ni al Dashboard (Figma P1–P6). El panel se abre en /admin. */}
      {/* D-27: cabecera fija con marca, subtítulo neutro (D-21: no anticipa qué se mide) y ayuda */}
      <header className="cabecera">
        <Group justify="space-between" wrap="nowrap" className="cabecera-interior">
          <Group gap="sm" wrap="nowrap">
            <span className="marca-logo" aria-hidden="true" />
            <div>
              <Text fw={800} size="lg" lh={1.1} className="marca-nombre">Makoto</Text>
              <Text size="xs" c="dimmed" lh={1.2}>{enPanel ? 'Panel de investigación' : 'Estudio académico · ESPE'}</Text>
            </div>
          </Group>
          {!enPanel && <AyudaEstudio />}
        </Group>
      </header>
      <main className="contenido" id="contenido" tabIndex={-1}>
        <Suspense fallback={<Group justify="center" p="xl"><Loader aria-label="Cargando" /></Group>}>
        <Routes>
          {/* D-17: la raíz presenta el estudio; el flujo del participante está en /estudio (conserva ?codigo=) */}
          <Route path="/" element={<BienvenidaView />} />
          <Route path="/estudio" element={<ExperimentoView />} />
          <Route path="/test" element={<TestView />} />
          {/* T2-20: todas las rutas del panel exigen sesión (A0 · login con JWT) */}
          {/* D-27: el panel conserva sus estilos (.legado) hasta su rediseño; el participante usa Mantine */}
          <Route path="/admin" element={<div className="legado"><PanelAdmin /></div>}>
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
            <Paper p="xl" maw={560} mx="auto" ta="center" shadow="sm">
              <Title order={1} mb="xs">Página no encontrada</Title>
              <Text c="dimmed" mb="lg">Revisa el enlace que te entregaron o vuelve al inicio.</Text>
              <Button component={Link} to="/" size="lg">Ir al inicio</Button>
            </Paper>} />
        </Routes>
        </Suspense>
      </main>
    </>
  )
}
