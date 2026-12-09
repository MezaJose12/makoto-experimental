# Avatar del agente (D-25)

Dos personajes **originales** del mismo estilo (animación 3D), «chica» y «chico». El agente muestra el que coincide con el
género de la voz que habla (la n.º 1 del ranking del participante o la del grupo aleatorio), para que la cara no contradiga la voz.

- `hoja-chica.png`, `hoja-chico.png`: hojas de 3 × 3 expresiones generadas el 09/12/2026 con Figma AI
  (modelo `gemini-3.1-flash-image`, archivo de Figma «Makoto · Avatares del agente (D-25)»).
- `recortar.py`: las corta en 9 cuadros de 320 × 320 px, los alinea y los guarda en
  `frontend/makoto-pwa/src/assets/avatar/` (≈ 8 KB cada uno, 18 en total).

| Fila | Cuadros |
| --- | --- |
| 1 | `neutral` · `neutral-e` (boca media) · `neutral-a` (boca abierta) |
| 2 | `sonrisa` · `sonrisa-habla` · `parpadeo` |
| 3 | `empatia` · `empatia-habla` · `animo` |

**Capas (desde el 09/12):** se muestra una *base* por emoción (`neutral`, `sonrisa`, `empatia`) y, encima, solo la zona de la boca de los cuadros que hablan y la de los ojos de `parpadeo`, recortadas con una máscara CSS (`index.css`, `.capa-boca` y `.capa-ojos`). El resto de la cara no cambia, así que no hay parpadeo de imagen. Los centros de boca y ojos de cada personaje están en `ROSTRO` (`AgenteApoyo.jsx`); si regenera un personaje, vuelva a medirlos. Un leve giro 3D y una respiración en CSS dan sensación de volumen.

**Cómo se usan** (`AgenteApoyo.jsx`): Gemini empieza cada respuesta con `[EMOCION:calida|empatica|animo|neutral]`
(el servidor la quita del texto y la envía aparte). La emoción elige la expresión; la amplitud del audio elige la boca
(cerrada · media · abierta, hasta 12 cambios por segundo); cada 3–6 s parpadea si no está hablando. Con voces de Gemini,
la emoción también cambia el estilo de lectura.

**Regenerar o cambiar el personaje:** genere una hoja nueva con el mismo prompt (abajo), guárdela como `hoja-<personaje>.png`
y ejecute `python tools/avatar/recortar.py` (requiere `pip install pillow numpy`). Mantenga el orden de las 9 celdas.

Prompt usado (chica; el del chico cambia «young woman … shoulder-length dark brown wavy hair with a side part, small gold
stud earrings» por «young man … short dark brown wavy hair, clean-shaven»):

> Character expression sheet of ONE original young woman, a friendly university student around 20 years old, Latin American,
> warm light-brown skin, shoulder-length dark brown wavy hair with a side part, small gold stud earrings, soft teal crew-neck
> sweater. Stylized 3D animated-film look (soft global illumination, subsurface skin, big expressive eyes), original design,
> not any existing character. Exact same character, same hairstyle, same clothes, same camera framing (head and shoulders,
> centered, facing the camera, head the same size and position in every cell), same lighting, plain solid soft-lavender
> background (#E9E4F5) in every cell. A strict 3 by 3 grid of 9 equal square cells with thin white gaps, no text, no labels,
> no numbers. Row 1: neutral calm face mouth closed; neutral face mouth slightly open as if saying "e"; neutral face mouth
> open wide as if saying "a". Row 2: warm gentle smile mouth closed; warm smile mouth open talking; eyes closed blinking with
> a calm face. Row 3: empathetic concerned look with raised inner eyebrows mouth closed; empathetic concerned look mouth open
> talking; encouraging cheerful expression with a big open smile.

**Nota metodológica:** el avatar no se mide. Es el mismo diseño para todos y solo cambia chica/chico según la voz;
se declara en la tesis como parte del módulo de apoyo posterior al estudio.
