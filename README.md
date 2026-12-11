# Makoto · plataforma experimental

Aplicación para evaluar cómo el género y la frecuencia fundamental (F0) de la voz de un chatbot de apoyo emocional influyen en la empatía que perciben estudiantes universitarios. Diseño 2 (género) × 3 (F0) **intra-sujeto**: cada participante escucha las 6 voces en orden contrabalanceado. Universidad de las Fuerzas Armadas ESPE · Ingeniería en TIC.

> **Estado (06/12/2026 · Sprint 3b de consolidación).** Desplegado en Render + Neon: flujo completo del participante (bienvenida, perfil anónimo con PSS-4, 6 voces con test por voz, comparación final), telemetría, panel con Identity (Admin e Investigador), Dashboard con CSV, voces dinámicas con certificación Praat en el servidor (A2, A4) y clonación opcional con Voice Studio (A5). Desde el 03/12 no hay pruebas locales: se compila en el PC y se prueba en Render (D-18). Planificación vigente: `docs/Planificacion_Scrum_Makoto_Tutores-v7.xlsx`.

## Documentación

| Documento | Para qué |
| --- | --- |
| [docs/ARQUITECTURA.md](docs/ARQUITECTURA.md) | **Empiece aquí.** Piezas, flujo de datos y dónde vive cada cosa, en una página |
| [docs/GUIA_DESPLIEGUE.md](docs/GUIA_DESPLIEGUE.md) | Despliegue desde cero, paso a paso, y operación durante la recolección |
| [docs/MANUAL_USUARIO.md](docs/MANUAL_USUARIO.md) | Uso de Makoto para participantes, investigadores y administrador |
| [docs/PROTOCOLO_PILOTO.md](docs/PROTOCOLO_PILOTO.md) | Cómo se hace el piloto con estudiantes y qué se analiza |
| [docs/API.md](docs/API.md) | Contrato REST completo |
| [docs/MAPA_DEL_PROYECTO.md](docs/MAPA_DEL_PROYECTO.md) | Cada archivo: qué hace, a qué tarea pertenece y su estado |
| [docs/decisiones.md](docs/decisiones.md) | Decisiones D-01 a D-18 |
| [docs/instrumentos.md](docs/instrumentos.md) | PETS, Calidez, intención de uso, chequeos, PSS-4 y criterios de exclusión |
| [docs/VERIFICACIONES.md](docs/VERIFICACIONES.md) | Listas de comprobación de cada revisión técnica |
| Figma | https://www.figma.com/design/BnRPGTBOFFFJMNFhBsl04p (participante P1–P6, panel A0–A5) |

## Estructura

```text
makoto-experimental/
├── Makoto.slnx · global.json   # Solución .NET 10
├── Dockerfile.render           # Imagen de Render: PWA + API + Python/Praat
├── render.yaml                 # Blueprint de Render (sin secretos)
├── .env.example                # Nombres de las variables de Render (sin valores reales)
├── backend/
│   ├── Makoto.Api/             # API ASP.NET Core 10 (Controllers, Services, Data, Models, Migrations…)
│   └── Makoto.Tests/           # Pruebas xUnit (no necesitan base de datos)
├── frontend/makoto-pwa/        # React 19 PWA: experimento y panel
├── datos/audios/certificados/  # Los 6 MP3 certificados (se importan a Neon en el primer arranque)
├── tools/audio-pipeline/       # Pipeline offline (Azure + Praat) y procesar.py (lo usa la API en Render)
├── tools/revision/             # Consultas SQL de resultados y telemetría, prueba de concurrencia, limpieza
├── tools/verificar.ps1         # Verificación antes de cada push (reemplaza a GitHub Actions, D-14)
├── Modulo_Extraccion/          # Voice Studio: clonación de voz con XTTS-v2 en Colab (A5, opcional)
├── .githooks/pre-commit        # Bloquea commits con .env o contraseñas
└── docs/                       # Arquitectura, API, mapa, decisiones, instrumentos, verificaciones, planificación
```

## Cómo se trabaja (D-18)

**Requisitos en el PC:** .NET SDK 10 con `dotnet-ef` (`dotnet tool install --global dotnet-ef --version 10.0.15`), Node.js 22, Git. Python 3.12 solo para las pruebas del pipeline de audio (opcional).

```powershell
git config core.hooksPath .githooks                           # una vez por clon: control de secretos
powershell -ExecutionPolicy Bypass -File tools\verificar.ps1  # antes de cada push
git add -A ; git commit -m "feat(T2-XX): …" ; git push
# Render → servicio → Manual Deploy → Deploy latest commit
```

`verificar.ps1` revisa: 1) secretos en los archivos versionados; 2) `dotnet test`; 3) lint y build de la PWA; 4) `pytest` del pipeline (si existe `tools/audio-pipeline/.venv`). Termina con «Todo en verde» o «NO suba ni despliegue». Guarde su salida como evidencia de cada revisión técnica.

**Sin pruebas locales:** no se levanta la API ni la base en el PC. Todo se prueba en Render; para pruebas que ensucian datos, use la rama `desarrollo` de Neon. Render no despliega solo (`autoDeployTrigger: off`): así un push con errores nunca llega a la URL de los participantes.

## Despliegue en Render

Un solo servicio web (Docker) sirve la PWA y la API desde el mismo dominio HTTPS, contra la rama `producción` de Neon. Ver el diagrama en [docs/ARQUITECTURA.md](docs/ARQUITECTURA.md).

**Variables obligatorias** (Render → Environment; nunca en Git):

| Variable | Valor |
| --- | --- |
| `DATABASE_URL` | Neon → rama producción → Connect → *Pooled connection* → URI |
| `Jwt__Clave` | La genera Render (mínimo 32 caracteres) |
| `Admin__ContrasenaInicial` | Contraseña del usuario `admin` del panel (mínimo 12) |
| `Estudio__CodigoAcceso` | Código del enlace o QR de los participantes |
| `Estudio__MetaParticipantes` | Meta del Dashboard, p. ej. `36` (múltiplo de 6) |
| `VoiceStudio__ApiKey` | Solo si se usa A5; igual a `API_KEY` del cuaderno de Colab |

**Primer despliegue** (o un servicio nuevo): dashboard.render.com → New + → Blueprint → repositorio `MezaJose12/makoto-experimental`, rama `main`, `render.yaml` → complete las variables → Deploy Blueprint (5–10 min). El log debe mostrar la migración aplicada, «Audios importados a la base de datos: 6 de 6» y «Administrador «admin» creado».

**Comprobación rápida:** `/health` → `Healthy`; `/health/ready` → `postgresql` y `audios` en `Healthy`; `/openapi/v1.json` → `404`; `/?codigo=<código>` → bienvenida.

**Enlace para participantes:** `https://makoto-experimental.onrender.com/?codigo=<Estudio__CodigoAcceso>`. Sin el código la API responde `403`. El plan gratuito duerme el servicio tras 15 min: ábralo junto con `/health/ready` unos minutos antes de cada sesión.

## Base de datos y migraciones

Las tablas se crean al arrancar con `MigrateAsync()`. Desde T2-34 (06/12) hay **una sola migración inicial** (`ModeloInicial`) que refleja el modelo completo. Para un cambio de modelo:

```powershell
dotnet ef migrations add <NombreDelCambio> --project backend/Makoto.Api   # desde la raíz; revísela y súbala
```

Tablas (snake_case): `condiciones_vocales`, `audios_voz`, `sesiones_experimentales`, `datos_participante`, `evaluaciones`, `instrumento_items`, `respuestas_item`, `eventos_telemetria`, `ajustes`, `accesos_admin` e `identity_*`. Las 6 voces y los ítems de los instrumentos se siembran en la migración.

**Recrear una rama de Neon desde cero** (solo si no tiene datos reales del estudio):
1. Neon → Branches → la rama → **Create branch** a partir de ella, con nombre `respaldo-AAAA-MM-DD` (copia completa, por si acaso).
2. En el SQL Editor de la rama original: `SELECT COUNT(*) FROM sesiones_experimentales;` para confirmar que solo hay pruebas, y luego `DROP SCHEMA public CASCADE; CREATE SCHEMA public;`
3. Render → Manual Deploy. Al arrancar se crean las tablas, se siembran las voces e ítems, se importan los 6 MP3 y se crea `admin`.
4. Vuelva a crear las cuentas del panel (p. ej. `tutor`, Investigador) y, si usa A5, pegue otra vez la URL de Colab.

**Respaldo antes de cambios riesgosos y durante la recolección:** CSV desde el Dashboard y una rama de Neon creada desde `producción` (paso 1).

## Seguridad de claves y accesos

| Qué | Dónde vive | Nunca en |
| --- | --- | --- |
| URI de Neon | Render → Environment | Git, `appsettings*.json`, `render.yaml`, capturas |
| `Jwt__Clave` | Render (generada) | PWA, código, Git |
| Contraseñas del panel | Render (`Admin__ContrasenaInicial`); en la base solo el hash de Identity | PWA, código, Git, capturas |
| Código del estudio | Render y el enlace o QR del laboratorio | Código de la PWA |
| Clave de Voice Studio | Render (`VoiceStudio__ApiKey`) y la celda 4 de Colab | PWA, Git |

- **Git:** `.gitignore` ignora `.env*` salvo `.env.example` (solo nombres); el hook `pre-commit` rechaza `.env`, certificados y URIs con contraseña.
- **Imagen:** `.dockerignore` deja fuera `.env`, `.git`, `docs/` y casi todo `tools/`; los secretos llegan como variables en tiempo de ejecución.
- **PWA:** todo lo `VITE_` es público; la PWA no lleva claves.
- **API en producción:** OpenAPI oculto, errores sin detalles internos, HSTS y cabeceras (CSP, `nosniff`, `X-Frame-Options: DENY`), límites por IP en el panel y el login, SSL obligatorio con Neon.

**Si una clave llega a GitHub:** cámbiela de inmediato (Neon → Branches → la rama → Roles → `neondb_owner` → *Reset password*, en cada rama que la comparta), actualícela en Render y quítela del archivo. Buscar secretos en el historial:

```powershell
git log -p --all | Select-String -Pattern "npg_|neon\.tech|ContrasenaInicial=|PASSWORD=" | Select-Object -First 20
```

## Panel del administrador (`/admin`)

**Login (A0 · T2-20).** ASP.NET Core Identity (solo núcleo) + JWT de 2 h. Roles: `Admin` (todo) e `Investigador` (solo lectura: Dashboard, cuotas, telemetría, CSV, ver voces). Bloqueo de 1 min tras 5 fallos; «Cerrar sesión» o cambiar la contraseña revoca los tokens. Registro de accesos y cuentas en *Cuenta y accesos*. No hay registro público: solo un Admin crea cuentas.

¿Olvidó la contraseña? Ponga la nueva en `Admin__ContrasenaInicial`, agregue `Admin__RestablecerContrasena=true`, despliegue, entre y vuelva a ponerla en `false`.

**Dashboard (A1 · T2-12).** Indicadores (participantes completos y meta, sesiones en curso, voces activas y certificadas), «Descargar resultados (CSV)», 3 tarjetas de acción, cuotas por voz, contrabalanceo voz × posición y sesiones recientes; se actualiza cada 30 s. No muestra puntajes de PETS: el equipo no ve resultados parciales mientras se recogen datos.

**Voces del experimento (A2 · Tarjeta 1 · D-16).** Subir pistas (MP3, WAV, M4A, OGG, WEBM, FLAC; ≤ 50 MB y 180 s): el servidor las mide con Praat (`procesar.py`), las iguala a 70 dB, las pasa a MP3 de 128 kbps y las certifica (F0 a ±5 Hz del objetivo si se indicó, fuera de 145–165 Hz, sin saturar). Quedan **inactivas**. Activar y ordenar con el interruptor y ↑ ↓ → «Guardar voces activas»:
- solo voces certificadas, y duraciones de las activas a ±1 s;
- el orden de la lista es la fila 1 del cuadrado latino; «Voz 1…n» es la posición de cada activa;
- **con sesiones existentes, cambiar el conjunto pide confirmar**: cada sesión conserva sus voces y su orden, el balance empieza de nuevo y en el análisis hay que separar los conjuntos;
- solo se eliminan voces inactivas que nadie escuchó.

**Voces personalizadas (A4 · Tarjeta 2).** Subir una grabación del guion → «Analizar con Praat» (F0, duración, intensidad y diferencia con las activas, sin guardar) → F0 objetivo opcional (mantener, el de una celda u otro): el servidor lo alcanza con **PSOLA** de Praat conservando la entonación y la duración → «Certificar y agregar».

**Voz a partir de un audio (A5 · Tarjeta 3 · D-15, opcional).** El panel habla con Voice Studio (XTTS-v2 en Colab) a través de Makoto; la clave queda en el servidor.
1. Render: `VoiceStudio__ApiKey`.
2. Colab: `Modulo_Extraccion/colab/VoiceStudio_API.ipynb`, celda 4 con la misma clave, celdas 1 a 5.
3. Panel A5: pegar la URL `https://….trycloudflare.com` → «Guardar y probar» (cambia cada vez que se ejecuta la celda 5).
4. Subir audio o video y elegir el tramo → extraer la voz → generar el guion → «Enviar a voces del experimento» (va a A4 para medirla y certificarla). Detalle: [Modulo_Extraccion/README.md](Modulo_Extraccion/README.md).

## Flujo del participante

1. `/?codigo=…` → **bienvenida** → «Participar» → `/estudio?codigo=…` → **consentimiento** (`v3`).
2. **Perfil anónimo** (edad, sexo, carrera y semestre opcionales, experiencia con asistentes de voz) y **PSS-4**. Sin perfil no se entrega audio.
3. Por cada voz, en el orden de su fila del **cuadrado latino de Williams** (cada voz igual de veces en cada posición y cada par seguido el mismo número de veces):
   - **reproductor bloqueado**: sin controles nativos, sin adelantar ni cambiar la velocidad (el servidor tampoco entrega la voz siguiente antes de tiempo);
   - el servidor verifica la escucha con su propio reloj (telemetría `PistaVerificada`);
   - **test de esa voz**: PETS (10 ítems de 0 a 100 en orden aleatorio), Calidez (4), intención de uso (2), género y tono percibidos, naturalidad y «¿escuchaste completo?». En la voz del medio, el **control de atención**.
4. **Comparación final**: ranking de las voces, pregunta abierta y observaciones → código `MK-…` y recurso de Bienestar Estudiantil.

Si recarga la página, retoma donde estaba. La telemetría registra inicio (con latencia), pausas, cortes de red, intentos bloqueados y cambios de pestaña; se consulta en el panel o con `tools/revision/telemetria.sql`. Ítems y criterios de exclusión: [docs/instrumentos.md](docs/instrumentos.md).

## Resultados (CSV)

`GET /api/admin/exportar.csv` (botón del Dashboard; Admin e Investigador). Formato largo: **una fila por participante y voz**, solo sesiones completas.

| Grupo | Columnas |
| --- | --- |
| Sesión | `participante` (`MK-…`), `fecha` (solo el día), `consentimiento`, `fila_cuadrado`, `posicion` |
| Voz | `voz`, `genero_voz`, `nivel_f0`, `f0_medido_hz` |
| Puntajes | `pets_er`, `pets_ut`, `pets_total` (0,6·ER + 0,4·UT), `calidez`, `intencion` |
| Ítems | `pets_e1`…`pets_u4`, `cal_1`…`cal_4`, `int_1`, `int_2`, `atn_1` |
| Chequeos | `genero_percibido`, `tono`, `naturalidad`, `escucha_completa`, `pista_verificada`, `puesto_ranking`, `comentario` |
| Perfil | `edad`, `sexo`, `carrera`, `semestre`, `experiencia_voz`, `pss_1`…`pss_4`, `pss_total`, `congruencia_genero` |
| Exclusión y final | `atencion_valor`, `atencion_ok`, `pregunta_abierta`, `observaciones`, `duracion_min` |

- **Análisis principal:** filtre `pista_verificada = 1`, `escucha_completa = 1` y `atencion_ok = 1`, e informe cuántas filas quedaron fuera. Diseño intra-sujeto: ANOVA de medidas repetidas 2 × 3 o modelo mixto con el participante como efecto aleatorio.
- **Anonimizado** (sin id interno, IP ni hora exacta) y **protegido contra fórmulas** (apóstrofo delante de `= + - @`).
- **Formato:** UTF-8 con BOM, separador `,` y punto decimal. En Excel en español: Datos → Desde texto/CSV → delimitador «Coma» (no con doble clic).

## Audios: generación offline y certificación

Los 6 estímulos se generaron **una vez, fuera de línea**, con `tools/audio-pipeline` (Azure AI Speech con es-EC-AndreaNeural y es-EC-LuisNeural; F0 fijado con `<prosody pitch>` y recalibrado con Praat hasta ±5 Hz; velocidad −7 % y +7 % para igualar duraciones) y se certificaron con `certificar.py` (70 dB, ±1 s, SHA-256). El panel ya no genera voces con Azure (A3 se descartó el 02/12, D-16): solo **certifica** pistas nuevas con el mismo método (A2, A4).

```bat
cd tools\audio-pipeline
python -m venv .venv
.venv\Scripts\activate
pip install -r requirements.txt
set AZURE_SPEECH_KEY=su_clave
set AZURE_SPEECH_REGION=su_region
python sintetizar.py generar
python certificar.py
```

(En `cmd`, sin espacios ni comillas alrededor del `=`.) Tras regenerar, suba la pista nueva desde A2: los MP3 del repositorio solo se importan en el primer arranque de una base vacía.

| Celda | Objetivo | F0 medido | Duración |
| --- | --- | --- | --- |
| F_GRAVE | 175 Hz | 173,13 Hz | 34,63 s |
| F_NEUTRA | 210 Hz | 207,89 Hz | 34,63 s |
| F_AGUDA | 255 Hz | 253,46 Hz | 34,65 s |
| M_GRAVE | 100 Hz | 101,53 Hz | 34,80 s |
| M_NEUTRA | 118 Hz | 116,71 Hz | 34,82 s |
| M_AGUDA | 138 Hz | 137,52 Hz | 34,82 s |

Ningún F0 cae en la banda ambigua de 145–165 Hz.

## Generar voces con IA (D-19 · Tarjeta 2)

Panel → Dashboard → **«Generar voz con IA»** (`/admin/generar-voz`, solo Admin):

1. **Claves (una vez):** Render → Environment → `ElevenLabs__ApiKey` (elevenlabs.io → Developers → API Keys, con permiso de *Text to Speech* y *Voices: read*) y `GoogleAI__ApiKey` (aistudio.google.com → Get API key) → *Save, rebuild and deploy*. Sin clave, el proveedor aparece «sin clave».
2. **Proveedor, voz y modelo.** ElevenLabs lista las voces de «Mis Voces», con filtro por **colección** y por **idioma** (por defecto español; muestra el acento verificado, p. ej. «es · latin american»). Para usar una voz de «Explorar», agréguela antes a «Mis Voces» o a una colección. El filtro **«Voces que se pueden usar»** oculta (sin borrar) las de la biblioteca cuando la cuenta es gratuita: con plan gratuito solo funcionan por API las predeterminadas («premade»); con un plan de pago se ven todas. El plan se lee de ElevenLabs si la clave tiene el permiso *User: read*. Gemini muestra sus 30 voces prediseñadas, todas multilingües (se escuchan en aistudio.google.com → Generate speech). Ajustes: ElevenLabs → estabilidad, similitud, velocidad y semilla; Gemini → estilo de la lectura en lenguaje natural.
3. **Generar toma:** el guion del estudio se envía al proveedor y vuelve el audio para escucharlo. Genere varias y compárelas (hasta 8; se pierden al salir). Cada toma gasta saldo (≈ 560 caracteres).
4. **Usar esta toma → Analizar con Praat → F0 objetivo de la celda → Certificar y agregar.** Queda inactiva en «Voces» (origen ElevenLabs o Google AI Studio); actívela allí.

**Costos:** con cuentas gratuitas no se cobra nada. ElevenLabs gratis trae créditos mensuales y, al agotarse, la API responde «sin saldo» hasta el mes siguiente (el saldo se ve en elevenlabs.io → su perfil → Suscripción/Uso). Gemini en AI Studio es gratis mientras el proyecto no tenga facturación de Google Cloud activada; tiene límites diarios y en el nivel gratuito Google puede usar los textos para mejorar sus productos (el guion no tiene datos personales). El uso se ve en aistudio.google.com → Dashboard → Usage / Rate limits.

Reglas para el estudio: el **mismo guion** y, en Gemini, el **mismo estilo** para todas las voces; ajuste la velocidad para que las duraciones de las activas difieran menos de 1 s.

## Agente de apoyo emocional (D-25 · pestaña «Agente»)

Después del «¡Gracias por participar!», la PWA ofrece conversar con un agente de apoyo emocional con avatar animado. Es **opcional y no forma parte del estudio** (no entra en el CSV ni en el análisis).

- **Voz:** la n.º 1 del ranking final del participante, hablada tal cual (sin PSOLA). Si esa voz no tiene «voz de agente», usa una al azar del grupo que marque el Admin. Las voces de Azure o grabadas solo existen como el MP3 del guion, así que cada voz del estudio se **asocia** a una voz de ElevenLabs o Gemini que sí puede decir cualquier texto; las generadas con «Generar voz con IA» ya la traen al certificarse.
- **Avatar (09/12):** personaje ilustrado original, «chica» o «chico» según el género de la voz que habla. Gemini marca la emoción de cada respuesta (`[EMOCION:calida|empatica|animo|neutral]`, el servidor la quita del texto) y el avatar cambia de expresión; la boca sigue la amplitud del audio y parpadea si no habla. Solo cambian la zona de la boca y la de los ojos (máscaras CSS), con un leve giro 3D, para evitar el parpadeo de imagen. Con voces de Gemini, la emoción también cambia el estilo de lectura. Imágenes y cómo regenerarlas: `tools/avatar/README.md`.
- **Cómo responde:** texto con Gemini (`GoogleAI__ModeloAgente` (primer modelo) o `GoogleAI__ModelosAgente` (lista en orden, separada por comas), por defecto `gemini-3.8-flash`, sin guardar la conversación en Google: `store=false`), voz con el proveedor de la voz, y el micrófono del participante se transcribe con ElevenLabs Scribe (el audio no se guarda). Subtítulos siempre visibles; «Silenciar la voz».
- **Seguridad:** aviso obligatorio antes de empezar (programa, no profesional; texto anónimo; Google y ElevenLabs). Cada mensaje pasa por un filtro de riesgo (`FiltroCrisis`) **antes** del modelo: si detecta suicidio, autolesión o peligro, responde con un texto fijo (contacto de ayuda, línea 171 opción 6, 911) y cierra la conversación; el modelo también puede marcar `[CRISIS]`. Límite de mensajes por participante, 500 caracteres por mensaje y 12 mensajes por minuto por sesión.
- **Panel → «Agente»** (`/admin/agente`): encender/apagar, nombre, mensajes por participante y contacto de ayuda; tabla «Voz del agente por cada voz del estudio» (proveedor, voz, «En el grupo», Probar, Guardar); conversaciones (solo Admin) con su texto.
- **Probar el agente (provisional):** en la misma pestaña, «Probar el agente» → elija qué voz del estudio simular como n.º 1 → «Abrir ensayo». Muestra el avatar y la conversación igual que en «Gracias», **aunque el agente esté apagado**, sin crear sesión ni guardar nada (sí gasta créditos). Solo Admin. Se quitará cuando el agente esté validado.
- **Nace apagado.** Enciéndalo solo con la aprobación del tutor. Con participantes reales conviene activar la facturación de Google AI Studio: en el nivel gratuito Google puede usar los textos para mejorar sus productos (el aviso lo menciona).

**Migración (una vez, en el PC):**
```powershell
dotnet ef migrations add AgenteConversacional --project backend/Makoto.Api
```
Crea `conversaciones_agente` y `mensajes_agente` y agrega a `condiciones_vocales` las columnas `agente_proveedor`, `agente_voz_id`, `agente_voz_nombre` y `agente_en_grupo`.

**Ajustes opcionales en Render** (si no se guardan desde el panel): `Agente__Activo`, `Agente__Nombre` (por defecto «Aru»), `Agente__MaxTurnos` (10), `Agente__ContactoAyuda`, `Agente__VentanaHoras` (3: horas tras terminar el estudio en que se ofrece), `Agente__MaxTokens` (1024; incluye los tokens de razonamiento), `Agente__NivelRazonamiento` (`low`; si el modelo lo rechaza, Makoto reintenta sin él), `Agente__ModeloStt` (`scribe_v2`), `GoogleAI__ModeloAgente`, `Seguridad__AgenteSolicitudesPorMinuto` (12). La cabecera `Permissions-Policy` ahora permite `microphone=(self)`.

## Voz adaptativa del agente (D-26)

Experimento **dentro del agente posterior** (el estudio principal no cambia). Mide si adaptar el tono de la voz del asistente a la emoción del participante cambia la empatía percibida.

1. **Antes de conversar:** el participante dice una frase («cuéntale cómo te fue hoy») y responde «¿Cómo te sientes ahora?» (alegre, tranquilo, triste o estresado). El navegador mide en esa grabación la variación del F0, el ritmo y la variación de energía (`vozTono.js`) y la clasifica como `animado`, `neutral` o `bajo`. **La grabación no se guarda ni se envía:** solo llega la categoría. Puede seguir sin micrófono (`sin-datos`).
2. **Sorteo equilibrado** por conversación: **adaptada** (tono animado → voz *alegre*; tono bajo → voz *gentil*, suave y lenta; neutral → normal; sin micrófono, decide el autorreporte) o **fija** (siempre normal). Cada mensaje de voz vuelve a medir el tono y la voz lo sigue. El **texto** de Gemini es el mismo en ambas condiciones: solo cambia cómo suena. ElevenLabs: estabilidad y velocidad (alegre 0,30 · 1,08; gentil 0,70 · 0,90; normal 0,50 · 1,00); Gemini: indicación de estilo de lectura.
3. **Al terminar** (no después de una crisis): PETS completa (10 ítems, 0–100) y un chequeo de manipulación («su tono de voz se ajustó a cómo me sentía», 1–7).
4. **Datos:** Panel → «Agente» → «Descargar CSV del agente» (`/api/admin/agente/exportar.csv`, también `?prueba=true`): una fila por conversación con condición, tono inicial, autorreporte, tonos y estilos por mensaje, ítems PETS, PETS-ER, PETS-UT, PETS total y chequeo. No incluye el texto de los mensajes.
5. **Ensayo:** «Probar el agente» permite elegir la condición y muestra el tono medido, sus números y el estilo de cada respuesta.

**Migración (una vez, en el PC):**
```powershell
dotnet ef migrations add VozAdaptativa --project backend/Makoto.Api
```
Agrega a `conversaciones_agente` las columnas `condicion_adaptacion`, `tono_inicial`, `autorreporte`, `tono_actual`, `evaluacion` (jsonb), `pets_total` y `evaluada_utc`, y a `mensajes_agente` `tono` y `estilo_voz`.

**Calibrar el detector:** `node tools/tono/probar-tono.mjs grabacion.wav …` (ver `tools/tono/README.md`). Los umbrales son heurísticos; ajústelos con el piloto comparando con el autorreporte.

## Sesiones de prueba y ajustes del estudio (D-22)

- **Panel → pestaña «Estudio»** (`/admin/estudio`): código del estudio, código de prueba y meta. Se aplican al instante, sin desplegar; muestra el enlace y el QR de cada código (copiar, descargar PNG, imprimir). El Investigador solo los ve.
- **Sesiones de prueba:** quien abre `/?codigo=<código de prueba>` ve «Sesión de prueba» arriba. Su sesión no ocupa filas del cuadrado latino ni cuenta en el Dashboard o el CSV principal; el Dashboard muestra cuántas hay y «Descargar su CSV» (`/api/admin/exportar.csv?prueba=true`). Úselo en la demo, el piloto y los ensayos: ya no hace falta vaciar Neon.
- **Participante:** si recarga a mitad de un cuestionario, recupera sus respuestas (borrador en la pestaña). Puede pulsar «Salir del estudio» (con confirmación): la sesión se cierra y no entra en los resultados. Si la sesión expiró (30 min sin actividad), ve una pantalla que lo explica y puede empezar de nuevo.

**Migración (una vez, en el PC):**
```powershell
dotnet ef migrations add SesionesDePrueba --project backend/Makoto.Api
```
Agrega la columna `es_prueba` (por defecto `false`) a `sesiones_experimentales`; se aplica sola al arrancar en Render.

## Análisis de resultados (T1-18 · D-23)

`tools/analisis/analisis.py` lee el CSV del Dashboard y escribe `informe.md` y la figura `pets_genero_f0.png` en la carpeta de salida: muestra y exclusiones, fiabilidad (α y ω de PETS, ER, UT y Calidez; Spearman-Brown de Intención; correlación ítem-total), chequeos de manipulación (aciertos de género, tono por nivel de F0 con Friedman), ANOVA de medidas repetidas 2 × 3 con η²p, modelo mixto (intercepto por participante, posición y PSS-4) y efecto de orden, ranking y palabras clave de la pregunta abierta.

```powershell
py -3.12 -m venv .venv-analisis
.venv-analisis\Scripts\python.exe -m pip install -r tools/analisis/requirements.txt
.venv-analisis\Scripts\python.exe tools/analisis/analisis.py makoto-prueba-2026-12-08.csv --salida informe-piloto
```

Para ensayar sin datos: `python tools/analisis/datos_sinteticos.py --n 36 --salida sintetico.csv` (valores inventados: **nunca** los reporte). Los CSV y los informes con datos de participantes **no se suben a Git**.

## Rediseño con Mantine (D-27 · etapa 1: participante)

- **Framework:** [Mantine](https://mantine.dev) 9.8.3 (`@mantine/core`, `@mantine/hooks`), con versión fija. Tema en `frontend/makoto-pwa/src/ui/tema.js`: color principal «pino» (neutro respecto al género), modo claro siempre y botones de al menos 44 px. La tipografía es Atkinson Hyperlegible Next, pensada para baja visión y empaquetada con la app porque la CSP no permite fuentes externas.
- **Componentes propios** en `src/ui/`:
  - `EtapasEstudio`: las 4 etapas; en celular, «Paso n de 4», y la pista de voces.
  - `BarraAcciones`: navegación fija abajo con «Atrás», el estado y la acción principal.
  - `AyudaEstudio`: preguntas frecuentes en un diálogo.
  - `Iconos`.
- **Heurísticas aplicadas:**
  - estado siempre visible: etapas, voces y contador de pendientes;
  - control del usuario: «Atrás» donde se puede volver, «Salir del estudio» con confirmación y ayuda siempre a mano;
  - consistencia: la acción principal siempre abajo a la derecha (ancho completo en celular);
  - prevención y recuperación de errores: botones deshabilitados con el motivo y salto a la primera pregunta pendiente;
  - lenguaje del participante.
- **D-28 · Escucha y cuestionario en una sola pantalla** (maqueta del 10/12):
  - **A la izquierda:** la lista de voces en el orden sorteado, con su estado (evaluada ✓, actual, pendiente 🔒). En celular se vuelve una fila de 6 círculos arriba.
  - **A la derecha:** la situación, el reproductor y, debajo, el cuestionario PETS de esa voz.
  - El cuestionario se ve desde el inicio, pero queda deshabilitado hasta que termina el audio. Entonces se desbloquea sin cambiar de pantalla y el foco pasa a su título.
  - El tiempo del cuestionario (`duracionSeg` de la telemetría) se cuenta desde que se desbloquea.
  - Si se recarga la página durante el cuestionario, el reproductor aparece completo y sin volver a sonar.
  - Las voces de la lista no se pueden elegir: el orden lo fija el cuadrado latino.
- **Dónde no hay «Atrás», a propósito:** cada voz se escucha una vez y su cuestionario queda guardado al enviarlo, para que todas se comparen en las mismas condiciones. La ayuda lo explica.
- **Panel:** conserva por ahora sus estilos (envoltorio `.legado` en `App.jsx`, reglas con `:where(.legado …)` en `index.css`) y se carga aparte (`React.lazy`). Su rediseño es la etapa 2.
- **Verificado:** axe-core (WCAG 2.2 AA) sin violaciones en 375 y 1280 px, en las 10 pantallas del participante y del panel, sin desplazamiento horizontal.

## Diseño y accesibilidad (D-21)

La PWA sigue WCAG 2.2 AA y funciona desde 320 px de ancho, con modo claro y oscuro según el sistema. Reglas para cualquier pantalla nueva:

- **Colores solo con los tokens** de `src/index.css` (`--texto`, `--suave`, `--acento`, `--pendiente`, `--error`…), nunca hexadecimales sueltos: así el contraste se mantiene en ambos modos.
- **Botones y opciones de al menos 44 px**; el botón principal lleva `className="principal"` (ancho completo en celular).
- **Nada se comunica solo con color**: una pendiente dice «Sin responder», un error lleva texto en `role="alert"`.
- **Formularios largos:** pendientes marcadas solo después del primer intento de envío y `irAPrimeraPendiente()` (`formulario.js`); el botón va en `<div className="acciones-fijas">`.
- **Barras fijas (D-24):** la cabecera y las etapas (con «Salir del estudio») quedan arriba al desplazarse; la acción principal (`acciones-fijas`, con `centradas` en la bienvenida) queda abajo. `scroll-padding` evita que tapen el elemento con foco.
- **Cada pantalla del participante** tiene un `<h1>`: al cambiar de paso se actualiza el título de la pestaña y el foco va al encabezado.
- **Tablas del panel** dentro de `<div className="tabla-scroll" tabIndex={0} role="region" aria-label="…">`.
- **Sin fuentes ni recursos externos:** la CSP de la API los bloquea y los participantes no deben hacer peticiones a terceros.

Comprobación (en Render, D-18): recorrer el flujo con el teclado (Tab, Espacio, flechas) y con el lector de pantalla del celular (TalkBack o VoiceOver), y el checklist «Verificación de D-21» en `docs/VERIFICACIONES.md`.

## Configuración

| Variable | Uso | Ejemplo |
| --- | --- | --- |
| `DATABASE_URL` | URI de Neon; se convierte a Npgsql con SSL | `postgresql://usuario:clave@host/neondb?sslmode=require` |
| `Jwt__Clave` · `Jwt__MinutosValidez` | Firma y duración de las sesiones del panel | (secreto) · `120` |
| `Admin__Usuario` · `Admin__ContrasenaInicial` · `Admin__RestablecerContrasena` | Cuenta inicial del panel | `admin` · (secreto) · `false` |
| `Estudio__CodigoAcceso` · `Estudio__ReservaMinutos` · `Estudio__MetaParticipantes` | Código del enlace, minutos antes de liberar una sesión abandonada, meta del Dashboard. D-22: el código y la meta se cambian desde el panel (Estudio y QR) y entonces mandan los del panel | (secreto) · `30` · `36` |
| `Estudio__CodigoPrueba` (opcional) | D-22: código de las sesiones de prueba (demo, piloto). También se define desde el panel | `PRUEBA-ESPE` |
| `Seguridad__LoginIntentosMaximos` · `__LoginBloqueoSegundos` · `__LoginSolicitudesPorMinuto` · `__AdminSolicitudesPorMinuto` · `__VoiceStudioSolicitudesPorMinuto` | Bloqueos y límites por IP | `5` · `60` · `10` · `30` · `120` |
| `VoiceStudio__ApiKey` · `VoiceStudio__Url` | Voice Studio (A5) | (secreto) · `https://….trycloudflare.com` |
| `ElevenLabs__ApiKey` · `ElevenLabs__Modelo` | D-19: generar voces con ElevenLabs desde el panel (opcional) | (secreto) · `eleven_multilingual_v2` |
| `GoogleAI__ApiKey` · `GoogleAI__ModelosTts` | D-19: generar voces con Gemini TTS de Google AI Studio (opcional); modelos separados por coma | (secreto) · `gemini-3.8-flash-tts,gemini-3.8-flash-lite-tts` |
| `Pipeline__Python` · `Pipeline__Script` | Python con Parselmouth y `procesar.py` (los fija `Dockerfile.render`) | `/opt/audio-venv/bin/python` |
| `Pipeline__ToleranciaHz` · `__IntensidadDb` · `__MaxDiferenciaDuracionS` · `__Mp3Kbps` | Criterios de certificación | `5` · `70` · `1` · `128` |
| `Database__AplicarMigraciones` | Aplica migraciones al arrancar | `true` |
| `Audios__Ruta` · `PORT` · `ASPNETCORE_FORWARDEDHEADERS_ENABLED` | Los fija la imagen | `/app/datos/audios` · `8080` · `true` |

## Pruebas

`dotnet test Makoto.slnx` no necesita base de datos: conversión de la cadena de conexión, catálogo 2 × 3, cuadrado latino y Asignador, instrumentos, CSV, seguridad del panel (401/403), telemetría y reglas de las voces. `pytest -q tests` en `tools/audio-pipeline` prueba la síntesis, la certificación y `procesar.py` con Praat real. Dependencias vulnerables: `dotnet list package --vulnerable --include-transitive`.

## Prueba de carga y respaldo (T2-21)

`tools/carga/carga.mjs` (Node 22, sin dependencias) simula N participantes en paralelo con el flujo completo y reporta, por endpoint, p50, p95, máximo y errores. **Nunca contra `producción`:** ensuciaría el Dashboard y el balance del cuadrado latino. Procedimiento:

1. Neon → rama `desarrollo` → SQL Editor: `DROP SCHEMA public CASCADE; CREATE SCHEMA public;` (queda vacía, como `producción` el 06/12).
2. Neon → `desarrollo` → Connect → *Pooled connection* → copie la URI.
3. Render → Environment → `DATABASE_URL` = la URI de `desarrollo` → *Save, rebuild and deploy*. En el log: migración aplicada y «6 de 6».
4. En el PC:
   ```powershell
   node tools/carga/carga.mjs --url https://makoto-experimental.onrender.com --codigo <código> --n 50 --rapido   # concurrencia (~1 min)
   node tools/carga/carga.mjs --url https://makoto-experimental.onrender.com --codigo <código> --n 50             # flujo real, 40 s por voz (~5 min)
   ```
   Termina con código 0 si las N sesiones se completan. En el Dashboard: N participantes y el balance voz × posición parejo.
5. **Respaldo y restauración:** descargue el CSV y verifique que tenga N × 6 filas; cree la rama `respaldo-carga-AAAA-MM-DD` desde `desarrollo` y compruebe en su SQL Editor que `SELECT COUNT(*) FROM sesiones_experimentales;` da lo mismo.
6. **Vuelva a poner** en Render `DATABASE_URL` = la URI de `producción` → *Save, rebuild and deploy* → `/health/ready` en verde y el Dashboard con los datos de antes.

Las sesiones simuladas llevan edad 99 y carrera `CARGA-T2-21`. Resultados en `docs/VERIFICACIONES.md` («Verificación de T2-21»).

## Versiones congeladas (T2-13)

`demo-50` marca el commit que se presenta en el hito del 50 % (08/12). Desde ese tag no se agregan funciones; solo correcciones con `fix(T2-XX)`.

```powershell
git tag -a demo-50 -m "Hito 50 %: regresión E2E aprobada en Render el 06/12"
git push origin demo-50
```

Para volver a desplegar esa versión exacta: Render → Manual Deploy → «Deploy a specific commit» y elija el commit del tag (`git rev-list -n 1 demo-50`).

**Rehacer `demo-50` sobre un commit nuevo** (p. ej. con el rediseño D-21). Solo después de desplegar ese commit y pasar su checklist en Render. Un tag movido no se actualiza solo en otros clones: quien ya lo tenga debe ejecutar `git fetch --tags --force`.

```powershell
git tag -d demo-50                      # borra el tag local
git push origin :refs/tags/demo-50      # borra el tag en GitHub
git tag -a demo-50 -m "Hito 50 %: rediseño D-21 y regresión aprobados en Render"
git push origin demo-50
```

## Ubicación del repositorio (T2-33)

El repo vive en `C:\dev\makoto-experimental`, **fuera de OneDrive**: la sincronización bloqueaba `bin`, `obj`, `node_modules` y `.pytest_cache`. Para moverlo desde otra carpeta (con OneDrive en pausa y VS Code cerrado):

```powershell
robocopy "<carpeta actual>" C:\dev\makoto-experimental /E /XD bin obj node_modules .venv .pytest_cache dist
cd C:\dev\makoto-experimental
git status        # debe decir «nothing to commit»
cd tools\audio-pipeline; py -3.12 -m venv .venv; .venv\Scripts\python.exe -m pip install -r requirements.txt; cd ..\..
powershell -ExecutionPolicy Bypass -File tools\verificar.ps1
```

`.git` (con `core.hooksPath=.githooks`) viaja con la copia. Los entornos (`.venv`, `node_modules`) no se copian: se recrean. Borre la copia vieja solo cuando `verificar.ps1` salga en verde en la nueva.

## Problemas frecuentes

| Síntoma | Causa y solución |
| --- | --- |
| ElevenLabs: «Free users cannot use library voices via the API» (402) | La voz viene de la biblioteca (Explorar). Con el plan gratuito solo se usan por API las voces predeterminadas (categoría «premade»). Opciones: elegir una predeterminada, usar Google AI Studio o un plan de pago (Starter o superior) |
| «Generar voz con IA»: «rechazó la clave» (502) | La clave de Render está mal o sin permisos. ElevenLabs: la clave necesita *Text to Speech* y *Voices: read*. Gemini: genere otra en AI Studio. Cámbiela en Render y despliegue |
| «Generar voz con IA»: «sin saldo o se superó la cuota» (429) | Se acabaron los créditos del plan o el límite por minuto del proveedor. Espere o use el otro proveedor |
| Gemini: «respondió sin audio» o «no aceptó la solicitud» | Google cambió el nombre del modelo. Ponga el vigente en `GoogleAI__ModelosTts` (ai.google.dev → Speech generation) y despliegue |
| Tras desplegar D-25, el log dice `relation "conversaciones_agente" does not exist` o `column c.agente_proveedor does not exist` | Falta la migración: `dotnet ef migrations add AgenteConversacional --project backend/Makoto.Api`, commit y desplegar de nuevo |
| El agente no aparece en «Gracias» | La pestaña «Agente» dice arriba si aparecerá y por qué no (apagado, sin clave de Gemini, sin voz de agente guardada). En una **sesión de prueba**, «Gracias» muestra el motivo. Pruebe también con «Probar el agente». Revise en el panel → «Agente»: encendido, Gemini configurado y al menos una voz con voz de agente. Solo se ofrece a sesiones completadas en las últimas 3 h (`Agente__VentanaHoras`) |
| Agente: «El asistente no pudo responder» (502) | Gemini rechazó la solicitud: clave, cuota o nombre del modelo. Si menciona el modelo, ponga el vigente en `GoogleAI__ModeloAgente` |
| Panel «Agente»: «Guardar» de una voz no parece hacer nada | Desde el 08/12 la fila muestra «Guardado ✓» o el error en la misma fila. Si el botón está gris, no hay cambios por guardar |
| Agente: «gemini-3.8-flash is currently experiencing high demand» (503) o «Gemini está saturado» | Pico de demanda de Google. Desde el 08/12 Makoto reintenta tras 1 s y pasa a `gemini-3.6-flash` y luego a `gemini-3.5-flash-lite` (también si un modelo agota su cuota, 429). Cambie el orden con `GoogleAI__ModelosAgente=modeloA,modeloB,…`. Si fallan todos, espere un minuto; con participantes reales conviene activar la facturación (prioridad más alta) |
| Agente: «Thinking level THINKING_LEVEL_MINIMAL is not supported for this model» | Corregido el 08/12: el nivel por defecto pasó a `low` y, si el modelo rechaza un nivel, se reintenta sin él. Si tenía `Agente__NivelRazonamiento=minimal` en Render, bórrelo |
| Después de D-27, `npm ci` falla en `verificar.ps1` | `package-lock.json` no coincide con `package.json`. Ejecute `npm install` en `frontend/makoto-pwa` y haga commit de ambos archivos |
| Después de desplegar D-27 se ve el diseño anterior | La PWA guardó la versión vieja: Ctrl+Shift+R. En el celular, cierre la pestaña y vuelva a abrir el enlace |
| Tras desplegar D-26: `column c.condicion_adaptacion does not exist` | Falta la migración: `dotnet ef migrations add VozAdaptativa --project backend/Makoto.Api`, commit y desplegar |
| Agente: el tono sale siempre `sin-datos` | La frase fue muy corta (menos de 1 s con voz) o el navegador no pudo decodificar la grabación. Pida hablar 5–10 s; en el ensayo se ven los números |
| Agente: el tono sale casi siempre `animado` o `bajo` | Los umbrales no se ajustan a esos micrófonos. Calíbrelos con `tools/tono/probar-tono.mjs` y `UMBRALES` en `vozTono.js` |
| Agente: responde solo con texto, sin voz | El proveedor de la voz falló (saldo, clave o id de la voz). Pruebe la voz con «Probar» en la pestaña «Agente»; el log dice «El agente no pudo sintetizar…» |
| Agente: «No se pudo usar el micrófono» | El participante negó el permiso o el navegador no permite grabar: puede escribir. Requiere HTTPS (Render lo tiene) |
| Tras desplegar D-22, el log dice `column s.es_prueba does not exist` | Falta la migración: `dotnet ef migrations add SesionesDePrueba --project backend/Makoto.Api`, commit y desplegar de nuevo |
| `dotnet ef`, `dotnet test` o `dotnet run`: «Una directiva de Control de aplicaciones bloqueó este archivo (0x800711C7)» | Windows bloquea la DLL recién compilada (Control inteligente de aplicaciones o WDAC). Seguridad de Windows → Control de aplicaciones y navegador → Control inteligente de aplicaciones → Desactivado (en Windows 11 actualizado se puede volver a activar), luego `Get-ChildItem -Recurse \| Unblock-File` y borre `bin` y `obj`. Confirme en el Visor de eventos → Microsoft → Windows → CodeIntegrity → Operational |
| `dotnet build` o `npm` fallan con «archivo en uso» o «acceso denegado» | Si el repo está en OneDrive, la sincronización traba `bin`, `obj` o `node_modules`. Pause OneDrive o mueva el repo fuera (p. ej. `C:\dev`) |
| `dotnet ef`: «No project was found» | Use `--project backend/Makoto.Api` desde la raíz |
| `dotnet ef migrations add` no puede crear el DbContext | Lo resuelve `Data/MakotoDbContextFactory.cs` (no se conecta a ninguna base) |
| Render tras T2-34: `relation "…" already exists` (42P07) | La base tiene tablas de las migraciones antiguas. Recree la rama (ver «Base de datos y migraciones») y despliegue de nuevo |
| Log: `relation "__EFMigrationsHistory" does not exist` | Normal en el primer arranque |
| La primera solicitud a Neon tarda o falla una vez | Neon despierta tras inactividad; `EnableRetryOnFailure` reintenta. Abra `/health/ready` antes de una sesión |
| La primera visita a Render tarda unos 50 s | El plan gratuito duerme el servicio tras 15 min. Ábralo unos minutos antes |
| Render avisa «Estudio:CodigoAcceso está vacío» o la PWA dice «El enlace no tiene un código de estudio válido» | Defina `Estudio__CodigoAcceso` y use `/?codigo=<ese valor>` |
| Panel: «Login no configurado» (`503`) | Falta `Jwt__Clave` en Render |
| Panel: «Usuario o contraseña incorrectos» con la contraseña correcta | La cuenta se creó con otra `Admin__ContrasenaInicial`: use `Admin__RestablecerContrasena=true` |
| Panel: «Cuenta bloqueada» (`423`) o `429` | 5 intentos fallidos o límite por minuto: espere 1 minuto |
| Panel: «Sin permiso» (`403`) | La cuenta es `Investigador` (solo lectura) |
| Panel: vuelve al login solo | La sesión dura 2 h y vive en la pestaña; también pasa si cambió `Jwt__Clave` o se revocó el token |
| A2: «El procesador de audio no está instalado en este servidor» | La imagen no tiene Python o `procesar.py`: despliegue con `Dockerfile.render` |
| A2: «No se detectó voz» o «No se pudo leer el audio» (`422`) | Archivo en silencio, solo música o dañado: conviértalo a WAV o MP3 |
| A2: «Ya hay participantes» al guardar | Esperado con sesiones existentes: confirme solo si quiere cambiar el conjunto de voces del estudio |
| A2: «Las voces activas difieren X s en duración» | Desactive la más larga o la más corta, o vuelva a generarla con otra velocidad |
| A2: «Voz en uso» al eliminar | Algún participante la escuchó: se conserva para el análisis; déjela inactiva |
| A4: «El F0 objetivo está demasiado lejos del original: más de una octava» | Elija un objetivo más cercano o grabe en otro tono |
| A4: la voz queda «No certificada» con el F0 fuera de ±5 Hz | Voz irregular o con ruido: grabe en un lugar silencioso o use un objetivo más cercano |
| A5: «Falta VoiceStudio__ApiKey», «rechazó la clave» (`502`) o «No responde» (`503`) | Clave ausente o distinta en Render y Colab, o Colab apagado / URL nueva: corrija la clave, ejecute la celda 5 y pegue la URL nueva |
| A5: «Not Found» al generar | En Colab está un `main.py` antiguo: suba el del repo (celda 2) y vuelva a lanzar la API |
| A5: `413` al subir un video | El túnel admite hasta 100 MB: recorte el video o extraiga el audio |
| Participante: «El audio de esta voz no está certificado» (`503`) | La voz no tiene su MP3 en Neon. Revise el log del arranque («Audios importados…») y que `datos/audios/certificados/*.mp3` esté en el commit desplegado |
| Participante: «Complete sus datos antes de escuchar las voces» (`409`) | La sesión no tiene perfil: recargue y vuelve a «Sobre ti» |
| `409 Pista bloqueada` | Esperado: la voz siguiente se desbloquea al evaluar la anterior |
| El Test dice «Faltan N respuestas» | Cada deslizador debe moverse o tocarse al menos una vez (empieza sin responder para no sesgar hacia 50) |
| Las cuotas del Dashboard incluyen sesiones de prueba | `tools/revision/limpiar-pruebas.sql` en el SQL Editor de Neon |
| CSV en Excel en una sola columna o con decimales mal | Impórtelo con Datos → Desde texto/CSV → delimitador «Coma» |
| CSV: un comentario aparece con `'` delante | Protección contra fórmulas: el texto empezaba con `= + - @` |
| `git commit`: «pre-commit: … puede contener secretos» | Quite el archivo del commit (`git restore --staged <archivo>`) y guarde el valor solo en Render |
| PowerShell: «la ejecución de scripts está deshabilitada» | `powershell -ExecutionPolicy Bypass -File …` |
| Azure (pipeline offline): URL con `%22` | Comillas o espacios en `set AZURE_SPEECH_REGION`: escríbalo sin ellos |
| `pytest`: `file or directory not found: tests` | Ejecútelo desde `tools/audio-pipeline` |
| `pytest`: casi todas las pruebas en `ERROR` con `PermissionError` (y `WinError 183` en `.pytest_cache`) | El `.venv` se creó con una versión de Python en desarrollo (p. ej. 3.15). Recréelo con 3.12: `Remove-Item -Recurse -Force .venv`, `py -3.12 -m venv .venv`, `.venv\Scripts\python.exe -m pip install -r requirements.txt` (si falta: `winget install Python.Python.3.12`) |
| `Remove-Item … .pytest_cache`: «Acceso denegado» | Python 3.15 creó `.pytest_cache` (y `%TEMP%\pytest-of-<usuario>`) con permisos que ni el dueño puede abrir. En PowerShell **como administrador** recupere la propiedad y borre: `takeown /f .pytest_cache /r /d S /a`, `icacls .pytest_cache /reset /t /c /q`, `Remove-Item -Recurse -Force .pytest_cache`; lo mismo con `$env:TEMP\pytest-of-$env:USERNAME` |
| `verificar.ps1`: «URI o contraseña en archivos» en `ConnectionStringResolverTests.cs` | Corregido el 06/12: el control acepta el servidor ficticio `ep-ejemplo` de esa prueba, igual que `usuario:clave@` |
| La pestaña Actions de GitHub no ejecuta nada | Está deshabilitada (D-14): use `tools\verificar.ps1` |
