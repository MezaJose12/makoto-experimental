# REV-TEC 05 · Telemetría y persistencia

**Tareas:** T2-10 (implementación) y T2-11 (revisión con el Tutor 2) · **Sprint:** 3 · **Fecha:** martes 01/12/2026

## 1. Qué se revisa

La telemetría **demuestra que cada participante escuchó cada voz completa**. También detecta comportamientos que invalidan una escucha: adelantar, cambiar la velocidad o salir de la página. Así se pueden excluir esas sesiones del análisis con un criterio objetivo.

| Componente | Archivo |
| --- | --- |
| Eventos del reproductor (inicio con latencia, pausa, reanudación, fin, adelantar o velocidad bloqueados, cortes de red, errores) | `frontend/.../ReproductorBloqueado.jsx` |
| Salidas de la página durante la escucha | `ExperimentoView.jsx` (`visibilitychange`) |
| Envío que no interrumpe al participante (`fetch` con `keepalive`) | `services/api.js` → `telemetria.enviar` |
| `POST /api/sesiones/{id}/eventos` con validación y tope de 1000 eventos por sesión | `SesionesController.Eventos` |
| **Verificación en el servidor** al terminar cada pista (`PistaVerificada`) | `SesionesController.FinPista` |
| Resumen y detalle para el panel | `GET /api/admin/telemetria` y `/api/admin/telemetria/{sesionId}` |
| Tabla `eventos_telemetria` (+ `pista`, `posicion_seg`, `cliente_utc`, `valida`) | migración `TelemetriaPorPista` |
| Consultas para el análisis | `tools/revision/telemetria.sql` |

## 2. Cómo se verifica una escucha

```text
Navegador: clic ▶ ──► AudioStart (latencia clic→sonido) ──► … ──► AudioEnd ──► POST /pistas/k/fin
                                                                                      │
Servidor:  tiempo real = ahora − primer AudioStart de la pista k (reloj del SERVIDOR) ┘
           válida = tiempo real ≥ duración certificada − 1 s  → evento PistaVerificada (valida = true/false)
```

- Se usa el reloj del servidor porque el del navegador se puede manipular.
- Las pausas alargan el tiempo real, nunca lo acortan. Por eso una escucha completa siempre resulta válida.
- Si alguien llama a `/fin` sin escuchar, la pista se desbloquea igual (para no bloquear a un participante por un fallo de red), pero queda `valida = false` y se excluye en el análisis.

## 3. Eventos

| Evento | Quién | Datos |
| --- | --- | --- |
| `AudioStart` | Navegador | Pista, latencia (ms), posición |
| `AudioPause` / `AudioResume` | Navegador | Posición (la reanudación también trae latencia) |
| `AudioEnd` | Navegador | Posición final |
| `SeekBlocked` | Navegador | Posición devuelta y segundo al que intentó ir |
| `RateBlocked` | Navegador | Velocidad intentada |
| `Buffering` | Navegador | Posición del corte por red |
| `AudioError` | Navegador | Código o motivo |
| `PageHidden` / `PageVisible` | Navegador | Pista que estaba escuchando |
| `PistaVerificada` | **Servidor** | Escucha real (s), duración (s), `valida` |
| `TestStart` / `TestSubmit` | Navegador (T2-08) | Reservados para el Test |

No se guarda ningún dato personal: solo la sesión anónima, tiempos y acciones. Cada evento lleva el reloj del servidor (`ocurrido_utc`) y el del navegador (`cliente_utc`).

## 4. Demostración

1. Ejecute `docker compose up --build` y `npm run dev`. Abra http://localhost:5173 y escuche una voz:
   - pause y continúe;
   - en la consola del navegador ejecute `document.querySelector('audio').currentTime = 30` (adelantar bloqueado);
   - luego `document.querySelector('audio').playbackRate = 2` (velocidad bloqueada);
   - cambie de pestaña y vuelva.
2. Consulte el resumen con la clave del panel:
   ```powershell
   Invoke-RestMethod http://localhost:8080/api/admin/telemetria -Headers @{ "X-Admin-Key" = "<clave>" } | Format-Table
   ```
   Debe mostrar `intentosAdelantar = 1`, `intentosVelocidad = 1`, `salidasDePagina = 1` y `pistasVerificadas = 1`.
3. Ejecute la línea de tiempo de la sesión con la consulta 3 de `tools/revision/telemetria.sql`.
4. Ejecute `powershell -ExecutionPolicy Bypass -File tools\verificar.ps1`. El paso 5 ahora también comprueba la telemetría.

## 5. Evidencia

| Criterio de la planificación | Cómo se comprueba | Resultado |
| --- | --- | --- |
| Eventos play · fin · test persistidos | Paso 2 y consulta 3 | ☐ |
| Latencia (ms) registrada | `latenciaInicioMediaMs` en el resumen | ☐ |
| Marcas de tiempo por id anónimo | `ocurrido_utc` y `cliente_utc` por sesión | ☐ |
| Escucha verificada en el servidor | `PistaVerificada` con `valida = true` tras escuchar completo | ☐ |
| Datos inválidos rechazados | `dotnet test`: `Eventos_ConDatosInvalidos_Responde400` | ☐ |
| `verificar.ps1` en verde | Paso 5 con telemetría | ☐ |

## 6. Pendiente

- `TestStart` y `TestSubmit` se emitirán desde el Test (T2-08).
- El panel del Figma (A1) mostrará este resumen. Por ahora se consulta por la API o con SQL (T2-12).
