# Guía de despliegue de Makoto (v0)

T1-16 · 06/12/2026 · versión `demo-50`. Para quien despliega Makoto desde cero, sin conocer el código. Arquitectura en [ARQUITECTURA.md](ARQUITECTURA.md); variables y problemas frecuentes en el [README](../README.md).

## 1. Qué se necesita

| Cuenta o herramienta | Para qué | Costo |
| --- | --- | --- |
| GitHub con acceso a `MezaJose12/makoto-experimental` | Código fuente | Gratis |
| [Neon](https://neon.tech) | Base de datos PostgreSQL 17 | Plan gratuito |
| [Render](https://render.com) | Servidor web con HTTPS (contenedor Docker) | Plan gratuito |
| PC con Git, .NET SDK 10, Node.js 22 y Python 3.12 | Solo para compilar y verificar antes de cada despliegue | — |

No hace falta instalar PostgreSQL ni Docker en el PC: la imagen se construye en Render (D-18).

## 2. Base de datos en Neon

1. Neon → **New project**: PostgreSQL 17, región **AWS US East 2 (Ohio)**, la misma que Render.
2. Cambie el nombre de la rama principal a `producción`. Cree una segunda rama, `desarrollo`, para pruebas que ensucian datos.
3. Rama `producción` → **Connect** → *Pooled connection* → copie la URI (`postgresql://…?sslmode=require`). **No la pegue en ningún archivo**: va solo en Render (paso 3).

Las tablas no se crean a mano. Las crea la API al arrancar, con la migración `ModeloInicial`.

## 3. Servicio en Render

1. Render → **New + → Blueprint** → repositorio `MezaJose12/makoto-experimental`, rama `main`. Render lee `render.yaml`: un servicio web Docker (`Dockerfile.render`), región Ohio, plan gratuito, *health check* en `/health`.
2. Complete las variables que pide:

| Variable | Valor |
| --- | --- |
| `DATABASE_URL` | La URI de Neon del paso 2 |
| `Admin__ContrasenaInicial` | Contraseña del usuario `admin` del panel (mínimo 12 caracteres) |
| `Estudio__CodigoAcceso` | Código que llevará el enlace o QR de los participantes |
| `VoiceStudio__ApiKey` | Solo si se usará la Tarjeta 3 (Voice Studio); si no, cualquier texto |
| `Jwt__Clave` | La genera Render; no se toca |

3. Opcional, en Environment: `Estudio__MetaParticipantes` (por ejemplo `36`, múltiplo de 6).
4. **Deploy Blueprint**. La primera construcción tarda de 5 a 10 minutos.

## 4. Comprobar el primer despliegue

En **Logs** del servicio deben aparecer:
- la migración `…_ModeloInicial` aplicada;
- `Audios importados a la base de datos: 6 de 6`;
- `Administrador «admin» creado`.

En el navegador (`https://<servicio>.onrender.com`):

| Dirección | Resultado esperado |
| --- | --- |
| `/health` | `Healthy` |
| `/health/ready` | `postgresql` y `audios` en `Healthy` |
| `/?codigo=<código>` | Pantalla de bienvenida |
| `/admin` | Login; entre con `admin` y la contraseña del paso 3 |

En el panel: Dashboard con «6 de 6 voces certificadas». Cree las cuentas de los tutores con rol **Investigador** (solo lectura y CSV).

## 5. Publicar un cambio

1. En el PC: `powershell -ExecutionPolicy Bypass -File tools\verificar.ps1` debe terminar en «Todo en verde».
2. `git commit` y `git push` a `main`.
3. Render → **Manual Deploy → Deploy latest commit**. Render no despliega solo (`autoDeployTrigger: off`), para que un error nunca llegue a los participantes.
4. Si el cambio toca el modelo de datos, la migración nueva se aplica sola al arrancar.

Los navegadores que ya abrieron la PWA ven la versión nueva en la segunda carga. Si hace falta verla de inmediato: Ctrl + Shift + R.

## 6. Operación durante la recolección

- **Antes de cada sesión de laboratorio:** el plan gratuito duerme el servicio tras 15 minutos. Abra `/health/ready` unos minutos antes.
- **Respaldo:** descargue el CSV desde el Dashboard al final de cada jornada y, antes de cualquier cambio riesgoso, cree en Neon una rama `respaldo-AAAA-MM-DD` a partir de `producción`.
- **Volver a la versión del hito:** Render → Manual Deploy → *Deploy a specific commit* → el commit del tag `demo-50` (`git rev-list -n 1 demo-50`).
- **Si se filtra una clave:** cámbiela en Neon (Roles → *Reset password*) o en Render, y vuelva a desplegar. El procedimiento completo está en el README, sección «Seguridad de claves y accesos».

## 7. Errores más comunes

| Síntoma | Causa y solución |
| --- | --- |
| El arranque falla con `42P07` (la tabla ya existe) | La base tiene tablas de una versión anterior. Respalde la rama y vacíela (README, «Recrear una rama de Neon desde cero») |
| `/health/ready` muestra `audios` en `Unhealthy` | No se importaron los MP3. Revise en el log la línea «Audios importados» |
| Los participantes ven «código incorrecto» | El enlace no lleva `?codigo=` o no coincide con `Estudio__CodigoAcceso` |
| La primera visita tarda unos 50 segundos | El servicio estaba dormido (plan gratuito). Es normal |

Más casos en el README, sección «Problemas frecuentes».
