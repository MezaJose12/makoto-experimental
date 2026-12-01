// T2-08 · Controles de respuesta del Test (Figma P4–P5), accesibles con teclado y lector de pantalla.

/** Deslizador 0–100 (PETS). Empieza «sin responder»: hay que moverlo o tocarlo al menos una vez. */
export function Deslizador({ id, texto, valor, onCambio }) {
  const respondido = valor != null
  return (
    <div className={respondido ? 'item' : 'item pendiente'}>
      <label htmlFor={id}>{texto}</label>
      <div className="deslizador">
        <input id={id} type="range" min="0" max="100" step="1" value={valor ?? 50}
          aria-valuetext={respondido ? `${valor} de 100` : 'Sin responder'}
          onChange={(e) => onCambio(Number(e.target.value))}
          onClick={(e) => onCambio(Number(e.currentTarget.value))} />
        <output htmlFor={id}>{respondido ? valor : '—'}</output>
      </div>
      <div className="anclas"><span>Totalmente en desacuerdo</span><span>Totalmente de acuerdo</span></div>
    </div>
  )
}

/** Opciones en fila (Likert 1–7, sí/no, género…). `opciones` = [[valor, etiqueta], …] */
export function Opciones({ nombre, texto, opciones, valor, onCambio, compacto = false }) {
  return (
    <fieldset className={valor == null ? 'item pendiente' : 'item'}>
      <legend>{texto}</legend>
      <div className={compacto ? 'opciones compacto' : 'opciones'} role="radiogroup">
        {opciones.map(([v, etiqueta]) => (
          <label key={String(v)} className={valor === v ? 'opcion elegida' : 'opcion'}>
            <input type="radio" name={nombre} value={String(v)} checked={valor === v} onChange={() => onCambio(v)} />
            {etiqueta}
          </label>
        ))}
      </div>
    </fieldset>
  )
}

