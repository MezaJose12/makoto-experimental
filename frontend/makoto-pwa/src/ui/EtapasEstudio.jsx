// D-27 · Dónde está el participante (heurística 1: visibilidad del estado del sistema).
// Escritorio: las 4 etapas con su estado. Celular: «Paso 3 de 4 · Voces» y una barra. En la etapa de voces se
// agrega la pista de voces (una franja por voz: hecha, actual, pendiente), que es el único elemento llamativo.
import { Group, Progress, Text, VisuallyHidden } from '@mantine/core'
import { IconoCheck } from './Iconos.jsx'

const ETAPAS = ['Consentimiento', 'Sobre ti', 'Voces', 'Comparación']

export default function EtapasEstudio({ actual, voces }) {
  return (
    <nav aria-label="Etapas del estudio" className="etapas-estudio">
      <ol className="etapas-lista">
        {ETAPAS.map((e, i) => {
          const estado = i < actual ? 'hecha' : i === actual ? 'actual' : 'pendiente'
          return (
            <li key={e} className={`etapa etapa-${estado}`} aria-current={i === actual ? 'step' : undefined}>
              <span className="etapa-marca" aria-hidden="true">{estado === 'hecha' ? <IconoCheck size={14} strokeWidth={3} /> : i + 1}</span>
              <span className="etapa-nombre">{e}</span>
              <VisuallyHidden>{estado === 'hecha' ? ' (completada)' : estado === 'actual' ? ' (actual)' : ''}</VisuallyHidden>
            </li>
          )
        })}
      </ol>
      <Text className="etapas-movil" size="sm" fw={600} aria-hidden="true">
        Paso {Math.min(actual + 1, ETAPAS.length)} de {ETAPAS.length} · {ETAPAS[Math.min(actual, ETAPAS.length - 1)]}
      </Text>
      {voces && (
        <Group gap={6} wrap="nowrap" className="pista-voces" aria-hidden="true">
          {Array.from({ length: voces.total }, (_, k) => {
            const n = k + 1
            const valor = n < voces.actual ? 100 : n === voces.actual ? (voces.evaluando ? 66 : 33) : 0
            return <Progress key={n} value={valor} size={8} radius="xl" className="pista-voz" aria-hidden="true" />
          })}
        </Group>
      )}
    </nav>
  )
}
