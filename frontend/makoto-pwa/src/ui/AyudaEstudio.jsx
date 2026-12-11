// D-27 · Ayuda siempre a mano (heurística 10: ayuda y documentación). Respuestas cortas a las dudas que
// aparecieron en las pruebas: audio, barras, volver atrás, salir y privacidad.
import { Accordion, Button, Modal, Text } from '@mantine/core'
import { useDisclosure } from '@mantine/hooks'
import { IconoAyuda } from './Iconos.jsx'

const PREGUNTAS = [
  ['No escucho el audio', 'Sube el volumen del dispositivo, revisa que los audífonos estén conectados y pulsa reproducir. Si sigue sin sonar, recarga la página: continuarás donde te quedaste.'],
  ['¿Cómo respondo las barras?', 'Toca o arrastra cada barra hasta el punto que refleje tu grado de acuerdo: 0 es «totalmente en desacuerdo» y 100 «totalmente de acuerdo». Empiezan sin respuesta para no influirte.'],
  ['¿Puedo volver atrás?', 'Puedes volver mientras no hayas empezado (bienvenida y consentimiento). Cada voz se escucha una sola vez y, al enviar su cuestionario, queda guardado: así todas las voces se comparan en las mismas condiciones.'],
  ['¿Puedo volver a escuchar una voz?', 'Durante la escucha puedes pausar y continuar, pero no adelantar. Al final, en la comparación, puedes oír 5 segundos de cada voz para recordarlas.'],
  ['¿Y si recargo la página o se va el internet?', 'Tus respuestas se guardan mientras avanzas. Al recargar vuelves al mismo punto, si no pasaron más de 30 minutos sin actividad.'],
  ['Quiero salir del estudio', 'Usa «Salir del estudio» arriba. Tus respuestas no se incluirán y no pasa nada: participar es voluntario.'],
  ['¿Qué datos se guardan?', 'Solo tus respuestas, de forma anónima: no se pide nombre, correo ni cédula. Se usan únicamente para el análisis estadístico.'],
]

export default function AyudaEstudio() {
  const [abierto, { open, close }] = useDisclosure(false)
  return (
    <>
      <Button variant="subtle" size="sm" leftSection={<IconoAyuda size={18} />} onClick={open} aria-haspopup="dialog">Ayuda</Button>
      <Modal opened={abierto} onClose={close} title={<Text fw={700} size="lg">Ayuda</Text>} size="lg">
        <Accordion variant="separated" radius="md" defaultValue={PREGUNTAS[0][0]}>
          {PREGUNTAS.map(([p, r]) => (
            <Accordion.Item key={p} value={p}>
              <Accordion.Control>{p}</Accordion.Control>
              <Accordion.Panel><Text size="sm">{r}</Text></Accordion.Panel>
            </Accordion.Item>
          ))}
        </Accordion>
        <Text size="sm" c="dimmed" mt="md">¿Otra duda? Levanta la mano o pregunta a la persona que coordina la sesión.</Text>
      </Modal>
    </>
  )
}
