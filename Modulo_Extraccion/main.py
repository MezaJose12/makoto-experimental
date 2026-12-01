"""
Voice Studio API (FastAPI)

Instalación (Python 3.11, con el entorno virtual activado):
    pip install -r requirements.txt
    (requiere FFmpeg instalado y en el PATH)

Ejecutar (CMD de Windows):
    set API_KEY=tu-clave
    set COQUI_TOS_AGREED=1
    python -m uvicorn main:app --port 8000

D-15 (01/12/2026): correcciones antes de integrarlo en Makoto (Tarjeta 4 · pantalla A5):
  1. Los ids de voz y de trabajo se validan (antes DELETE /api/voices/.. podía borrar toda la carpeta data).
  2. La clave solo se acepta en la cabecera X-API-Key (se quitó ?key=, que quedaba en registros e historial).
  3. Semilla fija por síntesis: la misma voz + guion + semilla produce el mismo audio (reproducible).
  4. Velocidad ajustable (speed) para igualar la duración con las demás voces del experimento (±1 s).
  5. Metadatos completos (origen de la muestra, motor y versiones, parámetros, SHA-256) para la tesis.
  6. Los trabajos se guardan también en disco: si la API se reinicia, el estado de los terminados no se pierde.
  7. Tamaño máximo de subida y extensiones permitidas.

Cambios del equipo integrados (01/12/2026):
  · Tramo de la muestra (start + duration): se elige qué parte del audio o video se usa como referencia.
  · Precarga del modelo al arrancar (PRELOAD_MODEL=1 por defecto) para que la primera generación no espere.
Documentación OpenAPI (para generar clientes en .NET): http://localhost:8000/docs
"""
import hashlib
import json
import os
import re
import shutil
import subprocess
import sys
import threading
import time
import uuid
from contextlib import asynccontextmanager
from datetime import datetime, timezone
from pathlib import Path

import numpy as np
from fastapi import (BackgroundTasks, Depends, FastAPI, File, Form, Header,
                     HTTPException, UploadFile)
from fastapi.middleware.cors import CORSMiddleware
from fastapi.responses import FileResponse
from pydantic import BaseModel, Field

DATA = Path(os.getenv("DATA_DIR", "data"))
# D-15: "jobs" guarda el estado de cada trabajo terminado (sobrevive a reinicios)
for sub in ("voices", "out", "jobs"):
    (DATA / sub).mkdir(parents=True, exist_ok=True)

API_KEY = os.getenv("API_KEY", "")  # vacío = sin autenticación (solo desarrollo)
ORIGINS = os.getenv("CORS_ORIGINS", "http://localhost:5173,http://localhost:3000").split(",")
MAX_SAMPLE_SECONDS = int(os.getenv("MAX_SAMPLE_SECONDS", "90"))  # XTTS solo usa ~30 s de referencia
# D-15: límite de subida (un video largo puede llenar el disco) y formatos que ffmpeg debe recibir
MAX_UPLOAD_MB = int(os.getenv("MAX_UPLOAD_MB", "500"))
EXTENSIONES = {".wav", ".mp3", ".m4a", ".aac", ".ogg", ".flac", ".webm", ".mp4", ".mov", ".mkv", ".avi"}
# D-15: ids que genera la propia API (uuid4 de 12 caracteres hexadecimales). Todo lo demás se rechaza.
ID_VALIDO = re.compile(r"^[0-9a-f]{12}$")
MOTOR = "xtts_v2"
MODELO = "tts_models/multilingual/multi-dataset/xtts_v2"


def auth(x_api_key: str = Header(default="")):
    """D-15: la clave solo viaja en la cabecera X-API-Key.
    (Antes también se aceptaba ?key=, pero la URL queda en registros, historial y proxies.)
    Makoto descarga los audios desde su servidor; el navegador nunca ve esta clave."""
    if API_KEY and x_api_key != API_KEY:
        raise HTTPException(401, "API key inválida")


def validar_id(valor: str, que: str = "Recurso") -> str:
    """D-15: impide rutas como «..» o «../out/x» (antes DELETE /api/voices/.. borraba data/ completa)."""
    if not ID_VALIDO.fullmatch(valor or ""):
        raise HTTPException(404, f"{que} no encontrado")
    return valor


def sha256(p: Path) -> str:
    h = hashlib.sha256()
    with p.open("rb") as f:
        for bloque in iter(lambda: f.read(1 << 20), b""):
            h.update(bloque)
    return h.hexdigest()


def ahora_iso() -> str:
    return datetime.now(timezone.utc).isoformat(timespec="seconds")


def versiones() -> dict:
    """D-15: versiones exactas de las librerías que produjeron el audio (reproducibilidad)."""
    from importlib.metadata import PackageNotFoundError, version
    out = {"python": sys.version.split()[0]}
    for paquete in ("coqui-tts", "torch", "demucs"):
        try:
            out[paquete] = version(paquete)
        except PackageNotFoundError:
            out[paquete] = None
    return out


JOBS: dict[str, dict] = {}
TTS_LOCK = threading.Lock()  # una generación a la vez (evita saturar GPU/RAM)
_tts = None
_latents: dict = {}  # huella de cada voz (se calcula una sola vez)


@asynccontextmanager
async def lifespan(_app):
    """Precarga el modelo en segundo plano al arrancar, para que la primera generación no espere.
    Desactívela con PRELOAD_MODEL=0 si necesita toda la CPU para otra cosa (o en las pruebas).
    (Equipo, 01/12/2026. D-15: se usa «lifespan» porque @app.on_event está obsoleto en FastAPI.)"""
    def cargar():
        with TTS_LOCK:
            try:
                get_tts()
            except Exception as e:  # sin modelo la API sigue funcionando: se cargará en la primera síntesis
                print("No se pudo precargar el modelo:", e)
    if os.getenv("PRELOAD_MODEL", "1") == "1":
        threading.Thread(target=cargar, daemon=True).start()
    yield


app = FastAPI(title="Voice Studio API", version="1.2", dependencies=[Depends(auth)], lifespan=lifespan)
app.add_middleware(CORSMiddleware, allow_origins=ORIGINS, allow_methods=["*"], allow_headers=["*"])


# ---------- Tareas y tiempo restante ----------
def new_job() -> str:
    jid = uuid.uuid4().hex[:12]
    JOBS[jid] = {"id": jid, "status": "queued", "result": None, "error": None,
                 "progress": 0, "stage": "En cola", "elapsed": 0, "eta": None,
                 "started": time.time()}
    return jid


def progress(job: str, pct: float, stage: str, t0: float | None = None):
    """Actualiza el avance (0-100) y estima los segundos restantes.

    Estimación: tiempo transcurrido / avance * avance pendiente.
    t0 permite medir desde otro instante (p. ej. después de cargar el modelo).
    Con menos del 3 % de avance no hay datos suficientes, así que eta = None.
    """
    j = JOBS[job]
    now = time.time()
    pct = max(0.0, min(99.0, pct))
    spent = now - (t0 or j["started"])
    eta = round(spent * (100 - pct) / pct) if pct >= 3 else None
    j.update(progress=round(pct), stage=stage, elapsed=round(now - j["started"]), eta=eta)


def guardar_job(job: str):
    """D-15: el estado final queda en data/jobs/{id}.json; si la API se reinicia, se sigue consultando."""
    (DATA / "jobs" / f"{job}.json").write_text(json.dumps(JOBS[job], ensure_ascii=False))


def finish(job: str, result: dict):
    j = JOBS[job]
    j.update(status="done", result=result, progress=100, stage="Listo", eta=0,
             elapsed=round(time.time() - j["started"]))
    guardar_job(job)


def fail(job: str, message: str):
    j = JOBS[job]
    j.update(status="error", error=message, eta=None, elapsed=round(time.time() - j["started"]))
    guardar_job(job)


# ---------- Utilidades ----------
def run(cmd: list[str]):
    r = subprocess.run(cmd, capture_output=True, text=True)
    if r.returncode:
        raise RuntimeError((r.stderr or r.stdout)[-600:])


def run_demucs(raw: Path, out: Path, on_pct):
    """Ejecuta Demucs y lee su barra de progreso (stderr) para informar el porcentaje."""
    p = subprocess.Popen(
        [sys.executable, "-m", "demucs", "--two-stems=vocals", "--shifts", "0", "--overlap", "0.1", "-o", str(out), str(raw)],
        stderr=subprocess.PIPE, stdout=subprocess.DEVNULL)
    tail = b""
    while chunk := p.stderr.read1(64):
        tail = (tail + chunk)[-600:]
        found = re.findall(rb"(\d{1,3})%\|", tail)
        if found:
            on_pct(min(int(found[-1]), 100))
    if p.wait():
        raise RuntimeError(tail.decode(errors="ignore")[-600:])


def duration(p: Path) -> float:
    r = subprocess.run(
        ["ffprobe", "-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0", str(p)],
        capture_output=True, text=True)
    return round(float(r.stdout.strip() or 0), 1)


def get_tts():
    global _tts
    if _tts is None:
        import torch
        from TTS.api import TTS
        torch.set_num_threads(int(os.getenv("TORCH_THREADS") or max(1, (os.cpu_count() or 8) // 2)))
        _tts = TTS(MODELO).to(
            "cuda" if torch.cuda.is_available() else "cpu")
    return _tts


def split_text(text: str, limit: int = 230) -> list[str]:
    """Divide el guion en trozos cortos (XTTS rinde mejor con frases breves)."""
    chunks, cur = [], ""
    for s in re.split(r"(?<=[.!?…])\s+", text.strip()):
        while len(s) > limit:
            cut = max(s.rfind(", ", 0, limit), s.rfind(" ", 0, limit), 1)
            if cur:
                chunks.append(cur)
                cur = ""
            chunks.append(s[:cut + 1].strip())
            s = s[cut + 1:].strip()
        if len(cur) + len(s) + 1 <= limit:
            cur = f"{cur} {s}".strip()
        else:
            if cur:
                chunks.append(cur)
            cur = s
    if cur:
        chunks.append(cur)
    return [c for c in chunks if c]


# ---------- Extracción de voz ----------
def extract_voice(src: Path, dst: Path, isolate: bool, on, start: float = 0, length: float = MAX_SAMPLE_SECONDS):
    raw = dst.with_suffix(".raw.wav")
    on(2, "Extrayendo el audio…")
    # Equipo (01/12): solo el tramo elegido (desde «start», «length» segundos)
    run(["ffmpeg", "-y", "-ss", str(start), "-i", str(src), "-vn", "-t", str(length),
         "-ac", "1", "-ar", "24000", str(raw)])
    if duration(raw) < 1:
        raise RuntimeError("El tramo elegido queda fuera de la duración del archivo.")
    if isolate:  # separa la voz de música/ruido con Demucs
        out = dst.parent / "demucs"
        on(10, "Separando la voz del fondo…")
        run_demucs(raw, out, lambda p: on(10 + p * 0.8, "Separando la voz del fondo…"))
        on(92, "Limpiando y normalizando…")
        vocals = next(out.rglob("vocals.wav"))
        run(["ffmpeg", "-y", "-i", str(vocals), "-ac", "1", "-ar", "24000", "-af",
             "silenceremove=start_periods=1:start_threshold=-45dB,loudnorm", str(dst)])
        shutil.rmtree(out, ignore_errors=True)
    else:
        on(50, "Limpiando y normalizando…")
        run(["ffmpeg", "-y", "-i", str(raw), "-af", "highpass=f=80,afftdn=nf=-25,loudnorm", str(dst)])
    raw.unlink(missing_ok=True)


def make_voice(job: str, vid: str, name: str, src: Path, isolate: bool, origin: str, archivo: str,
               start: float = 0.0, length: float = MAX_SAMPLE_SECONDS):
    JOBS[job]["status"] = "processing"
    d = src.parent
    try:
        extract_voice(src, d / "sample.wav", isolate, lambda p, s: progress(job, p, s), start, length)
        # D-15: trazabilidad de la muestra (origen, archivo, procesamiento y huellas) para la Metodología
        meta = {"id": vid, "name": name, "duration": duration(d / "sample.wav"),
                "origin": origin, "source_file": archivo, "source_sha256": JOBS[job].get("source_sha256"),
                "isolated": isolate, "separator": "demucs htdemucs (vocals)" if isolate else None,
                # D-15: tramo usado (equipo, 01/12): permite repetir exactamente la misma extracción
                "segment": {"start": start, "duration": length},
                "max_sample_seconds": MAX_SAMPLE_SECONDS, "sample_sha256": sha256(d / "sample.wav"),
                "created": ahora_iso(), "versions": versiones()}
        (d / "meta.json").write_text(json.dumps(meta, ensure_ascii=False))
        src.unlink(missing_ok=True)
        finish(job, meta)
    except Exception as e:
        shutil.rmtree(d, ignore_errors=True)
        fail(job, f"No se pudo extraer la voz: {e}")


@app.post("/api/voices", status_code=202)
async def create_voice(bg: BackgroundTasks, file: UploadFile = File(...), name: str = Form(...),
                       consent: bool = Form(...), isolate: bool = Form(True), origin: str = Form(""),
                       start: float = Form(0), duration: float = Form(MAX_SAMPLE_SECONDS)):
    if not consent:
        raise HTTPException(400, "Debes confirmar que tienes permiso para usar esta voz.")
    if not name.strip():
        raise HTTPException(400, "Escribe un nombre para la voz.")
    # D-15: solo formatos de audio o video conocidos y con tamaño acotado
    ext = Path(file.filename or "").suffix.lower()
    if ext not in EXTENSIONES:
        raise HTTPException(415, f"Formato no admitido ({ext or 'sin extensión'}). Use: {', '.join(sorted(EXTENSIONES))}")
    if file.size is not None and file.size > MAX_UPLOAD_MB * 1024 * 1024:
        raise HTTPException(413, f"El archivo supera {MAX_UPLOAD_MB} MB.")
    # Equipo (01/12): tramo dentro de límites (mínimo 5 s, máximo MAX_SAMPLE_SECONDS)
    start = max(0.0, start)
    duration = max(5.0, min(duration, MAX_SAMPLE_SECONDS))  # aquí «duration» es el largo del tramo (campo del formulario)
    vid = uuid.uuid4().hex[:12]
    d = DATA / "voices" / vid
    d.mkdir()
    src = d / ("source" + ext)
    with src.open("wb") as f:
        shutil.copyfileobj(file.file, f)
    if src.stat().st_size > MAX_UPLOAD_MB * 1024 * 1024:
        shutil.rmtree(d, ignore_errors=True)
        raise HTTPException(413, f"El archivo supera {MAX_UPLOAD_MB} MB.")
    job = new_job()
    JOBS[job]["source_sha256"] = sha256(src)  # D-15: huella del archivo original (antes de borrarlo)
    bg.add_task(make_voice, job, vid, name.strip()[:80], src, isolate, origin.strip()[:300],
                Path(file.filename or "").name[:200], start, duration)
    return {"job_id": job, "voice_id": vid}


@app.get("/api/voices")
def list_voices():
    return [json.loads(p.read_text()) for p in sorted((DATA / "voices").glob("*/meta.json"))]


@app.get("/api/voices/{vid}/sample")
def voice_sample(vid: str):
    p = DATA / "voices" / validar_id(vid, "Voz") / "sample.wav"
    if not p.exists():
        raise HTTPException(404, "Voz no encontrada")
    return FileResponse(p, media_type="audio/wav")


@app.delete("/api/voices/{vid}")
def delete_voice(vid: str):
    d = DATA / "voices" / validar_id(vid, "Voz")
    if not d.exists():
        raise HTTPException(404, "Voz no encontrada")
    shutil.rmtree(d)
    _latents.pop(vid, None)
    return {"ok": True}


# ---------- Síntesis ----------
class SpeechRequest(BaseModel):
    # D-15: solo ids generados por la API (evita rutas como «../out/x»)
    voice_id: str = Field(pattern=r"^[0-9a-f]{12}$")
    text: str = Field(min_length=1, max_length=5000)
    language: str = Field("es", pattern=r"^[a-z]{2}(-[a-z]{2})?$")
    # D-15: misma semilla + misma voz + mismo guion = mismo audio (se puede regenerar una pista del estudio)
    seed: int = Field(42, ge=0, le=2**31 - 1)
    # D-15: velocidad del habla (XTTS); sirve para igualar la duración con las otras voces (±1 s)
    speed: float = Field(1.0, ge=0.5, le=2.0)


def speak(job: str, req: SpeechRequest):
    JOBS[job]["status"] = "processing"
    try:
        import soundfile as sf
        sample = DATA / "voices" / req.voice_id / "sample.wav"
        out = DATA / "out" / f"{job}.wav"
        chunks = split_text(req.text)
        total = sum(len(c) for c in chunks)

        progress(job, 0, "Esperando turno…")
        with TTS_LOCK:
            import random

            import torch
            progress(job, 0, "Cargando el modelo de voz…")
            tts = get_tts()
            rate = tts.synthesizer.output_sample_rate
            model = tts.synthesizer.tts_model
            if req.voice_id not in _latents:
                progress(job, 0, "Analizando la voz…")
                _latents[req.voice_id] = model.get_conditioning_latents(
                    audio_path=[str(sample)], gpt_cond_len=30, gpt_cond_chunk_len=4, max_ref_length=30)
            cond, emb = _latents[req.voice_id]
            pause = np.zeros(int(0.25 * rate), dtype="float32")
            parts, done, t0 = [], 0, time.time()  # el tiempo se mide desde que el modelo está listo
            progress(job, 0, "Generando audio…", t0)
            # D-15: semilla fija en todas las fuentes de azar que usa XTTS (muestreo del GPT)
            random.seed(req.seed)
            np.random.seed(req.seed)
            torch.manual_seed(req.seed)
            for c in chunks:
                wav = model.inference(c, req.language, cond, emb, enable_text_splitting=False,
                                      speed=req.speed)["wav"]
                parts += [np.asarray(wav, dtype="float32"), pause]
                done += len(c)
                progress(job, 100 * done / total, "Generando audio…", t0)
        sf.write(str(out), np.concatenate(parts), rate)
        # D-15: metadatos de la pista generada (Makoto los guarda junto a la certificación)
        voz = json.loads((DATA / "voices" / req.voice_id / "meta.json").read_text())
        meta = {"job_id": job, "engine": MOTOR, "model": MODELO, "voice_id": req.voice_id,
                "voice_name": voz.get("name"), "voice_origin": voz.get("origin"),
                "sample_sha256": voz.get("sample_sha256"), "text": req.text,
                "text_sha256": hashlib.sha256(req.text.encode("utf-8")).hexdigest(),
                "language": req.language, "seed": req.seed, "speed": req.speed,
                "chunks": len(chunks), "pause_s": 0.25, "sample_rate": rate,
                "device": "cuda" if torch.cuda.is_available() else "cpu",
                "duration": duration(out), "audio_sha256": sha256(out),
                "created": ahora_iso(), "versions": versiones()}
        (DATA / "out" / f"{job}.json").write_text(json.dumps(meta, ensure_ascii=False))
        finish(job, {"audio_url": f"/api/audio/{job}", "meta_url": f"/api/audio/{job}/meta",
                     "duration": meta["duration"], "audio_sha256": meta["audio_sha256"]})
    except Exception as e:
        fail(job, f"No se pudo generar el audio: {e}")


@app.post("/api/speech", status_code=202)
def create_speech(req: SpeechRequest, bg: BackgroundTasks):
    if not (DATA / "voices" / req.voice_id / "sample.wav").exists():
        raise HTTPException(404, "Voz no encontrada")
    job = new_job()
    bg.add_task(speak, job, req)
    return {"job_id": job}


@app.get("/api/jobs/{job}")
def get_job(job: str):
    validar_id(job, "Tarea")
    j = JOBS.get(job)
    if not j:
        # D-15: tras un reinicio, el estado de los trabajos terminados se lee del disco
        guardado = DATA / "jobs" / f"{job}.json"
        if guardado.exists():
            return json.loads(guardado.read_text())
        raise HTTPException(404, "Tarea no encontrada")
    if j["status"] in ("queued", "processing"):
        j["elapsed"] = round(time.time() - j["started"])
    return j


@app.get("/api/audio/{job}")
def get_audio(job: str):
    p = DATA / "out" / f"{validar_id(job, 'Audio')}.wav"
    if not p.exists():
        raise HTTPException(404, "Audio no encontrado")
    return FileResponse(p, media_type="audio/wav")


@app.get("/api/audio/{job}/meta")
def get_audio_meta(job: str):
    """D-15: metadatos de la pista generada (voz, origen, semilla, velocidad, versiones y SHA-256)."""
    p = DATA / "out" / f"{validar_id(job, 'Audio')}.json"
    if not p.exists():
        raise HTTPException(404, "Metadatos no encontrados")
    return json.loads(p.read_text())
