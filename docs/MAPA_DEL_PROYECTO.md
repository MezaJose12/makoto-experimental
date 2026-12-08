# Mapa del proyecto Makoto

Qué hace cada carpeta y cada archivo, a qué tarea pertenece y en qué estado está.
**Mantener actualizado:** cada tarea que agregue, mueva o borre un archivo actualiza este mapa en el mismo commit.

Estado al 01/12/2026, después de T2-08 · Test y T2-10 · Telemetría (y D-15 · Voice Studio).

Leyenda de estado:
- ✅ terminado
- 🟡 parcial o con pendientes
- ⏳ contrato o esqueleto, la lógica llega en otra tarea
- 🧊 sin uso por ahora

## Flujo de un vistazo

```text
Participante (PWA) ─HTTPS─▶ Render: API ASP.NET Core + Python/Praat ─SSL─▶ Neon (PostgreSQL, con los MP3 en audios_voz)
Panel (Admin/Investigador) ─┘

tools/audio-pipeline (offline, Python): guion.txt ─Azure TTS─▶ crudos/*.wav ─Praat─▶ certificados/*.mp3 ─(primer arranque)─▶ Neon
```

> Resumen en una página: [ARQUITECTURA.md](ARQUITECTURA.md). Desde el 03/12 no hay pruebas locales (D-18) y el 06/12 se compactaron las migraciones y se limpió el repositorio (Sprint 3b, T2-34 y T2-35).

## Raíz

| Archivo | Qué hace | Tarea |
| --- | --- | --- |
| `Makoto.slnx` | Solución de Visual Studio 2026: `Makoto.Api` y `Makoto.Tests` | T2-01 ✅ |
| `global.json` | Fija el SDK de .NET 10 | T2-01 ✅ |
| `Dockerfile.render` | Imagen única para Render: compila la PWA (Node 22), compila la API (.NET 10) y copia los MP3 certificados. Production, sin secretos | T2-18 ✅ |
| `render.yaml` | Blueprint de Render: servicio Docker gratuito en Ohio, `/health`, despliegue manual. Secretos con `sync: false` o `generateValue` | T2-18 ✅ |
| `.env.example` | Nombres de las variables de Render, **sin valores reales** (T2-35: ya no hay entorno local) | T2-01, T2-18, T2-35 ✅ |
| `.env` | Sus secretos locales. **Nunca se sube** (ignorado) | — |
| `.gitignore` | Ignora `bin/obj`, `node_modules`, `.env*` (salvo plantillas), WAV/MP3 (salvo los certificados) y `.venv` | T2-18 ✅ |
| `.dockerignore` | Impide que `.env`, `.git`, `tools/`, `docs/` y audios crudos entren a una imagen | T2-18 ✅ |
| `.gitattributes` | El hook de Git conserva finales de línea LF | D-14 ✅ |
| `.githooks/pre-commit` | Rechaza commits con `.env`, certificados o URI y contraseñas de base de datos. Activo con `git config core.hooksPath .githooks` | D-14 ✅ |
| `.github/workflows/ci.yml` | CI de GitHub: back-end, PWA, pipeline de audio, gitleaks, imagen de Render y Docker Compose con concurrencia. **Actions está deshabilitado** (cuenta universitaria); lo reemplaza `tools/verificar.ps1` | T2-01…T2-18 🧊 Desactualizada desde T2-35: todavía levanta Docker Compose. |
| `README.md` | Guía principal: cómo se trabaja, despliegue, base de datos, seguridad, panel, flujo, CSV, audios, configuración y problemas frecuentes (reducida en T2-36: el contrato pasó a `docs/API.md` y las verificaciones a `docs/VERIFICACIONES.md`) | Todas ✅ · T2-36 |
| `CLAUDE.md` | Contexto y reglas de trabajo para Claude Code en este repositorio | — |

## `backend/Makoto.Api` · API ASP.NET Core 10

| Archivo | Qué hace | Tarea |
| --- | --- | --- |
| `Program.cs` | Arranque: puerto (`PORT`), conexión (`DATABASE_URL` o `ConnectionStrings:Default`) con reintentos, Asignador, CORS, límite de intentos del panel, salud, OpenAPI (solo en desarrollo), HSTS y cabeceras de seguridad, PWA estática con su caché, migraciones y sincronización de la certificación al arrancar | T2-01, T2-02, T2-05, T2-18 ✅ |
| `Makoto.Api.csproj` | Paquetes con versiones fijas: EF Core Design 10.0.15, Npgsql EF 10.0.4, OpenApi 10.0.15 | T2-02 ✅ |
| `appsettings.json` | Configuración sin secretos: `Estudio:ReservaMinutos` (30) y `Estudio:CodigoAcceso` (vacío) | T2-05 ✅ |
| `appsettings.Development.json` | Registro detallado en desarrollo | T2-01 ✅ |
| `Properties/launchSettings.json` | Perfil de `dotnet run` y Visual Studio | T2-01 ✅ |

### `Contracts/` · lo único que ve la PWA (DTO)

| Archivo | Qué hace | Tarea |
| --- | --- | --- |
| `SesionContracts.cs` | Solicitudes y respuestas del estudiante: inicio, `PistaResponse` («Voz k» y URL, sin revelar la condición), estado (`PistasEscuchadas`, `PistasEvaluadas`), eventos, `InstrumentoItemResponse`, `EvaluacionPistaRequest` y `FinalizarRequest/Response` | T2-02, T2-07, T2-08, T2-10 ✅ |
| `AdminContracts.cs` | `CondicionResponse` y `CuotaResponse` del Dashboard | T2-02 ✅ |

### `Controllers/`

| Archivo | Qué hace | Tarea |
| --- | --- | --- |
| `SesionesController.cs` | Endpoints públicos:<br>· `POST /api/sesiones` (consentimiento → orden de voces);<br>· `GET /{id}` (para retomar);<br>· `POST /{id}/perfil` (D-17: perfil anónimo y PSS-4, antes de la primera voz);<br>· `GET /{id}/pistas/{k}/audio` (MP3 de la posición k, bloqueado hasta terminar la anterior);<br>· `POST /{id}/pistas/{k}/fin` (desbloquea la siguiente y renueva la reserva).<br>· `POST /{id}/eventos` (telemetría con validación y tope de 1000 por sesión);<br>· en `/fin` registra `PistaVerificada` (tiempo real con el reloj del servidor contra la duración certificada).<br>· T2-08: `GET /instrumento`, `POST /{id}/pistas/{k}/evaluacion` (una vez por voz, en orden, completa) y `POST /{id}/finalizar` (ranking y datos; cierra la sesión). Audio y fin exigen la evaluación de la voz anterior | T2-05, T2-07, T2-08, T2-10 ✅ |
| `AdminController.cs` | Dashboard: `condiciones`, `cuotas`, `resumen` (indicadores A1), `balance` (voz × posición), `telemetria` y `exportar.csv` (dataset anonimizado en formato largo). Sesión JWT (Admin o Investigador) y límite de 30 solicitudes por minuto | T2-02, T2-12, T2-18, T2-20 ✅ |
| `AuthController.cs` | Login con Identity (`UserManager`): JWT de 2 h, bloqueo de 1 min tras 5 fallos, 10 intentos/min por IP, mismo mensaje si el usuario no existe. `sesion`, `logout` (revoca) y `contrasena`. Todo queda en `accesos_admin` | T2-20 ✅ |
| `UsuariosController.cs` | Solo Admin: listar, crear (Admin o Investigador) y eliminar cuentas; `GET /api/admin/accesos` | T2-20 ✅ |
| `VoiceStudioController.cs` | `/api/admin/voice-studio/*`: puente entre el panel y Voice Studio (Colab). Guarda y prueba la URL del túnel, lista, sube (≤ 100 MB, con tramo), escucha y borra voces, sintetiza, avance de trabajos, WAV y metadatos. Reenvía con `VoiceStudio:ApiKey` (solo en el servidor); traduce el 401 de Colab a 502 y la caída a 503. Límite propio de 120/min | D-15 ✅ |
| `TipoProblemDetailsFilter.cs` | Filtro global: los errores (ProblemDetails, incluidos los 400 de validación) salen como `application/problem+json` aunque el controlador declare `[Produces("application/json")]` | T2-35 ✅ |
| `VocesController.cs` | `/api/admin/voces`: A2. Lista con estado (certificada, duración fuera de rango…), escuchar el MP3, subir y certificar una pista (≤ 50 MB, `procesar.py`), guardar orden base y voces activas (confirmación si ya hay sesiones; duraciones ±1 s), eliminar voces sin uso y **analizar** una grabación sin guardarla (A4). Lectura Admin e Investigador; cambios solo Admin | D-16 fases 1 y 2 ✅ |
| `AgenteController.cs`, `AgenteAdminController.cs` | D-25: agente de apoyo emocional para el participante (`/api/sesiones/{id}/agente/…`) y su configuración en el panel (`/api/admin/agente`) | D-25 ✅ |
| `../Services/Agente/` | D-25: `AgenteApoyo` (voz, prompt, turno), `FiltroCrisis`, `GeminiConversacion` (Interactions API), `ElevenLabsTranscriptor` (Scribe), `AjustesAgente`; modelos `ConversacionAgente` y `MensajeAgente` (solo texto) | D-25 ✅ |

### `Data/` · acceso a datos (EF Core)

| Archivo | Qué hace | Tarea |
| --- | --- | --- |
| `MakotoDbContext.cs` | 8 tablas, enums como texto y columnas en snake_case | T2-02 ✅ |
| `MakotoDbContextFactory.cs` | Solo para `dotnet ef migrations add`; no se conecta a ninguna base | T2-02 ✅ |
| `ConnectionStringResolver.cs` | Convierte la URI de Neon (`postgresql://…`) a cadena Npgsql con SSL | T2-02 ✅ |
| `CatalogoInstrumentos.cs` | Los 21 ítems sembrados: PETS ER/UT 0–100, Calidez 1–7 y, desde D-17, Intención 1–7, control de atención y PSS-4 (0–4, 2 invertidos). Define qué va en cada voz y cuál lleva el control | T2-08, D-17 ✅ |
| `CatalogoCondiciones.cs` | Las 6 celdas 2×3 sembradas (código, género, nivel, F0 objetivo, archivo MP3) | T2-02, T2-03 ✅ |
| `CertificacionAudios.cs` | Lee `certificados/certificacion.json` y verifica que cada MP3 exista y su SHA-256 coincida | T2-04 ✅ |
| `SincronizadorCertificacion.cs` | Al arrancar, para las voces que aún no tienen audio en Neon (las 6 de T2-04): copia el F0, la duración, la huella y la voz, e **importa el MP3 a `audios_voz`** una sola vez. Después la base manda | T2-04 ✅ · D-16 ✅ |
| `Configurations/*.cs` | Una configuración por tabla: nombres, claves, índices, restricciones (`naturalidad` 1–7, `escala_min < escala_max`) y siembra. `SesionExperimentalConfiguration` incluye el arreglo `orden_condiciones` | T2-02, T2-07 ✅ |

### `Migrations/` · esquema (generado con `dotnet ef`, no se edita a mano)

| Archivo | Qué hace | Tarea |
| --- | --- | --- |
| `…_ModeloInicial(.Designer).cs` | **Única migración** desde T2-34 (06/12): crea todas las tablas (voces y audios, sesiones, perfil, evaluaciones, ítems, telemetría, ajustes, accesos, Identity) y siembra las 6 voces y los ítems de los instrumentos. Reemplaza a las 8 migraciones del 24/11 al 02/12 | T2-34 (la genera el autor con `dotnet ef`) |
| `MakotoDbContextModelSnapshot.cs` | Foto del modelo actual que usa EF para calcular la próxima migración | — |

### `Models/` · entidades (tablas)

| Archivo | Tabla | Notas | Tarea |
| --- | --- | --- | --- |
| `CondicionVocal.cs` | `condiciones_vocales` · `audios_voz` | Una voz: género, nivel (opcional), F0 objetivo (opcional) y medido, intensidad, SHA-256, **origen, activa, orden base, observaciones**. `AudioVoz`: el MP3 certificado en Neon (bytea). `OrigenVoz`: Azure, Subida, Grabacion, Clonada | T2-02 ✅ · D-16 fase 1 ✅ |
| `SesionExperimental.cs` | `sesiones_experimentales` | Participación anónima: código `MK-…`, consentimiento, estado, reserva, **orden de voces**, fila del cuadrado latino, pistas escuchadas, **ranking final** (`ranking_condiciones`). `CondicionVocalId` = primera voz | T2-02, T2-07, T2-08 ✅ |
| `DatosParticipante.cs` | `datos_participante` | Perfil anónimo del inicio (D-17): edad, sexo (columna `genero`), carrera, semestre, experiencia, PSS-4 (`pss`, `pss_total`); al final, pregunta abierta y observaciones | T2-08, D-17 ✅ |
| `Evaluacion.cs` | `evaluaciones` | **Una por voz**: pista, voz evaluada (la decide el servidor), género y tono percibidos, naturalidad, escucha completa, comentario | T2-08 ✅ |
| `InstrumentoItem.cs` | `instrumento_items` | Ítems de PETS y Calidez (sembrados) | T2-08 ✅ |
| `RespuestaItem.cs` | `respuestas_item` | Respuesta a cada ítem (validada contra la escala del ítem) | T2-08 ✅ |
| `EventoTelemetria.cs` | `eventos_telemetria` | Evento del reproductor o del servidor: tipo, pista, posición, latencia, reloj del servidor y del navegador, `valida` (en `PistaVerificada`) y detalles en jsonb | T2-10 ✅ |
| `UsuarioAdmin.cs` | `identity_usuarios` (+ `identity_roles`, `identity_usuarios_roles`…) | Usuario del panel de ASP.NET Core Identity (reemplaza `Administrador`) | T2-20 ✅ |
| `AccesoAdmin.cs` | `accesos_admin` | Registro de accesos al panel | T2-20 ✅ |
| `Ajuste.cs` | `ajustes` | Clave/valor editable desde el panel sin desplegar (hoy: `voice_studio.url`). Nunca secretos | D-15 ✅ |
| `Enums.cs` | — | `GeneroVocal`, `NivelFrecuencia`, `EstadoSesion` y `TipoEvento` (14 eventos, máx. 20 caracteres) | T2-02, T2-10 ✅ |

### Resto de `Makoto.Api`

| Archivo | Qué hace | Tarea |
| --- | --- | --- |
| `Services/VoiceStudio/VoiceStudioConexion.cs` | URL de Voice Studio (tabla `ajustes`, si no `VoiceStudio:Url`), clave (`VoiceStudio:ApiKey`) y validación de la URL (solo https; http solo en desarrollo) | D-15 ✅ |
| `Services/Audios/AlmacenAudios.cs` | Entrega el MP3 de una voz desde Neon, con caché en memoria por huella | D-16 ✅ |
| `Services/Audios/ProcesadorAudio.cs` | Ejecuta `procesar.py` (sin shell, un proceso a la vez, tiempo máximo) y traduce su JSON. Excepciones: procesador no disponible (503) y audio inválido (422) | D-16 ✅ |
| `Services/Audios/ParametrosPipeline.cs` | Criterios de certificación (tolerancia, banda ambigua, 70 dB, ±1 s, kbps…): `appsettings → Pipeline`, sobrescribibles desde la tabla `ajustes` (sin pantalla: A3 se descartó) | D-16 ✅ |
| `Contracts/VoiceStudioContracts.cs` | Conexión, estado y síntesis del panel de voces | D-15 ✅ |
| `Contracts/AuthContracts.cs` | Login (`usuario`, `contrasena`) → token y vencimiento; sesión vigente | T2-20 ✅ |
| `Services/AsignadorCondiciones.cs` | Dentro de una transacción con `pg_advisory_xact_lock`: expira las reservas vencidas, toma las voces **activas** y certificadas en su orden base (D-16), elige la fila del cuadrado latino menos usada (solo cuenta sesiones con el mismo conjunto y orden) (empate al azar) y crea la sesión con el código `MK-XXXXXXXX`. También valida el código del estudio | T2-05, T2-07 ✅ |
| `Services/CuadradoLatino.cs` | Órdenes de Williams: cada voz por igual en cada posición y cada par A→B por igual | T2-07 ✅ |
| `Security/TokenAdmin.cs` | Emite y valida el JWT HS256 (RFC 7519) sin paquetes externos: algoritmo exacto, firma en tiempo constante, emisor, audiencia, rol y vencimiento | T2-20 ✅ |
| `Security/IdentityErroresEs.cs` | Mensajes de Identity en español | T2-20 ✅ |
| `Services/ExportadorCsv.cs` | CSV RFC 4180 con cultura invariante, BOM UTF-8 y protección contra inyección de fórmulas | T2-12 ✅ |
| `Services/RegistroAccesos.cs` | Escribe la auditoría del panel (`accesos_admin`) | T2-20 ✅ |
| `Data/Configurations/IdentityConfiguration.cs` | Nombres `identity_*` en snake_case para las tablas de Identity | T2-20 ✅ |
| `Security/AdminAutenticadoAttribute.cs` | `[AdminAutenticado(Roles = …)]`: JWT válido, sello de seguridad vigente (revocación) y rol permitido; si no, `401` o `403` | T2-20 ✅ |
| `Services/SembradorAdministrador.cs` | Al arrancar crea los roles y, si no hay usuarios, `admin` con `Admin:ContrasenaInicial` (o la restablece con `Admin:RestablecerContrasena`) | T2-20 ✅ |
| `Health/HealthChecks.cs` | `/health` sin base de datos (para que Neon se duerma) y `/health/ready` con PostgreSQL y audios | T2-01 ✅ |

## `backend/Makoto.Tests` · xUnit (no necesitan PostgreSQL)

| Archivo | Qué prueba | Tarea |
| --- | --- | --- |
| `ApiTests.cs` | `/health`, OpenAPI oculto, CORS, clave del panel (401), 501, validación (400), consentimiento (400), código del estudio (403) y cabeceras de seguridad | T2-02, T2-05, T2-18 ✅ |
| `AsignadorCondicionesTests.cs` | Elección de la opción menos ocupada, empates, 600 asignaciones → 100 cada una, formato del código | T2-05 ✅ |
| `CatalogoInstrumentosTests.cs` | 10 PETS (6 ER, 4 UT, 0–100), 4 Calidez (1–7, sin masculino), ids y códigos únicos | T2-08 ✅ |
| `TelemetriaTests.cs` | Los 14 tipos de evento caben en `varchar(20)` y existen los eventos clave | T2-10 ✅ |
| `CuadradoLatinoTests.cs` | Permutaciones, equilibrio por posición y por pares, 6 filas con primeras voces distintas | T2-07 ✅ |
| `CatalogoCondicionesTests.cs` | 6 celdas, ningún F0 en la banda ambigua de 145–165 Hz, nombres de columna | T2-02 ✅ |
| `VocesTests.cs` | Banda ambigua con tolerancia y estados de A2 (certificada, duración fuera de rango, no certificada, sin audio) | D-16 ✅ |
| `CertificacionAudiosTests.cs` | Archivo faltante, huella alterada, intento de salir de la carpeta (`../`) | T2-04 ✅ |
| `ConnectionStringResolverTests.cs` | Conversión de la URI de Neon | T2-02 ✅ |
| `Makoto.Tests.csproj` | xUnit y `Microsoft.AspNetCore.Mvc.Testing` | T2-01 ✅ |

## `frontend/makoto-pwa` · React 19 + Vite 8 (PWA)

| Archivo | Qué hace | Tarea |
| --- | --- | --- |
| `package.json`, `package-lock.json` | Dependencias (React, react-router-dom, vite-plugin-pwa, oxlint). Node 22 | T2-02 ✅ |
| `vite.config.js` | PWA: guarda solo la interfaz, **nunca** `/api` ni audios | T2-02 ✅ |
| `.env.development` | `VITE_API_URL=http://localhost:8080` para `npm run dev` | T2-02 ✅ |
| `.env.production` | `VITE_API_URL=` vacío (mismo origen en Render) | T2-18 ✅ |
| `.oxlintrc.json` | Reglas del lint | T2-02 ✅ |
| `index.html`, `public/favicon.svg` | Página base e ícono | T2-02 ✅ |
| `README.md` | README de la plantilla de Vite (sin contenido propio) | 🧊 |
| `src/main.jsx` | Monta React con el enrutador | T2-02 ✅ |
| `src/App.jsx` | Barra «Makoto · Estudio de voz y empatía» y rutas: `/` Experimento, `/test`, `/admin` | T2-02, T2-07 ✅ |
| `src/index.css` | Sistema de diseño D-21: tokens de color con contraste AA (claro y oscuro), escala tipográfica, foco visible, objetivos táctiles de 44 px, etapas del estudio, barra de acciones fija y movimiento reducido | T2-02, T2-07, D-21 ✅ |
| `src/services/api.js` | **Único** lugar que llama a la API: `sesiones.iniciar`, `obtener`, `finPista`, `telemetria.enviar` (con `keepalive`, sin errores visibles), `urlApi`, `admin.*` y `ApiError` (ProblemDetails) | T2-02, T2-07, T2-10 ✅ |
| `src/modules/experimento/ExperimentoView.jsx` | Flujo del participante (Figma P1–P6; T2-08 agrega P4–P6):<br>1. consentimiento (en `/estudio`; D-17);<br>1b. perfil anónimo (D-17);<br>2. prueba de audio (tono Web Audio) y situación;<br>3. escucha de cada voz;<br>4. evaluación (aviso hasta T2-08);<br>5. fin.<br>Retoma la sesión de la pestaña. Lee `?codigo=` | T2-07 ✅ · P4–P6 ⏳ T2-08 |
| `src/modules/experimento/ReproductorBloqueado.jsx` | Sin controles nativos; impide adelantar y cambiar la velocidad; quita los controles de la pantalla de bloqueo; avisa al terminar. T2-10: informa inicio con latencia, pausas, reanudaciones, fin, intentos bloqueados, cortes y errores (`onEvento`) | T2-07, T2-10 ✅ |
| `src/modules/experimento/consentimiento.js` | Texto del consentimiento `v2` (varias voces, anónimo, uso estadístico, sin divulgación, mayores de 18) | D-07 ✅ |
| `src/modules/experimento/estimulo.js` | Mensaje del estudiante (`ESCENARIO`) que se muestra en pantalla | D-05 ✅ |
| `src/modules/experimento/EvaluacionVoz.jsx` | P4: PETS barajado por voz (+ control de atención en la voz del medio), Calidez, Intención de uso, chequeos y comentario; valida que todo esté respondido; emite `TestSubmit` | T2-08, D-17 ✅ |
| `src/modules/experimento/ComparacionFinal.jsx` | P5: ranking con ↑ ↓ y 5 s de cada voz, pregunta abierta y observaciones | T2-08, D-17 ✅ |
| `src/modules/experimento/Escalas.jsx`, `opcionesTest.js` | Controles accesibles: deslizador 0–100 que empieza sin responder y opciones en fila (Likert 1–7) | T2-08 ✅ |
| `src/modules/experimento/formulario.js` | D-21: lleva el foco y la vista a la primera pregunta sin responder al intentar enviar | D-21 ✅ |
| `src/modules/experimento/borrador.js` | D-22: borradores de los cuestionarios en `sessionStorage` (recargar no borra respuestas) | D-22 ✅ |
| `src/modules/dashboard/EstudioView.jsx` | D-22: pantalla «Estudio y QR»: códigos del estudio y de prueba, meta, enlaces y QR (librería `qrcode`, se carga solo en esta pantalla) | D-22 ✅ |
| `src/modules/dashboard/DetalleSesion.jsx` | D-23: línea de tiempo de la telemetría de una sesión, en un diálogo desde «Sesiones recientes» | D-23 ✅ |
| `src/modules/dashboard/GenerarVozView.jsx` | D-19: Tarjeta 2 «Generar voz con IA»: proveedor, voz, modelo y ajustes, tomas para comparar y certificación con `CertificarPista` | D-19 ✅ |
| `src/modules/experimento/AgenteApoyo.jsx` | D-25: oferta con aviso en «Gracias» y conversación con el agente: avatar SVG con boca según la amplitud (Web Audio), subtítulos, texto y micrófono (MediaRecorder), panel de crisis | D-25 ✅ |
| `src/modules/dashboard/AgenteView.jsx` | D-25: pestaña «Agente»: ajustes, voz de agente por voz del estudio (probar y guardar) y conversaciones | D-25 ✅ |
| `src/modules/test/TestView.jsx` | Marcador de posición de la ruta `/test` (el Test vive ahora dentro del flujo del Experimento) | 🧊 |
| `src/modules/experimento/BienvenidaView.jsx` | D-17: raíz del sitio. Presenta el estudio, botón «Participar» (conserva `?codigo=`) y enlace discreto al panel | D-17 ✅ |
| `src/modules/experimento/PerfilParticipante.jsx` | D-17: perfil anónimo al inicio (edad, sexo, carrera, semestre, experiencia) y PSS-4 | D-17 ✅ |
| `src/modules/dashboard/PanelAdmin.jsx` | Envuelve las rutas `/admin`: sin sesión muestra A0; con sesión, la vista y la barra «Sesión · Cerrar sesión». Pasa `{token, salir}` con `useOutletContext` | T2-20 ✅ |
| `src/modules/dashboard/AccesoAdmin.jsx` | A0 «Acceso del administrador»: usuario y contraseña | T2-20 ✅ |
| `src/modules/dashboard/CuentaView.jsx` | *Cuenta y accesos* (`/admin/cuenta`): cambiar contraseña; con rol Admin, usuarios y registro de accesos | T2-20 ✅ |
| `src/modules/dashboard/sesionAdmin.js` | Guarda el JWT y su vencimiento solo en la pestaña (`sessionStorage`) | T2-20 ✅ |
| `src/modules/dashboard/DashboardView.jsx` | A1: indicadores, «Descargar resultados (CSV)», 3 tarjetas de acción (T2-32 retiró «Parámetros y generación»), cuotas en vivo, contrabalanceo y sesiones recientes; se actualiza cada 30 s | T2-12 ✅ |
| `src/modules/dashboard/VocesView.jsx` | A2 «Voces del experimento» (`/admin/voces`): subir pistas con avance, resultado de Praat, tabla (etiqueta, código, origen, F0, duración, certificación, activa), ↑ ↓, escuchar, eliminar, guardar con confirmación. Investigador: solo lectura | D-16 fase 1 ✅ |
| `src/modules/dashboard/VocesPersonalizadasView.jsx` | A4 «Voces personalizadas» (`/admin/voces-personalizadas`, solo Admin): subir una grabación y certificarla con `CertificarPista` | D-16 fase 2 ✅ |
| `src/modules/dashboard/CertificarPista.jsx` | Formulario común de A4 y A5: nombre, código, género, F0 objetivo (mantener, celda u otro), nivel; «Analizar con Praat» y «Certificar y agregar» (PSOLA si hay objetivo) | D-16 fase 2 ✅ |
| `src/modules/dashboard/VozDesdeAudioView.jsx` | A5 «Voz a partir de un audio» (`/admin/voz-desde-audio`): conexión con Colab, subir audio o video con forma de onda y tramo, avance de subida y de proceso, voces (escuchar, borrar), generar guion con semilla y velocidad, WAV y JSON, y **«Enviar a voces del experimento»** (D-16 fase 2). Audios como blob (CSP `media-src blob:`) | D-15 ✅ |

## `datos/audios`

| Ruta | Qué contiene | Tarea |
| --- | --- | --- |
| `certificados/*.mp3` | Las 6 voces certificadas. **Se versionan** porque viajan dentro de la imagen de Render | T2-04 ✅ · hay que regenerarlas con el guion definitivo |
| `certificados/certificacion.json` | F0, duración, intensidad y SHA-256 de cada MP3 (la API lo verifica al arrancar) | T2-04 ✅ |
| `crudos/*.wav` | Salida de Azure sin normalizar. **No se versionan** | T2-03 |
| `crudos/sintesis.json` | Registro de la síntesis: voz, SSML aplicado, intentos y F0 medido | T2-03 ✅ |

## `tools/`

| Archivo | Qué hace | Tarea |
| --- | --- | --- |
| `audio-pipeline/sintetizar.py` | `voces` y `generar`: SSML con `<prosody pitch rate>` para Azure, mide el F0 con Praat y recalibra hasta ±5 Hz | T2-03 ✅ · offline (A3 descartada) |
| `audio-pipeline/certificar.py` | Normaliza a 70 dB, convierte a MP3 de 128 kbps, mide sobre el MP3 final, comprueba duraciones (±1 s) y escribe las huellas | T2-04 ✅ |
| `audio-pipeline/procesar.py` | Lo ejecuta la API en Render (A2–A4): `analizar` y `certificar` una pista (cualquier formato → WAV, PSOLA opcional al F0 objetivo, 70 dB, MP3, medición del MP3 final, SHA-256). Responde una línea JSON | D-16 ✅ |
| `audio-pipeline/requirements-servidor.txt` | Dependencias de `procesar.py` en la imagen de Render (Parselmouth, imageio-ffmpeg, numpy) | D-16 ✅ |
| `audio-pipeline/config.json` | Voces es-EC, velocidad por voz (−7 % / +7 %), tolerancias y las 6 celdas con su F0 objetivo | T2-03, T2-04 ✅ |
| `audio-pipeline/guion.txt` | Guion definitivo de 97 palabras, sin marcas de género | D-05 ✅ |
| `audio-pipeline/requirements.txt` | requests, praat-parselmouth, imageio-ffmpeg, pytest (versiones fijas) | T2-03 ✅ |
| `audio-pipeline/tests/` | 18 pruebas con Azure simulado y Praat real | T2-03, T2-04 ✅ |
| `audio-pipeline/README.md` | Cómo usar el pipeline | T2-03 ✅ |
| `revision/prueba-asignador.ps1` | N sesiones simultáneas, balance de cuotas, descarga del audio de la pista 1 y un evento de telemetría | T2-06, T2-07, T2-10 ✅ |
| `revision/limpiar-pruebas.sql` | Borra las sesiones de prueba (`prueba-rev-tec-03`, `ci`) | T2-06 ✅ |
| `revision/resultados.sql` | Resultados en formato largo (participante × voz): PETS-ER, PETS-UT, total, Calidez, chequeos, ranking y covariables; solo voces verificadas | T2-08 ✅ |
| `revision/telemetria.sql` | Consultas de telemetría: resumen por sesión, pistas no válidas y línea de tiempo | T2-10 ✅ |
| `verificar.ps1` | Reemplaza a la CI antes de cada push:<br>1. secretos;<br>2. `dotnet test`;<br>3. lint y compilación de la PWA;<br>4. `pytest`.<br>T2-35: sin Docker Compose ni imagen (sin pruebas locales, D-18) | D-14 ✅ · T2-35 |
| `carga/carga.mjs` | Prueba de carga (Node 22): N participantes en paralelo con el flujo completo; p50, p95 y errores por endpoint. Solo contra la rama `desarrollo` de Neon | T2-21 ✅ |
| `analisis/analisis.py`, `analisis/datos_sinteticos.py`, `analisis/requirements.txt` | T1-18 · D-23: informe del CSV (exclusiones, α/ω, chequeos, ANOVA de medidas repetidas 2 × 3, modelo mixto, orden, ranking) y generador de datos sintéticos para ensayar | D-23 ✅ |

## `Modulo_Extraccion/` · Voice Studio, clonación de voz (D-15, Tarjeta 3)

Servicio independiente en Python (FastAPI :8000). Makoto lo llamará desde el servidor en la pantalla A5.

| Archivo | Qué hace | Estado |
| --- | --- | --- |
| `main.py` | API:<br>· extracción de voz (ffmpeg → Demucs → limpieza y normalización);<br>· síntesis con XTTS-v2 con semilla y velocidad;<br>· trabajos con avance y tiempo restante, guardados en `data/jobs`;<br>· metadatos con origen, SHA-256 y tramo usado;<br>· tramo de muestra elegible (`start`, `duration` 5–90 s);<br>· precarga del modelo al arrancar (`PRELOAD_MODEL`).<br>Clave solo en `X-API-Key`; ids validados | ✅ base corregida · faltan optimizaciones |
| `requirements.txt` | Versiones fijas (fastapi, coqui-tts 0.28, demucs 4.1, torch 2.8 CPU…) | ✅ |
| `README.md` | Instalación, variables, API, correcciones D-15, pruebas y problemas frecuentes | ✅ |
| `REQUISITOS.txt` | Notas originales del módulo (las vigentes están en `README.md`) | 🧊 |
| `VoiceStudioClient.cs` | Cliente C# de referencia (semilla, velocidad, origen, tramo, metadatos). Makoto no lo usa: el puente `VoiceStudioController` reenvía las respuestas tal cual | 🧊 referencia |
| `tests/test_api.py` | 14 pruebas sin modelos: clave, ids inválidos, formatos, consentimiento, metadatos, reinicio, semilla, velocidad y tramo de muestra | ✅ |
| `colab/VoiceStudio_API.ipynb` | Colab con la API y un túnel temporal para el panel de Makoto (A5) o la web-app: instalación con versiones fijas y reinicio automático, clave, arranque con prueba local, registro y apagado. Solo sesiones cortas | ✅ |
| `data/` | Voces (`voices/{id}/sample.wav`, `meta.json`), audios generados (`out/`) y trabajos (`jobs/`). **No se versiona** | — |
| `venv/` | Entorno virtual local. **No se versiona**; conviene volver a crearlo (el copiado apunta a OneDrive) | — |

## `docs/`

| Archivo | Qué contiene |
| --- | --- |
| `README.md` | Índice de la documentación |
| `MAPA_DEL_PROYECTO.md` | Este archivo |
| `ARQUITECTURA.md` | Arquitectura en una página: piezas, flujo, certificación, dónde vive cada cosa y cómo se trabaja | T2-36 ✅ |
| `API.md` | Contrato REST completo (participante, login, panel, voces, Voice Studio, salud) | T2-36 ✅ |
| `GUIA_DESPLIEGUE.md` | Guía de despliegue v0: Neon, Render, comprobaciones, publicar cambios, respaldo y errores comunes | T1-16 ✅ |
| `MANUAL_USUARIO.md` | Manual de usuario v0: pasos del participante, panel por rol (Investigador y Admin) y preparación de cada sesión | T1-15 ✅ |
| `PROTOCOLO_PILOTO.md` | Protocolo del piloto (5–10 estudiantes): objetivo, ética D-07, guion, entrevista, hoja de observación, manejo de datos y análisis | T1-17 ✅ |
| `VERIFICACIONES.md` | Listas de comprobación de cada revisión (movidas del README) y la de la consolidación | T2-36 ✅ |
| `decisiones.md` | Decisiones D-01 a D-18 (intra-sujeto, instrumentos, ética, hosting, herramienta automática recortada, sin pruebas locales…), con el escenario y el guion |
| `instrumentos.md` | PETS (10 ítems, de 0 a 100), Calidez (4 ítems, de 1 a 7), chequeos de manipulación y covariables: especificación de T2-08 |
| `revisiones/REV-TEC-03.md` | Guion y evidencia de la revisión del Asignador (T2-06) |
| `revisiones/REV-TEC-05.md` | Guion y evidencia de la revisión de Telemetría (T2-10 y T2-11) |
| `pruebas/T2-19-moviles.md` | Matriz de compatibilidad del reproductor en celulares y navegadores |
| `Planificacion_Scrum_Makoto_Tutores-v6.xlsx` | Planificación Scrum (en su copia local) |
| `Planificacion_Scrum_Makoto_Tutores-v7.xlsx` | Replanificación del 02/12: hoja «Sprint 3b · Consolidación» (trabajo agregado T2-26 a T2-31 con evidencia y sprint T2-32 a T2-36), estados reales en «Tutor 2», riesgos R-19 y R-20 y control de cambios v7. Hitos sin cambios |

Diseño de interfaces: Figma «Makoto · Interfaces», https://www.figma.com/design/BnRPGTBOFFFJMNFhBsl04p (P1–P6 del participante, A0–A5 del administrador).

## Qué cambiará en las próximas tareas

| Tarea | Archivos que se tocarán |
| --- | --- |
| T2-09 · regresión E2E en Render | Evidencia en `docs/pruebas/` |
| T2-21 · carga y respaldos | `tools/revision/prueba-asignador.ps1` contra Render; rama de respaldo en Neon |
| T2-13 · congelamiento | Tag `demo-50` |
| Backlog posterior al 50 % (BL-01 a BL-04) | A5 con ElevenLabs o Gemini, motor ElevenLabs + PSOLA, avatar neutro, interacción guiada (ver la planificación v7) |
