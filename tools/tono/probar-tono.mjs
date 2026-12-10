// D-26 · Prueba el detector de tono (vozTono.js) con grabaciones WAV, sin navegador.
// Uso (desde la raíz del repo):  node tools/tono/probar-tono.mjs grabacion1.wav grabacion2.wav …
// Sirve para calibrar UMBRALES con las grabaciones del piloto (con permiso de quien graba) comparando con el
// autorreporte. Convierta antes a WAV PCM: ffmpeg -i entrada.m4a -ac 1 -ar 16000 salida.wav
import fs from 'node:fs'
import { analizarMuestras } from '../../frontend/makoto-pwa/src/modules/experimento/vozTono.js'

function leerWav(ruta) {
  const b = fs.readFileSync(ruta)
  let o = 12, fs_ = 16000, bits = 16, datos = null
  while (o < b.length) {
    const id = b.toString('ascii', o, o + 4)
    const n = b.readUInt32LE(o + 4)
    if (id === 'fmt ') { fs_ = b.readUInt32LE(o + 12); bits = b.readUInt16LE(o + 22) }
    if (id === 'data') {
      const m = bits === 16 ? n / 2 : n / 4
      datos = new Float32Array(m)
      for (let i = 0; i < m; i++) datos[i] = bits === 16 ? b.readInt16LE(o + 8 + i * 2) / 32768 : b.readFloatLE(o + 8 + i * 4)
    }
    o += 8 + n + (n % 2)
  }
  if (!datos) throw new Error(`${ruta}: no es un WAV PCM`)
  return { datos, fs: fs_ }
}

for (const ruta of process.argv.slice(2)) {
  const { datos, fs: frecuencia } = leerWav(ruta)
  const r = analizarMuestras(datos, frecuencia)
  console.log(ruta.split(/[\\/]/).pop().padEnd(28), r.tono.padEnd(10), String(r.puntaje).padEnd(6), JSON.stringify(r.medidas))
}
