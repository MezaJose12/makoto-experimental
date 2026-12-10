# Contrato REST de Makoto

Reunido aquí en T2-36 (06/12/2026); antes estaba repartido en el README. Todos los errores son ProblemDetails (`application/problem+json`). El contrato OpenAPI se publica solo en desarrollo (`/openapi/v1.json`).

## Participante (público)

| Método y ruta | Qué hace | Respuestas |
| --- | --- | --- |
| `POST /api/sesiones` | Consentimiento + código del estudio → sesión anónima con el orden contrabalanceado de las voces activas | `201` (`sesionId`, `pistas` «Voz k», `pistasEscuchadas`, `esPrueba`) · `400` sin consentimiento · `403` código incorrecto (D-22: el código de prueba crea una sesión de prueba) · `503` sin voces certificadas |
| `GET /api/sesiones/{id}` | Estado para retomar al recargar | `200` · `404` |
| `POST /api/sesiones/{id}/perfil` | Edad, sexo, carrera, semestre, experiencia y PSS-4 (D-17) | `201` · `400` · `404` · `409` |
| `GET /api/sesiones/{id}/pistas/{k}/audio` | MP3 de la voz en la posición k (solo la siguiente, con perfil y la anterior evaluada) | `200 audio/mpeg` · `404` · `409` bloqueada o sesión cerrada · `503` audio no certificado |
| `POST /api/sesiones/{id}/pistas/{k}/fin` | La pista terminó: el servidor verifica la escucha con su reloj y desbloquea el test | `204` · `404` · `409` |
| `POST /api/sesiones/{id}/eventos` | Telemetría del reproductor (inicio con latencia, pausas, cortes, intentos bloqueados, cambios de pestaña) | `201` · `400` · `404` · `409` · `429` (más de 1000 eventos) |
| `GET /api/sesiones/instrumento` | Ítems de PETS, Calidez, intención, atención y PSS-4 | `200` |
| `POST /api/sesiones/{id}/pistas/{k}/evaluacion` | Test de una voz (una vez, en orden, solo escuchada completa) | `201` · `400` · `404` · `409` |
| `POST /api/sesiones/{id}/abandonar` | D-22: el participante sale del estudio; la sesión pasa a Expirada y no entra en resultados | `204` · `404` · `409` ya completa |
| `POST /api/sesiones/{id}/finalizar` | Ranking, pregunta abierta y observaciones; cierra la sesión | `200` (código `MK-…`) · `400` · `404` · `409` |

## Login del panel (T2-20 · Identity + JWT)

| Método y ruta | Rol | Qué hace |
| --- | --- | --- |
| `POST /api/auth/login` | — | `{usuario, contrasena}` → `{token, expiraUtc, usuario, rol}` (JWT de 2 h). `423` tras 5 fallos (1 min) |
| `GET /api/auth/sesion` | Admin, Investigador | ¿Sigue vigente el token? |
| `POST /api/auth/logout` | Admin, Investigador | Revoca todos los tokens del usuario |
| `POST /api/auth/contrasena` | Admin, Investigador | `{actual, nueva}` → token nuevo |
| `GET · POST /api/admin/usuarios` · `DELETE /api/admin/usuarios/{id}` | Admin | Cuentas del panel |
| `GET /api/admin/accesos?limite=100` | Admin | Registro de accesos |

Todas las rutas `/api/admin/*` exigen `Authorization: Bearer <token>` (`401` sin él, `403` si el rol no alcanza) y tienen límite por IP (`429`).

## Dashboard y datos (Admin e Investigador)

| Método y ruta | Qué hace |
| --- | --- |
| `GET /api/admin/resumen` | Indicadores del Dashboard A1 |
| `GET /api/admin/balance` | Contrabalanceo voz × posición |
| `GET /api/admin/cuotas` | Evaluaciones y sesiones por voz |
| `GET /api/admin/condiciones` | Voces con su F0, certificación y estado |
| `GET /api/admin/telemetria` · `/telemetria/{sesionId}` | Resumen por sesión y línea de tiempo |
| `GET /api/admin/exportar.csv` | Dataset anonimizado en formato largo (columnas en el README, «Resultados (CSV)»). D-22: `?prueba=true` exporta solo las sesiones de prueba |
| `GET /api/admin/estudio` | D-22: código del estudio, código de prueba, meta y si vienen del panel o de Render |
| `PUT /api/admin/estudio` | D-22, solo Admin: `{codigoAcceso, codigoPrueba, metaParticipantes}` → `200` o `400` (formato o códigos iguales) |

## Voces (D-16 · A2 y A4)

| Método y ruta | Rol | Qué hace |
| --- | --- | --- |
| `GET /api/admin/voces` | Admin, Investigador | Voces con estado, criterios vigentes y sesiones existentes |
| `GET /api/admin/voces/{id}/audio` | Admin, Investigador | MP3 de una voz |
| `POST /api/admin/voces` | Admin | Multipart `archivo`, `codigo`, `genero`, `nivel?`, `f0ObjetivoHz?`, `ajustarF0`, `origen`, `nombre?` → mide, certifica y crea la voz inactiva (`201`, `409` código repetido, `422` audio inválido, `503` sin procesador) |
| `POST /api/admin/voces/analizar` | Admin | Mide una grabación sin guardarla (A4) |
| `PUT /api/admin/voces/conjunto` | Admin | `{orden, activas, confirmar}` → `200`, `409` (ya hay participantes: pide confirmar) o `422` |
| `DELETE /api/admin/voces/{id}` | Admin | Solo voces inactivas que nadie escuchó (`204` o `409`) |

## Generar voces con IA (D-19 · solo Admin, límite 120/min)

| Método y ruta | Qué hace |
| --- | --- |
| `GET /api/admin/generacion` | Proveedores (`elevenlabs`, `gemini`) y si tienen clave en Render |
| `GET /api/admin/generacion/{proveedor}/voces?coleccion=&idioma=` · `/modelos` · `/colecciones` · `/plan` | Voces (ElevenLabs: «Mis Voces», filtradas por colección e idioma ISO), modelos y colecciones |
| `POST /api/admin/generacion/{proveedor}/generar` | `{vozId, texto, modelo?, estilo?, estabilidad?, similitud?, velocidad?, semilla?}` → audio (`audio/mpeg` o `audio/wav`, cabecera `X-Modelo`). No guarda nada. `503` sin clave · `502` clave rechazada · `429` sin saldo · `400` solicitud rechazada |

La toma elegida se certifica con `POST /api/admin/voces` (`origen` = `ElevenLabs` o `Gemini`).

## Agente de apoyo emocional (D-25)

Participante (sin login, límite 12/min por sesión). Solo para sesiones `Completada`, con el agente encendido y dentro de `Agente__VentanaHoras`.

| Método y ruta | Qué hace |
| --- | --- |
| `GET /api/sesiones/{id}/agente` | `{disponible, nombre, iniciada, terminada, maxTurnos, turnosUsados, contactoAyuda}` |
| `POST /api/sesiones/{id}/agente/iniciar` | `{aceptaAviso: true}` → saludo. Elige la voz (ranking n.º 1 o aleatoria). Retomar repite el último mensaje |
| `POST /api/sesiones/{id}/agente/mensaje` | `{texto}` (1–500) → `{texto, audioBase64, tipoAudio, crisis, terminada, turnosRestantes, emocion, avatar}` (`emocion`: calida · empatica · animo · neutral; `avatar`: chica · chico). `409` si terminó · `502`/`504` si Gemini falla |
| `POST /api/sesiones/{id}/agente/voz` | multipart `audio` (≤ 5 MB) → igual que `mensaje` más `transcripcion`. `422` si no se escuchó nada |
| `POST /api/sesiones/{id}/agente/terminar` | `204` |
| `POST /api/sesiones/{id}/agente/evaluar` | D-26 · `{respuestas: {PETS_E1…PETS_U4: 0–100, CHK_ADAPTA: 1–7}}` → `204`. Una vez, solo si terminó sin crisis (`409` si no corresponde, `400` si falta alguna) |

D-26: `iniciar` acepta además `tono` (`animado` · `neutral` · `bajo` · `sin-datos`) y `autorreporte` (`alegre` · `tranquilo` · `triste` · `estresado`); `voz` acepta el campo de formulario `tono` (categoría medida en el navegador). `GET …/agente` devuelve `pideEvaluacion`.

Panel (`/api/admin/agente`, lectura Admin e Investigador; cambios solo Admin):

| Método y ruta | Qué hace |
| --- | --- |
| `GET /api/admin/agente` | Ajustes, si Gemini y ElevenLabs tienen clave, voces con su voz de agente y conteo de conversaciones |
| `PUT /api/admin/agente` | `{activo, nombre, maxTurnos (1–30), contactoAyuda}` |
| `PUT /api/admin/agente/voces/{id}` | `{proveedor: elevenlabs\|gemini\|null, vozId, vozNombre, enGrupo}` |
| `POST /api/admin/agente/probar` | `{proveedor, vozId, texto?}` → audio del saludo |
| `POST /api/admin/agente/ensayo` | Provisional, solo Admin, límite 120/min. `{condicionId?, mensaje?, historial: [{rol, texto}], turnosUsados}` → mismo turno que el participante (`mensaje` vacío = saludo). Funciona con el agente apagado; no guarda nada |
| `POST /api/admin/agente/ensayo/voz` | Provisional. multipart `audio` → `{texto}` (transcripción con Scribe) |
| `GET /api/admin/agente/exportar.csv?prueba=` | D-26 · CSV del experimento de voz adaptativa (Admin e Investigador; sin texto de los mensajes) |
| `GET /api/admin/agente/conversaciones` · `/{id}` | Lista (200 últimas) y mensajes de una conversación (solo Admin) |

`POST /api/admin/voces` acepta además `agenteProveedor`, `agenteVozId` y `agenteVozNombre` (los envía «Generar voz con IA»).

## Voice Studio (D-15 · A5, solo Admin, límite 120/min)

| Método | Ruta `/api/admin/voice-studio/…` | Qué hace |
| --- | --- | --- |
| GET · PUT | `conexion` | Ver o guardar la URL del túnel de Colab |
| GET | `estado` | ¿Responde? Voces y latencia |
| GET · POST | `voces` | Listar · subir audio o video con su tramo → `job_id` |
| GET · DELETE | `voces/{id}/muestra` · `voces/{id}` | Escuchar la muestra · borrar la voz |
| POST | `sintesis` | `{vozId, texto, idioma, semilla, velocidad}` → `job_id` |
| GET | `trabajos/{id}` | Avance |
| GET | `audios/{id}` · `audios/{id}/meta` | WAV generado · metadatos |

Un `401` de Colab se devuelve como `502` (clave de Voice Studio incorrecta). Colab apagado o URL vieja: `503`.

## Salud

| Ruta | Qué responde |
| --- | --- |
| `GET /health` | `Healthy` si la API vive (no consulta la base, para que Neon pueda dormir) |
| `GET /health/ready` | Estado de PostgreSQL y de los audios, sin detalles internos |
