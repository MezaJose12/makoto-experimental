import { useRef, useState } from 'react'
import { ActionIcon, Alert, Button, Group, Paper, Stack, Text, Textarea, Title } from '@mantine/core'
import BarraAcciones from '../../ui/BarraAcciones.jsx'
import { IconoAbajo, IconoArriba, IconoPlay } from '../../ui/Iconos.jsx'
import { sesiones, urlApi } from '../../services/api.js'

// T2-08 · Comparación final (Figma P5). El ranking se ordena con ↑ ↓ (funciona igual con teclado, mouse y
// pantalla táctil) y cada voz se puede volver a oír 5 segundos para recordarla.
// D-17: los datos del participante se piden al inicio (perfil); aquí se agrega una pregunta abierta.
export default function ComparacionFinal({ sesionId, pistas, onTerminada }) {
  const [orden, setOrden] = useState(() => pistas.map((p) => p.indice))
  const [preguntaAbierta, setPreguntaAbierta] = useState('')
  const [observaciones, setObservaciones] = useState('')
  const [error, setError] = useState(null)
  const [enviando, setEnviando] = useState(false)
  const sonando = useRef(null)
  // D-21: anuncia cada cambio de puesto a los lectores de pantalla y conserva el foco en el botón pulsado
  const [anuncio, setAnuncio] = useState('')

  const mover = (pos, delta) => {
    const destino = pos + delta
    if (destino < 0 || destino >= orden.length) return
    const n = [...orden];
    [n[pos], n[destino]] = [n[destino], n[pos]]
    setOrden(n)
    setAnuncio(`${pistas[n[destino] - 1].etiqueta} ahora en el puesto ${destino + 1} de ${n.length}`)
  }

  function oir5s(indice) {
    sonando.current?.pause()
    const a = new Audio(urlApi(pistas[indice - 1].audioUrl))
    sonando.current = a
    a.play().catch(() => {})
    setTimeout(() => a.pause(), 5000)
  }

  async function enviar() {
    setEnviando(true); setError(null)
    try {
      const r = await sesiones.finalizar(sesionId, {
        ranking: orden, preguntaAbierta: preguntaAbierta.trim() || null, observaciones: observaciones.trim() || null,
      })
      sonando.current?.pause()
      onTerminada(r.codigoParticipante)
    } catch (e) { setError(`No se pudo enviar: ${e.message}`) } finally { setEnviando(false) }
  }

  return (
    <>
      <Paper p={{ base: 'lg', sm: 'xl' }} shadow="sm" className="cuestionario">
        <Title order={1} mb={4}>Compara las voces</Title>
        <Text c="dimmed" mb="lg">Ordena las voces de la que más empatía te transmitió (1) a la que menos ({pistas.length}). Puedes volver a escuchar 5 segundos de cada una.</Text>
        <ol className="ranking">
          {orden.map((indice, pos) => (
            <li key={indice} className={pos === 0 ? 'primero' : ''}>
              <span className="puesto" aria-hidden="true">{pos + 1}</span>
              <span className="nombre"><span className="solo-lector">Puesto {pos + 1}: </span>{pistas[indice - 1].etiqueta}</span>
              <Group gap={6} wrap="nowrap" className="ranking-acciones">
                <Button variant="light" size="compact-md" h={44} leftSection={<IconoPlay size={14} />} onClick={() => oir5s(indice)}
                  aria-label={`Escuchar 5 segundos de la ${pistas[indice - 1].etiqueta}`}>5 s</Button>
                <ActionIcon variant="default" size={44} onClick={() => mover(pos, -1)} disabled={pos === 0} aria-label={`Subir la ${pistas[indice - 1].etiqueta}`}><IconoArriba /></ActionIcon>
                <ActionIcon variant="default" size={44} onClick={() => mover(pos, 1)} disabled={pos === orden.length - 1} aria-label={`Bajar la ${pistas[indice - 1].etiqueta}`}><IconoAbajo /></ActionIcon>
              </Group>
            </li>
          ))}
        </ol>
        <p className="solo-lector" role="status" aria-live="polite">{anuncio}</p>
        {/* D-17: pregunta abierta para el análisis cualitativo */}
        <Stack gap="md" mt="xl">
          <Textarea id="abierta" label={<>¿Qué hizo que una voz te pareciera más empática que otra? <Text span c="dimmed" size="sm">(opcional)</Text></>}
            maxLength={1000} minRows={4} value={preguntaAbierta} onChange={(e) => setPreguntaAbierta(e.currentTarget.value)}
            placeholder="El tono, la calidez, la velocidad, si sonaba natural…" />
          <Textarea id="obs" label={<>Observaciones generales <Text span c="dimmed" size="sm">(opcional)</Text></>} maxLength={2000}
            value={observaciones} onChange={(e) => setObservaciones(e.currentTarget.value)} placeholder="Algo más que quieras contarnos sobre el estudio…" />
        </Stack>
        {error && <Alert color="red" variant="light" role="alert" mt="md">{error}</Alert>}
      </Paper>
      <BarraAcciones estado="Último paso"
        principal={{ texto: enviando ? 'Enviando…' : 'Enviar respuestas', onClick: enviar, cargando: enviando, sinFlecha: true }} />
    </>
  )
}
