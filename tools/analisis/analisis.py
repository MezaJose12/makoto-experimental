"""
T1-18 · Análisis del CSV de Makoto (piloto y estudio principal).

Lee el CSV que descarga el Dashboard (formato largo: una fila por participante y voz) y produce un informe en
Markdown con figuras:

  1. Muestra y exclusiones (criterios fijados antes de recoger datos: docs/instrumentos.md).
  2. Fiabilidad: alfa de Cronbach y omega de McDonald de PETS (total, ER, UT), Calidez e Intención.
  3. Chequeos de manipulación: aciertos del género percibido y tono percibido por nivel de F0.
  4. Análisis principal (D-02, intra-sujeto): ANOVA de medidas repetidas 2 (género) × 3 (F0) sobre PETS,
     y modelo mixto con el participante como efecto aleatorio, la posición (orden) y el PSS-4 como covariables.
  5. Efecto de orden, ranking final y pregunta abierta (conteo de palabras clave).

Uso (en el PC, con Python 3.12):
    py -3.12 -m venv .venv-analisis
    .venv-analisis\\Scripts\\python.exe -m pip install -r tools/analisis/requirements.txt
    .venv-analisis\\Scripts\\python.exe tools/analisis/analisis.py makoto-resultados-2026-12-08.csv --salida informe-piloto

Con el piloto (5–10 personas) los resultados son ORIENTATIVOS: sirven para revisar ítems y procedimientos,
no para contrastar hipótesis (docs/PROTOCOLO_PILOTO.md, sección 10).
"""
from __future__ import annotations

import argparse
import re
import sys
from pathlib import Path

import matplotlib

matplotlib.use("Agg")
import matplotlib.pyplot as plt  # noqa: E402
import numpy as np  # noqa: E402
import pandas as pd  # noqa: E402
from scipy import stats  # noqa: E402
from sklearn.decomposition import FactorAnalysis  # noqa: E402
from statsmodels.formula.api import mixedlm  # noqa: E402
from statsmodels.stats.anova import AnovaRM  # noqa: E402

NIVELES = ["Grave", "Neutra", "Aguda"]
GENEROS = ["Femenino", "Masculino"]
PETS_ER = [f"pets_e{i}" for i in range(1, 7)]
PETS_UT = [f"pets_u{i}" for i in range(1, 5)]
CALIDEZ = [f"cal_{i}" for i in range(1, 5)]
INTENCION = ["int_1", "int_2"]
PALABRAS = ["tono", "cálida", "calidez", "velocidad", "lenta", "rápida", "natural", "robótica", "suave",
            "grave", "aguda", "amable", "cercana", "fría", "pausada", "clara"]


# ── Fiabilidad ──────────────────────────────────────────────────────────────

def alfa_cronbach(datos: pd.DataFrame) -> float:
    """Alfa de Cronbach (Cronbach, 1951) sobre filas completas."""
    x = datos.dropna()
    k = x.shape[1]
    if k < 2 or len(x) < 3:
        return float("nan")
    varianzas = x.var(ddof=1)
    total = x.sum(axis=1).var(ddof=1)
    return float(k / (k - 1) * (1 - varianzas.sum() / total)) if total > 0 else float("nan")


def omega_mcdonald(datos: pd.DataFrame) -> float:
    """Omega total (McDonald, 1999) con un modelo de un factor sobre los ítems estandarizados."""
    x = datos.dropna()
    if x.shape[1] < 3 or len(x) < x.shape[1] + 2 or (x.std(ddof=1) == 0).any():
        return float("nan")
    z = (x - x.mean()) / x.std(ddof=1)
    fa = FactorAnalysis(n_components=1, random_state=0).fit(z.to_numpy())
    cargas = np.abs(fa.components_[0])
    unicas = fa.noise_variance_
    suma = cargas.sum() ** 2
    return float(suma / (suma + unicas.sum()))


def spearman_brown(datos: pd.DataFrame) -> float:
    """Fiabilidad de una escala de 2 ítems (Eisinga et al., 2013: Spearman-Brown es preferible al alfa)."""
    x = datos.dropna()
    if x.shape[1] != 2 or len(x) < 3:
        return float("nan")
    r = x.iloc[:, 0].corr(x.iloc[:, 1])
    return float(2 * r / (1 + r)) if pd.notna(r) else float("nan")


def etiqueta_fiabilidad(v: float) -> str:
    if np.isnan(v):
        return "—"
    return "excelente" if v >= .9 else "buena" if v >= .8 else "aceptable" if v >= .7 else "baja"


# ── Utilidades ──────────────────────────────────────────────────────────────

def a_numero(df: pd.DataFrame, columnas: list[str]) -> None:
    for c in columnas:
        if c in df:
            df[c] = pd.to_numeric(df[c], errors="coerce")


def tabla_md(df: pd.DataFrame, decimales: int = 2) -> str:
    """Tabla Markdown sin depender de tabulate."""
    def fmt(v):
        if isinstance(v, (float, np.floating)):
            return "—" if np.isnan(v) else f"{v:.{decimales}f}"
        return str(v)
    cab = "| " + " | ".join(map(str, df.columns)) + " |"
    sep = "| " + " | ".join("---" for _ in df.columns) + " |"
    filas = ["| " + " | ".join(fmt(v) for v in fila) + " |" for fila in df.itertuples(index=False)]
    return "\n".join([cab, sep, *filas])


def eta_parcial(f: float, gl1: float, gl2: float) -> float:
    return f * gl1 / (f * gl1 + gl2)


# ── Análisis ────────────────────────────────────────────────────────────────

def analizar(ruta_csv: Path, salida: Path) -> Path:
    salida.mkdir(parents=True, exist_ok=True)
    df = pd.read_csv(ruta_csv, encoding="utf-8-sig")
    numericas = PETS_ER + PETS_UT + CALIDEZ + INTENCION + [
        "pets_er", "pets_ut", "pets_total", "calidez", "intencion", "tono", "naturalidad", "posicion",
        "puesto_ranking", "edad", "pss_total", "atencion_valor", "duracion_min", "f0_medido_hz",
        "escucha_completa", "pista_verificada", "atencion_ok", "semestre", "experiencia_voz"]
    a_numero(df, numericas)
    md: list[str] = [f"# Análisis de Makoto · {ruta_csv.name}", ""]

    # 1. Muestra y exclusiones ──────────────────────────────────────────────
    n_part = df["participante"].nunique()
    sin_atencion = set(df.loc[df["atencion_ok"] == 0, "participante"])
    filas_no_verificadas = int((df["pista_verificada"] != 1).sum())
    filas_no_escucha = int((df["escucha_completa"] != 1).sum())
    validas = df[~df["participante"].isin(sin_atencion)
                 & (df["pista_verificada"] == 1) & (df["escucha_completa"] == 1)].copy()
    # El ANOVA de medidas repetidas necesita las 6 voces de cada participante
    completos = validas.groupby("participante")["voz"].nunique()
    n_voces = df.groupby("participante")["voz"].nunique().max()
    balanceados = completos[completos == n_voces].index
    principal = validas[validas["participante"].isin(balanceados)].copy()

    perfil = df.drop_duplicates("participante")
    md += ["## 1. Muestra y exclusiones", "",
           f"- Participantes en el CSV: **{n_part}** ({len(df)} filas, {n_voces} voces cada uno).",
           f"- Excluidos por el control de atención (ATN_1 < 90): **{len(sin_atencion)}** participantes.",
           f"- Filas con la escucha no verificada por el servidor: {filas_no_verificadas}; "
           f"con «no escuché completo»: {filas_no_escucha}.",
           f"- Participantes en el análisis principal (las {n_voces} voces válidas): **{len(balanceados)}**.",
           f"- Edad: media {perfil['edad'].mean():.1f} (DE {perfil['edad'].std():.1f}); "
           f"sexo: {', '.join(f'{k} {v}' for k, v in perfil['sexo'].value_counts().items())}.",
           f"- PSS-4 (0–16): media {perfil['pss_total'].mean():.1f} (DE {perfil['pss_total'].std():.1f}). "
           f"Duración media: {perfil['duracion_min'].mean():.1f} min.", ""]
    if len(balanceados) < 10:
        md += ["> **Muestra pequeña:** con menos de 10 participantes los índices son orientativos. "
               "Úselos para revisar ítems y procedimientos, no para concluir sobre las hipótesis.", ""]

    # 2. Fiabilidad ──────────────────────────────────────────────────────────
    escalas = [("PETS total (10)", PETS_ER + PETS_UT), ("PETS · ER (6)", PETS_ER), ("PETS · UT (4)", PETS_UT),
               ("Calidez (4)", CALIDEZ)]
    filas = []
    for nombre, cols in escalas:
        cols = [c for c in cols if c in validas]
        a, o = alfa_cronbach(validas[cols]), omega_mcdonald(validas[cols])
        por_voz = [alfa_cronbach(g[cols]) for _, g in validas.groupby("voz")]
        filas.append({"Escala": nombre, "α (todas las filas)": a, "ω": o,
                      "α por voz (mín–máx)": f"{np.nanmin(por_voz):.2f}–{np.nanmax(por_voz):.2f}" if por_voz else "—",
                      "Lectura": etiqueta_fiabilidad(a)})
    sb = spearman_brown(validas[[c for c in INTENCION if c in validas]])
    filas.append({"Escala": "Intención (2)", "α (todas las filas)": float("nan"), "ω": float("nan"),
                  "α por voz (mín–máx)": f"Spearman-Brown {sb:.2f}", "Lectura": etiqueta_fiabilidad(sb)})
    md += ["## 2. Fiabilidad", "",
           "Calculada sobre todas las filas válidas (participante × voz). Al haber 6 filas por persona, "
           "el valor por voz (una fila por persona) es la referencia más conservadora.", "",
           tabla_md(pd.DataFrame(filas)), ""]
    # Ítems que bajan el alfa de PETS (correlación ítem-total corregida)
    pets = validas[[c for c in PETS_ER + PETS_UT if c in validas]].dropna()
    if len(pets) >= 5:
        it = []
        for c in pets.columns:
            resto = pets.drop(columns=c).sum(axis=1)
            it.append({"Ítem": c.upper(), "r ítem-total": pets[c].corr(resto),
                       "α si se elimina": alfa_cronbach(pets.drop(columns=c))})
        it = pd.DataFrame(it).sort_values("r ítem-total")
        md += ["Ítems de PETS ordenados de menor a mayor correlación ítem-total (revisar los de r < .30):", "",
               tabla_md(it), ""]

    # 3. Chequeos de manipulación ────────────────────────────────────────────
    v = validas.copy()
    esperado = v["genero_voz"].map({"Femenino": "Femenina", "Masculino": "Masculina"})
    v["acierto_genero"] = (v["genero_percibido"] == esperado).astype(int)
    aciertos = v.groupby("voz")["acierto_genero"].mean().mul(100)
    tono = (v.groupby(["genero_voz", "nivel_f0"])["tono"].agg(["mean", "std", "count"])
              .reindex(pd.MultiIndex.from_product([GENEROS, NIVELES])).reset_index())
    tono.columns = ["Género", "Nivel F0", "Tono medio (1–7)", "DE", "n"]
    md += ["## 3. Chequeos de manipulación", "",
           f"- Género percibido correctamente: **{v['acierto_genero'].mean() * 100:.0f} %** "
           f"(por voz: {', '.join(f'{k} {x:.0f} %' for k, x in aciertos.items())}). "
           "Criterio del piloto: 80 % o más.", "", tabla_md(tono), ""]
    for g in GENEROS:
        ancho = v[v["genero_voz"] == g].pivot_table(index="participante", columns="nivel_f0", values="tono")
        ancho = ancho.reindex(columns=NIVELES).dropna()
        if len(ancho) >= 3:
            chi, p = stats.friedmanchisquare(*[ancho[n] for n in NIVELES])
            md.append(f"- {g}: Friedman χ²(2) = {chi:.2f}, p = {p:.3f} (¿se distinguen grave, neutra y aguda?).")
    md.append("")

    # 4. Análisis principal ──────────────────────────────────────────────────
    md += ["## 4. Efecto del género y la F0 sobre la empatía percibida (PETS)", ""]
    medias = (principal.groupby(["genero_voz", "nivel_f0"])["pets_total"]
              .agg(["mean", "std", "count"]).reindex(pd.MultiIndex.from_product([GENEROS, NIVELES])).reset_index())
    medias.columns = ["Género", "Nivel F0", "PETS medio (0–100)", "DE", "n"]
    md += [tabla_md(medias), ""]

    if len(balanceados) >= 3:
        anova = AnovaRM(principal, depvar="pets_total", subject="participante",
                        within=["genero_voz", "nivel_f0"], aggregate_func="mean").fit().anova_table
        anova["η²p"] = [eta_parcial(r["F Value"], r["Num DF"], r["Den DF"]) for _, r in anova.iterrows()]
        anova = anova.reset_index().rename(columns={"index": "Efecto", "F Value": "F", "Num DF": "gl1",
                                                    "Den DF": "gl2", "Pr > F": "p"})
        anova["Efecto"] = anova["Efecto"].replace({"genero_voz": "Género (H1)", "nivel_f0": "F0 (H2)",
                                                   "genero_voz:nivel_f0": "Género × F0 (H3)"})
        md += ["**ANOVA de medidas repetidas 2 × 3** (sin corrección de esfericidad; con F0 de 3 niveles, "
               "revise Greenhouse-Geisser en el informe final):", "", tabla_md(anova, 3), ""]

        modelo = principal.dropna(subset=["pets_total", "posicion"]).copy()
        formula = "pets_total ~ C(genero_voz, Treatment('Femenino')) * C(nivel_f0, Treatment('Neutra')) + posicion"
        if modelo["pss_total"].notna().all() and modelo["pss_total"].nunique() > 1:
            formula += " + pss_total"
        try:
            ajuste = mixedlm(formula, modelo, groups=modelo["participante"]).fit(reml=True)
            coef = pd.DataFrame({"Coeficiente": ajuste.params, "EE": ajuste.bse, "p": ajuste.pvalues}).reset_index()
            coef = coef.rename(columns={"index": "Término"})
            coef["Término"] = coef["Término"].map(simplificar_termino)
            md += [f"**Modelo mixto** (`{formula}`, intercepto aleatorio por participante; referencia: "
                   "voz femenina neutra):", "", tabla_md(coef, 3), ""]
        except Exception as e:  # el piloto puede no tener datos suficientes
            md += [f"Modelo mixto no estimable con estos datos ({type(e).__name__}).", ""]
    else:
        md += ["ANOVA y modelo mixto: se necesitan al menos 3 participantes con las 6 voces válidas.", ""]

    figura_interaccion(principal, salida / "pets_genero_f0.png")
    md += ["![PETS por género y F0](pets_genero_f0.png)", ""]

    # 5. Orden, ranking y pregunta abierta ───────────────────────────────────
    orden = principal.groupby("posicion")["pets_total"].agg(["mean", "count"]).reset_index()
    orden.columns = ["Posición", "PETS medio", "n"]
    r_orden = stats.spearmanr(principal["posicion"], principal["pets_total"], nan_policy="omit")
    ranking = (validas.groupby("voz")["puesto_ranking"].mean().sort_values().reset_index()
               .rename(columns={"voz": "Voz", "puesto_ranking": "Puesto medio (1 = más empática)"}))
    textos = perfil["pregunta_abierta"].dropna().astype(str).str.lower()
    conteo = {p: int(textos.str.contains(rf"\b{re.escape(p)}", regex=True).sum()) for p in PALABRAS}
    conteo = pd.DataFrame(sorted(((k, c) for k, c in conteo.items() if c), key=lambda x: -x[1]),
                          columns=["Palabra", "Respuestas que la mencionan"])
    md += ["## 5. Orden, ranking y pregunta abierta", "",
           f"Efecto de orden (Spearman posición–PETS): ρ = {r_orden.statistic:.2f}, p = {r_orden.pvalue:.3f}. "
           "El cuadrado latino lo reparte entre voces; si es grande, inclúyalo como covariable (ya está en el modelo).",
           "", tabla_md(orden), "", tabla_md(ranking), "",
           f"Pregunta abierta: {len(textos)} respuestas. Palabras clave (para orientar el análisis temático):", "",
           tabla_md(conteo) if len(conteo) else "Sin coincidencias.", "",
           "---", "Generado por `tools/analisis/analisis.py`. Criterios de exclusión: docs/instrumentos.md."]

    informe = salida / "informe.md"
    informe.write_text("\n".join(md), encoding="utf-8")
    return informe


def simplificar_termino(t: str) -> str:
    t = re.sub(r"C\(genero_voz, Treatment\('Femenino'\)\)\[T\.(\w+)\]", r"Género: \1", t)
    t = re.sub(r"C\(nivel_f0, Treatment\('Neutra'\)\)\[T\.(\w+)\]", r"F0: \1", t)
    return t.replace("Group Var", "Varianza entre participantes").replace("posicion", "Posición").replace(
        "pss_total", "PSS-4").replace("Intercept", "Intercepto")


def figura_interaccion(df: pd.DataFrame, ruta: Path) -> None:
    fig, ax = plt.subplots(figsize=(6.4, 4.2), dpi=150)
    colores = {"Femenino": "#0f6e56", "Masculino": "#b5651d"}   # distinguibles también en escala de grises
    marcas = {"Femenino": "o", "Masculino": "s"}
    for g in GENEROS:
        sub = df[df["genero_voz"] == g]
        m = sub.groupby("nivel_f0")["pets_total"].mean().reindex(NIVELES)
        n = sub.groupby("nivel_f0")["pets_total"].count().reindex(NIVELES)
        ee = sub.groupby("nivel_f0")["pets_total"].std().reindex(NIVELES) / np.sqrt(n)
        ic = ee * stats.t.ppf(.975, np.maximum(n - 1, 1))
        ax.errorbar(NIVELES, m, yerr=ic, label=f"Voz {g.lower()}", color=colores[g], marker=marcas[g],
                    capsize=4, linewidth=2)
    ax.set_xlabel("Nivel de F0")
    ax.set_ylabel("PETS (0–100), media ± IC 95 %")
    ax.set_title("Empatía percibida por género y frecuencia de la voz")
    ax.grid(axis="y", alpha=.3)
    ax.legend(frameon=False)
    fig.tight_layout()
    fig.savefig(ruta)
    plt.close(fig)


def main(argv: list[str] | None = None) -> int:
    p = argparse.ArgumentParser(description="Análisis del CSV de Makoto (T1-18).")
    p.add_argument("csv", type=Path, help="CSV descargado del Dashboard")
    p.add_argument("--salida", type=Path, default=Path("informe-makoto"), help="carpeta del informe")
    a = p.parse_args(argv)
    if not a.csv.exists():
        print(f"No existe {a.csv}", file=sys.stderr)
        return 2
    informe = analizar(a.csv, a.salida)
    print(f"Informe: {informe}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
