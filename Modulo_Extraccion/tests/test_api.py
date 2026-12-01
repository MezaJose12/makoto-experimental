"""D-15: pruebas de la API sin descargar modelos (XTTS, Demucs y ffmpeg se simulan).
Ejecutar desde Modulo_Extraccion:  python -m pytest -q tests"""
import importlib
import json
import sys
from pathlib import Path

import numpy as np
import pytest
from fastapi.testclient import TestClient

RAIZ = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(RAIZ))


@pytest.fixture()
def app(tmp_path, monkeypatch):
    monkeypatch.setenv("DATA_DIR", str(tmp_path / "data"))
    monkeypatch.setenv("API_KEY", "clave-prueba")
    monkeypatch.setenv("PRELOAD_MODEL", "0")   # las pruebas no cargan XTTS (2 GB)
    import main
    main = importlib.reload(main)

    # Extracción simulada: copia el archivo subido como sample.wav y recuerda el tramo pedido
    def extract_voice(src, dst, isolate, on, start=0, length=90):
        main.ULTIMO_TRAMO = (start, length)
        dst.write_bytes(src.read_bytes())
    monkeypatch.setattr(main, "extract_voice", extract_voice)
    monkeypatch.setattr(main, "duration", lambda p: 1.0)
    return main


def cliente(main, clave="clave-prueba"):
    return TestClient(main.app, headers={"X-API-Key": clave} if clave else {})


def crear_voz(c, nombre="Voz de prueba"):
    r = c.post("/api/voices", files={"file": ("muestra.wav", b"RIFF-datos", "audio/wav")},
               data={"name": nombre, "consent": "true", "isolate": "false", "origin": "Grabación propia"})
    assert r.status_code == 202, r.text
    return r.json()


def test_sin_clave_responde_401(app):
    assert cliente(app, None).get("/api/voices").status_code == 401


def test_clave_en_la_url_ya_no_sirve(app):
    assert cliente(app, None).get("/api/voices?key=clave-prueba").status_code == 401


@pytest.mark.parametrize("ruta", ["/api/voices/..", "/api/voices/abc", "/api/voices/ZZZZZZZZZZZZ"])
def test_delete_con_id_invalido_no_borra_nada(app, ruta):
    c = cliente(app)
    crear_voz(c)
    assert c.delete(ruta).status_code == 404
    assert len(c.get("/api/voices").json()) == 1          # la voz sigue ahí


def test_speech_rechaza_voice_id_con_ruta(app):
    r = cliente(app).post("/api/speech", json={"voice_id": "../out/x", "text": "Hola"})
    assert r.status_code == 422


def test_rechaza_formatos_no_admitidos(app):
    r = cliente(app).post("/api/voices", files={"file": ("virus.exe", b"MZ", "application/octet-stream")},
                          data={"name": "x", "consent": "true"})
    assert r.status_code == 415


def test_sin_consentimiento_responde_400(app):
    r = cliente(app).post("/api/voices", files={"file": ("a.wav", b"x", "audio/wav")},
                          data={"name": "x", "consent": "false"})
    assert r.status_code == 400


def test_voz_guarda_origen_y_huellas(app):
    c = cliente(app)
    ids = crear_voz(c)
    job = c.get(f"/api/jobs/{ids['job_id']}").json()
    assert job["status"] == "done"
    meta = c.get("/api/voices").json()[0]
    assert meta["origin"] == "Grabación propia"
    assert len(meta["sample_sha256"]) == 64 and len(meta["source_sha256"]) == 64


def test_trabajo_terminado_sobrevive_a_un_reinicio(app):
    c = cliente(app)
    ids = crear_voz(c)
    app.JOBS.clear()                                       # simula reiniciar la API
    assert c.get(f"/api/jobs/{ids['job_id']}").json()["status"] == "done"


def test_sintesis_usa_semilla_y_velocidad_y_guarda_metadatos(app, monkeypatch):
    llamadas = []

    class Modelo:
        def get_conditioning_latents(self, **kw):
            return "cond", "emb"

        def inference(self, texto, idioma, cond, emb, enable_text_splitting, speed):
            import torch
            llamadas.append({"speed": speed, "azar": float(torch.rand(1))})
            return {"wav": np.zeros(240, dtype="float32")}

    class Sintetizador:
        output_sample_rate = 24000
        tts_model = Modelo()

    class TTS:
        synthesizer = Sintetizador()

    pytest.importorskip("torch")
    monkeypatch.setattr(app, "get_tts", lambda: TTS())
    c = cliente(app)
    voz = crear_voz(c)["voice_id"]
    r1 = c.post("/api/speech", json={"voice_id": voz, "text": "Hola. ¿Cómo estás?", "seed": 7, "speed": 1.1}).json()
    r2 = c.post("/api/speech", json={"voice_id": voz, "text": "Hola. ¿Cómo estás?", "seed": 7, "speed": 1.1}).json()
    assert llamadas[0] == llamadas[1]                      # misma semilla → mismo azar
    assert llamadas[0]["speed"] == 1.1
    meta = c.get(f"/api/audio/{r1['job_id']}/meta").json()
    assert meta["seed"] == 7 and meta["speed"] == 1.1 and meta["voice_origin"] == "Grabación propia"
    assert len(meta["audio_sha256"]) == 64
    assert c.get(f"/api/audio/{r2['job_id']}").headers["content-type"] == "audio/wav"


@pytest.mark.parametrize("inicio, largo, esperado", [("12.5", "30", (12.5, 30.0)), ("-3", "2", (0.0, 5.0)), ("0", "500", (0.0, 90.0))])
def test_tramo_se_acota_y_queda_en_los_metadatos(app, inicio, largo, esperado):
    c = cliente(app)
    r = c.post("/api/voices", files={"file": ("m.wav", b"RIFF", "audio/wav")},
               data={"name": "x", "consent": "true", "isolate": "false", "start": inicio, "duration": largo})
    assert r.status_code == 202
    assert app.ULTIMO_TRAMO == esperado                     # mínimo 5 s, máximo MAX_SAMPLE_SECONDS, inicio ≥ 0
    meta = c.get("/api/voices").json()[0]
    assert (meta["segment"]["start"], meta["segment"]["duration"]) == esperado
