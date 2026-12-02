import { useState } from 'react'
import { sesiones, ApiError } from '../../services/api.js'
import { Opciones } from './Escalas.jsx'

// D-17 · Perfil anónimo al inicio (después del consentimiento, antes de la primera voz). Sin nombre, correo ni
// cédula. Edad, sexo, carrera, semestre y experiencia son covariables; el PSS-4 mide el estrés del último mes
// (Cohen et al., 1983; Remor, 2006). Ver docs/instrumentos.md.
const PSS_OPCIONES = [[0, 'Nunca'], [1, 'Casi nunca'], [2, 'De vez en cuando'], [3, 'A menudo'], [4, 'Muy a menudo']]
const SEMESTRES = Array.from({ length: 10 }, (_, i) => [i + 1, String(i + 1)])

export default function PerfilParticipante({ sesionId, items, onGuardado }) {
  const pss = items.filter((i) => i.instrumento === 'PSS4')
  const [edad, setEdad] = useState('')
  const [sexo, setSexo] = useState(null)
  const [carrera, setCarrera] = useState('')
  const [semestre, setSemestre] = useState(null)
  const [experiencia, setExperiencia] = useState(null)
  const [estres, setEstres] = useState({})
  const [error, setError] = useState(null)
  const [enviando, setEnviando] = useState(false)

  const edadNum = Number(edad)
  const edadValida = Number.isInteger(edadNum) && edadNum >= 18 && edadNum <= 99
  const faltan = [edadValida, sexo != null, experiencia != null, ...pss.map((i) => estres[i.id] != null)].filter((ok) => !ok).length

  async function enviar() {
    if (faltan > 0) { setError(`Faltan ${faltan} respuestas (marcadas en amarillo). Carrera y semestre son opcionales.`); return }
    setEnviando(true); setError(null)
    try {
      await sesiones.perfil(sesionId, {
        edad: edadNum, sexo, carrera: carrera.trim() || null, semestre, experienciaVoz: experiencia,
        pss: pss.map((i) => ({ itemId: i.id, valor: estres[i.id] })),
      })
      onGuardado()
    } catch (e) {
      // 409: ya se había guardado (p. ej. doble clic o recarga): se sigue adelante
      if (e instanceof ApiError && e.status === 409 && e.problem?.title === 'Perfil ya enviado') onGuardado()
      else setError(`No se pudo guardar: ${e.message}`)
    } finally { setEnviando(false) }
  }

  return (
    <div className="pila">
      <section className="tarjeta cuestionario">
        <h1>Sobre ti</h1>
        <p className="nota">Datos anónimos, solo para el análisis estadístico. No te pedimos nombre, correo ni cédula.</p>
        <label className={edadValida ? 'item' : 'item pendiente'} htmlFor="edad">Edad
          <input id="edad" type="number" inputMode="numeric" min="18" max="99" value={edad} onChange={(e) => setEdad(e.target.value)} className="corto" />
        </label>
        <Opciones nombre="sexo" texto="Sexo" valor={sexo} onCambio={setSexo}
          opciones={[['Femenino', 'Femenino'], ['Masculino', 'Masculino'], ['PrefieroNoDecir', 'Prefiero no decir']]} />
        <label className="item" htmlFor="carrera">Carrera (opcional)
          <input id="carrera" className="texto" maxLength={80} value={carrera} onChange={(e) => setCarrera(e.target.value)} placeholder="Ej.: Ingeniería en Tecnologías de la Información" />
        </label>
        <fieldset className="item">
          <legend>Semestre (opcional)</legend>
          <div className="opciones compacto" role="radiogroup">
            {SEMESTRES.map(([v, e]) => (
              <label key={v} className={semestre === v ? 'opcion elegida' : 'opcion'}>
                <input type="radio" name="semestre" checked={semestre === v} onChange={() => setSemestre(v)} />{e}
              </label>
            ))}
          </div>
        </fieldset>
        <Opciones nombre="exp" texto="¿Con qué frecuencia usas asistentes de voz (Siri, Alexa, Google)?" valor={experiencia} onCambio={setExperiencia}
          opciones={[[1, 'Nunca'], [2, 'Rara vez'], [3, 'A veces'], [4, 'A menudo'], [5, 'A diario']]} />
      </section>

      <section className="tarjeta cuestionario">
        <h1>Cómo te has sentido</h1>
        <p className="nota">En el <strong>último mes</strong>, ¿con qué frecuencia…</p>
        {pss.map((i) => (
          <Opciones key={i.id} nombre={`pss-${i.id}`} texto={i.texto} opciones={PSS_OPCIONES} valor={estres[i.id]}
            onCambio={(v) => setEstres((x) => ({ ...x, [i.id]: v }))} />
        ))}
        {error && <p role="alert" className="error">{error}</p>}
        <div className="fila">
          <button onClick={enviar} disabled={enviando}>{enviando ? 'Guardando…' : 'Continuar'}</button>
          {faltan > 0 && <span className="nota">Faltan {faltan} respuestas</span>}
        </div>
      </section>
    </div>
  )
}
