// D-01 y D-05 (25/11/2026): el estímulo es fijo e igual para las 6 condiciones; solo cambia la voz.
// ESCENARIO: el mensaje del estudiante que se muestra en pantalla (interfaz tipo chat, un turno).
// La respuesta del asistente es el audio, sintetizado desde tools/audio-pipeline/guion.txt.
// Si cambia el guion, hay que volver a ejecutar sintetizar.py y certificar.py.
export const ESCENARIO =
  'Tengo varios exámenes esta semana y un proyecto que todavía no termino. ' +
  'Siento que no me alcanza el tiempo y ya no sé por dónde empezar.'

// D-19: guion del asistente (copia de tools/audio-pipeline/guion.txt) para generar voces con IA desde el panel.
// Si cambia guion.txt, cámbielo también aquí: todas las voces del estudio deben decir exactamente lo mismo.
export const GUION =
  'Gracias por contarme lo que estás viviendo. Tener varios exámenes y un proyecto pendiente en la misma semana es mucha carga, ' +
  'y es normal sentir que el tiempo no alcanza. Que te sientas así no significa que no puedas lograrlo; muestra que te importa hacerlo bien. ' +
  'Si te parece, empecemos por algo pequeño: respira con calma un momento y elige una sola tarea para avanzar hoy, aunque sea media hora. ' +
  'Paso a paso, la carga se vuelve más manejable. Y recuerda que no estás sin apoyo: en Bienestar Estudiantil de tu universidad hay personas dispuestas a escucharte.'

