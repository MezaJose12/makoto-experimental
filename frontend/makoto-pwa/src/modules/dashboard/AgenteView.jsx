import { useCallback, useEffect, useMemo, useRef, useState } from 'react'
import { Link, useOutletContext } from 'react-router-dom'
import { agenteAdmin, generacion } from '../../services/api.js'
// D-25 provisional: el mismo componente que ve el participante, con un cliente de ensayo
import AgenteApoyo from '../experimento/AgenteApoyo.jsx'

// D-25 · Pestaña «Agente» del panel: encender el agente de apoyo emocional, su nombre, límite de mensajes y
// contacto de ayuda; y la voz de agente de cada voz del estudio (la que usará cuando sea la n.º 1 del ranking
// del participante). Las voces generadas con IA (D-19) ya traen su voz; a las demás se les asigna una parecida.
// Investigador: solo ve la configuración. Admin: cambia, prueba voces y lee conversaciones.

const PROVEEDORES = [{ id: '', nombre: 'Sin voz de agente' }, { id: 'elevenlabs', nombre: 'ElevenLabs' }, { id: 'gemini', nombre: 'Google AI Studio (Gemini)' }]

function FilaVoz({ voz, catalogo, esAdmin, token, alGuardar, alError }) {
  const [proveedor, setProveedor] = useState(voz.agenteProveedor ?? '')
  const [vozId, setVozId] = useState(voz.agenteVozId ?? '')
  const [enGrupo, setEnGrupo] = useState(voz.agenteEnGrupo)
  const [estado, setEstado] = useState(null)
  const audioRef = useRef(null)
  const opciones = catalogo[proveedor] ?? []
  const nombreVoz = opciones.find((o) => o.id === vozId)?.nombre ?? voz.agenteVozNombre ?? vozId
  const cambiado = proveedor !== (voz.agenteProveedor ?? '') || vozId !== (voz.agenteVozId ?? '') || enGrupo !== voz.agenteEnGrupo

  async function probar() {
    setEstado('Generando…')
    try {
      const blob = await agenteAdmin.probar(token, { proveedor, vozId })
      const url = URL.createObjectURL(blob)
      if (audioRef.current) { audioRef.current.src = url; await audioRef.current.play().catch(() => {}) }
      setEstado(null)
    } catch (e) { if (e?.status === 401) alError(e); else setEstado(`No se pudo probar: ${e?.message ?? 'error'}`) }
  }

  async function guardar() {
    setEstado('Guardando…')
    try {
      await agenteAdmin.asignarVoz(token, voz.id, { proveedor: proveedor || null, vozId: proveedor ? vozId : null, vozNombre: proveedor ? nombreVoz : null, enGrupo })
      setEstado('Guardado ✓'); alGuardar()
    } catch (e) { if (e?.status === 401) alError(e); else setEstado(`No se guardó: ${e?.message ?? 'error'}`) }
  }

  return (
    <tr>
      <td data-label="Voz del estudio"><strong>{voz.codigo}</strong>{voz.nombre && <><br /><span className="nota">{voz.nombre}</span></>}
        <br /><span className="nota">{voz.origen}{voz.activa ? ' · activa' : ''}{voz.certificada ? '' : ' · sin certificar'}</span></td>
      <td data-label="Proveedor">
        <label className="solo-lector" htmlFor={`prov-${voz.id}`}>Proveedor de la voz del agente para {voz.codigo}</label>
        <select id={`prov-${voz.id}`} value={proveedor} disabled={!esAdmin} onChange={(e) => { setProveedor(e.target.value); setVozId('') }}>
          {PROVEEDORES.map((p) => <option key={p.id} value={p.id}>{p.nombre}</option>)}
        </select>
      </td>
      <td data-label="Voz del agente">
        {proveedor ? (
          <>
            <label className="solo-lector" htmlFor={`voz-${voz.id}`}>Voz del agente para {voz.codigo}</label>
            <select id={`voz-${voz.id}`} value={vozId} disabled={!esAdmin} onChange={(e) => setVozId(e.target.value)}>
              <option value="">— Elegir —</option>
              {vozId && !opciones.some((o) => o.id === vozId) && <option value={vozId}>{nombreVoz}</option>}
              {opciones.map((o) => <option key={o.id} value={o.id}>{o.nombre}{o.genero ? ` · ${o.genero}` : ''}{o.descripcion ? ` · ${o.descripcion}` : ''}</option>)}
            </select>
          </>
        ) : <span className="nota">No habla como agente</span>}
      </td>
      <td data-label="Grupo aleatorio">
        <label className="check"><input type="checkbox" checked={enGrupo} disabled={!esAdmin || !proveedor}
          onChange={(e) => setEnGrupo(e.target.checked)} /><span>En el grupo</span></label>
      </td>
      <td data-label="Acciones">
        {esAdmin && (
          <div className="vs-acciones">
            <button type="button" className="secundario chico" disabled={!proveedor || !vozId || estado === 'Generando…'} onClick={probar}>Probar</button>
            <button type="button" className="chico" disabled={!cambiado || (proveedor && !vozId) || estado === 'Guardando…'} onClick={guardar}>Guardar</button>
          </div>
        )}
        <audio ref={audioRef} hidden />
        {estado && <span className="nota" role="status">{estado}</span>}
      </td>
    </tr>
  )
}

function Conversacion({ token, id, alCerrar }) {
  const [mensajes, setMensajes] = useState(null)
  const dialogo = useRef(null)
  useEffect(() => {
    dialogo.current?.showModal()
    agenteAdmin.mensajes(token, id).then(setMensajes).catch(() => setMensajes([]))
  }, [token, id])
  return (
    <dialog ref={dialogo} className="dialogo dialogo-ancho" onClose={alCerrar} aria-labelledby="conv-titulo">
      <h2 id="conv-titulo">Conversación #{id}</h2>
      {!mensajes ? <p className="nota" role="status">Cargando…</p> : (
        <ol className="agente-mensajes">
          {mensajes.map((m, i) => (
            <li key={i} className={`burbuja ${m.rol === 'participante' ? 'burbuja-yo' : 'burbuja-agente'}`}>
              <span className="nota">{m.rol === 'participante' ? `Participante${m.entrada === 'voz' ? ' (voz)' : ''}` : 'Agente'}
                {m.riesgo ? ' · ⚠ riesgo' : ''}{m.tono ? ` · tono ${m.tono}` : ''}{m.estiloVoz ? ` · voz ${m.estiloVoz}` : ''} · {new Date(m.creadoUtc).toLocaleTimeString()}</span><br />{m.texto}
            </li>
          ))}
        </ol>
      )}
      <div className="fila"><button className="secundario" onClick={() => dialogo.current?.close()}>Cerrar</button></div>
    </dialog>
  )
}

// D-25 provisional · Ensayo: conversa con el agente como lo verá el participante, aunque esté apagado.
// El historial vive aquí (no se crea sesión ni se guarda la conversación).
function EnsayoAgente({ token, datos }) {
  const mapeadas = datos.voces.filter((v) => v.agenteVozId)
  const [condicionId, setCondicionId] = useState(mapeadas[0]?.id ?? '')
  const [abierto, setAbierto] = useState(0)          // cambia la key para reiniciar el ensayo
  const [condicion, setCondicion] = useState('adaptada')   // D-26: condición a probar

  // Se vacía en cada «Abrir ensayo». D-26: también guarda el tono y el autorreporte de la calibración.
  const memoria = useRef({ historial: [], usados: 0, tono: 'sin-datos', autorreporte: '' })

  const cliente = useMemo(() => {
    const turno = async (mensaje) => {
      const m = memoria.current
      const r = await agenteAdmin.ensayo(token, {
        condicionId: condicionId === '' ? null : Number(condicionId), mensaje, historial: [...m.historial], turnosUsados: m.usados,
        condicion, tono: m.tono, autorreporte: m.autorreporte || null,
      })
      if (mensaje) { m.historial.push({ rol: 'participante', texto: mensaje }); m.usados += 1 }
      m.historial.push({ rol: 'agente', texto: r.texto })
      return r
    }
    return {
      estado: async () => ({ disponible: true, nombre: datos.nombre, contactoAyuda: datos.contactoAyuda, maxTurnos: datos.maxTurnos }),
      iniciar: (calibracion = {}) => {
        memoria.current.tono = calibracion.tono ?? 'sin-datos'
        memoria.current.autorreporte = calibracion.autorreporte ?? ''
        return turno(null)
      },
      mensaje: (t) => turno(t),
      voz: async (blob, tono) => {
        if (tono && tono !== 'sin-datos') memoria.current.tono = tono   // D-26: el estilo sigue el último tono
        const { texto } = await agenteAdmin.ensayoVoz(token, blob)
        if (!texto?.trim()) throw Object.assign(new Error('No se escuchó nada. Intenta de nuevo.'), { status: 422 })
        return { ...(await turno(texto.trim())), transcripcion: texto.trim() }
      },
      terminar: async () => {},
      evaluar: async () => {},   // el ensayo no guarda el cuestionario
    }
  }, [token, condicionId, condicion, datos.nombre, datos.contactoAyuda, datos.maxTurnos])

  return (
    <section className="tarjeta ancha ensayo-agente" id="probar-agente">
      <h2>Probar el agente <span className="etiqueta-prueba">provisional</span></h2>
      <p className="nota">Abre el agente tal como aparece en «Gracias», aunque esté apagado. No crea sesión ni guarda la conversación,
        pero gasta créditos de Gemini y ElevenLabs. Elija qué voz del estudio simular como n.º 1 del ranking.</p>
      {!datos.geminiConfigurado && <p className="error" role="alert">Falta GoogleAI__ApiKey en Render: el agente no podrá responder.</p>}
      {mapeadas.length === 0 && <p className="aviso-texto">Ninguna voz tiene voz de agente: el ensayo funcionará solo con texto. Asigne una en la tabla de abajo.</p>}
      <div className="fila">
        <label className="campo">Voz n.º 1 simulada
          <select value={condicionId} onChange={(e) => { setCondicionId(e.target.value); setAbierto(0) }}>
            {mapeadas.length === 0 && <option value="">Sin voz (solo texto)</option>}
            {mapeadas.map((v) => <option key={v.id} value={v.id}>{v.codigo} → {v.agenteVozNombre ?? v.agenteVozId}</option>)}
          </select>
        </label>
        {/* D-26: probar la voz adaptativa o la fija */}
        <label className="campo">Condición de voz
          <select value={condicion} onChange={(e) => { setCondicion(e.target.value); setAbierto(0) }}>
            <option value="adaptada">Adaptada (sigue el tono de quien habla)</option>
            <option value="fija">Fija (siempre neutral)</option>
          </select>
        </label>
        <button type="button" className="principal" onClick={() => { memoria.current = { historial: [], usados: 0, tono: 'sin-datos', autorreporte: '' }; setAbierto((n) => n + 1) }}>
          {abierto ? 'Reiniciar ensayo' : 'Abrir ensayo'}
        </button>
      </div>
      {abierto > 0 && <AgenteApoyo key={`${abierto}-${condicionId}-${condicion}`} cliente={cliente} ensayo />}
    </section>
  )
}

export default function AgenteView() {
  const { token, rol, salir } = useOutletContext()
  const esAdmin = rol === 'Admin'
  const [datos, setDatos] = useState(null)
  const [form, setForm] = useState(null)
  const [catalogo, setCatalogo] = useState({})
  const [conversaciones, setConversaciones] = useState(null)
  const [abierta, setAbierta] = useState(null)
  const [mensaje, setMensaje] = useState(null)
  const [error, setError] = useState(null)

  // D-26: descarga del CSV del agente
  async function bajarCsv(prueba) {
    try {
      const blob = await agenteAdmin.csv(token, prueba)
      const url = URL.createObjectURL(blob)
      const a = Object.assign(document.createElement('a'), { href: url, download: `makoto-agente${prueba ? '-prueba' : ''}-${new Date().toISOString().slice(0, 10)}.csv` })
      a.click(); setTimeout(() => URL.revokeObjectURL(url), 1000)
    } catch (e) { alError(e) }
  }

  const alError = useCallback((e) => (e?.status === 401 ? salir() : setError(e?.message ?? 'Error')), [salir])

  const cargar = useCallback(() => {
    agenteAdmin.obtener(token).then((d) => {
      setDatos(d)
      setForm((f) => f ?? { activo: d.activo, nombre: d.nombre, maxTurnos: d.maxTurnos, contactoAyuda: d.contactoAyuda })
    }).catch(alError)
  }, [token, alError])

  useEffect(() => { cargar() }, [cargar])

  // Catálogo de voces de cada proveedor (solo Admin: la lista sale de la cuenta con la clave de Render)
  useEffect(() => {
    if (!esAdmin) return
    for (const p of ['elevenlabs', 'gemini'])
      generacion.voces(token, p).then((v) => setCatalogo((c) => ({ ...c, [p]: v }))).catch(() => setCatalogo((c) => ({ ...c, [p]: [] })))
    agenteAdmin.conversaciones(token).then(setConversaciones).catch(() => setConversaciones([]))
  }, [token, esAdmin])

  const errores = form && {
    nombre: form.nombre.trim().length >= 2 && form.nombre.trim().length <= 30 ? null : 'De 2 a 30 caracteres.',
    maxTurnos: Number.isInteger(form.maxTurnos) && form.maxTurnos >= 1 && form.maxTurnos <= 30 ? null : 'De 1 a 30.',
    contactoAyuda: form.contactoAyuda.trim().length >= 10 ? null : 'Escriba a quién acudir (mínimo 10 caracteres).',
  }
  const valido = errores && !Object.values(errores).some(Boolean)

  async function guardar(e) {
    e.preventDefault()
    if (!valido) return
    setError(null); setMensaje(null)
    try { setDatos(await agenteAdmin.guardar(token, form)); setMensaje('Guardado.') } catch (err) { alError(err) }
  }

  const conVoz = datos?.voces.filter((v) => v.agenteVozId).length ?? 0
  // D-25: por qué el agente aparece o no en «Gracias» (mismas reglas que el servidor)
  const vocesUtiles = datos?.voces.filter((v) => v.agenteVozId && ((v.agenteProveedor === 'gemini' && datos.geminiConfigurado)
    || (v.agenteProveedor === 'elevenlabs' && datos.elevenLabsConfigurado))).length ?? 0
  const faltas = !datos ? [] : [
    !datos.activo && 'está apagado: marque «Ofrecer el agente a los participantes» y pulse «Guardar»',
    !datos.geminiConfigurado && 'falta GoogleAI__ApiKey en Render',
    vocesUtiles === 0 && 'ninguna voz tiene una voz de agente guardada con un proveedor configurado',
  ].filter(Boolean)

  return (
    <div className="pila panel agente-panel">
      <section className="tarjeta ancha">
        <p className="nota"><Link to="/admin">← Dashboard</Link></p>
        <h1>Agente de apoyo emocional</h1>
        <p className="nota">Aparece en la pantalla de «Gracias», después de completar el estudio, y no forma parte del análisis.
          Habla con la voz n.º 1 del ranking de cada participante; si esa voz no tiene voz de agente, usa una al azar del grupo.</p>
        {error && <p role="alert" className="error">{error}</p>}
        {!datos || !form ? <p className="nota" role="status">Cargando…</p> : (
          <>
            <div className={faltas.length ? 'agente-diagnostico falta' : 'agente-diagnostico listo'} role="status">
              {faltas.length
                ? <><strong>El agente NO aparecerá en «Gracias» porque:</strong><ul>{faltas.map((f) => <li key={f}>{f}.</li>)}</ul></>
                : <strong>Listo: el agente aparece en «Gracias» a quien termine el estudio (en las 3 h siguientes).</strong>}
              <p className="nota">En una sesión de prueba, «Gracias» muestra el motivo si no aparece. {esAdmin && <a href="#probar-agente">Probar el agente ahora ↓</a>}</p>
            </div>
            <ul className="nota">
              <li>Texto (Gemini · {datos.modeloTexto}): {datos.geminiConfigurado ? 'configurado' : <strong className="aviso-texto">falta GoogleAI__ApiKey en Render</strong>}</li>
              <li>Voz y micrófono (ElevenLabs): {datos.elevenLabsConfigurado ? 'configurado' : <strong className="aviso-texto">falta ElevenLabs__ApiKey en Render</strong>}</li>
              <li>Voces con voz de agente: <strong>{conVoz}</strong> de {datos.voces.length}{conVoz === 0 && <span className="aviso-texto"> · asigne al menos una para que el agente aparezca</span>}</li>
              <li>Conversaciones: {datos.conversaciones}{datos.conversacionesCrisis > 0 && <strong className="aviso-texto"> · {datos.conversacionesCrisis} con señal de riesgo</strong>}</li>
            </ul>
            <form onSubmit={guardar} className="form-estudio" noValidate>
              <label className="check">
                <input type="checkbox" checked={form.activo} disabled={!esAdmin} onChange={(e) => setForm((f) => ({ ...f, activo: e.target.checked }))} />
                <span><strong>Ofrecer el agente a los participantes</strong><br />
                  <span className="nota">Enciéndalo solo con la aprobación del tutor (aviso, protocolo de crisis y uso de Google y ElevenLabs).</span></span>
              </label>
              {[['nombre', 'Nombre del agente', 'Cómo se presenta (p. ej. «Aru»).', {}],
                ['maxTurnos', 'Mensajes por participante', 'Al llegar al límite, el agente se despide.', { type: 'number', min: 1, max: 30, inputMode: 'numeric' }],
                ['contactoAyuda', 'Contacto de ayuda', 'Se muestra en el aviso y en la respuesta de crisis.', {}]].map(([n, etiqueta, ayuda, props]) => (
                <label key={n} className="campo">{etiqueta}
                  {n === 'contactoAyuda'
                    ? <textarea rows={2} value={form[n]} disabled={!esAdmin} aria-invalid={errores[n] ? true : undefined} aria-describedby={`${n}-ayuda`}
                        onChange={(e) => setForm((f) => ({ ...f, [n]: e.target.value }))} />
                    : <input {...props} value={form[n]} disabled={!esAdmin} aria-invalid={errores[n] ? true : undefined} aria-describedby={`${n}-ayuda`}
                        onChange={(e) => setForm((f) => ({ ...f, [n]: props.type === 'number' ? Number(e.target.value) : e.target.value }))} />}
                  <span id={`${n}-ayuda`} className={errores[n] ? 'nota error-campo' : 'nota'}>{errores[n] ?? ayuda}</span>
                </label>
              ))}
              {esAdmin ? <button className="principal" disabled={!valido}>Guardar</button> : <p className="nota">Solo un administrador puede cambiar estos ajustes.</p>}
              {mensaje && <p className="ok" role="status">{mensaje}</p>}
            </form>
          </>
        )}
      </section>

      {/* D-25 provisional: ensayo del agente */}
      {datos && esAdmin && <EnsayoAgente token={token} datos={datos} />}

      {datos && (
        <section className="tarjeta ancha">
          <h2>Voz del agente por cada voz del estudio</h2>
          <p className="nota">El agente habla siempre con voces de ElevenLabs o Gemini (pueden decir cualquier texto). Las voces generadas con IA
            ya traen la suya; a las voces de Azure, grabadas o clonadas asígneles una parecida y pruébela. «En el grupo» = puede salir al azar.</p>
          <table className="tabla-tarjetas">
            <thead><tr><th>Voz del estudio</th><th>Proveedor</th><th>Voz del agente</th><th>Grupo aleatorio</th><th>Acciones</th></tr></thead>
            <tbody>
              {datos.voces.map((v) => <FilaVoz key={v.id} voz={v} catalogo={catalogo} esAdmin={esAdmin} token={token} alGuardar={cargar} alError={alError} />)}
            </tbody>
          </table>
        </section>
      )}

      {esAdmin && conversaciones && (
        <section className="tarjeta ancha">
          <h2>Conversaciones</h2>
          <p className="nota">Solo texto, anónimas (código del participante). Uso exclusivo del equipo de investigación.</p>
          {/* D-26: CSV del experimento de voz adaptativa (una fila por conversación, sin texto) */}
          <div className="fila">
            <button type="button" className="secundario chico" onClick={() => bajarCsv(false)}>Descargar CSV del agente</button>
            <button type="button" className="enlace" onClick={() => bajarCsv(true)}>CSV de sesiones de prueba</button>
          </div>
          {conversaciones.length === 0 ? <p className="nota">Todavía no hay conversaciones.</p> : (
            <table className="tabla-tarjetas">
              <thead><tr><th>Inicio</th><th>Participante</th><th>Voz</th><th>Condición · tono</th><th>Mensajes</th><th>PETS</th><th>Estado</th><th><span className="solo-lector">Ver</span></th></tr></thead>
              <tbody>
                {conversaciones.map((c) => (
                  <tr key={c.id} className={c.crisis ? 'resaltado' : undefined}>
                    <td data-label="Inicio">{new Date(c.inicioUtc).toLocaleString()}</td>
                    <td data-label="Participante">{c.codigoParticipante}{c.esPrueba && <span className="etiqueta-prueba">prueba</span>}</td>
                    <td data-label="Voz">{c.voz ?? '—'} · {c.motivoVoz === 'ranking' ? 'su n.º 1' : 'al azar'}</td>
                    <td data-label="Condición · tono">{c.condicionAdaptacion || '—'} · {c.tonoInicial || '—'} / {c.autorreporte || '—'}</td>
                    <td data-label="Mensajes">{c.turnos}</td>
                    <td data-label="PETS">{c.petsTotal ?? '—'}</td>
                    <td data-label="Estado">{c.crisis ? '⚠ Riesgo' : c.finUtc ? 'Terminada' : 'Abierta'}</td>
                    <td data-label="Ver"><button className="secundario chico" onClick={() => setAbierta(c.id)}>Ver</button></td>
                  </tr>
                ))}
              </tbody>
            </table>
          )}
        </section>
      )}
      {abierta && <Conversacion token={token} id={abierta} alCerrar={() => setAbierta(null)} />}
    </div>
  )
}
