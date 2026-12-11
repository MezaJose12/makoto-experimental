import { Link, useLocation, useNavigate } from 'react-router-dom'
import { Anchor, Button, Group, Paper, SimpleGrid, Stack, Text, ThemeIcon, Title } from '@mantine/core'
import { IconoAudifonos, IconoEscudo, IconoMano, IconoReloj, IconoSiguiente } from '../../ui/Iconos.jsx'

// D-17 · Pantalla de inicio (raíz del sitio). Presenta el estudio y lleva al consentimiento conservando el
// código del laboratorio (?codigo=…). El acceso del administrador queda como un enlace discreto.
// D-27: rediseño con Mantine: una sola acción principal, datos clave con ícono y texto (no solo color).
const haySesion = () => { try { return Boolean(sessionStorage.getItem('makoto.sesion')) } catch { return false } }

const DATOS = [
  [IconoReloj, '≈ 25 minutos', 'Escuchas y respondes desde tu celular o computadora.'],
  [IconoAudifonos, 'Con audífonos', 'O con el volumen alto, en un lugar tranquilo.'],
  [IconoEscudo, 'Anónimo', 'Sin nombre, correo ni cédula.'],
  [IconoMano, 'Voluntario', 'Puedes salir cuando quieras.'],
]

export default function BienvenidaView() {
  const navegar = useNavigate()
  const { search } = useLocation()
  const continuar = haySesion()

  return (
    <Stack gap="lg" className="pantalla">
      <Paper p={{ base: 'lg', sm: 'xl' }} shadow="sm" className="bienvenida">
        <Text size="sm" fw={600} c="pino.8" mb={6}>Universidad de las Fuerzas Armadas ESPE</Text>
        <Title order={1} mb="md">Efecto del género y la frecuencia vocal en la empatía percibida de un chatbot de apoyo emocional estudiantil</Title>
        <Text size="lg" mb="xl" maw={620}>
          Queremos saber cómo perciben los estudiantes distintas voces de un asistente de apoyo emocional.
          Escucharás varias respuestas de voz a un mensaje sobre estrés académico y contarás qué te transmitió cada una.
        </Text>
        <SimpleGrid cols={{ base: 1, xs: 2 }} spacing="md" mb="xl" component="ul" className="lista-limpia">
          {DATOS.map(([Icono, titulo, texto]) => (
            <Group key={titulo} component="li" gap="sm" wrap="nowrap" align="flex-start">
              <ThemeIcon variant="light" size={40} radius="md"><Icono size={22} /></ThemeIcon>
              <div><Text fw={700}>{titulo}</Text><Text size="sm" c="dimmed">{texto}</Text></div>
            </Group>
          ))}
        </SimpleGrid>
        <Group justify="space-between" align="center" gap="md" className="bienvenida-accion">
          <Text size="sm" c="dimmed">Ingeniería en Tecnologías de la Información · Proyecto de titulación</Text>
          <Button size="xl" rightSection={<IconoSiguiente size={22} />} onClick={() => navegar(`/estudio${search}`)} className="boton-ancho-movil">
            {continuar ? 'Continuar mi participación' : 'Participar en el estudio'}
          </Button>
        </Group>
      </Paper>
      <Text ta="center" size="sm"><Anchor component={Link} to="/admin" c="dimmed">Acceso administrador</Anchor></Text>
    </Stack>
  )
}
