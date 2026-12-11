// D-26 · Antes de conversar: una frase hablada (su tono se mide en este dispositivo; la grabación no se guarda ni
// se envía) y el autorreporte «¿Cómo te sientes ahora?». Con eso el agente elige el estilo de su voz si a la
// persona le tocó la condición «adaptada». Se puede seguir sin micrófono.
import { useEffect, useRef, useState } from 'react'
import { Button } from '@mantine/core'
import { Opciones } from './Escalas.jsx'
import { analizarGrabacion } from './vozTono.js'

const MAX_S = 15
const AUTORREPORTE = [
  ['alegre', 'Alegre o animado/a'],
  ['tranquilo', 'Tranquilo/a'],
  ['triste', 'Triste o desanimado/a'],
  ['estresado', 'Estresado/a o ansioso/a'],
]

const tipoGrabacion = () => (typeof MediaRecorder === 'undefined' ? null
  : ['audio/webm;codecs=opus', 'audio/webm', 'audio/ogg;codecs=opus', 'audio/mp4'].find((t) => MediaRecorder.isTypeSupported?.(t)) ?? '')

export default function CalibracionTono({ nombre, onCambio, mostrarMedidas = false }) {
  const [paso, setPaso] = useState('inicio')        // inicio · grabando · analizando · listo · sin-micro
  const [segundos, setSegundos] = useState(0)
  const [resultado, setResultado] = useState(null)  // { tono, puntaje, medidas }
  const [autorreporte, setAutorreporte] = useState(null)
  const [error, setError] = useState(null)
  const grabadorRef = useRef(null)
  const flujoRef = useRef(null)
  const relojRef = useRef(null)
  const puedeGrabar = tipoGrabacion() !== null && !!navigator.mediaDevices?.getUserMedia

  // Avisa al padre: listo cuando hay tono (o se omitió el micrófono) y autorreporte
  useEffect(() => {
    const tono = paso === 'sin-micro' ? 'sin-datos' : resultado?.tono
    onCambio(tono && autorreporte ? { tono, autorreporte } : null)
  }, [paso, resultado, autorreporte, onCambio])

  useEffect(() => () => { clearInterval(relojRef.current); flujoRef.current?.getTracks().forEach((t) => t.stop()) }, [])

  const detener = () => { clearInterval(relojRef.current); if (grabadorRef.current?.state === 'recording') grabadorRef.current.stop() }

  async function grabar() {
    if (paso === 'grabando') { detener(); return }
    setError(null)
    let flujo
    try { flujo = await navigator.mediaDevices.getUserMedia({ audio: { echoCancellation: true, noiseSuppression: true } }) }
    catch { setError('No se pudo usar el micrófono. Revisa el permiso del navegador o continúa sin micrófono.'); return }
    flujoRef.current = flujo
    const tipo = tipoGrabacion()
    const grabador = new MediaRecorder(flujo, tipo ? { mimeType: tipo } : undefined)
    const partes = []
    grabador.ondataavailable = (ev) => { if (ev.data.size) partes.push(ev.data) }
    grabador.onstop = async () => {
      flujo.getTracks().forEach((t) => t.stop())
      setPaso('analizando')
      // El análisis se hace aquí; la grabación se descarta al salir de esta función
      const r = await analizarGrabacion(new Blob(partes, { type: grabador.mimeType || 'audio/webm' }))
      setResultado(r)
      if (r.tono === 'sin-datos') { setPaso('inicio'); setError('No se escuchó lo suficiente. Habla un poco más (unos 5 segundos) o continúa sin micrófono.') }
      else setPaso('listo')
    }
    grabadorRef.current = grabador
    grabador.start()
    setSegundos(0); setPaso('grabando')
    const inicio = Date.now()
    relojRef.current = setInterval(() => {
      const s = Math.floor((Date.now() - inicio) / 1000)
      setSegundos(s)
      if (s >= MAX_S) detener()
    }, 250)
  }

  return (
    <div className="calibracion">
      <p><strong>1. Cuéntale a {nombre} en una o dos frases cómo te fue hoy.</strong></p>
      <p className="nota">Tu voz no se graba ni se envía: solo se mide su tono en tu propio dispositivo, para que {nombre} pueda ajustar su forma de hablar.</p>
      {paso !== 'sin-micro' && (
        <div className="fila">
          {puedeGrabar && (
            <Button variant={paso === 'grabando' ? 'filled' : 'light'} color={paso === 'grabando' ? 'red' : undefined} onClick={grabar}
              loading={paso === 'analizando'} aria-pressed={paso === 'grabando'}>
              {paso === 'grabando' ? `Listo, terminar (${segundos} s)` : paso === 'listo' ? 'Grabar de nuevo' : 'Hablar'}
            </Button>
          )}
          <Button variant="subtle" onClick={() => { detener(); setPaso('sin-micro'); setError(null) }}>
            Prefiero no usar el micrófono
          </Button>
        </div>
      )}
      <p className="nota" role="status" aria-live="polite">
        {paso === 'grabando' && 'Te escucho… habla con naturalidad unos 5 a 10 segundos.'}
        {paso === 'analizando' && 'Midiendo el tono…'}
        {paso === 'listo' && 'Listo ✓'}
        {paso === 'sin-micro' && <>Sin micrófono. <Button variant="subtle" size="compact-sm" onClick={() => setPaso('inicio')}>Usar el micrófono</Button></>}
      </p>
      {mostrarMedidas && resultado?.medidas && (
        <p className="nota">Ensayo · tono detectado: <strong>{resultado.tono}</strong> (puntaje {resultado.puntaje ?? '—'}) ·
          F0 {resultado.medidas.f0Mediana} Hz · variación {resultado.medidas.sdSemitonos} st · {resultado.medidas.silabasPorSeg} sílabas/s ·
          energía ±{resultado.medidas.sdDb} dB · {resultado.medidas.segundosVoz} s con voz</p>
      )}
      {error && <p className="error" role="alert">{error}</p>}
      <Opciones nombre="autorreporte" texto={<><strong>2. ¿Cómo te sientes ahora?</strong></>} opciones={AUTORREPORTE}
        valor={autorreporte} onCambio={setAutorreporte} />
    </div>
  )
}
