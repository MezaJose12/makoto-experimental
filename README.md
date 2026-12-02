# Makoto · plataforma experimental

Aplicación para evaluar cómo el género y la frecuencia fundamental (F0) de la voz de un chatbot de apoyo emocional influyen en la empatía que perciben estudiantes universitarios (diseño factorial 2 × 3). Universidad de las Fuerzas Armadas ESPE · Ingeniería en TIC.

> Estado: **T2-07 · Experimento intra-sujeto con reproductor bloqueado** (sigue T2-19 · pruebas en móviles y T2-08 · Test). Ya están el modelo de datos (T2-02), los 6 audios sintetizados y certificados (T2-03 y T2-04), el Asignador (T2-05), Neon (T2-17) y el despliegue en Render (T2-18). Cada participante escucha todas las voces en orden contrabalanceado (D-02). Faltan el Test (T2-08), la Telemetría (T2-10) y el panel con generación automática (D-16).

## Estructura

```text
makoto-experimental/
├── Makoto.slnx                 # Solución (.NET 10, Visual Studio 2026)
├── global.json                 # Fija el SDK de .NET 10
├── docker-compose.yml          # Entorno local: postgres (:5432) + backend (:8080)
├── Dockerfile.render           # Imagen única para Render: PWA compilada dentro de la API (T2-18)
├── render.yaml                 # Blueprint de Render, sin secretos (T2-18)
├── .env.example                # Variables locales (copiar como .env)
├── backend/
│   ├── Makoto.Api/             # API ASP.NET Core 10
│   │   ├── Program.cs          # Arranque: puerto, base de datos, CORS, salud
│   │   ├── Models/             # Entidades: las 8 tablas del modelo E-R
│   │   ├── Data/               # MakotoDbContext, configuraciones, catálogo 2×3, cadena de conexión
│   │   ├── Migrations/         # Migraciones de EF Core (se generan con dotnet ef)
│   │   ├── Contracts/          # DTO: lo único que ve la PWA
│   │   ├── Controllers/        # SesionesController (público), AuthController (login JWT) y AdminController
│   │   ├── Services/           # AsignadorCondiciones: elige la celda 2×3 de cada participante (T2-05)
│   │   ├── Security/           # Clave temporal del panel (hasta el JWT de T2-20)
│   │   ├── Health/             # Comprobaciones de PostgreSQL y audios
│   │   └── Dockerfile          # Imagen multi-etapa; se construye desde la raíz
│   └── Makoto.Tests/           # Pruebas xUnit
├── frontend/makoto-pwa/        # React PWA (Vite): experimento, test y dashboard
├── datos/audios/certificados/  # Los 6 audios certificados (T2-03 y T2-04)
├── tools/audio-pipeline/       # Síntesis de los 6 audios con Azure Speech + medición de F0 con Praat (T2-03)
├── tools/revision/             # Script de concurrencia y limpieza para las revisiones técnicas (T2-06)
├── Modulo_Extraccion/          # Voice Studio: extracción y clonación de voz con Demucs + XTTS-v2 (Tarjeta 4, D-15)
├── tools/verificar.ps1         # Verificación local completa (reemplaza a GitHub Actions, D-14)
├── .githooks/pre-commit        # Bloquea commits con .env o contraseñas (D-14)
├── CLAUDE.md                   # Contexto y reglas para Claude Code
├── docs/                       # Mapa del proyecto, decisiones, instrumentos, pruebas y guiones de revisión
└── .github/workflows/ci.yml    # CI de GitHub (deshabilitada por ahora: ver «Verificación sin GitHub Actions»)
```

> Detalle de **cada** archivo, su tarea y su estado: [docs/MAPA_DEL_PROYECTO.md](docs/MAPA_DEL_PROYECTO.md).

## Requisitos

- Docker Desktop
- .NET SDK 10 (incluido en Visual Studio 2026) y la herramienta `dotnet-ef`
- Node.js 22 (para la PWA)
- Git

## Ejecutar con Docker Compose

```bash
cp .env.example .env          # en Windows: copy .env.example .env  (cambie la contraseña)
docker compose up --build
```

| URL | Qué responde |
| --- | --- |
| http://localhost:8080/health | `Healthy` si la API está viva. No consulta la base de datos. |
| http://localhost:8080/health/ready | Estado de PostgreSQL y de la carpeta de audios, en JSON. |
| http://localhost:8080/openapi/v1.json | Contrato OpenAPI (solo en desarrollo). |

Para borrar también los datos locales: `docker compose down -v`.

## Base de datos y migraciones

Las tablas se crean al arrancar la API con `MigrateAsync()` a partir de las migraciones guardadas en `Migrations/`. Cuando cambie el modelo:

```bash
dotnet tool install --global dotnet-ef        # una sola vez
cd backend/Makoto.Api
dotnet ef migrations add <NombreDelCambio>    # genera la migración; revísela y súbala a Git
```

Tablas (snake_case): `condiciones_vocales`, `sesiones_experimentales`, `datos_participante`, `eventos_telemetria`, `evaluaciones`, `instrumento_items`, `respuestas_item`, `administradores`. Las 6 condiciones 2×3 se siembran en la migración (`Data/CatalogoCondiciones.cs`).

**Si Windows bloquea `Makoto.Api.dll` (0x800711C7)**, la migración se puede generar dentro de Docker, desde la raíz del repo:
```powershell
docker run --rm -v "${PWD}:/src" -w /src mcr.microsoft.com/dotnet/sdk:10.0 bash -c "dotnet tool install -g dotnet-ef --version 10.0.15 && /root/.dotnet/tools/dotnet-ef migrations add <Nombre> --project backend/Makoto.Api"
```
Después borre `backend/Makoto.Api/bin` y `obj` (quedaron compilados en Linux) antes de volver a compilar en Windows.

## Contrato REST

| Método y ruta | Quién lo usa | Estado |
| --- | --- | --- |
| `POST /api/sesiones` | Experimento | Implementado (T2-05, T2-07) · asigna un orden contrabalanceado de todas las voces certificadas |
| `GET /api/sesiones/{id}` | Experimento y Test | Implementado · pistas y cuántas escuchó (para retomar al recargar) |
| `GET /api/sesiones/{id}/pistas/{indice}/audio` | Reproductor | Implementado (T2-07) · MP3 de la voz en esa posición; solo la siguiente a las ya escuchadas |
| `POST /api/sesiones/{id}/pistas/{indice}/fin` | Reproductor | Implementado (T2-07) · la pista terminó: desbloquea la siguiente y renueva la reserva |
| `POST /api/sesiones/{id}/eventos` | Reproductor | Implementado (T2-10) · telemetría: inicio con latencia, pausas, fin, adelantar o velocidad bloqueados, cortes, salidas de la página |
| `GET /api/sesiones/instrumento` | Test | Implementado (T2-08) · ítems de PETS (10) y Calidez (4) |
| `POST /api/sesiones/{id}/pistas/{indice}/evaluacion` | Test | Implementado (T2-08) · cuestionario de una voz (solo escuchada completa, una vez, en orden) |
| `POST /api/sesiones/{id}/finalizar` | Test | Implementado (T2-08) · ranking de voces, edad, género, experiencia y observaciones; cierra la sesión y devuelve el código |
| `POST /api/auth/login` | Login del panel (A0) | T2-20 · `{usuario, contrasena}` → `{token, expiraUtc}` (JWT de 2 h) |
| `GET /api/auth/sesion` | Panel | T2-20 · ¿sigue vigente el token? |
| `GET /api/admin/condiciones` | Dashboard | Implementado · `Authorization: Bearer <token>` |
| `GET /api/admin/cuotas` | Dashboard | Implementado · `Authorization: Bearer <token>` |
| `GET /api/admin/telemetria` | Dashboard | Implementado (T2-10) · resumen por sesión: pistas escuchadas y verificadas, intentos, salidas, latencia |
| `GET /api/admin/telemetria/{sesionId}` | Dashboard | Implementado (T2-10) · línea de tiempo de una sesión |

Desde T2-08 no quedan endpoints pendientes (`501`). Todos los errores se devuelven como ProblemDetails (`application/problem+json`).

Respuestas de `POST /api/sesiones`:
- `201` con `sesionId`, `estado`, `pistas` (`indice`, `etiqueta` «Voz k», `audioUrl`) y `pistasEscuchadas`;
- `400` sin consentimiento;
- `403` si el código del estudio falta o es incorrecto;
- `503` si no hay audios certificados.

Respuestas de `GET …/pistas/{indice}/audio`:
- `200 audio/mpeg`;
- `404` si la sesión o la pista no existen;
- `409` si la sesión terminó o expiró, o si la pista está bloqueada porque falta terminar la anterior;
- `503` si el audio no está certificado.

## Experimento intra-sujeto (T2-07 · D-02)

Cada participante escucha **todas** las voces certificadas, en el orden de una fila de un **cuadrado latino de Williams** (`Services/CuadradoLatino.cs`):
- cada voz aparece por igual en cada posición;
- cada par «voz A seguida de voz B» aparece el mismo número de veces, lo que controla el efecto de arrastre;
- con 6 voces hay 6 órdenes; con un número impar de voces, el doble.

El Asignador de T2-05 elige la fila menos usada (empates al azar), con el mismo candado y la misma expiración. `condicion_vocal_id` guarda la **primera** voz del orden; por eso las cuotas del Dashboard siguen balanceadas (cuentan la voz escuchada primero).

El flujo del participante sigue el Figma (P1–P3):
1. consentimiento;
2. prueba de audio y situación;
3. escucha de cada voz;
4. evaluación de cada voz (T2-08).

El **reproductor bloqueado** (`ReproductorBloqueado.jsx`):
- no muestra controles nativos;
- si algo intenta adelantar, vuelve al punto máximo escuchado (retroceder sí se permite);
- si algo cambia la velocidad, la devuelve a 1×;
- quita «adelantar» y «siguiente» de la pantalla de bloqueo del celular;
- activa «Evaluar esta voz» solo al llegar al final.

El servidor también lo impide: no entrega una pista hasta que la anterior se marcó como terminada. Si el estudiante recarga la página, continúa en la misma voz (la sesión se guarda solo en esa pestaña).

Pruebas en celulares y navegadores (T2-19): matriz de casos y planes B en [docs/pruebas/T2-19-moviles.md](docs/pruebas/T2-19-moviles.md).

Migración de este cambio (columnas `orden_condiciones integer[]`, `fila_orden`, `pistas_escuchadas`; ya generada como `20261126193140_OrdenIntraSujeto`):

```bash
cd backend/Makoto.Api
dotnet ef migrations add OrdenIntraSujeto
```

## Asignador de condiciones (T2-05)

Cada participante recibe una de las 6 celdas (género × frecuencia) sin poder elegirla:

1. Se toma un candado de PostgreSQL (`pg_advisory_xact_lock`) para que dos estudiantes que entran al mismo tiempo no ocupen la misma plaza.
2. Las sesiones abandonadas (sin terminar tras `Estudio:ReservaMinutos`, 30 min por defecto) pasan a `Expirada` y liberan su plaza.
3. Se cuenta la ocupación de cada celda certificada: sesiones completadas más las que están en curso.
4. Se elige la celda menos ocupada; si hay empate, al azar.
5. Se crea la sesión con un código de participante `MK-XXXXXXXX` generado en el servidor (sin datos personales).

Solo se asignan celdas cuyo audio pasó la certificación de T2-04. La CI comprueba que 60 sesiones simultáneas quedan 10 por celda.

## Probar la API desde Windows

PowerShell no interpreta las comillas `\"` como `cmd`, por eso el `curl.exe` copiado de `cmd` le envía un JSON roto (error `'\' is an invalid start of a property name`). En PowerShell use `Invoke-RestMethod`:

```powershell
$r = Invoke-RestMethod -Method Post -Uri http://localhost:8080/api/sesiones -ContentType "application/json" -Body '{"consentimientoAceptado":true,"consentimientoVersion":"v1"}'
$r                                                   # sesionId, estado, audioUrl
Start-Process ("http://localhost:8080" + $r.audioUrl) # escucha el audio asignado
# T2-20: login del administrador y cuotas con el token
$t = (Invoke-RestMethod -Method Post -Uri https://makoto-experimental.onrender.com/api/auth/login -ContentType "application/json" -Body '{"usuario":"admin","contrasena":"<Admin__ContrasenaInicial>"}').token
Invoke-RestMethod -Uri https://makoto-experimental.onrender.com/api/admin/cuotas -Headers @{ Authorization = "Bearer $t" }
```

En `cmd`:

```bat
curl.exe -X POST -H "Content-Type: application/json" -d "{\"consentimientoAceptado\":true,\"consentimientoVersion\":\"v1\"}" http://localhost:8080/api/sesiones
```

Si `ESTUDIO_CODIGO_ACCESO` tiene un valor en el `.env`, agregue `"codigoAcceso":"<ese valor>"` al JSON; si no, la API responde `403`.

## Probar contra Neon y prueba de concurrencia (T2-06 · REV-TEC 03)

Guion completo de la revisión: [docs/revisiones/REV-TEC-03.md](docs/revisiones/REV-TEC-03.md).

1. En el `.env`, defina `NEON_DATABASE_URL` con la URI de la rama **desarrollo** de Neon. Vacío = PostgreSQL local.
2. `docker compose up --build`: la API aplica la migración en Neon y sincroniza la certificación de los audios.
3. Envíe 30 sesiones simultáneas y compruebe el balanceo y el audio:

```powershell
powershell -ExecutionPolicy Bypass -File tools\revision\prueba-asignador.ps1 -Contrasena <contraseña del admin> -Sesiones 30
```

4. Borre las sesiones de prueba con `tools/revision/limpiar-pruebas.sql` (SQL Editor de Neon o psql) y vacíe de nuevo `NEON_DATABASE_URL`.

El script funciona en Windows PowerShell 5.1 y en PowerShell 7. Envía las solicitudes en paralelo con `HttpClient` y sube el límite de 2 conexiones por servidor que trae .NET Framework; sin ese cambio, las solicitudes saldrían de dos en dos y no se probaría la concurrencia. Las sesiones de prueba usan `consentimientoVersion = "prueba-rev-tec-03"` (y las de la CI, `"ci"`) para poder separarlas del estudio real.

## Despliegue en Render (T2-18)

Un solo servicio web de Render (Docker) sirve la API y la PWA desde el mismo dominio HTTPS:

```text
Estudiante ──HTTPS──▶ Render (TLS) ──▶ contenedor: ASP.NET Core
                                         ├── /            PWA (wwwroot, compilada en Dockerfile.render)
                                         ├── /api/...     API REST
                                         └── datos/audios/certificados (6 MP3 dentro de la imagen)
                                                │ SSL (sslmode=require)
                                                ▼
                                         Neon · rama «producción»
```

Al ser el mismo origen, no hace falta CORS ni escribir la URL de la API en la PWA (`VITE_API_URL` queda vacío).

### Primer despliegue

1. **Neon:** en la rama **producción**, Connect → *Pooled connection* → copie la URI.
2. **Render** (los cambios de T2-18 deben estar ya en `main` en GitHub, porque Render lee `render.yaml` desde allí):
   1. Entre a dashboard.render.com. Si no lo hizo antes, conecte GitHub: Account Settings → Git → GitHub → Connect y dé acceso al repositorio `makoto-experimental`.
   2. Pulse **New +** (arriba a la derecha) → **Blueprint**.
   3. Elija el repositorio `MezaJose12/makoto-experimental` → **Connect**.
   4. Escriba el nombre del Blueprint (`makoto`), deje la rama `main` y la ruta `render.yaml`.
   5. Render muestra el servicio `makoto-experimental` (Docker, Free, Ohio) y pide las variables con `sync: false`:
      - `DATABASE_URL`: la URI de producción del paso 1.
      - `Estudio__CodigoAcceso`: un código para los participantes, por ejemplo de 8 o más caracteres sin espacios.
      - `Admin__ContrasenaInicial`: la contraseña del usuario `admin` del panel (mínimo 12 caracteres). T2-20.
      - `Jwt__Clave` no se pide: Render la genera (firma las sesiones del panel).
   6. **Deploy Blueprint**. El primer despliegue tarda unos 5–10 min (compila la PWA y .NET). Siga el progreso en el servicio → **Logs**.
   7. Si el nombre `makoto-experimental` ya está ocupado, Render agrega un sufijo a la URL. La URL final aparece arriba en el servicio.
   8. Para cambiar una variable después: servicio → Environment → Edit → Save, rebuild and deploy. No la edite en `render.yaml`.
3. Espere a que termine el despliegue. El log debe mostrar la migración aplicada y «Audios certificados: 6 de 6», sin avisos de `Estudio:CodigoAcceso` ni de `Jwt:Clave`, y «Administrador «admin» creado».
4. Compruebe:
   - `https://<servicio>.onrender.com/health` → `Healthy`
   - `https://<servicio>.onrender.com/health/ready` → `postgresql` y `audios` en `Healthy`
   - `https://<servicio>.onrender.com/openapi/v1.json` → `404` (oculto en producción)
   - `https://<servicio>.onrender.com/?codigo=<código>` → consentimiento → sesión creada
5. Cuando funcione, borre en Render el Static Site y el Web Service anteriores (los de T2-02), para no dejar copias desactualizadas expuestas.

El enlace para los participantes (o su QR) es `https://<servicio>.onrender.com/?codigo=<Estudio__CodigoAcceso>`. Sin el código, la API responde `403` y nadie ajeno al laboratorio puede llenar las cuotas.

Render **no despliega solo** (`autoDeployTrigger: off`), porque sin GitHub Actions nadie comprueba el código antes. Para desplegar: `tools\verificar.ps1` en verde → `git push` → Render → **Manual Deploy → Deploy latest commit**. Así un push con errores nunca llega a la URL que usan los participantes.

Probar la imagen de Render en su equipo, contra el PostgreSQL local:

```powershell
docker build -f Dockerfile.render -t makoto-render .
docker run --rm -p 8081:8080 --network makoto_default -e Jwt__Clave=clave-local-larga-de-prueba-de-32-caracteres-o-mas -e Admin__ContrasenaInicial=contrasena-local-123 -e ConnectionStrings__Default="Host=postgres;Port=5432;Database=makoto;Username=makoto;Password=<la del .env>" makoto-render
# http://localhost:8081  (sin HTTPS en local; HSTS solo se activa detrás de Render)
```

## Seguridad de claves y accesos

| Qué | Dónde vive | Nunca en |
| --- | --- | --- |
| URI de Neon (usuario y contraseña) | `.env` local (rama desarrollo) y Render → Environment (rama producción) | `.env.example`, `appsettings*.json`, `render.yaml`, código, capturas |
| Clave de firma JWT (`Jwt__Clave`) | Render (generada aleatoria) y `.env` local | PWA, código, Git |
| Contraseña del administrador | Render (`Admin__ContrasenaInicial`); en la base solo su hash PBKDF2 | PWA, código, Git, capturas |
| Código del estudio | Render y el enlace o QR que se entrega en el laboratorio | Código de la PWA |
| Contraseña del PostgreSQL local | `.env` | Git |

Medidas en el código:
- **Git:** `.gitignore` ignora `.env` y cualquier variante `.env.*`, salvo la plantilla `.env.example`, que solo lleva valores de ejemplo.
- **Imagen:** `.dockerignore` impide que cualquier `.env`, `.git`, los audios crudos o `tools/` entren en la imagen. `Dockerfile.render` no recibe ningún secreto: llegan como variables de entorno en tiempo de ejecución.
- **Front-end:** todo lo que empieza por `VITE_` es público (queda en el JavaScript). La PWA no lleva claves; el código del estudio llega en el enlace.
- **API en producción:**
  - OpenAPI oculto y errores sin detalles internos.
  - HSTS y cabeceras de seguridad (CSP, `nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy`).
  - Panel limitado a `Seguridad:AdminSolicitudesPorMinuto` solicitudes por minuto y por IP (30 por defecto).
  - Avisos en el log si el código del estudio o la clave del panel faltan.
- **Base de datos:** conexión con SSL obligatorio. `/health` no la consulta, y `/health/ready` solo devuelve estados, nunca mensajes ni cadenas.

**Si una clave llega a GitHub** (aunque luego se borre, sigue en el historial):
1. Cámbiela de inmediato. En Neon: Branches → la rama → Roles → `neondb_owner` → *Reset password*. Hágalo en cada rama que comparta esa contraseña, porque una rama creada a partir de otra hereda sus contraseñas.
2. Actualice la URI nueva en su `.env` y en Render.
3. Quite el valor del archivo y haga commit. El valor antiguo ya no sirve, así que no hace falta reescribir el historial, aunque puede hacerlo con `git filter-repo`.
4. Revise GitHub → Security → Secret scanning por si GitHub detectó el valor.

Buscar secretos en todo el historial antes de cada revisión:

```powershell
git log -p --all | Select-String -Pattern "npg_|neon\.tech|ClaveTemporal=|ContrasenaInicial=|PASSWORD=" | Select-Object -First 20
```

Solo deben aparecer valores de ejemplo (`cambie_esta_clave…`) o vacíos.

## Login del panel con ASP.NET Core Identity (T2-20 · Figma A0)

El panel (`/admin`, incluida la pantalla A5) exige iniciar sesión. Se usa **ASP.NET Core Identity solo núcleo** (`AddIdentityCore`), sin las páginas Razor de *Areas/Identity* ni cookies: la PWA conserva su pantalla A0 y recibe un **JWT**, como pide T2-20.

- **Qué hace Identity:**
  - usuarios y roles (tablas `identity_*`);
  - hash PBKDF2-HMAC-SHA512 (100 000 iteraciones);
  - bloqueo de 1 min tras 5 fallos (`423`);
  - sello de seguridad.
- **Roles:**
  - `Admin` hace todo: Voice Studio, usuarios, accesos y datos.
  - `Investigador` es de solo lectura (cuotas, telemetría y CSV). Sirve para el tutor.
- **JWT HS256** de 2 h firmado con `Jwt__Clave`, con el id del usuario, el rol y el sello de seguridad.
- **Revocación:** cada solicitud compara el sello del token con el de la base. «Cerrar sesión», cambiar la contraseña o eliminar el usuario invalida sus tokens al instante.
- **Registro de accesos** (`accesos_admin`): inicios de sesión, contraseñas incorrectas, bloqueos, cierres, cambios de contraseña y de usuarios, con fecha, IP y navegador. Se ve en *Cuenta y accesos*.
- **Sin registro público de cuentas:** solo un `Admin` crea usuarios (pantalla *Cuenta y accesos*).
- **Participantes:** no tienen cuenta. Su perfil es anónimo (D-07, D-17).

**Puesta en marcha en Render:**
1. Environment:
   - `Admin__ContrasenaInicial`: mínimo 12 caracteres. No la muestre en capturas.
   - `Jwt__Clave`: pulse *Generate*, o escriba 40 o más caracteres al azar.
   - Puede borrar `Admin__ClaveTemporal`.
2. En su PC, genere la migración que crea las tablas de Identity y borra la tabla vieja `administradores`:
   `dotnet ef migrations add IdentityPanel --project backend/Makoto.Api`
3. Haga `verificar.ps1 -SinDocker`, commit, push y **Manual Deploy**. El log debe decir «Administrador «admin» creado con Admin:ContrasenaInicial».
4. Abra `https://makoto-experimental.onrender.com/admin` y entre con el usuario `admin` y la contraseña.
5. En *Cuenta y accesos* puede cambiar la contraseña y crear, por ejemplo, el usuario `tutor` con rol Investigador.

**¿Olvidó la contraseña?**
1. Ponga la nueva en `Admin__ContrasenaInicial` y agregue `Admin__RestablecerContrasena=true`.
2. Despliegue y entre.
3. Vuelva a ponerla en `false` (o bórrela) y despliegue otra vez.

| Endpoint | Rol | Hace |
| --- | --- | --- |
| `POST /api/auth/login` | — | `{usuario, contrasena}` → `{token, expiraUtc, usuario, rol}` |
| `GET /api/auth/sesion` | Admin, Investigador | ¿La sesión sigue vigente? |
| `POST /api/auth/logout` | Admin, Investigador | Revoca todos los tokens del usuario |
| `POST /api/auth/contrasena` | Admin, Investigador | `{actual, nueva}` → token nuevo; cierra las demás sesiones |
| `GET / POST /api/admin/usuarios` · `DELETE /api/admin/usuarios/{id}` | Admin | Cuentas del panel (`{usuario, contrasena, rol}`) |
| `GET /api/admin/accesos?limite=100` | Admin | Registro de accesos |

## Dashboard A1 y exportación CSV (T2-12 · REV-TEC 06)

`/admin`, con sesión. Sigue el Figma A1 y se actualiza cada 30 s mientras la pestaña está visible.

- **Indicadores:**
  - participantes completos (y la meta);
  - sesiones en curso (y expiradas);
  - voces activas;
  - voces certificadas.
  - Debajo: duración media, excluidos por control de atención y última sesión.
- **«Descargar resultados (CSV)»:** dataset anonimizado (detalle abajo). Lo pueden descargar Admin e Investigador.
- **Las 4 tarjetas de acción:**
  - Tarjeta 1 → A2 «Voces del experimento» (D-16, ver abajo). Investigador: solo lectura.
  - Tarjeta 3 → A4 «Voces personalizadas» (D-16 fase 2, solo Admin).
  - Tarjeta 4 → A5 (Voice Studio, solo Admin).
  - La tarjeta 2 (A3) dice «Próximamente»: llega en la fase 3 de D-16.
- **Cuotas en vivo:** por voz, las evaluaciones de sesiones completas (con barra hacia la meta), cuántas sesiones empezaron por esa voz y cuántas están en curso.
- **Contrabalanceo voz × posición:** veces que cada voz se escuchó en 1.º, 2.º… lugar. Con el cuadrado latino las filas deben quedar parejas.
- **Sesiones recientes:** voces verificadas, intentos de adelantar, salidas de la página y latencia.
- **No muestra puntajes de PETS por voz:** el equipo no ve resultados parciales mientras se recogen datos. Se analizan con el CSV al cerrar la recolección.

**Meta de participantes:** en Render → Environment, `Estudio__MetaParticipantes`. Ejemplo: `36`, múltiplo de 6 para completar filas del cuadrado latino. Use el número del análisis de potencia (T1-07). Con `0` no se muestra meta.

**CSV** (`GET /api/admin/exportar.csv`, formato largo: **una fila por participante y voz**, solo sesiones completas):

| Grupo | Columnas |
| --- | --- |
| Sesión | `participante` (código `MK-…`), `fecha` (solo el día), `consentimiento`, `fila_cuadrado`, `posicion` |
| Voz | `voz`, `genero_voz`, `nivel_f0`, `f0_medido_hz` |
| Puntajes | `pets_er`, `pets_ut`, `pets_total` (0,6·ER + 0,4·UT), `calidez`, `intencion` |
| Ítems | `pets_e1`…`pets_u4`, `cal_1`…`cal_4`, `int_1`, `int_2`, `atn_1` (para la fiabilidad, α de Cronbach) |
| Chequeos | `genero_percibido`, `tono`, `naturalidad`, `escucha_completa`, `pista_verificada` (T2-10), `puesto_ranking`, `comentario` |
| Perfil (D-17) | `edad`, `sexo`, `carrera`, `semestre`, `experiencia_voz`, `pss_1`…`pss_4`, `pss_total`, `congruencia_genero` |
| Exclusión y final | `atencion_valor`, `atencion_ok`, `pregunta_abierta`, `observaciones`, `duracion_min` |

- **Exclusiones:** el CSV trae **todas** las sesiones completas, con banderas. En el análisis principal filtre `pista_verificada = 1`, `escucha_completa = 1` y `atencion_ok = 1` (criterios de `docs/instrumentos.md`) e informe cuántas filas quedaron fuera.
- **Anonimizado:** sin id interno de sesión, IP ni hora exacta.
- **Protección contra fórmulas:** los textos que empiezan con `= + - @` llevan un apóstrofo delante (inyección de fórmulas en Excel).
- **Formato:** UTF-8 con BOM, separador `,` y punto decimal (R: `read.csv`; Python: `pandas.read_csv`; SPSS: separador coma). **En Excel en español:** Datos → Obtener datos → Desde texto/CSV → delimitador «Coma». No lo abra con doble clic, porque Excel usaría «;» y la coma decimal.

**Por API** (para la revisión del tutor):
```powershell
$U = "https://makoto-experimental.onrender.com"
$t = (Invoke-RestMethod -Method Post "$U/api/auth/login" -ContentType "application/json" -Body '{"usuario":"admin","contrasena":"<contraseña>"}').token
Invoke-RestMethod "$U/api/admin/resumen" -Headers @{ Authorization = "Bearer $t" }
Invoke-RestMethod "$U/api/admin/balance" -Headers @{ Authorization = "Bearer $t" }
Invoke-WebRequest "$U/api/admin/exportar.csv" -Headers @{ Authorization = "Bearer $t" } -OutFile resultados.csv
```

## Voces del experimento · pantalla A2 (D-16, Tarjeta 1)

`/admin/voces`. Las voces dejan de ser 6 celdas fijas: el panel sube pistas, las certifica y elige cuáles escuchan los participantes.

**Dónde viven los audios.** En Neon, tabla `audios_voz` (el disco de Render se borra en cada despliegue).
- En el **primer arranque** tras desplegar D-16, la API importa a Neon los 6 MP3 de `datos/audios/certificados/` (los de T2-04), una sola vez, si su huella coincide con `certificacion.json`.
- Desde entonces **la base manda**: cambiar los MP3 del repositorio ya no cambia lo que escuchan los participantes. Para reemplazar una voz, súbala desde A2.
- El participante sigue recibiendo el audio en `GET /api/sesiones/{id}/pistas/{n}/audio`; la API lo lee de Neon (con caché en memoria) y comprueba que su huella sea la certificada.

**Subir una pista** (solo Admin). MP3, WAV, M4A, OGG, WEBM o FLAC, hasta 50 MB y 180 s. El servidor ejecuta `tools/audio-pipeline/procesar.py` (Python + Praat, el mismo método que `certificar.py`):
1. mide el original (F0, duración, intensidad);
2. iguala la intensidad a 70 dB y la pasa a MP3 de 128 kbps;
3. mide el MP3 final y calcula su SHA-256;
4. la certifica si: el F0 está a ±5 Hz del objetivo (si se indicó uno), queda fuera de la banda ambigua 145–165 Hz y no satura.

La voz queda **inactiva** al final de la lista, certificada o con sus observaciones. En A2 la pista no se modifica en tono; el ajuste con PSOLA es de la Tarjeta 3 (A4).

**Activar y ordenar.** Interruptor «Activa» y botones ↑ ↓; luego «Guardar voces activas». Reglas del servidor:
- solo se activan voces certificadas, y al menos una;
- las duraciones de las activas no pueden diferir más de 1 s (si no, la voz se marca «Duración fuera de rango»);
- el orden de la lista es el **orden base**: la fila 1 del cuadrado latino de Williams. «Voz 1…n» es la posición de cada activa;
- **si ya hay sesiones** (completas o en curso) y cambia el conjunto u orden activo, el panel pide confirmar. Cada sesión conserva sus voces y su orden; el Asignador vuelve a balancear desde cero para el conjunto nuevo, y en el análisis hay que separar los conjuntos.
- **Eliminar** solo voces inactivas que ningún participante escuchó; las usadas se conservan para el análisis.

**Endpoints** (JWT del panel; lectura Admin e Investigador, cambios solo Admin):

| Método | Ruta | Qué hace |
| --- | --- | --- |
| GET | `/api/admin/voces` | Voces con estado, criterios vigentes, sesiones existentes y si el procesador está instalado |
| GET | `/api/admin/voces/{id}/audio` | MP3 de una voz (para escucharla en el panel) |
| POST | `/api/admin/voces` | Multipart: `archivo`, `codigo`, `genero`, `nivel?`, `f0ObjetivoHz?`, `ajustarF0`, `origen`, `nombre?` → `201` |
| PUT | `/api/admin/voces/conjunto` | `{ orden: [ids], activas: [ids], confirmar }` → `200`, `409` (pide confirmar) o `422` |
| DELETE | `/api/admin/voces/{id}` | Solo voces inactivas y sin sesiones → `204` o `409` |
| POST | `/api/admin/voces/analizar` | D-16 fase 2 (A4). Multipart: `archivo`, `genero` → F0, duración e intensidad del original y diferencia de duración con las activas. No guarda nada |

**Python en Render.** `Dockerfile.render` instala Python, un entorno en `/opt/audio-venv` con `tools/audio-pipeline/requirements-servidor.txt` (Parselmouth, imageio-ffmpeg, numpy) y copia `procesar.py` a `/app/audio-pipeline/`. Variables (ya fijadas en la imagen): `Pipeline__Python`, `Pipeline__Script`. Sin ellas (p. ej. `dotnet run` en Windows sin Python), A2 funciona pero no deja subir pistas. Se procesa una pista a la vez (el plan gratuito tiene 512 MB).

**Criterios** (`appsettings.json → Pipeline`, se podrán editar en A3): `ToleranciaHz` 5, `BandaAmbiguaMinHz`/`MaxHz` 145/165, `IntensidadDb` 70, `MaxDiferenciaDuracionS` 1, `Mp3Kbps` 128, `MaxIntentos` 5, `PrecisionHz` 2.

**Despliegue de esta fase:**
```powershell
# 1) Migración (columnas nuevas de condiciones_vocales + tabla audios_voz)
dotnet ef migrations add VocesDinamicas --project backend/Makoto.Api
# 2) Compilar y probar
powershell -ExecutionPolicy Bypass -File tools\verificar.ps1 -SinDocker
# 3) Commit, push y Render → Manual Deploy (la imagen tarda ~2 min más por Python)
```
En el log de Render, el primer arranque debe decir `Audios importados a la base de datos: 6 de 6 pendientes.`

### Voces personalizadas · A4 y voz clonada A5 → A2 (D-16 fase 2)

**A4** (`/admin/voces-personalizadas`, Tarjeta 3, solo Admin): sube una grabación del guion (WAV, MP3, M4A…).
1. **Analizar con Praat:** F0 medio, duración e intensidad, y cuánto se aleja la duración de las voces activas (máximo 1 s). No guarda nada.
2. **F0 objetivo:** «Mantener original», el de una celda del diseño (p. ej. `M_GRAVE · 100 Hz`) u «Otro…». Si se elige, el servidor lleva el F0 medio al objetivo con **PSOLA** de Praat (Manipulation → PitchTier × factor → overlap-add): toda la curva se multiplica por igual, así que se conserva la entonación y la duración. Se rechaza un objetivo a más de una octava; el panel avisa si el cambio es mayor de ±25–33 %, porque suele sonar artificial.
3. **Certificar y agregar:** 70 dB, MP3, medición del MP3 final y certificación (F0 a ±5 Hz del objetivo, fuera de 145–165 Hz). La voz queda **inactiva** en A2 con origen «Grabación».

**A5 → A2:** después de generar el guion con una voz clonada, «Enviar a voces del experimento» descarga el WAV de Colab (Colab debe seguir encendido) y abre el mismo formulario. La voz queda con origen «Clonada (XTTS)» y el nombre de la voz de Voice Studio.

## Flujo del participante: bienvenida, perfil anónimo e instrumentos (D-17)

1. `/`: **bienvenida** (`BienvenidaView.jsx`). Presenta el estudio (≈ 25 min, anónimo, voluntario) y tiene el botón «Participar en el estudio». Abajo hay un enlace discreto a «Acceso administrador». Conserva el código del laboratorio: `/?codigo=XXXX` pasa a `/estudio?codigo=XXXX`. Los enlaces y QR que ya circulan siguen funcionando.
2. `/estudio`: **consentimiento** (versión `v3`, menciona el perfil y las preguntas de estrés).
3. **Perfil anónimo** (`PerfilParticipante.jsx`, `POST /api/sesiones/{id}/perfil`):
   - edad (18–99), sexo, carrera (opcional), semestre (opcional) y experiencia con asistentes de voz;
   - **PSS-4**: estrés del último mes, 0–16.
   - Sin nombre, correo ni cuenta. Hasta completarlo, el servidor no entrega ningún audio (`409`).
4. Prueba de audio y situación. Luego, por cada voz: escucha → **PETS + Calidez + Intención de uso (2 ítems) + chequeos**. En la voz del medio, un **control de atención** mezclado con PETS («mueve esta barra hasta 100»).
5. **Final:** ranking, **pregunta abierta** («¿Qué hizo que una voz te pareciera más empática?») y observaciones. Los datos personales ya no se piden aquí.

Ítems, fuentes y puntuación: `docs/instrumentos.md` (secciones 4 a 8). Criterio de exclusión: control de atención < 90.

Migración: `dotnet ef migrations add PerfilEInstrumentos --project backend/Makoto.Api`. Agrega 7 ítems al catálogo (2 de intención, 1 de atención y 4 del PSS-4) y las columnas `carrera`, `semestre`, `pss`, `pss_total`, `perfil_utc` y `pregunta_abierta` en `datos_participante`.

Las sesiones que estaban a mitad del Test al desplegar (sin perfil) vuelven a la pantalla del perfil al recargar.

## Test por voz y comparación final (T2-08)

Pantallas P4–P6 del Figma, ítems de `docs/instrumentos.md`:

| Pantalla | Qué responde el participante | Componente |
| --- | --- | --- |
| **P4 · después de cada voz** | PETS (10 deslizadores de 0 a 100, **orden aleatorio en cada voz**), Calidez (4 ítems de 1 a 7), género y tono percibidos, naturalidad, «¿escuchaste completo?» y comentario opcional | `EvaluacionVoz.jsx` |
| **P5 · al final** | Ranking de las voces (↑ ↓, con 5 s de cada una para recordarlas), pregunta abierta y observaciones. Desde D-17, edad, sexo y experiencia se piden al inicio | `ComparacionFinal.jsx` |
| **P6** | Código anónimo `MK-…` y recurso de Bienestar Estudiantil | `ExperimentoView.jsx` |

Reglas que aplica el servidor:
- Orden estricto: **escuchar → evaluar → siguiente voz**. No se entrega el audio de la voz k+1 sin la evaluación de la voz k (`409`).
- Cada voz se evalúa **una sola vez** (índice único `sesion_id, pista`) y solo si se escuchó completa.
- Todas las respuestas son obligatorias, una por ítem activo y dentro de su escala (`400`).
- La **voz evaluada la decide el servidor** (`condicion_vocal_id`) según el orden de la sesión; el navegador solo conoce «Voz k».
- `finalizar` exige las n voces evaluadas y un ranking con cada voz exactamente una vez. Guarda el ranking como ids de voz (`ranking_condiciones`), cierra la sesión y libera la pestaña.
- Si el estudiante recarga la página, retoma en la evaluación pendiente, la siguiente voz o la comparación final.

En la telemetría quedan `TestStart` y `TestSubmit`, este último con el orden en que se mostraron los ítems de PETS y el tiempo de respuesta.

**Resultados en formato largo** (una fila por participante y voz, con PETS-ER, PETS-UT, PETS total, Calidez, chequeos, puesto en el ranking y covariables), solo de voces verificadas como escuchadas: `tools/revision/resultados.sql`.

Migración de este cambio:
- `evaluaciones`: una por voz, con `pista`, `condicion_vocal_id`, `tono` (1–7), `escucha_completa` y `comentario`;
- `datos_participante`: `edad`, `experiencia_voz` y `observaciones`;
- `sesiones_experimentales.ranking_condiciones`;
- siembra de los 14 ítems.

```bash
dotnet ef migrations add TestPorVoz --project backend/Makoto.Api
```

## Telemetría (T2-10 · REV-TEC 05)

Demuestra que cada voz se escuchó completa y registra lo que podría invalidar una escucha. Guion de la revisión: [docs/revisiones/REV-TEC-05.md](docs/revisiones/REV-TEC-05.md). Consultas para el análisis: `tools/revision/telemetria.sql`.

- **El reproductor envía**:
  - `AudioStart` (con latencia del clic al sonido), `AudioPause`, `AudioResume` y `AudioEnd`;
  - `SeekBlocked` y `RateBlocked` (intentos bloqueados);
  - `Buffering` (cortes de red) y `AudioError`;
  - `PageHidden` y `PageVisible` (cambió de pestaña o de app).

  Usa `fetch` con `keepalive`: si la red falla, el participante no se entera ni se bloquea.
- **El servidor verifica** cada pista al recibir `/pistas/{k}/fin`: el tiempo real desde el primer `AudioStart`, medido con el **reloj del servidor**, debe cubrir la duración certificada (−1 s). Guarda `PistaVerificada` con `valida = true` o `false`. Una pista no válida se desbloquea igual, pero queda marcada para excluirla del análisis.
- **Límites:** 1000 eventos por sesión (`429`), pista dentro del orden, hasta 10 detalles de 200 caracteres, y `PistaVerificada` solo la puede crear el servidor (`400`).
- **Privacidad:** solo tiempos y acciones de la sesión anónima.

Migración de este cambio (columnas `pista`, `posicion_seg`, `cliente_utc`, `valida` e índice por sesión y pista):

```bash
dotnet ef migrations add TelemetriaPorPista --project backend/Makoto.Api
```

## Clonación de voz · Modulo_Extraccion (D-15, Tarjeta 4)

Servicio aparte (FastAPI, puerto 8000) que extrae una voz de un audio o video (Demucs) y genera el guion con ella (XTTS-v2). Instalación, variables, API, pruebas y problemas frecuentes: [Modulo_Extraccion/README.md](Modulo_Extraccion/README.md).

Correcciones aplicadas antes de integrarlo (01/12/2026):
- validación de ids (antes `DELETE /api/voices/..` podía borrar todas las voces);
- la clave solo va en la cabecera `X-API-Key`;
- semilla y velocidad en la síntesis;
- metadatos de origen y SHA-256;
- trabajos guardados en disco;
- límite de subida;
- dependencias fijas.

`venv/`, `Modulo_Extraccion/data/` (voces y audios de personas), `web-app/.env`, `node_modules/`, `__pycache__/`, `.ipynb_checkpoints/`, los ZIP exportados y los archivos de modelos (`*.pth`, `*.pt`, `*.ckpt`, `*.safetensors`) no se suben a Git (ver `.gitignore`).

**Con GPU gratuita:** el cuaderno `Modulo_Extraccion/colab/VoiceStudio.ipynb` hace lo mismo en Google Colab, desde el cuaderno y sin servidor (Colab prohíbe servir APIs, proxies y deepfakes). Guarda modelos, voces y pistas en Google Drive y exporta un ZIP (WAV + JSON) para subirlo a Makoto.

### Desde el panel de Makoto (pantalla A5 · `/admin/voz-desde-audio`)

```
Navegador (admin) ──JWT──▶ Makoto (Render) ──X-API-Key──▶ Voice Studio (Colab, túnel https)
```

El navegador solo habla con Makoto. Makoto reenvía al túnel de Colab con `VoiceStudio__ApiKey`, que vive solo en Render: ni la clave ni la URL llegan al JavaScript y la CSP sigue en `'self'`.

**Puesta en marcha:**
1. **Render → Environment:** agregue `VoiceStudio__ApiKey` (una clave larga) y despliegue (Manual Deploy). En local va en `.env` como `VOICE_STUDIO_API_KEY`.
2. **Migración** (tabla `ajustes`, donde se guarda la URL): `dotnet ef migrations add AjustesVoiceStudio --project backend/Makoto.Api`. Se aplica sola al arrancar.
3. **Colab:** abra `Modulo_Extraccion/colab/VoiceStudio_API.ipynb`. En la celda 4 ponga en `API_KEY` la **misma** clave de Render y ejecute las celdas 1 a 5.
4. **Makoto:** abra `/admin`, luego «Voz a partir de un audio», pegue la URL `https://….trycloudflare.com` y pulse «Guardar y probar». Debe decir «Conectado».
5. **Usar:**
   1. suba un audio o video (hasta 100 MB) y elija el tramo de 5 a 90 s;
   2. extraiga la voz;
   3. escúchela;
   4. pegue el guion y genere el audio;
   5. descargue el WAV y su JSON (semilla, velocidad, SHA-256).

La URL del túnel cambia cada vez que se ejecuta la celda 5. Vuelva a pegarla en el panel.

**Endpoints** (todos con la sesión del administrador, `Authorization: Bearer`, límite propio de 120 solicitudes por minuto por IP):

| Método | Ruta `/api/admin/voice-studio/…` | Hace |
| --- | --- | --- |
| GET / PUT | `conexion` | Ver o guardar la URL del túnel (PUT valida https y prueba la conexión) |
| GET | `estado` | ¿Responde Voice Studio? Número de voces y latencia |
| GET / POST | `voces` | Listar voces · subir audio o video (`archivo`, `nombre`, `consentimiento`, `aislar`, `origen`, `inicio`, `duracion`) → `job_id` |
| GET / DELETE | `voces/{id}/muestra` · `voces/{id}` | Escuchar la muestra · borrar la voz |
| POST | `sintesis` | `{vozId, texto, idioma, semilla, velocidad}` → `job_id` |
| GET | `trabajos/{id}` | Avance (`progress`, `stage`, `eta`) |
| GET | `audios/{id}` · `audios/{id}/meta` | WAV generado · metadatos |

Un `401` de Colab se devuelve como `502` («clave de Voice Studio incorrecta»), para no confundirlo con la clave del panel. Colab apagado o URL vieja: `503`.

> Colab gratuito no permite servir APIs ni túneles prolongados: use el panel solo para generar las voces (sesiones cortas) y apague la API con la celda 7. Las pistas generadas aún deben medirse y certificarse como las demás voces (pantalla A2, pendiente) antes de usarse en el test.

## Audios: síntesis y certificación (T2-03 y T2-04)

Se ejecuta desde `tools/audio-pipeline` (necesita Python 3.12 y una clave de Azure Speech):

```bat
cd tools\audio-pipeline
python -m venv .venv
.venv\Scripts\activate
pip install -r requirements.txt
python -m pytest -q tests

set AZURE_SPEECH_KEY=su_clave
set AZURE_SPEECH_REGION=su_region
python sintetizar.py voces       # comprueba que es-EC-AndreaNeural y es-EC-LuisNeural existen
python sintetizar.py generar     # datos/audios/crudos/*.wav + sintesis.json
python certificar.py             # datos/audios/certificados/*.mp3 + certificacion.json
```

- En `cmd`, `set VARIABLE=valor` va sin espacios alrededor del `=` y sin comillas: `set AZURE_SPEECH_REGION="brazilsouth"` guarda las comillas y la URL falla con `%22brazilsouth%22`. `sintetizar.py` ya limpia comillas y espacios, pero conviene escribirlo bien. En PowerShell: `$env:AZURE_SPEECH_KEY="su_clave"`.
- Ejecute `activate` y `pytest` en líneas separadas y siempre desde `tools/audio-pipeline` (desde otra carpeta pytest no encuentra `tests`).
- El F0 se calibra por iteraciones: se sintetiza con `<prosody pitch>`, se mide con Praat y se corrige hasta quedar a ±5 Hz del objetivo.
- La certificación iguala la intensidad a 70 dB, exige que las 6 pistas duren lo mismo (±1 s) y guarda el SHA-256 de cada MP3. La API recalcula las huellas al arrancar y solo asigna las celdas que coinciden.
- Luis habla más lento que Andrea (37,25 s frente a 32,21 s con el mismo guion), por eso `config.json` usa una velocidad por voz: Femenino `-7%` y Masculino `+7%`.
- El guion definitivo (D-05, 25/11) y sus criterios están en [docs/decisiones.md](docs/decisiones.md). Cada vez que cambie `guion.txt`, vuelva a ejecutar `generar` y `certificar`, suba los 6 MP3 nuevos y `certificacion.json`, y vuelva a desplegar en Render. La API solo asigna las celdas cuya huella coincide.

Resultado aprobado (25/11/2026, con el guion borrador de 87 palabras; se repite con el guion definitivo):

| Celda | Objetivo | F0 medido | Duración |
| --- | --- | --- | --- |
| F_GRAVE | 175 Hz | 173,13 Hz | 34,63 s |
| F_NEUTRA | 210 Hz | 207,89 Hz | 34,63 s |
| F_AGUDA | 255 Hz | 253,46 Hz | 34,65 s |
| M_GRAVE | 100 Hz | 101,53 Hz | 34,80 s |
| M_NEUTRA | 118 Hz | 116,71 Hz | 34,82 s |
| M_AGUDA | 138 Hz | 137,52 Hz | 34,82 s |

Ningún F0 cae en la banda ambigua de 145–165 Hz. El contrato completo está en http://localhost:8080/openapi/v1.json (solo en desarrollo).

## PWA

```bash
cd frontend/makoto-pwa
npm install
npm run dev        # http://localhost:5173, conectada a la API local
```

## Ejecutar sin Docker (Visual Studio o `dotnet run`)

La API necesita una base de datos. Use una de estas dos opciones, guardadas como secreto de usuario (nunca en `appsettings.json`):

```bash
cd backend/Makoto.Api
# Opción A: el PostgreSQL de Docker Compose
dotnet user-secrets set "ConnectionStrings:Default" "Host=localhost;Port=5432;Database=makoto;Username=makoto;Password=<la del .env>"
# Opción B: Neon (rama de desarrollo)
dotnet user-secrets set "ConnectionStrings:Default" "<cadena de Neon en formato Npgsql>"
dotnet run
```

También puede definir la variable de entorno `DATABASE_URL` con la URI que entrega Neon (`postgresql://…`); tiene prioridad sobre `ConnectionStrings:Default`.

## Configuración

| Variable | Uso | Ejemplo |
| --- | --- | --- |
| `DATABASE_URL` | URI de PostgreSQL (Neon). Se convierte a Npgsql con SSL. | `postgresql://usuario:clave@host/neondb?sslmode=require` |
| `NEON_DATABASE_URL` (solo `.env`) | Docker Compose la pasa como `DATABASE_URL`, para probar contra la rama desarrollo de Neon | (secreto) |
| `ConnectionStrings__Default` | Cadena de Npgsql, si no hay `DATABASE_URL` | `Host=postgres;Port=5432;…` |
| `Audios__Ruta` | Carpeta de audios | `/app/datos/audios` |
| `Cors__Origenes__0` | Origen permitido de la PWA | `http://localhost:5173` |
| `PORT` | Puerto, si la plataforma lo define (Render) | `8080` |
| `Estudio__MetaParticipantes` | T2-12: meta de participantes completos (Dashboard). `0` = sin meta | `36` |
| `Jwt__Clave` | T2-20: firma los JWT del panel (mínimo 32 caracteres). Render la genera | (secreto) |
| `Jwt__MinutosValidez` | T2-20: duración de la sesión del panel | `120` |
| `Admin__Usuario` | T2-20: usuario del panel que se crea al arrancar | `admin` |
| `Admin__ContrasenaInicial` | T2-20: contraseña de ese usuario (mínimo 12). Solo se usa para crearlo o restablecerlo | (secreto) |
| `Admin__RestablecerContrasena` | T2-20: `true` vuelve a poner la contraseña inicial y quita el bloqueo (después, `false`) | `false` |
| `Seguridad__LoginIntentosMaximos` / `Seguridad__LoginBloqueoSegundos` | T2-20: bloqueo de la cuenta tras N fallos | `5` / `60` |
| `Seguridad__LoginSolicitudesPorMinuto` | T2-20: intentos de login por IP y minuto (`429`) | `10` |
| `Estudio__CodigoAcceso` | Código que se entrega a los participantes; vacío = sin código | (secreto) |
| `Estudio__ReservaMinutos` | Minutos antes de liberar la plaza de una sesión abandonada | `30` |
| `Database__AplicarMigraciones` | Aplica migraciones al arrancar (por defecto `true`) | `true` |
| `Seguridad__AdminSolicitudesPorMinuto` | Límite de solicitudes al panel por IP y minuto (`429` al superarlo) | `30` |
| `VoiceStudio__ApiKey` | D-15: clave de Voice Studio, igual a `API_KEY` de Colab. Solo en el servidor | (secreto) |
| `VoiceStudio__Url` | D-15: URL por defecto de Voice Studio; la que se pega en el panel tiene prioridad | `https://….trycloudflare.com` |
| `Seguridad__VoiceStudioSolicitudesPorMinuto` | D-15: límite del panel de voces (consulta el avance cada 2 s) | `120` |
| `Pipeline__Python` / `Pipeline__Script` | D-16: Python con Parselmouth y ruta de `procesar.py`. `Dockerfile.render` los fija; en local, por defecto `python3` y `tools/audio-pipeline/procesar.py` | `/opt/audio-venv/bin/python` |
| `Pipeline__TiempoMaximoSegundos` | D-16: tiempo máximo para procesar una pista | `180` |
| `Pipeline__ToleranciaHz`, `__IntensidadDb`, `__MaxDiferenciaDuracionS`… | D-16: criterios de certificación por defecto (ver «Voces del experimento») | `5`, `70`, `1` |
| `ASPNETCORE_FORWARDEDHEADERS_ENABLED` | Lo fija `Dockerfile.render`: la API reconoce el HTTPS y la IP real detrás del proxy de Render | `true` |

## Verificación sin GitHub Actions (D-14)

GitHub Actions está deshabilitado en la cuenta universitaria, así que la CI no corre en GitHub. Hasta resolverlo, la misma verificación se ejecuta en local:

```powershell
git config core.hooksPath .githooks                                     # una vez por clon: control de secretos en cada commit
powershell -ExecutionPolicy Bypass -File tools\verificar.ps1            # antes de cada push y de cada despliegue
powershell -ExecutionPolicy Bypass -File tools\verificar.ps1 -SinDocker # versión rápida (sin Docker)
```

`verificar.ps1` revisa:
1. que no haya secretos en los archivos versionados;
2. `dotnet test`;
3. lint y compilación de la PWA;
4. `pytest` del pipeline de audio;
5. Docker Compose desde cero, en un proyecto aparte que no borra sus datos locales: salud, 6 condiciones, 60 sesiones simultáneas → 10 por celda y audio MP3;
6. la compilación de `Dockerfile.render`.

Termina con un resumen y «Todo en verde» o «NO suba ni despliegue». Antes del paso 5, detenga su entorno (`docker compose stop`), porque usa el puerto 8080.

El hook `pre-commit` rechaza el commit si incluye `.env`, certificados (`.pem`, `.pfx`, `.key`) o una URI o contraseña de base de datos. Los ejemplos `usuario:clave@` sí se permiten.

Guarde la salida de `verificar.ps1` (captura o `... | Tee-Object verificacion.txt`) como evidencia en cada revisión técnica, en lugar de la pestaña Actions.

## Pruebas

```bash
dotnet test Makoto.slnx
```

Las pruebas no necesitan PostgreSQL: comprueban la conversión de la cadena de conexión, el catálogo 2×3 (ningún F0 en la banda ambigua), los nombres de columna, `/health` sin base de datos, OpenAPI oculto en producción, CORS, la clave del panel, los códigos 400, 403 y 501, la verificación de huellas de los audios y las reglas del Asignador (celda menos ocupada, empates al azar, 600 asignaciones → 100 por celda, formato del código de participante). La concurrencia real con PostgreSQL se prueba en la CI.

Para revisar dependencias vulnerables: `dotnet list package --vulnerable --include-transitive`.

## Verificación de REV-TEC 01

- [ ] `docker compose up --build` levanta `postgres` y `backend` sin errores.
- [ ] `GET /health` responde `200 Healthy`.
- [ ] `GET /health/ready` responde `200` con `postgresql` y `audios` en `Healthy`.
- [ ] `dotnet test` pasa todas las pruebas.
- [ ] La CI termina en verde (mientras Actions esté deshabilitado: `tools\verificar.ps1` en verde).
- [ ] Ningún secreto en el repositorio (`.env` y contraseñas fuera de Git).

## Verificación de REV-TEC 02

- [ ] La migración crea las 8 tablas y siembra las 6 condiciones (en local y en Neon).
- [ ] `GET /api/admin/condiciones` con sesión (antes `X-Admin-Key`, desde T2-20 JWT) devuelve las 6 celdas; sin ella, `401`.
- [ ] `/openapi/v1.json` muestra todos los endpoints con sus esquemas.
- [ ] La PWA (`npm run dev`) muestra las cuotas en el Dashboard y el aviso 501 en el Experimento.
- [ ] La CI termina en verde: back-end, PWA y Docker Compose (o `tools\verificar.ps1`).

## Verificación de REV-TEC 03

- [ ] Los 6 audios están en `datos/audios/certificados/` y `/health/ready` informa «Audios certificados: 6 de 6» en el log.
- [ ] `POST /api/sesiones` responde `201` con `sesionId` y `audioUrl`, y el audio se reproduce.
- [ ] Sin consentimiento responde `400`; con un código de estudio incorrecto, `403`.
- [ ] El Dashboard muestra la sesión «en curso» en su celda.
- [ ] 60 sesiones simultáneas → 10 por celda (`tools\verificar.ps1`, paso 5).

## Problemas frecuentes

| Síntoma | Causa y solución |
| --- | --- |
| `dotnet ef migrations add` dice que no puede crear el DbContext | Falta la cadena en tiempo de diseño. La resuelve `Data/MakotoDbContextFactory.cs`; ejecute el comando desde `backend/Makoto.Api`. |
| Docker: `relation "administradores" already exists` | El volumen tiene tablas de una migración anterior o hay dos migraciones iniciales. `docker compose down -v` (si persiste, `docker volume rm makoto_makoto_pgdata`) y deje una sola migración en `Migrations/`. |
| Log: `relation "__EFMigrationsHistory" does not exist` | Normal en el primer arranque: EF Core la crea en ese momento. |
| La PWA dice «página no encontrada» | La PWA corre en http://localhost:5173 con `npm run dev`; el puerto 8080 es solo la API. |
| Advertencia NU1903 (vulnerabilidad transitiva) | Use las versiones fijas del `.csproj` (Design 10.0.15, Npgsql EF 10.0.4), no `10.0.*`. |
| `git push`: `'origin' does not appear to be a git repository` | `git remote add origin https://github.com/MezaJose12/makoto-experimental.git` y luego `git push -u origin main`. |
| `curl.exe` en PowerShell: `'\' is an invalid start of a property name` | Use `Invoke-RestMethod` (ver «Probar la API desde Windows»). |
| Azure: URL con `%22` o `ConnectionError` | Comillas o espacios en `set AZURE_SPEECH_REGION`. Escríbalo sin comillas ni espacios. |
| `pytest`: `file or directory not found: tests` | Ejecútelo desde `tools/audio-pipeline`. |
| Neon o Render: `relation "…" already exists` (SqlState 42P07) al migrar | La rama tiene tablas creadas antes con `EnsureCreatedAsync()` (despliegue de T2-02) y sin historial de migraciones. Pasa en **desarrollo** y también en **producción** en el primer despliegue de T2-18. En el SQL Editor de Neon, con la rama correcta seleccionada: 1) compruebe que no hay datos reales del estudio (`SELECT COUNT(*) FROM sesiones_experimentales;`); 2) `DROP SCHEMA public CASCADE; CREATE SCHEMA public;`; 3) vuelva a desplegar (Render → Manual Deploy → Deploy latest commit) o a arrancar la API. Con datos reales, no borre: exporte primero (`pg_dump`). |
| La primera solicitud a Neon tarda o falla una vez | Arranque en frío de Neon: la base se apaga por inactividad. `EnableRetryOnFailure` reintenta. Antes de una demostración, abra `/health/ready`. |
| PowerShell: «la ejecución de scripts está deshabilitada» | Ejecute el script con `powershell -ExecutionPolicy Bypass -File …`. Solo afecta a esa ejecución. |
| Las cuotas del Dashboard incluyen sesiones de prueba | Ejecute `tools/revision/limpiar-pruebas.sql`. |
| Render: el log avisa «Estudio:CodigoAcceso está vacío» | Defina `Estudio__CodigoAcceso` en Render → Environment y vuelva a desplegar. |
| La PWA en Render dice «El enlace no tiene un código de estudio válido» | Abra la URL con `?codigo=<código>`, el mismo valor de `Estudio__CodigoAcceso`. |
| El panel responde `429 Too Many Requests` | Se superó el límite de intentos por minuto. Espere un minuto. |
| La primera visita a Render tarda unos 50 s | El plan gratuito duerme el servicio tras 15 min sin uso. Ábralo unos minutos antes de cada sesión o demostración, junto con `/health/ready` para despertar Neon. |
| `git status` muestra miles de archivos de `Modulo_Extraccion/venv` | `.gitignore` ya ignora `venv/`. Si se agregaron antes, quítelos del índice: `git rm -r --cached Modulo_Extraccion/venv` (no borra la carpeta) |
| Tras actualizar a T2-10, `column e.pista does not exist` | Falta la migración: `dotnet ef migrations add TelemetriaPorPista --project backend/Makoto.Api` |
| La telemetría muestra `pistasVerificadas` menor que `pistasEscuchadas` | Alguna pista terminó antes de su duración (p. ej. se llamó a `/fin` sin escuchar o el reloj del servidor cambió). Revise la consulta 2 de `tools/revision/telemetria.sql` |
| `docker compose build` tarda mucho o dice «transferring context» de varios GB | Algo pesado entró al contexto de Docker. `.dockerignore` ya excluye `Modulo_Extraccion` (venv y modelos de Voice Studio); revise que no haya otra carpeta grande nueva |
| Tras actualizar a T2-08, `column e.pista does not exist` en `evaluaciones` o `relation … instrumento_items` vacía | Falta la migración: `dotnet ef migrations add TestPorVoz --project backend/Makoto.Api` |
| `409 Pista bloqueada · Evalúe la voz anterior` | Es lo esperado: la voz siguiente se desbloquea al enviar el cuestionario de la anterior |
| El Test dice «Faltan N respuestas (marcadas en amarillo)» | Cada deslizador hay que moverlo o tocarlo al menos una vez (empieza «sin responder» para no sesgar hacia 50) |
| La pestaña Actions de GitHub no ejecuta nada | Actions está deshabilitado en la cuenta universitaria (D-14). Use `tools\verificar.ps1`. |
| `verificar.ps1`: «El puerto 8080 está en uso» | Detenga su entorno con `docker compose stop` y repita. |
| `git commit`: «pre-commit: … puede contener secretos» | El hook detectó un `.env` o una contraseña. Quítelo del commit (`git restore --staged <archivo>`) y guarde el valor solo en `.env` o en Render. |
| La CI falla en «Crear .env de prueba» | `.env.example` debe estar en Git (no en `.gitignore`) y sin valores reales. |
| `dotnet ef`, `dotnet test` o `dotnet run`: «Could not load file or assembly … Makoto.Api.dll. Una directiva de Control de aplicaciones bloqueó este archivo (0x800711C7)» | No es un error del código: Windows (**Control inteligente de aplicaciones** o una directiva WDAC del equipo) bloquea la DLL recién compilada porque no está firmada. 1) Desbloquee la carpeta: `Get-ChildItem -Recurse \| Unblock-File` desde la raíz del repo, borre `bin` y `obj` y compile de nuevo. 2) Si sigue: Seguridad de Windows → Control de aplicaciones y navegador → Control inteligente de aplicaciones → Desactivado (no se puede volver a activar sin reinstalar Windows). 3) Sin tocar Windows: genere la migración en Docker (ver «Base de datos y migraciones»). Confirme la causa en el Visor de eventos → Microsoft → Windows → CodeIntegrity → Operational |
| `dotnet ef`: «No project was found» | El comando se ejecutó fuera de `backend/Makoto.Api`. Desde la raíz del repositorio: `dotnet ef migrations add <Nombre> --project backend/Makoto.Api`. |
| `GET …/pistas/2/audio` responde `409 Pista bloqueada` | Es lo esperado: la voz 2 se desbloquea cuando la PWA avisa que la voz 1 terminó (`POST …/pistas/1/fin`). |
| Tras actualizar a T2-07, la API falla con `column s.orden_condiciones does not exist` | Falta la migración: `dotnet ef migrations add OrdenIntraSujeto` en `backend/Makoto.Api` y volver a arrancar. |
| Participante: «Complete sus datos antes de escuchar las voces» (`409`) | La sesión no tiene perfil (D-17). Recargue la página: vuelve a la pantalla «Sobre ti» |
| Participante: el enlace viejo `/?codigo=…` muestra la bienvenida en lugar del consentimiento | Es lo esperado (D-17): «Participar en el estudio» lleva a `/estudio?codigo=…` con el mismo código |
| `resultados.sql`: faltan filas de algunos participantes | Desde D-17 se excluyen las sesiones con control de atención < 90 (`atn_1`). Para verlas, quite esa condición del `WHERE` |
| CSV en Excel: todo en una columna o los decimales mal | Excel en español usa «;» y coma decimal. Impórtelo con Datos → Desde texto/CSV → delimitador «Coma» |
| CSV: un comentario aparece con `'` delante | Es la protección contra fórmulas: el texto empezaba con `= + - @`. Quítelo al analizar si hace falta |
| Dashboard: la barra de «Evaluaciones» no aparece | No hay meta definida: agregue `Estudio__MetaParticipantes` en Render y despliegue |
| Panel: «Login no configurado» (`503`) | Falta `Jwt__Clave` (mínimo 32 caracteres) en Render → Environment. Agréguela y despliegue |
| Panel: «Usuario o contraseña incorrectos» con la contraseña correcta | La cuenta se creó con otra `Admin__ContrasenaInicial`, o no se creó (el log dice «nadie puede entrar»). Use `Admin__RestablecerContrasena=true` (ver «Login del panel con ASP.NET Core Identity») |
| Tras migrar a Identity, la contraseña de antes no sirve | La tabla `administradores` se reemplazó por `identity_usuarios`: la cuenta se vuelve a crear con `Admin__ContrasenaInicial` en el primer arranque. Si ya existía otra, use `Admin__RestablecerContrasena=true` |
| Panel: «La sesión se cerró o la contraseña cambió» | Se cerró sesión en otro lado, se cambió la contraseña o se eliminó el usuario (Identity revocó el token). Vuelva a entrar |
| Panel: «Sin permiso» (`403`) | La cuenta es `Investigador` (solo lectura). Voice Studio, usuarios y accesos son de `Admin` |
| `dotnet ef migrations add IdentityPanel`: «The type or namespace name 'IdentityDbContext' could not be found» | Falta restaurar el paquete nuevo: `dotnet restore backend/Makoto.Api` y repita |
| Panel: «Cuenta bloqueada» (`423`) | 5 intentos fallidos: espere 1 minuto. Si fue otra persona, cambie la contraseña |
| Panel: vuelve al login solo | La sesión dura 2 h y vive en la pestaña: al cerrarla o vencer se pide de nuevo. También pasa si se cambió `Jwt__Clave` (invalida todas las sesiones) o si Identity revocó el token |
| `prueba-asignador.ps1`: «no se encuentra el parámetro ClaveAdmin» | Desde T2-20 se usa `-Contrasena <contraseña del admin>` (y `-Usuario`, por defecto `admin`) |
| Panel de voces: «Falta VoiceStudio__ApiKey en el servidor» | Agréguela en Render → Environment (o `VOICE_STUDIO_API_KEY` en `.env`) y despliegue de nuevo |
| Panel de voces: «Voice Studio rechazó la clave» o `502` | `VoiceStudio__ApiKey` (Render) y `API_KEY` (celda 4 de Colab) no son iguales. Corrija una y, si cambió Colab, vuelva a ejecutar la celda 5 y pegue la URL nueva |
| Panel de voces: «No responde» o `503` | Colab se apagó o la URL cambió. Ejecute la celda 5 de `VoiceStudio_API.ipynb` y pegue la URL nueva |
| Panel de voces: «URL no válida» | Pegue solo `https://xxxx.trycloudflare.com`, sin rutas ni `?…`. En producción no se acepta `http://` |
| Tras actualizar a D-15, `relation "ajustes" does not exist` | Falta la migración: `dotnet ef migrations add AjustesVoiceStudio --project backend/Makoto.Api` |
| Panel de voces: «Not Found» al generar (o falta el JSON de metadatos) | En Colab está el `main.py` antiguo (el de la carpeta del Escritorio), que no tiene `/api/audio/{id}/meta` ni el campo `origin`. Suba `Modulo_Extraccion/main.py` del repo en la celda 2 (responda `s` para reemplazarlo), ejecute la celda 5 y pegue la URL nueva |
| Subir un video: `413` | El túnel de Colab admite hasta 100 MB. Recorte el video o extraiga solo el audio |
| Tras actualizar a D-16, `column c.activa does not exist` o `relation "audios_voz" does not exist` | Falta la migración: `dotnet ef migrations add VocesDinamicas --project backend/Makoto.Api` |
| A2: «El procesador de audio no está instalado en este servidor» | La API no encuentra `procesar.py` o Python. En Render, despliegue con el `Dockerfile.render` de D-16. En local, instale `tools/audio-pipeline/requirements.txt` y defina `Pipeline__Python` (p. ej. `python`) |
| A2: «No se detectó voz en el audio» (`422`) | El archivo está en silencio o es música. Suba la pista con la voz |
| A2: «No se pudo leer el audio» (`422`) | El archivo está dañado o no es audio. Conviértalo a WAV o MP3 |
| A2: «Ya hay participantes» al guardar | Es lo esperado si ya hay sesiones: confirme solo si quiere cambiar el conjunto de voces del estudio (se analiza por separado) |
| A2: «Las voces activas difieren X s en duración» (`422`) | Desactive la voz más larga o la más corta, o vuelva a generarla con otra velocidad |
| A4: «El F0 objetivo está demasiado lejos del original: más de una octava» (`422`) | Elija un objetivo más cercano o grabe en un tono más cercano al deseado |
| A4: la voz queda «No certificada» con «F0 … fuera de ±5 Hz del objetivo» | PSOLA no alcanzó el objetivo (voz muy irregular o con ruido). Grabe en un lugar silencioso o elija un objetivo más cercano |
| A5: «No se pudo descargar el audio de Colab» al enviar a voces | Colab se apagó o cambió la URL: vuelva a conectarlo y genere de nuevo, o descargue el WAV y súbalo en A4 |
| A2: «Voz en uso» al eliminar | Algún participante la escuchó: se conserva para el análisis. Déjela inactiva |
| Participante: «El audio de esta voz no está certificado» (`503`) tras D-16 | La voz no tiene su audio en Neon: el log del arranque dice cuántas se importaron. Compruebe que `datos/audios/certificados/*.mp3` está en el commit desplegado y vuelva a desplegar |
| Certificación rechazada por duración | Ajuste `velocidad` por voz en `config.json` y repita `generar` y `certificar`. |

Para la revisión con el Tutor 2, la misma verificación contra Neon: ver [docs/revisiones/REV-TEC-03.md](docs/revisiones/REV-TEC-03.md), sección 5.

## Verificación de T2-18 (despliegue en Render)

- [ ] `https://<servicio>.onrender.com/health` → `Healthy` y `/health/ready` con `postgresql` y `audios` en `Healthy`, contra la rama producción de Neon.
- [ ] `/openapi/v1.json` → `404` y el panel sin clave → `401`.
- [ ] La PWA con `?codigo=` crea la sesión; sin el código, aviso de enlace incorrecto (`403`).
- [ ] El audio se reproduce desde la URL de Render.
- [ ] En el log de Render no aparecen avisos de seguridad.
- [ ] La búsqueda de secretos en el historial solo encuentra valores de ejemplo.

## Verificación de T2-07 (REV-TEC 04)

- [ ] Migración `OrdenIntraSujeto` aplicada (local y Neon): la API arranca sin errores.
- [ ] `tools\verificar.ps1` en verde, con 60 sesiones → 10 por voz en el paso 5.
- [ ] El flujo consentimiento → prueba de audio → situación → 6 voces funciona en local y en Render.
- [ ] No se puede adelantar ni cambiar la velocidad, y «Evaluar esta voz» se activa solo al terminar.
- [ ] Al recargar la página se retoma la misma voz.
- [ ] `GET …/pistas/3/audio` sin haber terminado la 2 → `409 Pista bloqueada`.

## Verificación de T2-10 y T2-11 (REV-TEC 05)

- [ ] Migración `TelemetriaPorPista` aplicada (local y Neon).
- [ ] Al escuchar una voz, `/api/admin/telemetria` muestra eventos, latencia y `pistasVerificadas = 1`.
- [ ] Adelantar, cambiar la velocidad y cambiar de pestaña quedan contados.
- [ ] `dotnet test` en verde (incluye `Eventos_ConDatosInvalidos_Responde400` y `TelemetriaTests`).
- [ ] `tools\verificar.ps1` en verde (el paso 5 comprueba la telemetría).

## Verificación de T2-08 (Test)

- [ ] Migración `TestPorVoz` aplicada: `instrumento_items` tiene 14 filas (10 PETS y 4 Calidez).
- [ ] Flujo completo: voz → cuestionario → voz… → comparación → código `MK-…`.
- [ ] No se puede enviar el cuestionario incompleto ni escuchar la voz siguiente sin evaluar la anterior.
- [ ] Al recargar en mitad del Test se retoma en el mismo punto.
- [ ] `tools/revision/resultados.sql` devuelve una fila por voz con PETS y Calidez.
- [ ] `dotnet test` en verde (`EvaluacionDeVoz_…`, `Finalizar_…`, `CatalogoInstrumentosTests`).

## Verificación de T2-20 (login del panel con Identity)

- [ ] `https://makoto-experimental.onrender.com/admin` muestra «Acceso del administrador» (A0).
- [ ] Con la contraseña correcta entra al Dashboard; la barra dice «Sesión: admin · vence a las …».
- [ ] Una contraseña incorrecta dice «Quedan N intentos»; a la quinta, «Cuenta bloqueada» durante 1 minuto.
- [ ] `GET /api/admin/cuotas` sin token, con un token falso o con `X-Admin-Key` responde `401`.
- [ ] «Cerrar sesión» vuelve al login y el token anterior ya no sirve (`401`).
- [ ] En *Cuenta y accesos*: cambiar la contraseña, crear `tutor` (Investigador) y ver los eventos en el registro de accesos.
- [ ] Con `tutor`: ve las cuotas, no ve Voice Studio ni usuarios (`403` en sus rutas).
- [ ] En la base, `SELECT user_name, left(password_hash, 10) FROM identity_usuarios;` muestra un hash (`AQAAAAIAAY…`), nunca la contraseña.

## Verificación de D-17 (bienvenida, perfil e instrumentos)

- [ ] `https://makoto-experimental.onrender.com/?codigo=<código>` muestra la bienvenida; «Participar» lleva al consentimiento con el mismo código.
- [ ] Tras aceptar aparece «Sobre ti» (edad, sexo, carrera, semestre, experiencia) y «Cómo te has sentido» (PSS-4). Sin completarlo no se puede escuchar.
- [ ] Cada voz pide PETS, Calidez, los 2 ítems de intención y los chequeos. Solo la 3.ª voz tiene la barra «mueve esta barra hasta el final (100)».
- [ ] El final pide ranking, pregunta abierta y observaciones (ya no edad ni sexo).
- [ ] `SELECT edad, genero, carrera, semestre, pss, pss_total FROM datos_participante ORDER BY perfil_utc DESC LIMIT 5;` muestra el perfil, con `pss_total` entre 0 y 16.
- [ ] `tools/revision/resultados.sql` trae `intencion`, `pss_total`, `congruencia_genero` y `atn_1`.

## Verificación de D-16 fase 1 (A2 · voces del experimento)

- [ ] Primer arranque en Render: log «Audios importados a la base de datos: 6 de 6» y `SELECT condicion_vocal_id, length(mp3) FROM audios_voz;` devuelve 6 filas.
- [ ] Un participante de prueba escucha las 6 voces como antes (mismo orden contrabalanceado).
- [ ] `/admin/voces` muestra las 6 voces certificadas y activas («Voz 1…6»); el botón ▶ reproduce cada una.
- [ ] Subir un WAV de prueba: aparece inactiva al final con su F0, duración y estado. Un archivo de texto renombrado a `.mp3` responde «No se pudo leer el audio».
- [ ] Desactivar una voz y guardar con sesiones existentes pide confirmación; al confirmar, una sesión nueva recibe 5 voces.
- [ ] Con la cuenta `Investigador`, A2 se ve sin botones de cambio y `PUT /api/admin/voces/conjunto` responde `403`.
- [ ] `pytest -q tests` en `tools/audio-pipeline` (incluye `test_procesar.py`) y `dotnet test` en verde.

## Verificación de D-16 fase 2 (A4 y A5 → A2)

- [ ] Tarjeta 3 abre A4; con la cuenta `Investigador` dice «Solo administrador».
- [ ] Subir una grabación, elegir género y «Analizar con Praat»: muestra F0, duración, intensidad y la diferencia con las activas.
- [ ] Con F0 objetivo `M_GRAVE · 100 Hz`, «Certificar y agregar» crea la voz con F0 medido a ±5 Hz de 100 y la misma duración; aparece inactiva en A2 con origen «Grabación».
- [ ] En A5, tras generar un audio, «Enviar a voces del experimento» crea una voz con origen «Clonada (XTTS)».
- [ ] `POST /api/admin/voces/analizar` con la cuenta `Investigador` responde `403`.

## Verificación de T2-12 (Dashboard y CSV · REV-TEC 06)

- [ ] `/admin` muestra los 4 indicadores, las 4 tarjetas, las cuotas, el contrabalanceo y las sesiones recientes. Tras completar una sesión, los números cambian en ≤ 30 s.
- [ ] «Descargar resultados (CSV)» baja `makoto-resultados-AAAA-MM-DD.csv`: una fila por participante y voz, sin ids internos ni IP.
- [ ] Con la cuenta `Investigador` también se descarga el CSV y se ven las cuotas; la Tarjeta 4 dice «Solo administrador».
- [ ] Sin sesión, `/api/admin/resumen`, `/balance` y `/exportar.csv` responden `401`.
- [ ] Importado en Excel o R, `pets_total` coincide con `tools/revision/resultados.sql` para las mismas filas.

