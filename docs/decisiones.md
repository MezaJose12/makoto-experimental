# Decisiones del proyecto (Iteración 0 y posteriores)

Estado al 06/12/2026 (D-16 recortada y D-18 agregadas en la consolidación del Sprint 3b; D-19 y D-20 planificadas el 08/12 para el Sprint 5; D-21 a D-23 hechas el 08/12). La versión del 25/11 está en el historial de Git. Cada decisión indica qué se eligió, por qué y dónde se aplica en el código.

Interfaces: Figma «Makoto · Interfaces» (https://www.figma.com/design/BnRPGTBOFFFJMNFhBsl04p). Contiene las pantallas P1–P6 del participante y A0–A5 del administrador.

| ID | Decisión | Elección | Dónde se aplica |
| --- | --- | --- | --- |
| D-01 | Alcance del «chatbot» | Un turno: el estudiante lee un mensaje fijo de estrés académico y escucha la respuesta en **todas las voces activas**, una tras otra. Diálogo y chat abierto quedan como trabajo futuro | `estimulo.js`, pantallas P2–P4 |
| D-02 | Diseño estadístico | **Cambia a intra-sujeto (25/11):** cada participante escucha todas las voces activas en orden contrabalanceado (cuadrado latino) y las evalúa. Análisis: ANOVA de medidas repetidas 2×3 o modelo lineal mixto (participante como efecto aleatorio), con el orden como covariable. Requiere menos participantes que el diseño entre sujetos. La Metodología debe reemplazar «ANOVA factorial entre sujetos» | El Asignador pasa a asignar un **orden** de voces, no una celda |
| D-03 | F0 por celda | F 175/210/255 Hz · M 100/118/138 Hz, ±5 Hz, fuera de 145–165 Hz. Cambia respecto a los valores de partida del plan (F 175/205/235 · M 105/122/138) para separar más los niveles | `tools/audio-pipeline/config.json`, `CatalogoCondiciones.cs` |
| D-04 | Voces de síntesis | Azure Speech, es-EC-AndreaNeural y es-EC-LuisNeural, velocidad −7 % / +7 % para igualar duración. Solo en el proceso de síntesis previo, nunca en ejecución | `tools/audio-pipeline` |
| D-05 | Escenario y guion | Un escenario (exámenes y proyecto en la misma semana) y un guion de 97 palabras (≈ 39 s), sin marcas de género (ver abajo) | `guion.txt`, `estimulo.js` |
| D-06 | Instrumentos | PETS (principal) y Calidez **después de cada voz**, más chequeos de manipulación y un comentario por voz. Al final: ranking de las voces, observaciones generales y covariables | [instrumentos.md](instrumentos.md) · pantallas P4–P5 |
| D-07 | Ética y datos | Proyecto académico sin comité de ética. Consentimiento informado obligatorio: participación anónima y voluntaria, solo 18+, uso exclusivamente estadístico, sin divulgación individual, recursos de apoyo | `consentimiento.js` (versión `v1`) |
| D-08 | Aleatorización | Celda menos ocupada (completadas **+ reservas activas**), empates al azar, reserva de 30 min, transacción con candado. Equivale a bloques permutados de 6. Se cuentan las reservas activas porque, si solo contaran las completadas, las sesiones simultáneas caerían todas en la misma celda | `AsignadorCondiciones` |
| D-09 | Seguridad | HTTPS de Render, HSTS, CSP, límite de intentos del panel, PWA sin caché de API ni audio. Login del panel con ASP.NET Core Identity + JWT (D-17) | `Program.cs`, `vite.config.js` |
| D-10 / D-11 / D-12 | Roles, tablero y acuerdos con tutores | Organización del equipo; ver la planificación | Excel de planificación |
| D-13 | Hosting | Render (un servicio Docker con API y PWA) + Neon (rama producción, AWS us-east-2). **La generación de pistas también corre en el servidor:** Python, Praat y ffmpeg dentro de la imagen, y los audios guardados en Neon, porque el disco de Render gratis se borra en cada despliegue | `render.yaml`, `Dockerfile.render` |
| D-14 | Integración continua | **GitHub Actions deshabilitado** (cuenta universitaria). Se reemplaza por `tools/verificar.ps1` antes de cada push y por el hook `.githooks/pre-commit` contra secretos. Render despliega solo manualmente | `tools/verificar.ps1`, `render.yaml` |
| D-15 | Voz a partir de un audio (clonación) | **Hecho (01/12):** Voice Studio (XTTS-v2 + Demucs) en Colab, usado desde la pantalla A5 a través de Makoto. Desde el 02/12, «Enviar a voces del experimento» la lleva a A4 para medirla y certificarla. Antes faltaba que la pista generada se certifique y entre al test (A2) | `Modulo_Extraccion/`, `VoiceStudioController` |
| D-16 | Herramienta experimental automática | **Hecho y recortado (02/12):** A2 con voces dinámicas, audios en Neon y certificación con Praat en el servidor (`procesar.py`), con confirmación si ya hay participantes; A4 con PSOLA; A5 → A2. **A3 (generar voces con Azure desde el panel) se descartó**: las 6 voces ya están certificadas y la generación queda como pipeline offline (`tools/audio-pipeline`); lo que garantiza la validez de los estímulos es la certificación, que se conserva. El código de A3 quedó en un `git stash` del 02/12. Intención original: un panel que hiciera todo sin scripts (guion, voces, F0, velocidad, síntesis, calibración y certificación) | Pantallas A0, A1, A2, A4, A5; `Controllers/VocesController.cs`, `Services/Audios/`, `tools/audio-pipeline/procesar.py` |
| D-17 | Cuentas y acceso (02/12) | **Panel:** ASP.NET Core Identity solo núcleo (sin páginas Razor de *Areas/Identity* ni cookies): usuarios, roles «Admin» e «Investigador» (solo lectura, p. ej. el tutor), hash PBKDF2-HMAC-SHA512, bloqueo de 1 min tras 5 fallos, sello de seguridad para revocar sesiones y registro de accesos. La PWA conserva su pantalla A0 y recibe un JWT de 2 h, como pide T2-20. Sin registro público: las cuentas las crea un Admin. **Participantes:** sin cuenta ni correo; perfil anónimo al inicio (edad, sexo, carrera, semestre…), para respetar D-07 | `AuthController`, `UsuariosController`, `CuentaView` |
| D-18 | Cómo se prueba (03/12) | **Sin pruebas locales.** En el PC solo se compila (`tools/verificar.ps1`: secretos, `dotnet test`, lint y build de la PWA, pytest); todo se prueba directamente en Render (rama `desarrollo` de Neon cuando hace falta). Se retiran Docker Compose, el Dockerfile local y la web-app de Voice Studio (T2-35), y las migraciones se compactan en una sola `ModeloInicial` (T2-34, 06/12; Neon solo tenía datos de prueba) | `tools/verificar.ps1`, `docs/ARQUITECTURA.md`, `Migrations/` |
| D-19 | Voces con IA (08/12, Sprint 5) | **Planificada (14–16/12):** ElevenLabs y Gemini (Google AI Studio) generan voces desde el servidor, con las claves solo en Render (`ElevenLabs__ApiKey`, `GoogleAI__ApiKey`). Toda voz generada pasa por la certificación Praat de A4 antes de poder activarse en A2, y su origen se exporta en el CSV | Planificación v7, hoja «Sprint 5» (T2-37 a T2-41) |
| D-20 | Asistente guía (08/12, Sprint 5) | **Planificada (17–19/12):** introducción oral e indicaciones dentro del formulario con un avatar animado. Voz y avatar configurables por el autor, con una voz predeterminada (generada con ElevenLabs, Gemini u otra). No se mide su influencia: es igual para todos los participantes de un estudio, nunca suena durante los estímulos ni lee ítems, se exporta en el CSV y se declara como limitación | Planificación v7, hoja «Sprint 5» (T2-42 a T2-46) |
| D-21 | Diseño, accesibilidad y UX (08/12) | **Hecho:** sistema de diseño propio en `index.css` (tokens AA en claro y oscuro, tipografía del sistema porque la CSP no admite fuentes externas, foco visible, objetivos de 44 px). Heurísticas aplicadas: etapas del estudio siempre visibles, título de pestaña y foco por pantalla, vuelta arriba al cambiar de voz, pendientes marcadas solo tras intentar enviar (color + texto «Sin responder») con salto a la primera, barra de acciones fija, deslizador sin pulgar hasta responder (evita anclar en 50), subtítulo neutro en la cabecera. Verificado con axe-core (WCAG 2.2 AA) en 375 y 1280 px, claro y oscuro: 0 violaciones | `frontend/makoto-pwa/src` |
| D-22 | Operación del estudio (08/12) | **Hecho:** (1) **sesiones de prueba**: quien entra con el código de prueba ve «Sesión de prueba» y su sesión (`EsPrueba`) no ocupa filas del cuadrado latino ni cuenta en el Dashboard o el CSV principal (se descarga aparte); reemplaza vaciar Neon para la demo y el piloto. (2) **Ajustes del estudio** en el panel (código del estudio, código de prueba y meta) con enlace y QR, en la tabla `ajustes` y en memoria; si nunca se guardaron, valen los de Render. (3) **Borradores** de los cuestionarios en `sessionStorage`: recargar no borra respuestas. (4) **Salir del estudio** con confirmación (`POST /abandonar`) y pantalla clara si la sesión expiró | `AjustesEstudio.cs`, `EstudioController.cs`, `EstudioView.jsx`, `borrador.js` |
| D-23 | Panel y análisis (08/12) | **Hecho:** navegación del panel en pestañas (Dashboard · Voces · Estudio · Cuenta), tablas de Voces y Usuarios como tarjetas en celular, detalle de cada sesión (línea de tiempo de la telemetría) desde el Dashboard, y `tools/analisis/analisis.py`: lee el CSV y genera un informe con exclusiones, α y ω, chequeos de manipulación, ANOVA de medidas repetidas 2 × 3 con η²p y modelo mixto (posición y PSS-4 como covariables). Probado con datos sintéticos (`datos_sinteticos.py`), que nunca se reportan | `DetalleSesion.jsx`, `PanelAdmin.jsx`, `tools/analisis/` |

## D-05 · Estímulo

**Mensaje del estudiante (en pantalla):**

> Tengo varios exámenes esta semana y un proyecto que todavía no termino. Siento que no me alcanza el tiempo y ya no sé por dónde empezar.

**Respuesta del asistente (audio, igual en las 6 voces):**

> Gracias por contarme lo que estás viviendo. Tener varios exámenes y un proyecto pendiente en la misma semana es mucha carga, y es normal sentir que el tiempo no alcanza. Que te sientas así no significa que no puedas lograrlo; muestra que te importa hacerlo bien. Si te parece, empecemos por algo pequeño: respira con calma un momento y elige una sola tarea para avanzar hoy, aunque sea media hora. Paso a paso, la carga se vuelve más manejable. Y recuerda que no estás sin apoyo: en Bienestar Estudiantil de tu universidad hay personas dispuestas a escucharte.

Criterios del guion:
- **Componentes de una respuesta empática:**
  - gratitud por compartir;
  - reflejo del contenido (exámenes y proyecto, falta de tiempo);
  - validación y normalización («es normal sentir…»);
  - reencuadre («muestra que te importa hacerlo bien»);
  - un paso concreto y pequeño;
  - esperanza;
  - derivación a un recurso humano (Bienestar Estudiantil).
- **Sin marcas de género.** El asistente no usa adjetivos sobre sí mismo, y al estudiante no se le dice «solo/sola» ni «cansado/a». Así, la única diferencia entre condiciones es la voz.
- **Seguridad.** No da consejos clínicos ni diagnósticos, y termina derivando a un recurso humano.
- **Duración.** 97 palabras, unos 39 s con las velocidades de D-04, dentro del rango de 35–45 s.

Cada cambio del guion exige volver a sintetizar y certificar los 6 audios (pipeline offline) y subirlos desde A2. Ver la sección «Audios» del README.
