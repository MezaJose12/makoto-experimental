"""
T1-18 · Genera un CSV SINTÉTICO con el mismo formato que el Dashboard, para ensayar analisis.py antes de
tener datos reales. Los valores son inventados (incluye un efecto pequeño a propósito): NUNCA los reporte.

    python tools/analisis/datos_sinteticos.py --n 36 --salida sintetico.csv
"""
from __future__ import annotations

import argparse
import random

import numpy as np
import pandas as pd

VOCES = [("F-GRAVE", "Femenino", "Grave", 175), ("F-NEUTRA", "Femenino", "Neutra", 210),
         ("F-AGUDA", "Femenino", "Aguda", 255), ("M-GRAVE", "Masculino", "Grave", 100),
         ("M-NEUTRA", "Masculino", "Neutra", 118), ("M-AGUDA", "Masculino", "Aguda", 138)]
# Cuadrado latino de Williams para 6 condiciones (mismo que CuadradoLatino.cs)
WILLIAMS = [[0, 1, 5, 2, 4, 3], [1, 2, 0, 3, 5, 4], [2, 3, 1, 4, 0, 5],
            [3, 4, 2, 5, 1, 0], [4, 5, 3, 0, 2, 1], [5, 0, 4, 1, 3, 2]]


def generar(n: int, semilla: int = 7) -> pd.DataFrame:
    rng = np.random.default_rng(semilla)
    random.seed(semilla)
    filas = []
    for p in range(n):
        persona = rng.normal(0, 8)                       # nivel general de cada participante
        fila = p % 6
        orden = [VOCES[i] for i in WILLIAMS[fila]]
        atencion = 100 if rng.random() > .05 else 40
        edad, sexo = int(rng.integers(18, 27)), random.choice(["Femenino", "Masculino", "PrefieroNoDecir"])
        pss = [int(x) for x in rng.integers(0, 5, 4)]
        ranking = list(rng.permutation(6) + 1)
        for pos, (codigo, genero, nivel, f0) in enumerate(orden, start=1):
            efecto = (4 if genero == "Femenino" else 0) + {"Grave": 2, "Neutra": 3, "Aguda": -3}[nivel] - 0.5 * pos
            base = 60 + persona + efecto
            er = np.clip(rng.normal(base, 10, 6), 0, 100).round()
            ut = np.clip(rng.normal(base - 3, 10, 4), 0, 100).round()
            cal = np.clip(rng.normal(4.5 + efecto / 10, 1, 4), 1, 7).round()
            inten = np.clip(rng.normal(4.2 + efecto / 10, 1.1, 2), 1, 7).round()
            percibido = ("Femenina" if genero == "Femenino" else "Masculina") if rng.random() > .08 else "NoSabe"
            fila_csv = {
                "participante": f"MK-SINT{p:04d}", "fecha": "2026-12-08", "consentimiento": "v3",
                "fila_cuadrado": fila + 1, "posicion": pos, "voz": codigo, "genero_voz": genero, "nivel_f0": nivel,
                "f0_medido_hz": f0 + rng.normal(0, 1.5),
                "pets_er": er.mean(), "pets_ut": ut.mean(), "pets_total": .6 * er.mean() + .4 * ut.mean(),
                "calidez": cal.mean(), "intencion": inten.mean(), "genero_percibido": percibido,
                "tono": int(np.clip(round({"Grave": 2.5, "Neutra": 4, "Aguda": 5.5}[nivel] + rng.normal(0, .8)), 1, 7)),
                "naturalidad": int(rng.integers(3, 7)), "escucha_completa": 1, "pista_verificada": 1,
                "puesto_ranking": ranking[pos - 1], "comentario": "",
                **{f"pets_e{i + 1}": er[i] for i in range(6)}, **{f"pets_u{i + 1}": ut[i] for i in range(4)},
                **{f"cal_{i + 1}": cal[i] for i in range(4)}, "int_1": inten[0], "int_2": inten[1],
                "atn_1": atencion if pos == 3 else "", "edad": edad, "sexo": sexo, "carrera": "", "semestre": "",
                "experiencia_voz": int(rng.integers(1, 6)), **{f"pss_{i + 1}": pss[i] for i in range(4)},
                "pss_total": pss[0] + (4 - pss[1]) + (4 - pss[2]) + pss[3],
                "congruencia_genero": "", "atencion_valor": atencion, "atencion_ok": int(atencion >= 90),
                "pregunta_abierta": random.choice(["El tono más cálido y pausado", "La velocidad y que sonara natural",
                                                   "La voz grave me pareció más cercana", ""]),
                "observaciones": "", "duracion_min": round(rng.normal(23, 4), 1),
            }
            filas.append(fila_csv)
    return pd.DataFrame(filas)


if __name__ == "__main__":
    a = argparse.ArgumentParser(description="CSV sintético de Makoto (solo para ensayar el análisis).")
    a.add_argument("--n", type=int, default=36)
    a.add_argument("--salida", default="sintetico.csv")
    args = a.parse_args()
    generar(args.n).to_csv(args.salida, index=False, encoding="utf-8-sig")
    print(f"CSV sintético: {args.salida} ({args.n} participantes). No contiene datos reales.")
