"""D-16 · Pruebas del procesador del panel (procesar.py) con señales sintéticas y Praat real."""
import json
import sys
from pathlib import Path

import numpy as np
import parselmouth
import pytest

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import procesar as p  # noqa: E402


def voz(ruta: Path, f0: float, segundos: float = 3.0, amplitud: float = 0.3, fs: int = 24000) -> Path:
    """Señal armónica con un vibrato leve (la curva de F0 no es plana, como en el habla)."""
    t = np.arange(int(segundos * fs)) / fs
    fase = 2 * np.pi * np.cumsum(f0 * (1 + 0.03 * np.sin(2 * np.pi * 3 * t))) / fs
    senal = sum(np.sin(k * fase) / k for k in range(1, 9))
    parselmouth.Sound(amplitud * senal / np.max(np.abs(senal)), sampling_frequency=fs).save(str(ruta), "WAV")
    return ruta


def ejecutar(capsys, *args: str) -> tuple[int, dict]:
    codigo = p.main(list(args))
    return codigo, json.loads(capsys.readouterr().out.strip().splitlines()[-1])


def test_analizar_mide_f0_y_duracion(tmp_path, capsys):
    codigo, r = ejecutar(capsys, "analizar", "--entrada", str(voz(tmp_path / "a.wav", 210)), "--genero", "Femenino")
    assert codigo == 0 and r["ok"]
    assert abs(r["original"]["f0MedioHz"] - 210) <= 3
    assert abs(r["original"]["duracionS"] - 3.0) <= 0.05


def test_certificar_sin_psola_iguala_intensidad_y_genera_mp3(tmp_path, capsys):
    salida = tmp_path / "salida.mp3"
    codigo, r = ejecutar(capsys, "certificar", "--entrada", str(voz(tmp_path / "a.wav", 118, amplitud=0.05)),
                         "--salida", str(salida), "--genero", "Masculino")
    assert codigo == 0 and r["ok"], r
    assert salida.exists() and r["sha256"] == p.sha256(salida)
    assert abs(r["final"]["intensidadDb"] - 70) <= 1.0
    assert abs(r["final"]["f0MedioHz"] - 118) <= 3
    assert r["psola"] is False and r["observaciones"] == []


def test_certificar_con_psola_lleva_el_f0_al_objetivo_sin_cambiar_la_duracion(tmp_path, capsys):
    salida = tmp_path / "salida.mp3"
    codigo, r = ejecutar(capsys, "certificar", "--entrada", str(voz(tmp_path / "a.wav", 128)),
                         "--salida", str(salida), "--genero", "Masculino", "--f0-objetivo", "100")
    assert codigo == 0 and r["ok"], r
    assert abs(r["final"]["f0MedioHz"] - 100) <= 5
    assert abs(r["final"]["duracionS"] - r["original"]["duracionS"]) <= 0.1
    assert r["psola"] is True and r["ajusteF0"]


def test_objetivo_a_mas_de_una_octava_se_rechaza(tmp_path, capsys):
    codigo, r = ejecutar(capsys, "certificar", "--entrada", str(voz(tmp_path / "a.wav", 110)),
                         "--salida", str(tmp_path / "s.mp3"), "--genero", "Masculino", "--f0-objetivo", "290")
    assert codigo == 2 and not r["ok"] and "octava" in r["error"]


def test_silencio_se_rechaza_con_mensaje_claro(tmp_path, capsys):
    ruta = tmp_path / "silencio.wav"
    parselmouth.Sound(np.zeros(24000), sampling_frequency=24000).save(str(ruta), "WAV")
    codigo, r = ejecutar(capsys, "analizar", "--entrada", str(ruta), "--genero", "Femenino")
    assert codigo == 2 and "No se detectó voz" in r["error"]


def test_archivo_que_no_es_audio_se_rechaza(tmp_path, capsys):
    ruta = tmp_path / "falso.mp3"
    ruta.write_text("esto no es un audio")
    codigo, r = ejecutar(capsys, "analizar", "--entrada", str(ruta), "--genero", "Femenino")
    assert codigo == 2 and "No se pudo leer" in r["error"]


@pytest.mark.parametrize("genero", ["Otro", ""])
def test_genero_invalido_lo_rechaza_argparse(tmp_path, genero):
    with pytest.raises(SystemExit):
        p.main(["analizar", "--entrada", "x.wav", "--genero", genero])
