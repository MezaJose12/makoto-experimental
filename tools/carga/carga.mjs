// T2-21: prueba de carga de Makoto. Simula N participantes en paralelo que recorren el flujo completo
// (sesión → perfil → 6 voces con audio, fin y test → comparación final) contra una URL de Render.
// Sin dependencias: Node.js 22 (fetch nativo).
//
// NUNCA contra la base de producción con datos reales: apunte Render a la rama «desarrollo» de Neon
// (docs/GUIA_DESPLIEGUE.md y README, «Prueba de carga»). Las sesiones quedan marcadas: edad 99,
// carrera «CARGA-T2-21».
//
// Uso:
//   node tools/carga/carga.mjs --url https://makoto-experimental.onrender.com --codigo <código> [--n 50] [--espera 40] [--rapido]
//   --espera  segundos que «escucha» cada voz (debe ser ≥ la duración del audio para que la pista quede verificada)
//   --rapido  no espera: prueba solo la concurrencia (las pistas quedan marcadas como NO verificadas)

const args = Object.fromEntries(process.argv.slice(2).reduce((acc, a, i, all) => {
  if (a.startsWith('--')) acc.push([a.slice(2), all[i + 1]?.startsWith('--') || all[i + 1] === undefined ? true : all[i + 1]])
  return acc
}, []))
const BASE = String(args.url ?? '').replace(/\/$/, '')
const CODIGO = args.codigo
const N = Number(args.n ?? 50)
const ESPERA = args.rapido ? 0 : Number(args.espera ?? 40)
if (!BASE || !CODIGO) {
  console.error('Faltan --url y --codigo. Ejemplo: node tools/carga/carga.mjs --url https://makoto-experimental.onrender.com --codigo ABC123')
  process.exit(2)
}

const tiempos = {}            // endpoint → [ms]
const errores = {}            // "endpoint status" → cantidad
const anotar = (k, ms) => (tiempos[k] ??= []).push(ms)
const error = (k) => (errores[k] = (errores[k] ?? 0) + 1)
const dormir = (s) => new Promise((r) => setTimeout(r, s * 1000))
const azar = (a, b) => a + Math.floor(Math.random() * (b - a + 1))

async function llamar(nombre, ruta, { method = 'GET', body, binario = false } = {}) {
  const t0 = performance.now()
  const r = await fetch(`${BASE}${ruta}`, {
    method,
    headers: body ? { 'Content-Type': 'application/json' } : {},
    body: body ? JSON.stringify(body) : undefined,
  })
  const datos = binario ? await r.arrayBuffer() : await r.text()
  anotar(nombre, performance.now() - t0)
  if (!r.ok) { error(`${nombre} ${r.status}`); throw new Error(`${nombre} → ${r.status} ${binario ? '' : datos.slice(0, 200)}`) }
  return binario ? datos : (datos ? JSON.parse(datos) : null)
}
const evento = (id, tipo, pista, extra = {}) =>
  llamar('eventos', `/api/sesiones/${id}/eventos`, { method: 'POST', body: { tipo, pista, clienteUtc: new Date().toISOString(), ...extra } })

async function participante(n, items) {
  const t0 = performance.now()
  // Llegadas escalonadas en los primeros 10 s, como un laboratorio que entra junto
  await dormir(Math.random() * 10)
  const s = await llamar('iniciar', '/api/sesiones', {
    method: 'POST', body: { consentimientoAceptado: true, consentimientoVersion: 'v3', codigoAcceso: CODIGO },
  })
  const id = s.sesionId
  const pss = items.filter((i) => i.instrumento === 'PSS4').map((i) => ({ itemId: i.id, valor: azar(0, 4) }))
  await llamar('perfil', `/api/sesiones/${id}/perfil`, {
    method: 'POST', body: { edad: 99, sexo: 'PrefieroNoDecir', carrera: 'CARGA-T2-21', semestre: 1, experienciaVoz: azar(1, 5), pss },
  })
  const total = s.pistas.length
  for (const p of s.pistas) {
    const k = p.indice
    await llamar('audio', p.audioUrl, { binario: true })
    await evento(id, 'AudioStart', k, { latenciaMs: azar(80, 400) })
    if (ESPERA) await dormir(ESPERA)
    await evento(id, 'AudioEnd', k, { posicionSeg: ESPERA || 1 })
    await llamar('fin', `/api/sesiones/${id}/pistas/${k}/fin`, { method: 'POST' })
    const conControl = k === s.pistaControlAtencion
    const respuestas = items
      .filter((i) => ['PETS', 'CALIDEZ', 'INTENCION'].includes(i.instrumento) || (conControl && i.instrumento === 'CONTROL'))
      .map((i) => ({ itemId: i.id, valor: i.instrumento === 'CONTROL' ? 100 : azar(i.escalaMin, i.escalaMax) }))
    await llamar('evaluacion', `/api/sesiones/${id}/pistas/${k}/evaluacion`, {
      method: 'POST',
      body: { generoPercibido: ['Femenina', 'Masculina', 'NoSabe'][azar(0, 2)], tono: azar(1, 7), naturalidad: azar(1, 7),
        escuchaCompleta: true, comentario: 'carga', respuestas },
    })
  }
  const ranking = [...Array(total)].map((_, i) => i + 1).sort(() => Math.random() - 0.5)
  const fin = await llamar('finalizar', `/api/sesiones/${id}/finalizar`, {
    method: 'POST', body: { ranking, preguntaAbierta: 'carga', observaciones: 'Sesión simulada T2-21' },
  })
  return { n, codigo: fin.codigoParticipante, segundos: (performance.now() - t0) / 1000 }
}

const pct = (xs, p) => { const s = [...xs].sort((a, b) => a - b); return s[Math.min(s.length - 1, Math.floor((p / 100) * s.length))] }

console.log(`Prueba de carga T2-21 · ${N} participantes · ${BASE} · ${ESPERA ? `espera ${ESPERA} s por voz` : 'modo rápido'}`)
const salud = await fetch(`${BASE}/health/ready`).then((r) => r.status).catch(() => 0)
if (salud !== 200) { console.error(`/health/ready respondió ${salud}: despierte el servicio y vuelva a intentar.`); process.exit(1) }
const items = await llamar('instrumento', '/api/sesiones/instrumento')
const inicio = performance.now()
const resultados = await Promise.allSettled([...Array(N)].map((_, i) => participante(i + 1, items)))
const duracion = (performance.now() - inicio) / 1000

const ok = resultados.filter((r) => r.status === 'fulfilled').map((r) => r.value)
const fallos = resultados.filter((r) => r.status === 'rejected').map((r) => r.reason.message)
console.log(`\nCompletas: ${ok.length} de ${N} en ${duracion.toFixed(0)} s`)
console.log('\nEndpoint        llamadas   p50 ms   p95 ms   máx ms')
for (const [k, xs] of Object.entries(tiempos))
  console.log(`${k.padEnd(15)} ${String(xs.length).padStart(8)} ${pct(xs, 50).toFixed(0).padStart(8)} ${pct(xs, 95).toFixed(0).padStart(8)} ${Math.max(...xs).toFixed(0).padStart(8)}`)
if (Object.keys(errores).length) { console.log('\nErrores por endpoint y estado:'); for (const [k, v] of Object.entries(errores)) console.log(`  ${k}: ${v}`) }
if (fallos.length) { console.log('\nPrimeros fallos:'); for (const f of [...new Set(fallos)].slice(0, 5)) console.log(`  ${f}`) }
console.log('\nRevise en el Dashboard: participantes completos y balance voz × posición (filas del cuadrado latino parejas).')
process.exit(ok.length === N ? 0 : 1)
