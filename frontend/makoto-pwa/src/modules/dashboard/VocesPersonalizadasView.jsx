import { useState } from 'react'
import { Link, useOutletContext } from 'react-router-dom'
import CertificarPista from './CertificarPista.jsx'

// D-16 fase 2 · Pantalla A4 «Voces personalizadas» (Figma, Tarjeta 3). Solo Admin.
// Sube una grabación del guion (p. ej. la propia voz), la analiza con Praat y, si se elige un F0 objetivo,
// la lleva a ese F0 con PSOLA antes de igualarla a 70 dB y certificarla como las voces sintéticas.

const MAX_SUBIDA = 50 * 1024 * 1024

export default function VocesPersonalizadasView() {
  const { token, rol } = useOutletContext()
  const [archivo, setArchivo] = useState(null)
  const [arrastrando, setArrastrando] = useState(false)
  const [error, setError] = useState('')
  const [vuelta, setVuelta] = useState(0)     // reinicia el formulario para subir otra grabación

  function elegir(f) {
    if (!f) return
    setError('')
    if (f.size > MAX_SUBIDA) { setError('El archivo supera los 50 MB.'); return }
    setArchivo(f); setVuelta((v) => v + 1)
  }

  return (
    <div className="pila panel">
      <section className="tarjeta ancha">
        <Link to="/admin" className="nota">← Dashboard</Link>
        <h1>Voces personalizadas</h1>
        <p className="nota">
          Sube una grabación del guion (por ejemplo, tu propia voz). El sistema puede llevarla al F0 objetivo con Praat (PSOLA),
          igualar la intensidad y certificarla igual que las voces sintéticas.
        </p>
      </section>

      <section className="tarjeta ancha">
        {rol !== 'Admin' ? <p className="nota">Solo el rol Admin puede subir voces.</p> : (
          <>
            <label
              className={`vs-zona${arrastrando ? ' activa' : ''}`}
              onDragOver={(e) => { e.preventDefault(); setArrastrando(true) }}
              onDragLeave={() => setArrastrando(false)}
              onDrop={(e) => { e.preventDefault(); setArrastrando(false); elegir(e.dataTransfer.files?.[0]) }}
            >
              <input type="file" accept="audio/*,.wav,.mp3,.m4a,.ogg,.flac,.webm"
                     onChange={(e) => { elegir(e.target.files?.[0]); e.target.value = '' }} />
              <strong>{archivo ? archivo.name : 'Arrastra aquí una grabación (WAV, MP3 o M4A)'}</strong>
              <span className="nota">
                {archivo ? `${(archivo.size / 1048576).toFixed(1)} MB · haz clic para cambiarla`
                  : 'Lee el guion actual completo, en un lugar silencioso. Duración esperada: 35–45 s.'}
              </span>
            </label>
            {error && <p role="alert" className="error">{error}</p>}
            {archivo && <CertificarPista key={vuelta} token={token} archivo={archivo} origen="Grabacion" />}
          </>
        )}
      </section>
    </div>
  )
}
