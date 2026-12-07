# Protocolo del piloto de Makoto

T1-17 · 07/12/2026 · versión `demo-50`. Basado en D-07 (ética y datos), [instrumentos.md](instrumentos.md) y la [guía de despliegue](GUIA_DESPLIEGUE.md).

## 1. Objetivo

El piloto **no prueba las hipótesis**. Comprueba que el estudio se puede hacer como está diseñado:

1. **Técnico:** el flujo completo funciona en los dispositivos reales del laboratorio (audio, bloqueo de pistas, test, cierre, CSV).
2. **Comprensión:** los ítems de PETS, Calidez, intención y PSS-4 se entienden en español sin ayuda.
3. **Manipulación:** los participantes perciben el género de la voz y distinguen grave, neutra y aguda (`genero_percibido`, `tono`).
4. **Tiempo y carga:** cuánto dura la sesión y si hay fatiga al escuchar 6 voces.

Lo que salga del piloto alimenta T1-18 (análisis preliminar, 09/12) y T2-23 (correcciones prioritarias, 09/12).

## 2. Participantes

- **Tamaño:** de 5 a 10 estudiantes. Es suficiente para detectar problemas, no para estimar efectos.
- **Inclusión:** estudiantes de la ESPE, de 18 años o más, que participen voluntariamente.
- **Exclusión:** autores del proyecto y estudiantes que ya conozcan los audios o el objetivo del estudio. Quien participe en el piloto **no participa** en la recolección principal.
- **Reclutamiento:** invitación verbal o por mensaje a compañeros de otros cursos, con este texto:

> «Estamos probando una aplicación de tesis sobre voces de asistentes de apoyo estudiantil. Son unos 25 minutos: escuchas 6 audios cortos y respondes preguntas desde tu celular o PC. Es anónimo y voluntario. ¿Te gustaría participar el <día> a las <hora> en <lugar>?»

## 3. Ética y datos (D-07)

- Proyecto académico sin comité de ética. El **consentimiento informado está dentro de la aplicación** (versión `v3`) y es obligatorio: participación anónima y voluntaria, solo mayores de 18 años, uso exclusivamente estadístico, sin divulgación individual, y opción de retirarse en cualquier momento sin explicación.
- No se registran nombres, correos, cédulas ni la IP. El participante solo recibe un código `MK-…`.
- Los datos viven en Neon (rama `producción`) y se exportan como CSV anonimizado. Las hojas de observación en papel **no llevan nombres**, solo el código `MK-…`.
- El guion trata el estrés académico. Si alguien se siente afectado, se detiene la sesión y se le indica el recurso de Bienestar Estudiantil que también aparece al final de la aplicación.

## 4. Materiales

- [ ] Celular o PC con navegador actualizado (Chrome, Edge o Safari) por participante.
- [ ] **Audífonos** (los mismos modelos en lo posible) y volumen fijado al inicio en un nivel cómodo.
- [ ] Enlace o QR: `https://makoto-experimental.onrender.com/?codigo=<código del estudio>`.
- [ ] Una hoja de observación por participante (sección 8) y un reloj.
- [ ] Sala silenciosa, con un participante por puesto y sin que puedan ver la pantalla de otro.

## 5. Antes de la sesión (15 minutos antes)

1. Abra `/health/ready`: `postgresql` y `audios` deben estar en `Healthy`. El servicio gratuito tarda unos 50 s en despertar.
2. Entre al panel y confirme «6 de 6 voces certificadas». Anote cuántos «participantes completos» hay **antes** del piloto: así se distinguen las sesiones de prueba del 06/12 (T2-09).
3. Pruebe un audio en cada dispositivo con los audífonos.
4. Anote la hora de inicio en la hoja de observación.

## 6. Guion para el investigador

**Bienvenida (leer tal cual):**

> «Gracias por venir. Vas a escuchar 6 voces de un asistente de apoyo para estudiantes. Todas dicen el mismo mensaje. Después de cada voz respondes unas preguntas sobre cómo te pareció. No hay respuestas correctas ni incorrectas: nos interesa tu opinión. Es anónimo y puedes dejarlo cuando quieras. Usa los audífonos y escucha cada audio completo; la aplicación no deja adelantarlos. Si algo no funciona, levanta la mano. Yo no puedo explicarte las preguntas: si alguna no se entiende, respóndela como la entiendas y luego me lo cuentas.»

**Durante la sesión:**
- No responda dudas sobre el contenido de los ítems. Anote la duda y el ítem en la hoja.
- Sí ayude con problemas técnicos (volumen, conexión). Anote qué pasó y en qué voz.
- Observe sin mirar las respuestas: gestos de confusión, si se saltan la lectura, si se distraen con el celular.

**Al terminar (cuando aparece el código `MK-…`):** pida el código, anótelo en la hoja y haga la entrevista breve (sección 7).

## 7. Entrevista breve después de la sesión (5 minutos)

1. ¿Hubo alguna pregunta que no entendiste o que te pareció rara? ¿Cuál?
2. ¿Notaste diferencias entre las voces? ¿Cuáles?
3. ¿Se te hizo largo? ¿En qué momento empezaste a cansarte?
4. ¿Algún audio se escuchó mal, con cortes o muy bajo?
5. ¿Cómo describirías a la voz que más te gustó?

Al despedir: agradecer y pedir que **no comente** los audios ni las preguntas con otros compañeros hasta que termine el estudio.

## 8. Hoja de observación (una por participante)

| Campo | Anotar |
| --- | --- |
| Código `MK-…` | |
| Dispositivo y navegador | |
| Hora de inicio · hora de fin | |
| Problemas técnicos (voz y qué pasó) | |
| Ítems con dudas (código del ítem) | |
| Señales de fatiga o distracción (en qué voz) | |
| Respuestas de la entrevista (1–5) | |
| Observaciones del investigador | |

## 9. Después del piloto

1. Descargue el CSV desde el Dashboard y guárdelo como `piloto-2026-12-08.csv` (fuera de Git).
2. En Neon cree la rama `piloto-2026-12-08` a partir de `producción`: es la copia de los datos del piloto.
3. Antes de la recolección principal, vacíe `producción` siguiendo el README («Recrear una rama de Neon desde cero»), para que ni el piloto ni las pruebas del 06/12 se mezclen con los datos reales.
4. Pase las hojas de observación a una tabla y clasifique cada hallazgo como **Must** (impide el estudio o daña los datos: se corrige en T2-23), **Should** (molesta pero no invalida) o **Could** (mejora futura, al backlog).

## 10. Qué se analiza (T1-18)

- **Fiabilidad:** α y ω de PETS y de Calidez. Con 5–10 personas el valor es **solo orientativo**; sirve para detectar ítems que funcionan al revés, no para reportar fiabilidad.
- **Comprensión:** ítems con dudas, de la hoja y de la entrevista.
- **Manipulación:** porcentaje de aciertos de `genero_percibido` y si `tono` sube de grave a aguda en cada género.
- **Exclusiones:** cuántos fallan `atencion_ok` o `escucha_completa`.
- **Tiempo:** media y rango de `duracion_min`; latencias y cortes en la telemetría del panel.

**Criterio para pasar a la recolección principal:** ningún hallazgo Must abierto, al menos el 80 % acierta el género percibido y ninguna sesión se pierde por fallas técnicas.
