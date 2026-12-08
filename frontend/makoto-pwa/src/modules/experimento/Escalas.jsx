// T2-08 · Controles de respuesta del Test (Figma P4–P5), accesibles con teclado y lector de pantalla.
// D-21: «marcar» se activa solo después de intentar enviar: entonces las preguntas sin respuesta se resaltan
// con color Y con el texto «Sin responder» (no solo con color). Antes, el formulario no se llena de avisos.

const claseItem = (respondido, marcar) => `item ${respondido ? 'respondido' : marcar ? 'pendiente' : ''}`

/** Deslizador 0–100 (PETS). Empieza «sin responder»: hay que moverlo o tocarlo al menos una vez.
 *  D-21: sin respuesta no se dibuja el pulgar en 50, para no anclar la respuesta al centro de la escala. */
export function Deslizador({ id, texto, valor, onCambio, marcar = false }) {
  const respondido = valor != null
  return (
    <div className={claseItem(respondido, marcar)} data-pendiente={!respondido || undefined}>
      <label htmlFor={id}>{texto}</label>
      <div className={respondido ? 'deslizador' : 'deslizador sin-valor'}>
        <input id={id} type="range" min="0" max="100" step="1" value={valor ?? 50}
          style={{ '--v': `${valor ?? 0}%` }}
          aria-valuetext={respondido ? `${valor} de 100` : 'Sin responder'}
          aria-describedby={`${id}-anclas`}
          onChange={(e) => onCambio(Number(e.target.value))}
          onClick={(e) => onCambio(Number(e.currentTarget.value))} />
        <output htmlFor={id} aria-hidden="true">{respondido ? valor : '—'}</output>
      </div>
      <div className="anclas" id={`${id}-anclas`}><span>0 · Totalmente en desacuerdo</span><span>100 · Totalmente de acuerdo</span></div>
    </div>
  )
}

/** Opciones en fila (Likert 1–7, sí/no, género…). `opciones` = [[valor, etiqueta], …].
 *  D-21: `anclas` = [texto del extremo izquierdo, texto del extremo derecho] debajo de la escala. */
export function Opciones({ nombre, texto, opciones, valor, onCambio, compacto = false, marcar = false, anclas }) {
  const respondido = valor != null
  return (
    <fieldset className={claseItem(respondido, marcar)} data-pendiente={!respondido || undefined}>
      <legend>{texto}</legend>
      <div className={compacto ? 'opciones compacto' : 'opciones'}>
        {opciones.map(([v, etiqueta]) => (
          <label key={String(v)} className={valor === v ? 'opcion elegida' : 'opcion'}>
            <input type="radio" name={nombre} value={String(v)} checked={valor === v} onChange={() => onCambio(v)} />
            {etiqueta}
          </label>
        ))}
      </div>
      {anclas && <div className={compacto ? 'anclas compacto' : 'anclas'} aria-hidden="true"><span>{anclas[0]}</span><span>{anclas[1]}</span></div>}
    </fieldset>
  )
}
