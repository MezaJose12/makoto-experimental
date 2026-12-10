# Detector de tono de voz (D-26)

El agente posterior al estudio mide el tono de voz del participante **en el navegador**
(`frontend/makoto-pwa/src/modules/experimento/vozTono.js`). La grabación no se guarda ni se envía para esto;
al servidor solo llega la categoría: `animado`, `neutral`, `bajo` o `sin-datos`.

**Medidas** (primeros 25 s, remuestreado a 16 kHz, tramas de 40 ms cada 20 ms):

| Medida | Qué indica | Centro · escala |
| --- | --- | --- |
| `sdSemitonos`: variación del F0 (YIN) en semitonos respecto a su mediana | entonación movida o monótona | 2,5 · 1,0 |
| `silabasPorSeg`: picos de energía por segundo de habla | ritmo | 4,0 · 1,0 |
| `sdDb`: variación de la energía en dB | voz viva o apagada | 4,0 · 1,5 |

`puntaje` = promedio de los tres z (acotados a ±3). `> 0,65` → animado; `< −0,5` → bajo; si no, neutral.
Menos de 1 s con voz → `sin-datos`. Estima la **activación**; si la emoción es positiva o negativa no se
puede saber bien solo por la voz, por eso se pide también el autorreporte.

**Prueba del 09/12** con dos voces del estudio (`f_neutra`, `m_neutra`) manipuladas con Praat (rango del F0
×2,2 y 18 % más rápida = «animado»; ×0,3, 20 % más lenta y comprimida = «bajo»), con y sin ruido de fondo:
6 de 6 bien clasificadas en `animado` y `bajo`; las originales quedaron `neutral` (la masculina, sin ruido, en 0,63,
cerca del umbral). En Chromium, con micrófono simulado, el flujo completo envió `bajo`, `animado` y `neutral`.

**Calibrar con el piloto:** pida permiso para grabar la frase de calibración de algunos voluntarios, conviértala
a WAV y ejecute `node tools/tono/probar-tono.mjs *.wav`. Compare con su autorreporte y ajuste `UMBRALES` en
`vozTono.js`. Esas grabaciones no van al repositorio (`.gitignore` ya excluye `*.wav`, revise antes del commit).
