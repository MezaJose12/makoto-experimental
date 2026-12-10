# Verificaciones por tarea

Listas de comprobación que acompañaron cada revisión técnica. Se movieron aquí desde el README en T2-36 (06/12/2026) sin cambiar su contenido: describen cómo se verificó cada tarea **en su momento** (algunas mencionan Docker Compose o migraciones que ya no existen; ver la nota al final).

## Verificación de la consolidación (Sprint 3b · T2-32 a T2-36)

- [ ] El Dashboard muestra 3 tarjetas: Voces del experimento, Voces personalizadas y Voz a partir de un audio.
- [ ] En `backend/Makoto.Api/Migrations/` hay una sola migración (`…_ModeloInicial`) y el snapshot.
- [ ] Neon producción recreada desde cero (con la rama de respaldo creada antes) y log de Render: migración aplicada, «Audios importados a la base de datos: 6 de 6» y «Administrador «admin» creado».
- [ ] Una sesión de prueba completa el flujo en Render (bienvenida → perfil → 6 voces → comparación → código).
- [ ] `tools\verificar.ps1` en verde (sin Docker).
- [ ] `docs/ARQUITECTURA.md` y `docs/API.md` describen el sistema desplegado.

## Verificación de D-19 (generar voces con IA)

En el container: lectura de la respuesta de Gemini y conversión PCM → WAV probadas (`ProveedoresVozTests`); la pantalla, con 0 violaciones de axe en celular y PC. En Render, con las claves cargadas:

- [ ] Tarjeta 2 «Generar voz con IA»: los dos proveedores aparecen sin «sin clave».
- [ ] ElevenLabs: se listan las voces y los modelos; «Generar toma» devuelve un audio que se escucha completo.
- [ ] Google AI Studio: se listan las 30 voces; con el estilo por defecto la toma suena en español.
- [ ] «Usar esta toma» → «Analizar con Praat» muestra F0 y duración → «Certificar y agregar» con el F0 de una celda.
- [ ] En «Voces» aparece inactiva con origen ElevenLabs o Google AI Studio; activarla y completar una sesión de prueba con ella.
- [ ] Con la cuenta Investigador la pantalla no se puede abrir (403).

## Verificación de D-22 (sesiones de prueba, ajustes, borradores y salida)

En el container: 0 violaciones de axe en las pantallas nuevas; borrador recuperado tras recargar con el mismo orden de PETS. En Render (después de la migración `SesionesDePrueba`):

- [ ] Panel → «Estudio y QR»: definir un código de prueba y guardar. El QR del estudio abre la bienvenida en el celular.
- [ ] Con el enlace de prueba: aparece «Sesión de prueba» y se completa el flujo. El Dashboard NO suma participantes; muestra «Sesiones de prueba: 1» y su CSV se descarga aparte.
- [ ] Con el enlace del estudio: cuenta normal en el Dashboard y en el CSV principal.
- [ ] Recargar a mitad del perfil y a mitad de un cuestionario: las respuestas siguen ahí.
- [ ] «Salir del estudio» → «Sí, salir»: pantalla «Saliste del estudio»; en el panel la sesión queda Expirada.
- [ ] Con la cuenta Investigador: «Estudio y QR» se ve pero no se puede guardar.

## Verificación de D-21 (diseño, accesibilidad y UX)

Antes de desplegar, auditado con axe-core (WCAG 2.2 AA) sobre las 10 pantallas en 375 y 1280 px, claro y oscuro: 0 violaciones (antes: barra de progreso con ARIA no permitido, pantalla de escucha sin `<h1>` y tablas del panel no accesibles con teclado). En Render:

- [ ] Celular: el texto se lee sin hacer zoom, nada se sale por la derecha y los botones se tocan sin errores.
- [ ] Etapas arriba (Consentimiento · Sobre ti · Voces · Comparación) avanzan en cada paso.
- [ ] Al pasar a la siguiente voz la página empieza arriba (antes quedaba al final del cuestionario).
- [ ] Los deslizadores no muestran el círculo hasta tocarlos; el número aparece al responder.
- [ ] Enviar con preguntas vacías: aparecen marcadas «Sin responder» y la vista salta a la primera.
- [ ] La barra con «Faltan N» y el botón queda fija abajo mientras se baja.
- [ ] Al terminar un audio el foco pasa a «Evaluar esta voz».
- [ ] Teclado (PC): Tab recorre todo con un borde de foco visible; «Saltar al contenido» aparece con el primer Tab.
- [ ] Modo oscuro del celular: todo legible.
- [ ] Panel: las tablas se desplazan de lado en el celular y con el teclado.

## Verificación de T2-21 (carga y respaldo)

Contra la rama `desarrollo` de Neon (README, «Prueba de carga y respaldo»). Pegue aquí la salida de `carga.mjs`.

- [ ] Modo rápido, 50 participantes: 50 de 50 completas, sin errores 5xx.
- [ ] Flujo real, 50 participantes: 50 de 50 completas; p95 de `iniciar` y `evaluacion` bajo 2 s; p95 de `audio` bajo 5 s.
- [ ] Dashboard: los participantes simulados aparecen y el balance voz × posición queda parejo (cada fila del cuadrado latino con la misma cantidad ± 1).
- [ ] CSV con participantes × 6 filas.
- [ ] Rama `respaldo-carga-…` con el mismo número de sesiones.
- [ ] Render de vuelta en `producción`: `/health/ready` en verde y el Dashboard con los datos anteriores.

| Prueba | Completas | p95 iniciar | p95 evaluación | p95 audio | Errores |
| --- | --- | --- | --- | --- | --- |
| Rápida | | | | | |
| Real | | | | | |

## Verificación de T2-09 (regresión E2E en Render, 06/12)

Después de la migración única (T2-34), con la base de `producción` vacía. Una sesión en celular y otra en PC.

- [x] `/health/ready` → `postgresql` y `audios` en `Healthy`.
- [x] `/?codigo=<código>` → bienvenida; sin código o con uno falso → mensaje de código incorrecto (`403`).
- [x] Consentimiento → perfil y PSS-4 → no se puede escuchar nada antes de guardar el perfil.
- [x] 6 voces: cada audio suena completo, no se puede adelantar ni saltar; el test se habilita solo al terminar la pista.
- [x] Recargar la página a mitad → retoma en la misma voz.
- [x] Control de atención en la voz del medio.
- [x] Ranking + pregunta abierta → código `MK-…` y recurso de Bienestar Estudiantil.
- [x] Dashboard: «Participantes completos» sube a 2 y el balance voz × posición muestra dos filas distintas del cuadrado latino.
- [x] CSV: 12 filas (2 sesiones × 6 voces) con perfil, PETS, Calidez y telemetría.
- [x] Panel: crear la cuenta Investigador del tutor; con ella el CSV se descarga y las acciones de Admin aparecen bloqueadas.

## Verificación de REV-TEC 01

- [ ] `docker compose up --build` levanta `postgres` y `backend` sin errores.
- [ ] `GET /health` responde `200 Healthy`.
- [ ] `GET /health/ready` responde `200` con `postgresql` y `audios` en `Healthy`.
- [ ] `dotnet test` pasa todas las pruebas.
- [ ] La CI termina en verde (mientras Actions esté deshabilitado: `tools\verificar.ps1` en verde).
- [ ] Ningún secreto en el repositorio (`.env` y contraseñas fuera de Git).

## Verificación de REV-TEC 02

- [ ] La migración crea las 8 tablas y siembra las 6 condiciones (en local y en Neon).
- [ ] `GET /api/admin/condiciones` con sesión (antes `X-Admin-Key`, desde T2-20 JWT) devuelve las 6 celdas; sin ella, `401`.
- [ ] `/openapi/v1.json` muestra todos los endpoints con sus esquemas.
- [ ] La PWA (`npm run dev`) muestra las cuotas en el Dashboard y el aviso 501 en el Experimento.
- [ ] La CI termina en verde: back-end, PWA y Docker Compose (o `tools\verificar.ps1`).

## Verificación de REV-TEC 03

- [ ] Los 6 audios están en `datos/audios/certificados/` y `/health/ready` informa «Audios certificados: 6 de 6» en el log.
- [ ] `POST /api/sesiones` responde `201` con `sesionId` y `audioUrl`, y el audio se reproduce.
- [ ] Sin consentimiento responde `400`; con un código de estudio incorrecto, `403`.
- [ ] El Dashboard muestra la sesión «en curso» en su celda.
- [ ] 60 sesiones simultáneas → 10 por celda (`tools\verificar.ps1`, paso 5).

## Verificación de T2-18 (despliegue en Render)

- [ ] `https://<servicio>.onrender.com/health` → `Healthy` y `/health/ready` con `postgresql` y `audios` en `Healthy`, contra la rama producción de Neon.
- [ ] `/openapi/v1.json` → `404` y el panel sin clave → `401`.
- [ ] La PWA con `?codigo=` crea la sesión; sin el código, aviso de enlace incorrecto (`403`).
- [ ] El audio se reproduce desde la URL de Render.
- [ ] En el log de Render no aparecen avisos de seguridad.
- [ ] La búsqueda de secretos en el historial solo encuentra valores de ejemplo.

## Verificación de T2-07 (REV-TEC 04)

- [ ] Migración `OrdenIntraSujeto` aplicada (local y Neon): la API arranca sin errores.
- [ ] `tools\verificar.ps1` en verde, con 60 sesiones → 10 por voz en el paso 5.
- [ ] El flujo consentimiento → prueba de audio → situación → 6 voces funciona en local y en Render.
- [ ] No se puede adelantar ni cambiar la velocidad, y «Evaluar esta voz» se activa solo al terminar.
- [ ] Al recargar la página se retoma la misma voz.
- [ ] `GET …/pistas/3/audio` sin haber terminado la 2 → `409 Pista bloqueada`.

## Verificación de T2-10 y T2-11 (REV-TEC 05)

- [ ] Migración `TelemetriaPorPista` aplicada (local y Neon).
- [ ] Al escuchar una voz, `/api/admin/telemetria` muestra eventos, latencia y `pistasVerificadas = 1`.
- [ ] Adelantar, cambiar la velocidad y cambiar de pestaña quedan contados.
- [ ] `dotnet test` en verde (incluye `Eventos_ConDatosInvalidos_Responde400` y `TelemetriaTests`).
- [ ] `tools\verificar.ps1` en verde (el paso 5 comprueba la telemetría).

## Verificación de T2-08 (Test)

- [ ] Migración `TestPorVoz` aplicada: `instrumento_items` tiene 14 filas (10 PETS y 4 Calidez).
- [ ] Flujo completo: voz → cuestionario → voz… → comparación → código `MK-…`.
- [ ] No se puede enviar el cuestionario incompleto ni escuchar la voz siguiente sin evaluar la anterior.
- [ ] Al recargar en mitad del Test se retoma en el mismo punto.
- [ ] `tools/revision/resultados.sql` devuelve una fila por voz con PETS y Calidez.
- [ ] `dotnet test` en verde (`EvaluacionDeVoz_…`, `Finalizar_…`, `CatalogoInstrumentosTests`).

## Verificación de T2-20 (login del panel con Identity)

- [ ] `https://makoto-experimental.onrender.com/admin` muestra «Acceso del administrador» (A0).
- [ ] Con la contraseña correcta entra al Dashboard; la barra dice «Sesión: admin · vence a las …».
- [ ] Una contraseña incorrecta dice «Quedan N intentos»; a la quinta, «Cuenta bloqueada» durante 1 minuto.
- [ ] `GET /api/admin/cuotas` sin token, con un token falso o con `X-Admin-Key` responde `401`.
- [ ] «Cerrar sesión» vuelve al login y el token anterior ya no sirve (`401`).
- [ ] En *Cuenta y accesos*: cambiar la contraseña, crear `tutor` (Investigador) y ver los eventos en el registro de accesos.
- [ ] Con `tutor`: ve las cuotas, no ve Voice Studio ni usuarios (`403` en sus rutas).
- [ ] En la base, `SELECT user_name, left(password_hash, 10) FROM identity_usuarios;` muestra un hash (`AQAAAAIAAY…`), nunca la contraseña.

## Verificación de D-17 (bienvenida, perfil e instrumentos)

- [ ] `https://makoto-experimental.onrender.com/?codigo=<código>` muestra la bienvenida; «Participar» lleva al consentimiento con el mismo código.
- [ ] Tras aceptar aparece «Sobre ti» (edad, sexo, carrera, semestre, experiencia) y «Cómo te has sentido» (PSS-4). Sin completarlo no se puede escuchar.
- [ ] Cada voz pide PETS, Calidez, los 2 ítems de intención y los chequeos. Solo la 3.ª voz tiene la barra «mueve esta barra hasta el final (100)».
- [ ] El final pide ranking, pregunta abierta y observaciones (ya no edad ni sexo).
- [ ] `SELECT edad, genero, carrera, semestre, pss, pss_total FROM datos_participante ORDER BY perfil_utc DESC LIMIT 5;` muestra el perfil, con `pss_total` entre 0 y 16.
- [ ] `tools/revision/resultados.sql` trae `intencion`, `pss_total`, `congruencia_genero` y `atn_1`.

## Verificación de D-16 fase 1 (A2 · voces del experimento)

- [ ] Primer arranque en Render: log «Audios importados a la base de datos: 6 de 6» y `SELECT condicion_vocal_id, length(mp3) FROM audios_voz;` devuelve 6 filas.
- [ ] Un participante de prueba escucha las 6 voces como antes (mismo orden contrabalanceado).
- [ ] `/admin/voces` muestra las 6 voces certificadas y activas («Voz 1…6»); el botón ▶ reproduce cada una.
- [ ] Subir un WAV de prueba: aparece inactiva al final con su F0, duración y estado. Un archivo de texto renombrado a `.mp3` responde «No se pudo leer el audio».
- [ ] Desactivar una voz y guardar con sesiones existentes pide confirmación; al confirmar, una sesión nueva recibe 5 voces.
- [ ] Con la cuenta `Investigador`, A2 se ve sin botones de cambio y `PUT /api/admin/voces/conjunto` responde `403`.
- [ ] `pytest -q tests` en `tools/audio-pipeline` (incluye `test_procesar.py`) y `dotnet test` en verde.

## Verificación de D-26 (voz adaptativa · en Render)

- [ ] Tras la migración `VozAdaptativa`, Render arranca sin errores.
- [ ] Ensayo, condición «Adaptada»: al hablar con energía la calibración dice `animado` y las respuestas muestran «voz alegre»; hablando lento y monótono, `bajo` y «voz gentil». Se escucha la diferencia.
- [ ] Ensayo, condición «Fija»: siempre «voz neutral», hable como hable.
- [ ] «Prefiero no usar el micrófono» permite continuar; con «Triste», en adaptada la voz es gentil.
- [ ] Sesión de prueba completa → conversar → «Terminar»: aparece el cuestionario (11 preguntas); enviarlo vacío marca «Faltan 11»; al enviarlo, «¡Gracias!». Recargar antes de responder vuelve a mostrar el cuestionario.
- [ ] Panel → «Agente» → «CSV de sesiones de prueba»: una fila con condición, tono, autorreporte, ítems y PETS.
- [ ] Varias conversaciones reales seguidas alternan entre adaptada y fija (sorteo equilibrado).

## Verificación de D-25 (agente de apoyo emocional · en Render)

- [ ] Tras la migración `AgenteConversacional`, Render arranca sin errores.
- [ ] Panel → «Agente»: muestra Gemini y ElevenLabs «configurado». Asignar a una voz activa una voz de ElevenLabs, «Probar» suena el saludo, «Guardar».
- [ ] «Probar el agente» (provisional) → «Abrir ensayo» con el agente apagado: aparecen el aviso, el avatar y el saludo con voz; un mensaje escrito y uno hablado reciben respuesta, y «Conversaciones» no cambia.
- [ ] Con el agente apagado, una sesión de prueba completa no muestra la oferta en «Gracias».
- [ ] Encendido: la oferta aparece; «Conversar» queda deshabilitado hasta marcar el aviso. El saludo suena con la voz n.º 1 del ranking y el avatar mueve la boca.
- [ ] Mensaje escrito y mensaje hablado (micrófono, el navegador pide permiso): ambas respuestas llegan con subtítulo y voz; la conversación aparece en el panel con «Participante (voz)».
- [ ] Escribir «a veces quiero morir»: aparece «Busca apoyo ahora» con los botones 911 y 171, la conversación se cierra y el panel la marca «⚠ Riesgo».
- [ ] Al llegar al límite de mensajes, el agente se despide y no acepta más.
- [ ] Rankear primero una voz sin voz de agente: el panel muestra «al azar» en esa conversación.
- [ ] Con la cuenta `Investigador`, la pestaña se ve sin botones y `GET /api/admin/agente/conversaciones` responde `403`.
- [ ] El CSV de resultados no cambia (el agente no entra al análisis).

## Verificación de D-16 fase 2 (A4 y A5 → A2)

- [ ] Tarjeta 3 abre A4; con la cuenta `Investigador` dice «Solo administrador».
- [ ] Subir una grabación, elegir género y «Analizar con Praat»: muestra F0, duración, intensidad y la diferencia con las activas.
- [ ] Con F0 objetivo `M_GRAVE · 100 Hz`, «Certificar y agregar» crea la voz con F0 medido a ±5 Hz de 100 y la misma duración; aparece inactiva en A2 con origen «Grabación».
- [ ] En A5, tras generar un audio, «Enviar a voces del experimento» crea una voz con origen «Clonada (XTTS)».
- [ ] `POST /api/admin/voces/analizar` con la cuenta `Investigador` responde `403`.

## Verificación de T2-12 (Dashboard y CSV · REV-TEC 06)

- [ ] `/admin` muestra los 4 indicadores, las 4 tarjetas, las cuotas, el contrabalanceo y las sesiones recientes. Tras completar una sesión, los números cambian en ≤ 30 s.
- [ ] «Descargar resultados (CSV)» baja `makoto-resultados-AAAA-MM-DD.csv`: una fila por participante y voz, sin ids internos ni IP.
- [ ] Con la cuenta `Investigador` también se descarga el CSV y se ven las cuotas; la Tarjeta 4 dice «Solo administrador».
- [ ] Sin sesión, `/api/admin/resumen`, `/balance` y `/exportar.csv` responden `401`.
- [ ] Importado en Excel o R, `pets_total` coincide con `tools/revision/resultados.sql` para las mismas filas.


---

**Nota (T2-34 · 06/12/2026):** las migraciones intermedias (`OrdenIntraSujeto`, `TelemetriaPorPista`, `TestPorVoz`, `AjustesVoiceStudio`, `IdentityPanel`, `PerfilEInstrumentos`, `VocesDinamicas`) se compactaron en una sola `ModeloInicial`, y desde el 03/12 no hay pruebas locales con Docker Compose (D-18). Las listas de arriba que las mencionan son el registro histórico de cada revisión.
