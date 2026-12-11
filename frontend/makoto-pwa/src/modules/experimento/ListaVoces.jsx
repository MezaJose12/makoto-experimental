// D-28 · Columna «Voces» de la pantalla única de escucha y cuestionario (maqueta del 10/12).
// Muestra las voces en el orden que le tocó al participante (cuadrado latino) con su estado: evaluada, actual
// o pendiente. No son botones: el orden lo fija el diseño del estudio y cada voz se evalúa una sola vez.
// Escritorio: columna fija a la izquierda. Celular: una fila de 6 círculos arriba (el detalle queda para lectores de pantalla).
import { Text } from '@mantine/core'
import { IconoCandado, IconoCheck } from '../../ui/Iconos.jsx'

export default function ListaVoces({ pistas, actual, evaluando }) {
  const hechas = actual - 1
  return (
    <nav aria-label="Voces del estudio" className="lista-voces">
      <Text fw={700} className="lista-voces-titulo">Voces <Text span c="dimmed" fw={500} size="sm">· {hechas} de {pistas.length} evaluadas</Text></Text>
      <ol aria-label="Orden de las voces">
        {pistas.map((p) => {
          const estado = p.indice < actual ? 'hecha' : p.indice === actual ? 'actual' : 'pendiente'
          const detalle = estado === 'hecha' ? 'Evaluada' : estado === 'actual' ? (evaluando ? 'Respondiendo' : 'Escuchando') : 'Pendiente'
          return (
            <li key={p.indice} className={`voz-item voz-${estado}`} aria-current={estado === 'actual' ? 'step' : undefined}>
              <span className="voz-marca" aria-hidden="true">
                {estado === 'hecha' ? <IconoCheck size={16} strokeWidth={3} /> : estado === 'pendiente' ? <IconoCandado size={14} /> : p.indice}
              </span>
              <span className="voz-texto">
                <span className="voz-nombre">{p.etiqueta}</span>
                <span className="voz-detalle">{detalle}</span>
              </span>
            </li>
          )
        })}
      </ol>
    </nav>
  )
}
