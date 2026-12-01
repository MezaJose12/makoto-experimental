# Modulo_Extraccion · Voice Studio (clonación de voz)

Servicio aparte de Makoto para la **Tarjeta 4 · «Voz a partir de un audio»** (pantalla A5 del Figma, decisión D-15):
1. **Extrae** la voz de un audio o video: ffmpeg, separación del fondo con Demucs, limpieza y normalización.
2. **Genera** el guion con esa voz usando **XTTS-v2** (coqui-tts).

La pista resultante (WAV de 24 kHz) **no se usa tal cual en el experimento**. Makoto la lleva al F0 objetivo con Praat (PSOLA), la normaliza a 70 dB, la convierte a MP3 y la certifica con SHA-256, igual que cualquier otra voz.

```text
web-app (solo pruebas locales) ─┐
                                ├─X-API-Key─► Voice Studio API (FastAPI :8000) ─► data/voices/{id}/sample.wav + meta.json
Makoto API (VoiceStudioClient) ─┘                                               └► data/out/{trabajo}.wav + .json
```

## Requisitos

- **Python 3.11** (3.10–3.12 también sirven).
- **FFmpeg** con `ffprobe` en el PATH (`winget install ffmpeg`).
- Unos 8 GB de disco (PyTorch, XTTS-v2 ~2 GB, Demucs ~80 MB) y 8–16 GB de RAM.
- **GPU NVIDIA:** opcional. El `venv` actual tiene `torch 2.8.0+cpu`, que funciona pero es lento (minutos por guion).
- Internet en la primera ejecución, para descargar los modelos.

## Instalación (CMD de Windows, dentro de `Modulo_Extraccion`)

```bat
py -3.11 -m venv venv
venv\Scripts\activate
python -m pip install --upgrade pip
pip install -r requirements.txt
```

Si copió la carpeta desde otra ubicación, **vuelva a crear el `venv`**. El que vino de OneDrive apunta a `OneDrive\Desktop\Modulo_Extraccion\venv`, y sus ejecutables (`pip.exe`, `uvicorn.exe`) no funcionan desde otra ruta. Si aun así lo usa, use siempre `venv\Scripts\python -m …`.

Con GPU NVIDIA, después de instalar los requisitos:

```bat
pip install torch==2.8.0 torchaudio==2.8.0 --index-url https://download.pytorch.org/whl/cu126
```

## Ejecutar

```bat
venv\Scripts\activate
set API_KEY=una-clave-larga-y-aleatoria
set COQUI_TOS_AGREED=1
python -m uvicorn main:app --port 8000
```

- **Documentación OpenAPI:** http://localhost:8000/docs
- **`COQUI_TOS_AGREED=1`** acepta la licencia CPML de XTTS-v2 (solo uso no comercial; sirve para la tesis). Es una variable **de la API**, no de la web-app.

Interfaz de pruebas (otra terminal):

```bat
cd web-app
npm install
npm run dev
```

Abra http://localhost:5173. La web-app lee `VITE_API_URL` y `VITE_API_KEY` de `web-app\.env`, que no se sube a Git. **Úsela solo en su PC**: todo lo que empieza por `VITE_` queda visible en el navegador. En Makoto, la pantalla A5 hablará con la API de Makoto y la clave se quedará en el servidor.

## Variables de entorno de la API

| Variable | Uso | Por defecto |
| --- | --- | --- |
| `API_KEY` | Clave exigida en la cabecera `X-API-Key`. Vacía = sin autenticación (solo pruebas) | vacía |
| `COQUI_TOS_AGREED` | `1` = acepta la licencia de XTTS-v2 (sin esto, la primera síntesis se queda esperando la confirmación) | — |
| `CORS_ORIGINS` | Orígenes permitidos, separados por coma | `http://localhost:5173,http://localhost:3000` |
| `DATA_DIR` | Carpeta de voces, audios y trabajos | `data` |
| `MAX_SAMPLE_SECONDS` | Segundos que se procesan de cada archivo | `90` |
| `MAX_UPLOAD_MB` | Tamaño máximo del archivo subido | `500` |
| `PRELOAD_MODEL` | `1` = carga XTTS en segundo plano al arrancar, para que la primera generación no espere; `0` = lo carga en la primera síntesis (pruebas o poca RAM) | `1` |
| `TORCH_THREADS` | Hilos de CPU para PyTorch | mitad de los núcleos |

## API

| Método y ruta | Qué hace |
| --- | --- |
| `POST /api/voices` (multipart: `file`, `name`, `consent`, `isolate`, `origin`, `start`, `duration`) | Extrae la voz del tramo elegido (inicio en s y duración de 5 a 90 s) → `202 {job_id, voice_id}` |
| `GET /api/voices` | Lista las voces con sus metadatos |
| `GET /api/voices/{id}/sample` | Muestra limpia (WAV) |
| `DELETE /api/voices/{id}` | Borra una voz |
| `POST /api/speech` (JSON: `voice_id`, `text`, `language`, `seed`, `speed`) | Genera el audio → `202 {job_id}` |
| `GET /api/jobs/{id}` | Estado, avance (%), etapa y tiempo restante |
| `GET /api/audio/{id}` | Audio generado (WAV) |
| `GET /api/audio/{id}/meta` | Metadatos de la pista generada |

## Correcciones D-15 (01/12/2026)

| # | Antes | Ahora |
| --- | --- | --- |
| 1 | `DELETE /api/voices/..` podía borrar toda la carpeta `data` | Los ids se validan (`^[0-9a-f]{12}$`) en todos los endpoints |
| 2 | La clave también se aceptaba en `?key=` (queda en registros e historial) | Solo la cabecera `X-API-Key`. La web-app descarga los audios con la cabecera y los reproduce como `blob:` |
| 3 | Cada síntesis salía distinta | `seed` (por defecto 42): misma voz, guion y semilla = mismo audio |
| 4 | Sin control de duración | `speed` (0,5–2,0) para igualar la duración con las demás voces (±1 s) |
| 5 | `meta.json` con id, nombre y duración | Además: origen, archivo, SHA-256 de la muestra, separador, fecha y versiones. Cada pista tiene su `.json` con semilla, velocidad, dispositivo y SHA-256 |
| 6 | Los trabajos se perdían al reiniciar | El estado final se guarda en `data/jobs/{id}.json` |
| 7 | Cualquier archivo y tamaño | Solo extensiones de audio o video y hasta `MAX_UPLOAD_MB` |
| 8 | `Requirements.txt` con `>=` | `requirements.txt` con las versiones exactas del `venv` probado |
| 9 | `COQUI_TOS_AGREED` en el `.env` de la web-app | Va como variable de la API (ver «Ejecutar») |

**Mejoras del equipo integradas (01/12/2026):**
- **Tramo de la muestra.** En la web-app se elige el inicio y la duración (mm:ss) sobre la forma de onda, y el tramo queda resaltado. La API lo acota (inicio ≥ 0, de 5 a 90 s) y lo guarda en `meta.json` → `segment`, para repetir exactamente la misma extracción. Si el tramo queda fuera del archivo, el trabajo falla con un mensaje claro. El cuaderno de Colab tiene los mismos campos (`inicio_seg`, `duracion_seg`).
- **Precarga del modelo** al arrancar la API (`PRELOAD_MODEL`). Se implementó con `lifespan`, porque `@app.on_event` está obsoleto en FastAPI.
- Al integrarlas se conservaron las 9 correcciones de arriba.

## Google Colab (GPU gratuita) · `colab/VoiceStudio.ipynb`

Para generar más rápido sin GPU propia. Usa **las mismas funciones** de `main.py`, pero desde el cuaderno, **sin servidor web**: Colab prohíbe servir APIs y conectarse por proxies, y en todas sus versiones prohíbe crear deepfakes.

1. Abra https://colab.research.google.com con la cuenta que tiene espacio en Drive → Archivo → Subir cuaderno → `Modulo_Extraccion/colab/VoiceStudio.ipynb`.
2. Entorno de ejecución → Cambiar tipo de entorno de ejecución → **GPU T4**.
3. Ejecute las celdas en orden:
   1. comprobar la GPU;
   2. montar Drive;
   3. obtener `main.py` (desde Drive, GitHub o subiéndolo);
   4. instalar;
   5. licencia;
   6. cargar;
   7. extraer la voz;
   8. listar voces;
   9. generar;
   10. ajustar la velocidad a una duración (opcional);
   11. exportar un ZIP con el WAV y el JSON.
4. Todo queda en `Mi unidad/Makoto/VoiceStudio/`: `codigo/`, `modelos/` (caché de unos 2 GB, se descarga solo la primera vez), `voices/`, `out/`, `jobs/` y `exportar/`.
5. Suba las pistas exportadas a Makoto (Tarjeta 1 o 3) con su `.json`.

Use **una sola cuenta** (las condiciones prohíben varias cuentas para obtener más GPU) y solo voces propias o autorizadas. Si el repositorio es privado, copie `Modulo_Extraccion/main.py` y `tools/audio-pipeline/guion.txt` en `Mi unidad/Makoto/VoiceStudio/codigo/` antes de la celda 3.

### Variante para probar la web-app · `colab/VoiceStudio_API.ipynb`

Levanta la API en Colab y la expone con un túnel temporal (`cloudflared`). La usa el **panel de Makoto** (`/admin/voz-desde-audio`: pegue la URL y la clave va en `VoiceStudio__ApiKey` de Render; ver el README principal) o la `web-app` de pruebas de su PC. **Solo para pruebas cortas**: va contra las reglas de Colab gratuito y la URL es pública (la protege solo la clave). Apáguela con la celda 7.

1. Celda 1: instala versiones fijas (`torch 2.8.0`, `transformers 4.57.6`, `coqui-tts 0.28.0`), quita `torchvision` y **reinicia la sesión sola**. Vuelva a ejecutarla: debe decir `Entorno listo`.
2. Celdas 2–4: `main.py`, Drive (opcional) y `API_KEY` (igual a `VITE_API_KEY`).
3. Celda 5: apaga lo anterior, arranca la API con `sys.executable`, espera la «Prueba local: 200 OK» e imprime `VITE_API_URL=…`. Cópiela en `web-app/.env` y reinicie `npm run dev`. **La URL cambia cada vez.**
4. Celda 6: registro (`api.log`) si algo falla.

Regla: **nunca instale paquetes con la API encendida**; los errores `GPT2PreTrainedModel`, `download_url` y `_HAS_OPS` del 01/12 vinieron de mezclar versiones en memoria.

## Pruebas

```bat
venv\Scripts\activate
python -m pytest -q tests
```

Las pruebas no descargan modelos: simulan Demucs y XTTS. Comprueban la clave, los ids inválidos (incluido `..`), los formatos, el consentimiento, los metadatos, el tramo (límites y `segment`), los trabajos después de un reinicio y la semilla y la velocidad.

## Integración con Makoto (D-15, hecho el 01/12/2026)

1. ✅ Makoto reenvía las solicitudes del panel a Voice Studio desde el servidor (`Controllers/VoiceStudioController.cs`, rutas `/api/admin/voice-studio/*`). La clave es `VoiceStudio__ApiKey` (Render → Environment). No se usa `VoiceStudioClient.cs`: el puente devuelve las respuestas tal cual, así que un campo nuevo de la API no obliga a cambiar C#.
2. ✅ La pantalla A5 (`/admin/voz-desde-audio`) permite pegar la URL del túnel de Colab, subir el audio o video con su tramo, escuchar y borrar voces, generar el guion y descargar el WAV con su JSON.
3. ⏳ Pendiente: el WAV generado pasa por el procesador de pistas de Makoto (F0 con PSOLA, 70 dB, MP3, SHA-256) y queda como una voz nueva en «Voces del experimento» (A2).
4. Voice Studio corre en Colab (`colab/VoiceStudio_API.ipynb`) o en una PC con un túnel de Cloudflare.

## Problemas frecuentes

| Síntoma | Solución |
| --- | --- |
| `pip.exe` o `uvicorn.exe`: «Fatal error in launcher» | El `venv` se copió de otra carpeta. Vuelva a crearlo o use `venv\Scripts\python -m pip …` |
| La primera síntesis no avanza | Falta `set COQUI_TOS_AGREED=1` en la terminal de la API |
| Demucs falla con errores de torchaudio o torchcodec | `pip install torchcodec`, o mantener `torch==2.8.0` y `torchaudio==2.8.0` |
| `401 API key inválida` en la web-app | `VITE_API_KEY` de `web-app\.env` debe ser igual a `API_KEY` de la API. Reinicie `npm run dev` después de cambiar el `.env` |
| `415 Formato no admitido` | Convierta el archivo a MP3, WAV, M4A o MP4 |
| Al arrancar la API, la CPU sube durante 1–2 min | Es la precarga de XTTS (`PRELOAD_MODEL=1`). Para evitarla: `set PRELOAD_MODEL=0` |
| «El tramo elegido queda fuera de la duración del archivo» | El inicio es mayor que la duración del archivo. Revise el inicio (mm:ss) |
| La generación tarda varios minutos | Es normal en CPU. Con GPU NVIDIA, instale la variante CUDA de torch, o use el cuaderno de Colab |
| Colab: «You must restart the runtime» al instalar | Entorno de ejecución → Reiniciar sesión y vuelva a ejecutar desde la celda 2 |
| Colab: *CUDA out of memory* | Reinicie la sesión (XTTS usa ~4 GB de la T4) |
| Colab se desconecta | Lo que está en Drive se conserva. Vuelva a ejecutar las celdas 1 a 6 y siga |
| Colab: `OSError: Invalid cross-device link` | Use `shutil.move` y no `rename` entre `/content` y Drive (el cuaderno ya lo hace) |
| Colab con túnel: `401 API key inválida` aunque el `.env` esté bien | Sigue corriendo el uvicorn lanzado con la clave anterior (editar la celda no cambia un proceso en marcha). Ejecute `!pkill -f uvicorn; pkill -f cloudflared`, vuelva a lanzar la API con la nueva `API_KEY` y copie la URL nueva al `.env`. Prueba rápida: `Invoke-RestMethod -Uri "$U/api/voices" -Headers @{ "X-API-Key" = "<clave>" }` |
| «Could not import module 'GPT2PreTrainedModel'» al generar | Colab (o un `pip install` sin versiones) trae `transformers` 5.x, incompatible con coqui-tts. Instale las versiones fijas: `pip install "coqui-tts==0.28.0" "transformers==4.57.6"`, reinicie la sesión y vuelva a lanzar la API |
| `cannot import name 'download_url'` o `'_HAS_OPS' from 'torchvision.extension'` | Se instalaron paquetes con la API encendida (versiones mezcladas en memoria) o torchvision no corresponde a torch 2.8. `pip uninstall -y torchvision`, reinicie la sesión y vuelva a lanzar la API. El cuaderno `VoiceStudio_API.ipynb` ya lo hace |
| Web-app: «Failed to fetch» | La API o el túnel se cerraron (p. ej. al reiniciar la sesión) y la URL del `.env` ya no existe. Ejecute la celda 5, copie la URL nueva y reinicie `npm run dev` |
