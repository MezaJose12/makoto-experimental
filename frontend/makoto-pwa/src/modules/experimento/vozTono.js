// D-26 · Tono de voz del participante, medido SOLO en el navegador.
// El audio no se guarda ni se envía para esto: se calcula aquí y al servidor solo llega la categoría
// («animado», «neutral», «bajo» o «sin-datos»). En los mensajes de voz el audio sí viaja, pero solo para
// transcribirlo (como antes de D-26).
//
// Qué se mide (prosodia, independiente del idioma y casi del sexo del hablante):
//  · variación del F0 en semitonos alrededor de su propia mediana (voz animada = entonación más movida);
//  · ritmo: picos de energía (≈ sílabas) por segundo de habla;
//  · variación de la energía en dB (voz apagada = más monótona).
// Con eso se estima la ACTIVACIÓN (animado ↔ bajo), que la prosodia distingue razonablemente; si la emoción es
// positiva o negativa no se puede saber bien solo por la voz, por eso se pide también el autorreporte.
// Los umbrales son heurísticos: se calibran con el piloto comparando con el autorreporte.

export const UMBRALES = {
  sdSemitonos: 2.5, escalaSd: 1.0,      // variación típica del F0 en habla leída ≈ 2–3 st
  silabasPorSeg: 4.0, escalaSilabas: 1.0,
  sdDb: 4.0, escalaDb: 1.5,           // habla normal ≈ 4 dB; voz apagada < 2,5 dB
  animado: 0.65, bajo: -0.5,            // puntaje de activación (promedio de los tres z)
  minVozSeg: 1.0,                       // menos de 1 s con voz → «sin-datos»
}

const FS = 16000            // se remuestrea a 16 kHz
const VENTANA = 640         // 40 ms
const SALTO = 320           // 20 ms
const F0_MIN = 70, F0_MAX = 400
const MAX_SEG = 25          // solo los primeros 25 s (suficiente y rápido en celulares)

function remuestrear(datos, fs) {
  if (fs === FS) return datos.slice(0, MAX_SEG * FS)
  const r = fs / FS
  const n = Math.min(Math.floor(datos.length / r), MAX_SEG * FS)
  const out = new Float32Array(n)
  for (let i = 0; i < n; i++) {
    // promedio simple (filtro paso bajo burdo) antes de diezmar
    const a = Math.floor(i * r), b = Math.min(datos.length, Math.floor((i + 1) * r))
    let s = 0
    for (let j = a; j < b; j++) s += datos[j]
    out[i] = s / Math.max(1, b - a)
  }
  return out
}

// F0 de una ventana con YIN (diferencia normalizada acumulada); null si no es sonora
function f0Yin(x, inicio) {
  const tauMin = Math.floor(FS / F0_MAX), tauMax = Math.ceil(FS / F0_MIN)
  const W = VENTANA - tauMax
  if (W <= 0) return null
  const d = new Float32Array(tauMax + 1)
  for (let tau = 1; tau <= tauMax; tau++) {
    let s = 0
    for (let j = 0; j < W; j++) { const v = x[inicio + j] - x[inicio + j + tau]; s += v * v }
    d[tau] = s
  }
  let acumulado = 0
  for (let tau = 1; tau <= tauMax; tau++) {
    acumulado += d[tau]
    const cmnd = acumulado > 0 ? d[tau] * tau / acumulado : 1
    if (tau >= tauMin && cmnd < 0.15) {
      // mínimo local y refinamiento parabólico
      let t = tau
      while (t + 1 <= tauMax && d[t + 1] < d[t]) t++
      const a = d[t - 1] ?? d[t], b = d[t], c = d[t + 1] ?? d[t]
      const p = (a - c) / (2 * (a - 2 * b + c) || 1)
      return FS / (t + (Number.isFinite(p) ? p : 0))
    }
  }
  return null
}

const mediana = (v) => { const s = [...v].sort((a, b) => a - b); const m = s.length >> 1; return s.length % 2 ? s[m] : (s[m - 1] + s[m]) / 2 }
const desv = (v) => { const m = v.reduce((a, b) => a + b, 0) / v.length; return Math.sqrt(v.reduce((a, b) => a + (b - m) ** 2, 0) / v.length) }
const percentil = (v, p) => { const s = [...v].sort((a, b) => a - b); return s[Math.min(s.length - 1, Math.floor(p * s.length))] }

/** Analiza muestras mono (Float32Array) y devuelve { tono, puntaje, medidas }. Exportada para las pruebas. */
export function analizarMuestras(datos, fs) {
  const x = remuestrear(datos, fs)
  const tramas = Math.floor((x.length - VENTANA) / SALTO)
  if (tramas < 10) return { tono: 'sin-datos', puntaje: null, medidas: null }

  const rms = new Float32Array(tramas)
  for (let k = 0; k < tramas; k++) {
    let s = 0
    for (let j = 0; j < VENTANA; j++) { const v = x[k * SALTO + j]; s += v * v }
    rms[k] = Math.sqrt(s / VENTANA)
  }
  // Umbral de voz adaptado al ruido de fondo de esa grabación
  const umbral = Math.max(0.004, percentil(rms, 0.2) * 3)
  const sonoras = []
  const f0 = []
  const db = []
  for (let k = 0; k < tramas; k++) {
    if (rms[k] < umbral) continue
    const hz = f0Yin(x, k * SALTO)
    if (hz && hz >= F0_MIN && hz <= F0_MAX) { sonoras.push(k); f0.push(hz); db.push(20 * Math.log10(rms[k])) }
  }
  const segundosVoz = sonoras.length * SALTO / FS
  if (segundosVoz < UMBRALES.minVozSeg) return { tono: 'sin-datos', puntaje: null, medidas: { segundosVoz } }

  // F0 en semitonos respecto a su mediana; se descartan saltos de octava (errores típicos del detector)
  const m = mediana(f0)
  const st = f0.map((h) => 12 * Math.log2(h / m)).filter((s) => Math.abs(s) < 10)
  const sdSemitonos = desv(st)
  const sdDb = desv(db)

  // Ritmo: picos de la envolvente de energía (suavizada 60 ms) separados ≥ 120 ms, dentro del tramo con habla
  const env = Array.from(rms, (_, k) => {
    let s = 0, n = 0
    for (let j = Math.max(0, k - 1); j <= Math.min(tramas - 1, k + 1); j++) { s += rms[j]; n++ }
    return s / n
  })
  let picos = 0, ultimo = -10
  for (let k = 1; k < tramas - 1; k++) {
    if (env[k] > umbral * 1.5 && env[k] >= env[k - 1] && env[k] > env[k + 1] && k - ultimo >= 6) { picos++; ultimo = k }
  }
  const tramoSeg = (sonoras[sonoras.length - 1] - sonoras[0] + 1) * SALTO / FS
  const silabasPorSeg = picos / Math.max(tramoSeg, 0.5)

  const U = UMBRALES
  const z = [
    (sdSemitonos - U.sdSemitonos) / U.escalaSd,
    (silabasPorSeg - U.silabasPorSeg) / U.escalaSilabas,
    (sdDb - U.sdDb) / U.escalaDb,
  ].map((v) => Math.max(-3, Math.min(3, v)))
  const puntaje = z.reduce((a, b) => a + b, 0) / z.length
  const tono = puntaje > U.animado ? 'animado' : puntaje < U.bajo ? 'bajo' : 'neutral'
  const r2 = (v) => Math.round(v * 100) / 100
  return { tono, puntaje: r2(puntaje), medidas: { segundosVoz: r2(segundosVoz), f0Mediana: Math.round(m), sdSemitonos: r2(sdSemitonos), silabasPorSeg: r2(silabasPorSeg), sdDb: r2(sdDb) } }
}

/** Decodifica una grabación (Blob del MediaRecorder) y la analiza. Nunca lanza: si falla, «sin-datos». */
export async function analizarGrabacion(blob) {
  try {
    const Contexto = window.AudioContext || window.webkitAudioContext
    if (!Contexto || !blob?.size) return { tono: 'sin-datos', puntaje: null, medidas: null }
    const ctx = new Contexto()
    try {
      const buf = await ctx.decodeAudioData(await blob.arrayBuffer())
      const canal = buf.getChannelData(0)
      return analizarMuestras(canal, buf.sampleRate)
    } finally { ctx.close().catch(() => {}) }
  } catch {
    return { tono: 'sin-datos', puntaje: null, medidas: null }
  }
}
