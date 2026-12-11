// D-27 · Barra de navegación del participante, fija abajo y siempre en el mismo lugar (consistencia y control
// del usuario): «Atrás» a la izquierda cuando se puede volver, el estado en el centro y la acción principal a la
// derecha. En celular la acción principal ocupa el ancho para alcanzarla con el pulgar.
import { Button, Group, Text } from '@mantine/core'
import { IconoAtras, IconoSiguiente } from './Iconos.jsx'

export default function BarraAcciones({ atras, estado, principal }) {
  return (
    <div className="barra-acciones" role="group" aria-label="Navegación">
      <Group className="barra-acciones-interior" justify="space-between" wrap="nowrap" gap="sm">
        {atras
          ? <Button variant="default" size="md" leftSection={<IconoAtras size={18} />} onClick={atras.onClick} disabled={atras.disabled}
              className="barra-acciones-atras">
              {/* En celular queda solo la flecha (el texto sigue disponible para lectores de pantalla) */}
              <span className="barra-acciones-atras-texto">{atras.texto ?? 'Atrás'}</span>
            </Button>
          : <span className="barra-acciones-hueco" />}
        {estado && <Text size="sm" c="dimmed" className="barra-acciones-estado" aria-live="polite">{estado}</Text>}
        {principal && (
          <Button size="lg" onClick={principal.onClick} disabled={principal.disabled} loading={principal.cargando}
            id={principal.id} aria-describedby={principal.describedBy} className="barra-acciones-principal"
            rightSection={principal.sinFlecha ? null : <IconoSiguiente size={20} />}>
            {principal.texto}
          </Button>
        )}
      </Group>
    </div>
  )
}
