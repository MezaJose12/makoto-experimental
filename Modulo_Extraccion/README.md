# Modulo_Extraccion · Voice Studio (clonación de voz)

Servicio aparte de Makoto para la **Tarjeta 3 · «Voz a partir de un audio»** (pantalla A5 del Figma, decisión D-15):
1. **Extrae** la voz de un audio o video: ffmpeg, separación del fondo con Demucs, limpieza y normalización.
2. **Genera** el guion con esa voz usando **XTTS-v2** (coqui-tts).

La pista resultante (WAV de 24 kHz) **no se usa tal cual en el experimento**. Makoto la lleva al F0 objetivo con Praat (PSOLA), la normaliza a 70 dB, la convierte a MP3 y la certifica con SHA-256, igual que cualquier otra voz.

```text
Makoto (Render) ─X-API-Key─► Voice Studio API (FastAPI :8000, en Colab) ─► data/voices/{id}/sample.wav + meta.json
                                                                          └► data/out/{trabajo}.wav + .json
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
- **`COQUI_TOS_AGREED=1`** acepta la licencia CPML de XTTS-v2 (solo uso no comercial; sirve para la tesis). Es una variable **de la API**.

> T2-35 (06/12): se retiró la `web-app` de pruebas locales. La interfaz es la pantalla A5 del panel de Makoto.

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
| 2 | La clave también se aceptaba en `?key=` (queda en registros e historial) | Solo la cabecera `X-API-Key`. El panel descarga los audios con la cabecera y los reproduce como `blob:` |
| 3 | Cada síntesis salía distinta | `seed` (por defecto 42): misma voz, guion y semilla = mismo audio |
| 4 | Sin control de duración | `speed` (0,5–2,0) para igualar la duración con las demás voces (±1 s) |
| 5 | `meta.json` con id, nombre y duración | Además: origen, archivo, SHA-256 de la muestra, separador, fecha y versiones. Cada pista tiene su `.json` con semilla, velocidad, dispositivo y SHA-256 |
| 6 | Los trabajos se perdían al reiniciar | El estado final se guarda en `data/jobs/{id}.json` |
| 7 | Cualquier archivo y tamaño | Solo extensiones de audio o video y hasta `MAX_UPLOAD_MB` |
| 8 | `Requirements.txt` con `>=` | `requirements.txt` con las versiones exactas del `venv` probado |
| 9 | `COQUI_TOS_AGREED` en el `.env` de la web-app (ya retirada) | Va como variable de la API (ver «Ejecutar») |

**Mejoras del equipo integradas (01/12/2026):**
- **Tramo de la muestra.** En el panel (A5) se elige el inicio y la duración (mm:ss) sobre la forma de onda, y el tramo queda resaltado. La API lo acota (inicio ≥ 0, de 5 a 90 s) y lo guarda en `meta.json` → `segment`, para repetir exactamente la misma extracción. Si el tramo queda fuera del archivo, el trabajo falla con un mensaje claro. 
- **Precarga del modelo** al arrancar la API (`PRELOAD_MODEL`). Se implementó con `lifespan`, porque `@app.on_event` está obsoleto en FastAPI.
- Al integrarlas se conservaron las 9 correcciones de arriba.

## Google Colab con API · `colab/VoiceStudio_API.ipynb`

> T2-35 (06/12): se retiró el cuaderno sin servidor `VoiceStudio.ipynb`; queda solo este, que usa el panel.

Levanta la API en Colab y la expone con un túnel temporal (`cloudflared`). La usa el **panel de Makoto** (`/admin/voz-desde-audio`: pegue la URL y la clave va en `VoiceStudio__ApiKey` de Render; ver el README principal). **Solo para pruebas cortas**: va contra las reglas de Colab gratuito y la URL es pública (la protege solo la clave). Apáguela con la celda 7.

1. Celda 1: instala versiones fijas (`torch 2.8.0`, `transformers 4.57.6`, `coqui-tts 0.28.0`), quita `torchvision` y **reinicia la sesión sola**. Vuelva a ejecutarla: debe decir `Entorno listo`.
2. Celdas 2–4: `main.py`, Drive (opcional) y `API_KEY` (igual a `VoiceStudio__ApiKey` de Render).
3. Celda 5: apaga lo anterior, arranca la API con `sys.executable`, espera la «Prueba local: 200 OK» e imprime la URL del túnel. Péguela en el panel (A5 → «Guardar y probar»). **La URL cambia cada vez.**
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
3. ✅ (02/12) «Enviar a voces del experimento» lleva el WAV generado al procesador de Makoto (F0 con PSOLA opcional, 70 dB, MP3, SHA-256) y lo deja como voz nueva en A2.
4. Voice Studio corre en Colab (`colab/VoiceStudio_API.ipynb`) o en una PC con un túnel de Cloudflare.

## Problemas frecuentes

| Síntoma | Solución |
| --- | --- |
| `pip.exe` o `uvicorn.exe`: «Fatal error in launcher» | El `venv` se copió de otra carpeta. Vuelva a crearlo o use `venv\Scripts\python -m pip …` |
| La primera síntesis no avanza | Falta `set COQUI_TOS_AGREED=1` en la terminal de la API |
| Demucs falla con errores de torchaudio o torchcodec | `pip install torchcodec`, o mantener `torch==2.8.0` y `torchaudio==2.8.0` |
| `415 Formato no admitido` | Convierta el archivo a MP3, WAV, M4A o MP4 |
| Al arrancar la API, la CPU sube durante 1–2 min | Es la precarga de XTTS (`PRELOAD_MODEL=1`). Para evitarla: `set PRELOAD_MODEL=0` |
| «El tramo elegido queda fuera de la duración del archivo» | El inicio es mayor que la duración del archivo. Revise el inicio (mm:ss) |
| La generación tarda varios minutos | Es normal en CPU. Con GPU NVIDIA, instale la variante CUDA de torch, o use Colab |
| Colab: «You must restart the runtime» al instalar | Entorno de ejecución → Reiniciar sesión y vuelva a ejecutar desde la celda 2 |
| Colab: *CUDA out of memory* | Reinicie la sesión (XTTS usa ~4 GB de la T4) |
| Colab se desconecta | Lo que está en Drive se conserva. Vuelva a ejecutar las celdas 1 a 6 y siga |
| Colab: `OSError: Invalid cross-device link` | Use `shutil.move` y no `rename` entre `/content` y Drive (el cuaderno ya lo hace) |
| Colab con túnel: `401 API key inválida` aunque el `.env` esté bien | Sigue corriendo el uvicorn lanzado con la clave anterior (editar la celda no cambia un proceso en marcha). Ejecute `!pkill -f uvicorn; pkill -f cloudflared`, vuelva a lanzar la API con la nueva `API_KEY` y pegue la URL nueva en el panel. Prueba rápida: `Invoke-RestMethod -Uri "$U/api/voices" -Headers @{ "X-API-Key" = "<clave>" }` |
| «Could not import module 'GPT2PreTrainedModel'» al generar | Colab (o un `pip install` sin versiones) trae `transformers` 5.x, incompatible con coqui-tts. Instale las versiones fijas: `pip install "coqui-tts==0.28.0" "transformers==4.57.6"`, reinicie la sesión y vuelva a lanzar la API |
| `cannot import name 'download_url'` o `'_HAS_OPS' from 'torchvision.extension'` | Se instalaron paquetes con la API encendida (versiones mezcladas en memoria) o torchvision no corresponde a torch 2.8. `pip uninstall -y torchvision`, reinicie la sesión y vuelva a lanzar la API. El cuaderno `VoiceStudio_API.ipynb` ya lo hace |
| Panel A5: «No responde» | La API o el túnel se cerraron (p. ej. al reiniciar la sesión). Ejecute la celda 5 y pegue la URL nueva en el panel |
