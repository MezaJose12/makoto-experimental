// Único lugar de la PWA que habla con la API. Las vistas nunca usan fetch directamente.
const BASE_URL = import.meta.env.VITE_API_URL ?? ''

export class ApiError extends Error {
  constructor(status, problem) {
    super(problem?.detail || problem?.title || `Error HTTP ${status}`)
    this.status = status
    this.problem = problem
  }
}

async function request(path, { method = 'GET', body, headers = {} } = {}) {
  const response = await fetch(`${BASE_URL}${path}`, {
    method,
    headers: { ...(body ? { 'Content-Type': 'application/json' } : {}), ...headers },
    body: body ? JSON.stringify(body) : undefined,
  })
  const isJson = response.headers.get('content-type')?.includes('json')
  const data = isJson ? await response.json() : null
  // D-22: si el servidor dice que la sesión del participante se cerró (expiró o terminó), la PWA lo avisa una vez
  if (response.status === 409 && data?.title === 'Sesión cerrada' && path.startsWith('/api/sesiones/'))
    window.dispatchEvent(new CustomEvent('makoto:sesion-cerrada'))
  if (!response.ok) throw new ApiError(response.status, data)
  return data
}

// ── Estudiante ──
export const sesiones = {
  iniciar: (consentimientoVersion, codigoAcceso) =>
    request('/api/sesiones', { method: 'POST', body: { consentimientoAceptado: true, consentimientoVersion, codigoAcceso } }),
  obtener: (id) => request(`/api/sesiones/${id}`),
  // D-17: perfil anónimo al inicio (edad, sexo, carrera, semestre, experiencia y PSS-4)
  perfil: (id, datos) => request(`/api/sesiones/${id}/perfil`, { method: 'POST', body: datos }),
  // T2-07: avisa que la pista terminó; el servidor desbloquea la siguiente
  finPista: (id, indice) => request(`/api/sesiones/${id}/pistas/${indice}/fin`, { method: 'POST' }),
  // T2-08: Test (PETS · Calidez) por voz y cierre con la comparación final
  instrumento: () => request('/api/sesiones/instrumento'),
  evaluarPista: (id, indice, evaluacion) =>
    request(`/api/sesiones/${id}/pistas/${indice}/evaluacion`, { method: 'POST', body: evaluacion }),
  finalizar: (id, cierre) => request(`/api/sesiones/${id}/finalizar`, { method: 'POST', body: cierre }),
  // D-22: el participante decide salir; la sesión se cierra y no entra en los resultados
  abandonar: (id) => request(`/api/sesiones/${id}/abandonar`, { method: 'POST' }),
}

// T2-10: telemetría. Nunca interrumpe al participante: si falla la red, el evento se pierde en silencio.
// keepalive permite que el envío termine aunque el estudiante cierre o cambie de página.
export const telemetria = {
  enviar: (sesionId, tipo, datos = {}) => {
    try {
      fetch(`${BASE_URL}/api/sesiones/${sesionId}/eventos`, {
        method: 'POST',
        keepalive: true,
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ tipo, clienteUtc: new Date().toISOString(), ...datos }),
      }).catch(() => {})
    } catch { /* navegador sin fetch keepalive: se ignora */ }
  },
}

// T2-07: las URL de audio que devuelve la API son relativas (/api/...); en desarrollo la API está en otro puerto
export const urlApi = (ruta) => `${BASE_URL}${ruta}`

// ── Administrador ──
// T2-20: el panel usa el JWT del login (Authorization: Bearer). Reemplaza a la clave temporal X-Admin-Key.
const autorizacion = (token) => ({ Authorization: `Bearer ${token}` })
const conClave = (token) => ({ headers: autorizacion(token) })
export const auth = {
  login: (usuario, contrasena) => request('/api/auth/login', { method: 'POST', body: { usuario, contrasena } }),
  sesion: (token) => request('/api/auth/sesion', conClave(token)),
  // T2-20 (Identity): cerrar sesión revoca el token en el servidor; cambiar la contraseña devuelve uno nuevo
  logout: (token) => request('/api/auth/logout', { method: 'POST', ...conClave(token) }),
  cambiarContrasena: (token, actual, nueva) =>
    request('/api/auth/contrasena', { method: 'POST', body: { actual, nueva }, ...conClave(token) }),
}
// T2-20: cuentas del panel y registro de accesos (solo rol Admin)
export const cuentas = {
  usuarios: (token) => request('/api/admin/usuarios', conClave(token)),
  crear: (token, datos) => request('/api/admin/usuarios', { method: 'POST', body: datos, ...conClave(token) }),
  eliminar: (token, id) => request(`/api/admin/usuarios/${id}`, { method: 'DELETE', ...conClave(token) }),
  accesos: (token, limite = 100) => request(`/api/admin/accesos?limite=${limite}`, conClave(token)),
}
export const admin = {
  condiciones: (clave) => request('/api/admin/condiciones', conClave(clave)),
  cuotas: (clave) => request('/api/admin/cuotas', conClave(clave)),
  // T2-12: indicadores, contrabalanceo, telemetría reciente y dataset anonimizado (CSV)
  resumen: (token) => request('/api/admin/resumen', conClave(token)),
  balance: (token) => request('/api/admin/balance', conClave(token)),
  telemetria: (token) => request('/api/admin/telemetria', conClave(token)),
  // D-23: línea de tiempo de una sesión (todos sus eventos)
  eventos: (token, sesionId) => request(`/api/admin/telemetria/${sesionId}`, conClave(token)),
  // D-22: prueba = true descarga solo las sesiones de prueba (piloto, demo)
  csv: (token, prueba = false) => blobConClave(`/api/admin/exportar.csv${prueba ? '?prueba=true' : ''}`, token),
}

// D-22: ajustes del estudio (códigos y meta) sin volver a desplegar
export const estudio = {
  obtener: (token) => request('/api/admin/estudio', conClave(token)),
  guardar: (token, datos) => request('/api/admin/estudio', { method: 'PUT', body: datos, ...conClave(token) }),
}

// ── D-15 · Voice Studio (A5 «Voz a partir de un audio») ──
// El navegador solo habla con Makoto (sesión JWT del panel). Makoto reenvía a Colab con la clave de Voice Studio,
// que vive en Render y nunca llega aquí. Los audios se descargan como blob con la cabecera (no hay ?key=).
const VS = '/api/admin/voice-studio'
async function blobConClave(ruta, clave) {
  const r = await fetch(`${BASE_URL}${ruta}`, { headers: autorizacion(clave) })
  if (!r.ok) throw new ApiError(r.status, await r.json().catch(() => null))
  return r.blob()
}
export const voiceStudio = {
  conexion: (clave) => request(`${VS}/conexion`, conClave(clave)),
  guardarConexion: (clave, url) => request(`${VS}/conexion`, { method: 'PUT', body: { url }, ...conClave(clave) }),
  estado: (clave) => request(`${VS}/estado`, conClave(clave)),
  voces: (clave) => request(`${VS}/voces`, conClave(clave)),
  borrarVoz: (clave, id) => request(`${VS}/voces/${id}`, { method: 'DELETE', ...conClave(clave) }),
  muestra: (clave, id) => blobConClave(`${VS}/voces/${id}/muestra`, clave),
  sintetizar: (clave, datos) => request(`${VS}/sintesis`, { method: 'POST', body: datos, ...conClave(clave) }),
  trabajo: (clave, id) => request(`${VS}/trabajos/${id}`, conClave(clave)),
  audio: (clave, id) => blobConClave(`${VS}/audios/${id}`, clave),
  metadatos: (clave, id) => request(`${VS}/audios/${id}/meta`, conClave(clave)),
  // Con XMLHttpRequest para mostrar el avance de la subida (fetch no lo informa); los videos pesan
  subirVoz: (clave, formulario, onAvance) => new Promise((resolve, reject) => {
    const xhr = new XMLHttpRequest()
    xhr.open('POST', `${BASE_URL}${VS}/voces`)
    xhr.setRequestHeader('Authorization', `Bearer ${clave}`)
    xhr.upload.onprogress = (e) => e.lengthComputable && onAvance?.(Math.round((100 * e.loaded) / e.total))
    xhr.onload = () => {
      let datos = null
      try { datos = JSON.parse(xhr.responseText) } catch { /* respuesta sin JSON */ }
      if (xhr.status >= 200 && xhr.status < 300) resolve(datos)
      else reject(new ApiError(xhr.status, datos))
    }
    xhr.onerror = () => reject(new ApiError(0, { detail: 'Sin conexión con Makoto.' }))
    xhr.send(formulario)
  }),
}

// ── D-16 · Voces del experimento (A2; A4 y A5 crean voces por la misma vía) ──
// Subida con XMLHttpRequest para mostrar el avance; el servidor mide con Praat y certifica (puede tardar ~20 s).
function subirConAvance(ruta, token, formulario, onAvance) {
  return new Promise((resolve, reject) => {
    const xhr = new XMLHttpRequest()
    xhr.open('POST', `${BASE_URL}${ruta}`)
    xhr.setRequestHeader('Authorization', `Bearer ${token}`)
    xhr.upload.onprogress = (e) => e.lengthComputable && onAvance?.(Math.round((100 * e.loaded) / e.total))
    xhr.upload.onload = () => onAvance?.(100)
    xhr.onload = () => {
      let datos = null
      try { datos = JSON.parse(xhr.responseText) } catch { /* respuesta sin JSON */ }
      if (xhr.status >= 200 && xhr.status < 300) resolve(datos)
      else reject(new ApiError(xhr.status, datos))
    }
    xhr.onerror = () => reject(new ApiError(0, { detail: 'Sin conexión con el servidor.' }))
    xhr.send(formulario)
  })
}
export const voces = {
  listar: (token) => request('/api/admin/voces', conClave(token)),
  audio: (token, id) => blobConClave(`/api/admin/voces/${id}/audio`, token),
  subir: (token, formulario, onAvance) => subirConAvance('/api/admin/voces', token, formulario, onAvance),
  // D-16 fase 2 (A4): mide una grabación con Praat sin guardarla
  analizar: (token, formulario, onAvance) => subirConAvance('/api/admin/voces/analizar', token, formulario, onAvance),
  guardarConjunto: (token, orden, activas, confirmar = false) =>
    request('/api/admin/voces/conjunto', { method: 'PUT', body: { orden, activas, confirmar }, ...conClave(token) }),
  eliminar: (token, id) => request(`/api/admin/voces/${id}`, { method: 'DELETE', ...conClave(token) }),
}

export const salud = () => request('/health/ready')

// ── D-19 · Generar voces con IA (ElevenLabs y Google AI Studio). Solo Admin. ──
// Makoto llama al proveedor con la clave de Render; aquí solo viaja el JWT del panel.
export const generacion = {
  proveedores: (token) => request('/api/admin/generacion', conClave(token)),
  // filtros = { coleccion, idioma } (ElevenLabs: colecciones de «Mis Voces» e idioma ISO, p. ej. «es»)
  voces: (token, proveedor, filtros = {}) => {
    const q = new URLSearchParams(Object.entries(filtros).filter(([, v]) => v)).toString()
    return request(`/api/admin/generacion/${proveedor}/voces${q ? `?${q}` : ''}`, conClave(token))
  },
  colecciones: (token, proveedor) => request(`/api/admin/generacion/${proveedor}/colecciones`, conClave(token)),
  plan: (token, proveedor) => request(`/api/admin/generacion/${proveedor}/plan`, conClave(token)),
  modelos: (token, proveedor) => request(`/api/admin/generacion/${proveedor}/modelos`, conClave(token)),
  // Devuelve { blob, modelo }: el audio de la toma (MP3 o WAV) para escucharlo y, si se elige, certificarlo
  generar: async (token, proveedor, datos) => {
    const r = await fetch(`${BASE_URL}/api/admin/generacion/${proveedor}/generar`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json', ...autorizacion(token) },
      body: JSON.stringify(datos),
    })
    if (!r.ok) throw new ApiError(r.status, await r.json().catch(() => null))
    return { blob: await r.blob(), modelo: r.headers.get('X-Modelo') }
  },
}


// ── D-25 · Agente de apoyo emocional (pantalla «Gracias» del participante) ──
// Cada turno devuelve { texto, audioBase64, tipoAudio, crisis, terminada, turnosRestantes, transcripcion? }
export const agente = {
  estado: (id) => request(`/api/sesiones/${id}/agente`),
  // D-26: { tono, autorreporte } de la calibración (el tono es una categoría; el audio no sale del dispositivo)
  iniciar: (id, calibracion = {}) => request(`/api/sesiones/${id}/agente/iniciar`, { method: 'POST', body: { aceptaAviso: true, ...calibracion } }),
  mensaje: (id, texto) => request(`/api/sesiones/${id}/agente/mensaje`, { method: 'POST', body: { texto } }),
  // Mensaje hablado: el audio del micrófono (webm/ogg/mp4) se transcribe en el servidor y no se guarda
  voz: async (id, blob, tono) => {
    const datos = new FormData()
    if (tono) datos.append('tono', tono)   // D-26
    datos.append('audio', blob, `mensaje.${blob.type.includes('mp4') ? 'm4a' : blob.type.includes('ogg') ? 'ogg' : 'webm'}`)
    const r = await fetch(`${BASE_URL}/api/sesiones/${id}/agente/voz`, { method: 'POST', body: datos })
    const data = r.headers.get('content-type')?.includes('json') ? await r.json() : null
    if (!r.ok) throw new ApiError(r.status, data)
    return data
  },
  terminar: (id) => request(`/api/sesiones/${id}/agente/terminar`, { method: 'POST' }),
  // D-26: cuestionario final { PETS_E1: 0–100, …, CHK_ADAPTA: 1–7 }
  evaluar: (id, respuestas) => request(`/api/sesiones/${id}/agente/evaluar`, { method: 'POST', body: { respuestas } }),
}

// D-25: configuración del agente en el panel
export const agenteAdmin = {
  obtener: (token) => request('/api/admin/agente', conClave(token)),
  guardar: (token, datos) => request('/api/admin/agente', { method: 'PUT', body: datos, ...conClave(token) }),
  asignarVoz: (token, id, datos) => request(`/api/admin/agente/voces/${id}`, { method: 'PUT', body: datos, ...conClave(token) }),
  probar: async (token, datos) => {
    const r = await fetch(`${BASE_URL}/api/admin/agente/probar`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json', ...autorizacion(token) },
      body: JSON.stringify(datos),
    })
    if (!r.ok) throw new ApiError(r.status, await r.json().catch(() => null))
    return r.blob()
  },
  conversaciones: (token) => request('/api/admin/agente/conversaciones', conClave(token)),
  // D-26: CSV del experimento de voz adaptativa (sin texto de los mensajes)
  csv: async (token, prueba = false) => {
    const r = await fetch(`${BASE_URL}/api/admin/agente/exportar.csv${prueba ? '?prueba=true' : ''}`, { headers: autorizacion(token) })
    if (!r.ok) throw new ApiError(r.status, await r.json().catch(() => null))
    return r.blob()
  },
  mensajes: (token, id) => request(`/api/admin/agente/conversaciones/${id}`, conClave(token)),
  // D-25 provisional: ensayo del agente desde el panel (sin sesión; no guarda nada)
  ensayo: (token, datos) => request('/api/admin/agente/ensayo', { method: 'POST', body: datos, ...conClave(token) }),
  ensayoVoz: async (token, blob) => {
    const datos = new FormData()
    datos.append('audio', blob, `mensaje.${blob.type.includes('mp4') ? 'm4a' : blob.type.includes('ogg') ? 'ogg' : 'webm'}`)
    const r = await fetch(`${BASE_URL}/api/admin/agente/ensayo/voz`, { method: 'POST', body: datos, headers: autorizacion(token) })
    const data = r.headers.get('content-type')?.includes('json') ? await r.json() : null
    if (!r.ok) throw new ApiError(r.status, data)
    return data
  },
}
