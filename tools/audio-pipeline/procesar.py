"""
D-16 · Procesador de pistas para el panel (pantallas A2–A4). Lo ejecuta la API de Makoto en Render.

La API guarda el archivo subido en una carpeta temporal y llama a este script. El script responde
con UNA línea JSON en stdout: {"ok": true, ...} o {"ok": false, "error": "..."}.

Mismo procedimiento que certificar.py (T2-04), pero para una sola pista:
  1. Decodifica cualquier audio (MP3, WAV, M4A, OGG…) a WAV mono con ffmpeg.
  2. Mide el original con Praat: F0 (media, DE, mín., máx.), duración e intensidad.
  3. Opcional (--f0-objetivo): lleva el F0 medio al objetivo con PSOLA (Praat: Manipulation →
     PitchTier × factor → overlap-add). Conserva la entonación: toda la curva se multiplica por igual.
  4. Iguala la intensidad media (Praat: Scale intensity) y comprueba que no sature.
  5. Convierte a MP3 y mide el MP3 FINAL, que es lo que escucha el participante.
  6. Calcula la huella SHA-256.

Uso:
    python procesar.py analizar   --entrada voz.wav --genero Femenino
    python procesar.py certificar --entrada voz.m4a --salida voz.mp3 --genero Masculino \
        [--f0-objetivo 118] [--intensidad 70] [--kbps 128] [--precision 2] [--intentos 3]
"""
from __future__ import annotations

import argparse
import hashlib
import json
import subprocess
import sys
import tempfile
from pathlib import Path

import imageio_ffmpeg
import parselmouth
from parselmouth.praat import call

# Rango de búsqueda del F0 en Praat según el género de la voz (igual que config.json → rangoPraatHz)
RANGO_PRAAT_HZ = {"Femenino": (100.0, 500.0), "Masculino": (70.0, 300.0)}
PICO_MAXIMO = 0.99
DURACION_MAXIMA_S = 180.0


class ErrorProceso(Exception):
    """Error que se muestra tal cual al administrador (sin rutas ni trazas internas)."""


def ffmpeg(*args: str) -> None:
    r = subprocess.run([imageio_ffmpeg.get_ffmpeg_exe(), "-y", "-loglevel", "error", *args],
                       capture_output=True, text=True)
    if r.returncode != 0:
        raise ErrorProceso("No se pudo leer el audio. Use un archivo WAV, MP3, M4A u OGG válido.")


def decodificar(entrada: Path, destino: Path) -> Path:
    """Cualquier formato → WAV mono, 44,1 kHz, 16 bits (sin video)."""
    ffmpeg("-i", str(entrada), "-vn", "-ac", "1", "-ar", "44100", "-sample_fmt", "s16", str(destino))
    return destino


def medir(sonido: parselmouth.Sound, genero: str) -> dict:
    piso, techo = RANGO_PRAAT_HZ[genero]
    pitch = sonido.to_pitch(pitch_floor=piso, pitch_ceiling=techo)
    valores = {
        "f0MedioHz": call(pitch, "Get mean", 0, 0, "Hertz"),
        "f0DesviacionHz": call(pitch, "Get standard deviation", 0, 0, "Hertz"),
        "f0MinimoHz": call(pitch, "Get minimum", 0, 0, "Hertz", "Parabolic"),
        "f0MaximoHz": call(pitch, "Get maximum", 0, 0, "Hertz", "Parabolic"),
        "duracionS": sonido.duration,
        "intensidadDb": call(sonido, "Get intensity (dB)"),
    }
    if valores["f0MedioHz"] != valores["f0MedioHz"]:  # NaN: Praat no encontró tramos con voz
        raise ErrorProceso("No se detectó voz en el audio (¿está en silencio o es solo música?).")
    return {k: round(float(v), 2) for k, v in valores.items()}


def psola(sonido: parselmouth.Sound, genero: str, factor: float) -> parselmouth.Sound:
    """Multiplica toda la curva de F0 por «factor» sin cambiar la duración (PSOLA de Praat)."""
    piso, techo = RANGO_PRAAT_HZ[genero]
    manipulacion = call(sonido, "To Manipulation", 0.01, piso, techo)
    curva = call(manipulacion, "Extract pitch tier")
    call(curva, "Multiply frequencies", sonido.xmin, sonido.xmax, factor)
    call([curva, manipulacion], "Replace pitch tier")
    return call(manipulacion, "Get resynthesis (overlap-add)")


def ajustar_f0(sonido: parselmouth.Sound, genero: str, objetivo: float, precision: float,
               intentos: int) -> tuple[parselmouth.Sound, list[dict]]:
    """Corrige el factor con el error medido hasta quedar a ±precision Hz (como la calibración de T2-03)."""
    historial, actual, factor_total = [], sonido, 1.0
    mejor = (abs(medir(sonido, genero)["f0MedioHz"] - objetivo), sonido, 1.0)
    for _ in range(intentos):
        f0 = medir(actual, genero)["f0MedioHz"]
        factor = objetivo / f0
        if not 0.5 <= factor_total * factor <= 2.0:
            raise ErrorProceso(f"El F0 objetivo ({objetivo:g} Hz) está demasiado lejos del original "
                               f"({f0:.1f} Hz): más de una octava. Elija otro objetivo o grabe de nuevo.")
        # Siempre desde el original: encadenar resíntesis acumula artefactos
        factor_total *= factor
        actual = psola(sonido, genero, factor_total)
        medido = medir(actual, genero)["f0MedioHz"]
        historial.append({"factor": round(factor_total, 4), "f0MedidoHz": medido})
        if abs(medido - objetivo) < mejor[0]:
            mejor = (abs(medido - objetivo), actual, factor_total)
        if abs(medido - objetivo) <= precision:
            break
    return mejor[1], historial


def sha256(ruta: Path) -> str:
    return hashlib.sha256(ruta.read_bytes()).hexdigest()


def comando_analizar(a: argparse.Namespace) -> dict:
    with tempfile.TemporaryDirectory() as tmp:
        wav = decodificar(Path(a.entrada), Path(tmp) / "original.wav")
        sonido = parselmouth.Sound(str(wav))
        if sonido.duration > DURACION_MAXIMA_S:
            raise ErrorProceso(f"El audio dura {sonido.duration:.0f} s; el máximo es {DURACION_MAXIMA_S:.0f} s.")
        return {"original": medir(sonido, a.genero)}


def comando_certificar(a: argparse.Namespace) -> dict:
    salida = Path(a.salida)
    with tempfile.TemporaryDirectory() as tmp:
        wav = decodificar(Path(a.entrada), Path(tmp) / "original.wav")
        sonido = parselmouth.Sound(str(wav))
        if sonido.duration > DURACION_MAXIMA_S:
            raise ErrorProceso(f"El audio dura {sonido.duration:.0f} s; el máximo es {DURACION_MAXIMA_S:.0f} s.")
        original = medir(sonido, a.genero)

        historial: list[dict] = []
        if a.f0_objetivo:
            sonido, historial = ajustar_f0(sonido, a.genero, a.f0_objetivo, a.precision, a.intentos)

        call(sonido, "Scale intensity", a.intensidad)
        pico = float(abs(sonido.values).max())
        igualada = Path(tmp) / "igualada.wav"
        sonido.save(str(igualada), "WAV")

        salida.parent.mkdir(parents=True, exist_ok=True)
        ffmpeg("-i", str(igualada), "-codec:a", "libmp3lame", "-b:a", f"{a.kbps}k", "-ac", "1", str(salida))
        final = medir(parselmouth.Sound(str(salida)), a.genero)

    observaciones = []
    if pico > PICO_MAXIMO:
        observaciones.append(f"Satura al igualar a {a.intensidad:g} dB (pico {pico:.2f}).")
    return {
        "original": original,
        "final": final,
        "psola": bool(a.f0_objetivo),
        "ajusteF0": historial,
        "picoNormalizado": round(pico, 3),
        "sha256": sha256(salida),
        "bytes": salida.stat().st_size,
        "observaciones": observaciones,
        "herramientas": {"praat": parselmouth.PRAAT_VERSION, "parselmouth": parselmouth.__version__},
    }


def main(argv: list[str] | None = None) -> int:
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = p.add_subparsers(dest="comando", required=True)
    for nombre in ("analizar", "certificar"):
        s = sub.add_parser(nombre)
        s.add_argument("--entrada", required=True)
        s.add_argument("--genero", required=True, choices=list(RANGO_PRAAT_HZ))
    c = sub.choices["certificar"]
    c.add_argument("--salida", required=True)
    c.add_argument("--f0-objetivo", type=float, default=None)
    c.add_argument("--intensidad", type=float, default=70.0)
    c.add_argument("--kbps", type=int, default=128, choices=[96, 128, 160, 192, 256, 320])
    c.add_argument("--precision", type=float, default=2.0)
    c.add_argument("--intentos", type=int, default=3)
    a = p.parse_args(argv)

    try:
        resultado = comando_analizar(a) if a.comando == "analizar" else comando_certificar(a)
        print(json.dumps({"ok": True, **resultado}, ensure_ascii=False))
        return 0
    except ErrorProceso as e:
        print(json.dumps({"ok": False, "error": str(e)}, ensure_ascii=False))
        return 2
    except Exception as e:  # noqa: BLE001 — la API muestra un mensaje genérico; el detalle va al log
        print(json.dumps({"ok": False, "error": "Error interno al procesar el audio."}, ensure_ascii=False))
        print(f"{type(e).__name__}: {e}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    sys.exit(main())
