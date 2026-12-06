# Arquitectura de Makoto (T2-36 · 06/12/2026)

Una página para retomar el contexto: qué piezas hay, cómo viaja la información y dónde vive cada cosa. El detalle de cada archivo está en [MAPA_DEL_PROYECTO.md](MAPA_DEL_PROYECTO.md); las decisiones, en [decisiones.md](decisiones.md); los endpoints, en [API.md](API.md).

## Qué mide

Cada estudiante escucha **6 voces** de un asistente de apoyo emocional (género 2 × F0 3: grave, neutra, aguda) en un orden contrabalanceado y, después de cada una, responde PETS, Calidez, intención de uso y chequeos de manipulación. El diseño es **intra-sujeto** (D-02): el análisis es un ANOVA de medidas repetidas 2 × 3 o un modelo mixto con el participante como efecto aleatorio.

## Piezas

```text
                       HTTPS (Render, mismo dominio)
 Estudiante (PWA) ──────────────┐
 Admin / Investigador (panel) ──┤
                                ▼
                 ┌────────────────────────────────────────────┐
                 │ Render · un contenedor (Dockerfile.render)  │
                 │  ASP.NET Core 10                            │
                 │   ├─ /            PWA React (wwwroot)        │
                 │   ├─ /api/sesiones  flujo del participante   │
                 │   ├─ /api/auth      login (Identity + JWT)   │
                 │   ├─ /api/admin/…   panel, voces, CSV        │
                 │   └─ Python + Praat (procesar.py)            │
                 └───────┬──────────────────────┬──────────────┘
                         │ SSL (EF Core/Npgsql) │ X-API-Key (solo panel A5, opcional)
                         ▼                      ▼
                 Neon · PostgreSQL       Voice Studio (XTTS en Colab)

 Fuera de línea (una vez, en el PC del autor): tools/audio-pipeline
   sintetizar.py (Azure AI Speech, SSML) → certificar.py (Praat) → 6 MP3 + certificacion.json
```

| Pieza | Qué hace | Dónde |
| --- | --- | --- |
| **PWA** (React 19 + Vite) | Bienvenida, consentimiento, perfil anónimo con PSS-4, reproductor bloqueado, test por voz, comparación final. Panel: login (A0), Dashboard (A1), Voces (A2), Voces personalizadas (A4), Voz desde audio (A5) | `frontend/makoto-pwa` → compilada dentro de la imagen de Render |
| **API** (ASP.NET Core 10) | Asigna el orden de las voces (cuadrado latino de Williams), entrega solo audio certificado, guarda respuestas y telemetría, panel con roles Admin e Investigador, exporta el CSV | `backend/Makoto.Api` |
| **Procesador de audio** (Python + Parselmouth + ffmpeg) | Mide F0, duración e intensidad con Praat, ajusta el F0 con PSOLA, iguala a 70 dB, convierte a MP3 y calcula SHA-256 | `tools/audio-pipeline/procesar.py`, instalado en la imagen |
| **Base de datos** (Neon, PostgreSQL 17) | Todo el estado: voces y sus MP3, sesiones, perfiles, respuestas, telemetría, cuentas del panel, ajustes | Rama `producción` (Render) y rama `desarrollo` |
| **Pipeline offline** | Generó los 6 estímulos con Azure AI Speech (es-EC-AndreaNeural y es-EC-LuisNeural) y los certificó | `tools/audio-pipeline` (no corre en Render) |
| **Voice Studio** (opcional) | Clonación de voz con XTTS-v2 en Colab para crear voces nuevas desde el panel | `Modulo_Extraccion` |

## Flujo del participante

1. Enlace o QR `https://makoto-experimental.onrender.com/?codigo=<código del estudio>` → bienvenida.
2. Consentimiento (`v3`) → `POST /api/sesiones`: la API elige la fila del cuadrado latino menos usada (candado de PostgreSQL) y crea la sesión anónima `MK-…`.
3. Perfil anónimo y PSS-4 (`/perfil`). Sin perfil no se entrega ningún audio.
4. Por cada voz: audio (`/pistas/k/audio`, solo la siguiente), fin verificado con el reloj del servidor (`/fin`), test de esa voz (`/evaluacion`). En la voz del medio va el control de atención.
5. Comparación final (ranking + pregunta abierta) → `/finalizar` → código `MK-…` y recurso de Bienestar Estudiantil.

## Certificación de una voz (por qué importa)

Una voz solo puede activarse si su MP3 final cumple: F0 a ±5 Hz del objetivo, fuera de la banda ambigua 145–165 Hz, intensidad igualada a 70 dB, sin saturar, y duración a ±1 s de las demás activas. Su SHA-256 se guarda: el participante recibe exactamente el audio certificado. Así las diferencias de empatía no pueden atribuirse al volumen, a la duración ni a una manipulación fallida.

## Dónde vive cada cosa

| Qué | Dónde | Nunca en |
| --- | --- | --- |
| Código | GitHub `MezaJose12/makoto-experimental` (rama `main`) | — |
| Audios certificados | Neon, tabla `audios_voz` (se importan de `datos/audios/certificados/` en el primer arranque) | Disco de Render (se borra en cada despliegue) |
| URI de Neon, `Jwt__Clave`, `Admin__ContrasenaInicial`, `Estudio__CodigoAcceso`, `VoiceStudio__ApiKey` | Render → Environment | Git, PWA, capturas |
| Parámetros de certificación | `appsettings.json → Pipeline` (sobrescribibles en la tabla `ajustes`) | — |
| Resultados | CSV del Dashboard (`/api/admin/exportar.csv`) | — |

## Cómo se trabaja (D-18)

- **Sin pruebas locales.** En el PC solo se compila: `tools\verificar.ps1` (secretos, `dotnet test`, lint y build de la PWA, pytest).
- **Se prueba en Render:** commit → push → Render → Manual Deploy (no despliega solo). Para pruebas que ensucian datos, la rama `desarrollo` de Neon.
- **Migraciones:** una sola inicial (`ModeloInicial`, T2-34). Cada cambio de modelo: `dotnet ef migrations add <Nombre> --project backend/Makoto.Api`; se aplica sola al arrancar en Render.
- **Respaldo:** CSV desde el Dashboard y una rama de Neon creada desde `producción` antes de cualquier cambio riesgoso.
