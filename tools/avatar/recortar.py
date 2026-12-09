"""D-25 · Recorta las hojas de expresiones (3 × 3) en los 9 cuadros del avatar del agente.

Uso (desde la raíz del repo):  python tools/avatar/recortar.py
Lee tools/avatar/hoja-chica.png y hoja-chico.png y escribe
frontend/makoto-pwa/src/assets/avatar/<personaje>-<cuadro>.webp (320 × 320, ~8 KB cada uno).
Alinea cada cuadro con el primero (correlación de fase) para que la cara no «salte» al cambiar la boca.
Requiere: pip install pillow numpy
"""
from pathlib import Path

import numpy as np
from PIL import Image

RAIZ = Path(__file__).resolve().parents[2]
SALIDA = RAIZ / "frontend/makoto-pwa/src/assets/avatar"
# Orden de la hoja, fila por fila (ver el prompt en tools/avatar/README.md)
NOMBRES = ["neutral", "neutral-e", "neutral-a", "sonrisa", "sonrisa-habla", "parpadeo", "empatia", "empatia-habla", "animo"]
LADO = 320


def cortes(mascara_blanca, eje):
    """Posiciones de las franjas blancas entre celdas (más del 90 % de píxeles blancos)."""
    v = mascara_blanca.mean(axis=eje)
    grupos = []
    for i, x in enumerate(v):
        if x > 0.9:
            if grupos and i - grupos[-1][-1] <= 1:
                grupos[-1].append(i)
            else:
                grupos.append([i])
    return [(g[0], g[-1]) for g in grupos]


def desplazamiento(ref, img):
    a = np.fft.fft2(ref - ref.mean())
    b = np.fft.fft2(img - img.mean())
    r = a * np.conj(b)
    r /= np.abs(r) + 1e-9
    corr = np.fft.ifft2(r).real
    dy, dx = np.unravel_index(corr.argmax(), corr.shape)
    h, w = ref.shape
    return (dx - w if dx > w / 2 else dx), (dy - h if dy > h / 2 else dy)


def procesar(personaje):
    hoja = Image.open(Path(__file__).with_name(f"hoja-{personaje}.png")).convert("RGB")
    blanco = np.asarray(hoja).min(axis=2) > 245
    cx = cortes(blanco, 0)
    cy = cortes(blanco, 1)
    if len(cx) != 4 or len(cy) != 4:
        raise SystemExit(f"{personaje}: no se encontraron las 4 franjas de la cuadrícula ({cx} · {cy})")
    xs = [cx[0][1] + 3] + [c[1] + 3 for c in cx[1:3]] + [cx[3][0] - 2]
    ys = [cy[0][1] + 3] + [c[1] + 3 for c in cy[1:3]] + [cy[3][0] - 2]
    celdas = []
    for f in range(3):
        for c in range(3):
            fin_x = xs[c + 1] - (5 if c < 2 else 0)
            fin_y = ys[f + 1] - (5 if f < 2 else 0)
            celdas.append(hoja.crop((xs[c], ys[f], fin_x, fin_y)))
    w = min(c.size[0] for c in celdas)
    h = min(c.size[1] for c in celdas)
    celdas = [c.crop((0, 0, w, h)) for c in celdas]
    ref = np.asarray(celdas[0].convert("L"), float)
    fondo = tuple(int(v) for v in np.asarray(celdas[0])[5, 5])
    SALIDA.mkdir(parents=True, exist_ok=True)
    for i, celda in enumerate(celdas):
        dx, dy = (0, 0) if i == 0 else desplazamiento(ref, np.asarray(celda.convert("L"), float))
        lienzo = Image.new("RGB", (w, h), fondo)
        lienzo.paste(celda, (int(dx), int(dy)))
        destino = SALIDA / f"{personaje}-{NOMBRES[i]}.webp"
        lienzo.resize((LADO, LADO), Image.LANCZOS).save(destino, quality=82)
        print(f"{destino.name}: desplazamiento ({dx}, {dy})")


if __name__ == "__main__":
    for p in ("chica", "chico"):
        procesar(p)
