import { useEffect, useRef, useState } from 'react'
import { Alert, Paper, Text, TextInput, Title } from '@mantine/core'
import BarraAcciones from '../../ui/BarraAcciones.jsx'
import { sesiones, ApiError } from '../../services/api.js'
import { Opciones } from './Escalas.jsx'
import { irAPrimeraPendiente } from './formulario.js'
import { leerBorrador, guardarBorrador, borrarBorrador } from './borrador.js'

// D-17 · Perfil anónimo al inicio (después del consentimiento, antes de la primera voz). Sin nombre, correo ni
// cédula. Edad, sexo, carrera, semestre y experiencia son covariables; el PSS-4 mide el estrés del último mes
// (Cohen et al., 1983; Remor, 2006). Ver docs/instrumentos.md.
// D-21: una sola tarjeta con dos secciones, pendientes marcadas solo tras intentar enviar y barra de acciones fija.
const PSS_OPCIONES = [[0, 'Nunca'], [1, 'Casi nunca'], [2, 'De vez en cuando'], [3, 'A menudo'], [4, 'Muy a menudo']]
const SEMESTRES = Array.from({ length: 10 }, (_, i) => [i + 1, String(i + 1)])

export default function PerfilParticipante({ sesionId, items, onGuardado }) {
  const pss = items.filter((i) => i.instrumento === 'PSS4')
  // D-22: borrador por si recarga la página antes de continuar
  const [b] = useState(() => leerBorrador(sesionId, 'perfil') ?? {})
  const [edad, setEdad] = useState(b.edad ?? '')
  const [sexo, setSexo] = useState(b.sexo ?? null)
  const [carrera, setCarrera] = useState(b.carrera ?? '')
  const [semestre, setSemestre] = useState(b.semestre ?? null)
  const [experiencia, setExperiencia] = useState(b.experiencia ?? null)
  const [estres, setEstres] = useState(b.estres ?? {})
  useEffect(() => {
    guardarBorrador(sesionId, 'perfil', { edad, sexo, carrera, semestre, experiencia, estres })
  }, [sesionId, edad, sexo, carrera, semestre, experiencia, estres])
  const [error, setError] = useState(null)
  const [enviando, setEnviando] = useState(false)
  const [marcar, setMarcar] = useState(false)
  const formulario = useRef(null)

  const edadNum = Number(edad)
  const edadValida = Number.isInteger(edadNum) && edadNum >= 18 && edadNum <= 99
  const total = 3 + pss.length
  const faltan = [edadValida, sexo != null, experiencia != null, ...pss.map((i) => estres[i.id] != null)].filter((ok) => !ok).length

  async function enviar() {
    if (faltan > 0) {
      setMarcar(true)
      setError(`Faltan ${faltan} ${faltan === 1 ? 'respuesta' : 'respuestas'}. Carrera y semestre son opcionales.`)
      requestAnimationFrame(() => irAPrimeraPendiente(formulario.current))
      return
    }
    setEnviando(true); setError(null)
    try {
      await sesiones.perfil(sesionId, {
        edad: edadNum, sexo, carrera: carrera.trim() || null, semestre, experienciaVoz: experiencia,
        pss: pss.map((i) => ({ itemId: i.id, valor: estres[i.id] })),
      })
      borrarBorrador(sesionId, 'perfil')
      onGuardado()
    } catch (e) {
      // 409: ya se había guardado (p. ej. doble clic o recarga): se sigue adelante
      if (e instanceof ApiError && e.status === 409 && e.problem?.title === 'Perfil ya enviado') onGuardado()
      else setError(`No se pudo guardar: ${e.message}`)
    } finally { setEnviando(false) }
  }

  const claseEdad = `item ${edadValida ? 'respondido' : marcar ? 'pendiente' : ''}`
  return (
    <>
    <Paper p={{ base: 'lg', sm: 'xl' }} shadow="sm" className="cuestionario" ref={formulario}>
      <Title order={1} mb={4}>Sobre ti</Title>
      <Text c="dimmed" mb="lg">Datos anónimos, solo para el análisis estadístico. No te pedimos nombre, correo ni cédula.</Text>

      <div className={claseEdad} data-pendiente={!edadValida || undefined}>
        <TextInput id="edad" label="Edad" description="Entre 18 y 99 años" type="number" inputMode="numeric" min={18} max={99}
          value={edad} onChange={(e) => setEdad(e.currentTarget.value)} w={180}
          error={marcar && !edadValida ? 'Escribe tu edad (18 a 99)' : null} />
      </div>
      <Opciones nombre="sexo" texto="Sexo" valor={sexo} onCambio={setSexo} marcar={marcar}
        opciones={[['Femenino', 'Femenino'], ['Masculino', 'Masculino'], ['PrefieroNoDecir', 'Prefiero no decir']]} />
      <div className="item">
        <TextInput id="carrera" label={<>Carrera <Text span c="dimmed" size="sm">(opcional)</Text></>} maxLength={80} value={carrera}
          onChange={(e) => setCarrera(e.currentTarget.value)} placeholder="Ej.: Ingeniería en Tecnologías de la Información" autoComplete="off" />
      </div>
      <fieldset className="item">
        <legend>Semestre <span className="nota">(opcional)</span></legend>
        <div className="opciones numeros">
          {SEMESTRES.map(([v, e]) => (
            <label key={v} className={semestre === v ? 'opcion elegida' : 'opcion'}>
              <input type="radio" name="semestre" checked={semestre === v} onChange={() => setSemestre(v)} />{e}
            </label>
          ))}
        </div>
      </fieldset>
      <Opciones nombre="exp" texto="¿Con qué frecuencia usas asistentes de voz (Siri, Alexa, Google)?" valor={experiencia} onCambio={setExperiencia} marcar={marcar}
        opciones={[[1, 'Nunca'], [2, 'Rara vez'], [3, 'A veces'], [4, 'A menudo'], [5, 'A diario']]} />

      <Title order={2} mt="xl" mb={4}>Cómo te has sentido</Title>
      <Text c="dimmed" mb="sm">En el <strong>último mes</strong>, ¿con qué frecuencia…</Text>
      {pss.map((i) => (
        <Opciones key={i.id} nombre={`pss-${i.id}`} texto={i.texto} opciones={PSS_OPCIONES} valor={estres[i.id]} marcar={marcar}
          onCambio={(v) => setEstres((x) => ({ ...x, [i.id]: v }))} />
      ))}

      {error && <Alert color="red" variant="light" role="alert" mt="md">{error}</Alert>}
    </Paper>
    {/* D-27: barra fija con el contador de pendientes y el botón */}
    <BarraAcciones estado={faltan > 0 ? `Faltan ${faltan} de ${total}` : 'Todo respondido ✓'}
      principal={{ texto: enviando ? 'Guardando…' : 'Continuar', onClick: enviar, cargando: enviando }} />
    </>
  )
}
