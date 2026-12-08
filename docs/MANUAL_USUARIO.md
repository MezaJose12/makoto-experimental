# Manual de usuario de Makoto (v0)

T1-15 · 07/12/2026 · versión `demo-50`. Para quienes usan Makoto: participantes, investigadores y administrador. Para instalarlo, vea la [guía de despliegue](GUIA_DESPLIEGUE.md). Las capturas se agregan en la versión final (T1-19), a partir de Figma «Makoto · Interfaces» (P1–P6 y A0–A5).

## Parte 1 · Participante

**Qué necesita:** un celular o computador con navegador actualizado (Chrome, Edge o Safari), audífonos y unos 25 minutos sin interrupciones.

| Paso | Pantalla | Qué hacer |
| --- | --- | --- |
| 1 | Enlace o QR | Abra el enlace que le entregó el investigador. Ya lleva el código del estudio; si dice «código incorrecto», pida el enlace de nuevo. |
| 2 | Bienvenida (P1) | Lea de qué se trata y pulse **Participar en el estudio** (o **Continuar mi participación** si ya había empezado). |
| 3 | Consentimiento (P2) | Lea el consentimiento. Participar es anónimo y voluntario, solo para mayores de 18 años. Si está de acuerdo, márquelo y continúe. |
| 4 | Sus datos (P3) | Edad, sexo, carrera y semestre (estos dos son opcionales), experiencia con asistentes de voz y 4 preguntas sobre el último mes. No se pide nombre ni correo. |
| 5 | Voz 1 a 6 (P4) | Pulse reproducir y escuche **el audio completo**. No se puede adelantar ni cambiar la velocidad. Al terminar se habilita el cuestionario. |
| 6 | Cuestionario de la voz (P5) | Mueva cada barra o elija una opción según lo que percibió en esa voz. No hay respuestas correctas. Luego pasa a la voz siguiente. |
| 7 | Comparación final (P6) | Ordene las 6 voces de la que le pareció más empática a la que menos, y si quiere cuente por qué. |
| 8 | Fin | Aparece su código anónimo `MK-…`. Si el tema le removió algo, ahí encuentra el contacto de Bienestar Estudiantil. |

**Preguntas frecuentes**
- *Se cerró la página o se fue la conexión.* Vuelva a abrir el mismo enlace en el mismo navegador: continúa en la voz donde estaba.
- *El audio no suena.* Revise el volumen y los audífonos, y que el celular no esté en silencio. Si sigue sin sonar, avise al investigador.
- *Quiero retirarme.* Cierre la página en cualquier momento, sin dar explicaciones. Una sesión que no se completa no entra en los resultados.

## Parte 2 · Panel del investigador (`/admin`)

### Entrar
1. Abra `https://makoto-experimental.onrender.com/admin` e ingrese su usuario y contraseña. Las cuentas las crea el administrador: no hay registro público.
2. Tras 5 intentos fallidos el acceso se bloquea 1 minuto. La sesión dura 2 horas.
3. En **Cuenta y accesos** puede cambiar su contraseña y cerrar sesión.

### Qué puede hacer cada rol

| Acción | Investigador | Admin |
| --- | --- | --- |
| Ver el Dashboard, las cuotas y la telemetría | ✓ | ✓ |
| Descargar los resultados (CSV) | ✓ | ✓ |
| Ver y escuchar las voces | ✓ | ✓ |
| Subir, certificar, activar u ordenar voces | — | ✓ |
| Voz a partir de un audio (Voice Studio) | — | ✓ |
| Crear o eliminar cuentas y ver el registro de accesos | — | ✓ |

### Dashboard (A1)
- **Indicadores:** participantes completos frente a la meta, sesiones en curso, voces activas y voces certificadas. Se actualiza cada 30 segundos.
- **Balance voz × posición:** cuántas veces apareció cada voz en cada lugar. En un estudio sano las filas quedan parejas.
- **Descargar resultados (CSV):** una fila por participante y voz, solo sesiones completas. Para abrirlo en Excel en español: Datos → Desde texto/CSV → delimitador «Coma» (no con doble clic).
- Durante la recolección **no se muestran puntajes de empatía**, a propósito: el equipo no ve resultados parciales.

### Voces del experimento (Tarjeta 1 · A2, solo Admin)
1. **Subir voz:** elija el archivo (MP3, WAV, M4A, OGG, WEBM o FLAC; hasta 50 MB y 3 minutos), el código, el género y, si corresponde, el F0 objetivo. El servidor la mide con Praat, la iguala a 70 dB y la certifica. Puede tardar unos 20 segundos.
2. La voz queda **inactiva**. Con el interruptor se activa y con ↑ ↓ se ordena. Luego pulse **Guardar voces activas**.
3. Solo se pueden activar voces certificadas, y sus duraciones deben diferir en 1 segundo o menos.
4. **Si ya hay participantes,** cambiar las voces activas pide confirmación: las sesiones anteriores conservan sus voces, pero el balance empieza de nuevo y en el análisis hay que separar los dos conjuntos. Evítelo durante la recolección.

### Voces personalizadas (Tarjeta 2 · A4, solo Admin)
Suba una grabación del guion → **Analizar con Praat** (muestra F0, duración e intensidad sin guardar nada) → elija un F0 objetivo si quiere ajustarlo → **Certificar y agregar**. La voz aparece en la Tarjeta 1, inactiva.

### Voz a partir de un audio (Tarjeta 3 · A5, opcional, solo Admin)
Requiere el cuaderno de Voice Studio corriendo en Colab. Pegue la URL del túnel → **Guardar y probar** → suba un audio o video y elija el tramo → genere el guion → **Enviar a voces del experimento**, que la lleva a la Tarjeta 2 para medirla y certificarla. Detalle en `Modulo_Extraccion/README.md`.

## Parte 3 · Antes de cada sesión de laboratorio (investigador)
1. Abra `/health/ready` 5 minutos antes: el servicio gratuito tarda unos 50 segundos en despertar.
2. Compruebe en el Dashboard «6 de 6 voces certificadas».
3. Entregue el enlace o el QR con el código del estudio, y pida audífonos y silencio.
4. Al terminar la jornada, descargue el CSV como respaldo.

El procedimiento completo de una sesión con participantes está en el [protocolo del piloto](PROTOCOLO_PILOTO.md).
