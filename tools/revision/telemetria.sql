-- T2-10 · Consultas de telemetría para revisar sesiones y preparar el análisis.
-- Ejecútelas en el SQL Editor de Neon (rama correspondiente) o con psql contra el PostgreSQL local.

-- 1) Resumen por sesión: voces escuchadas, verificadas por el servidor y comportamientos dudosos
SELECT s.codigo_participante,
       s.estado,
       cardinality(s.orden_condiciones)                                            AS total_pistas,
       s.pistas_escuchadas,
       COUNT(*) FILTER (WHERE e.tipo = 'PistaVerificada' AND e.valida)             AS pistas_validas,
       COUNT(*) FILTER (WHERE e.tipo = 'SeekBlocked')                              AS intentos_adelantar,
       COUNT(*) FILTER (WHERE e.tipo = 'RateBlocked')                              AS intentos_velocidad,
       COUNT(*) FILTER (WHERE e.tipo = 'PageHidden')                               AS salidas_pagina,
       COUNT(*) FILTER (WHERE e.tipo = 'Buffering')                                AS cortes_red,
       ROUND(AVG(e.latencia_ms) FILTER (WHERE e.tipo = 'AudioStart'))              AS latencia_inicio_ms
FROM sesiones_experimentales s
LEFT JOIN eventos_telemetria e ON e.sesion_id = s.id
GROUP BY s.id
ORDER BY s.inicio_utc DESC;

-- 2) Pistas que NO superaron la verificación (escucha más corta que el audio): candidatas a excluir
SELECT s.codigo_participante, e.pista, e.metadatos->>'escuchaSeg' AS escucha_seg,
       e.metadatos->>'duracionSeg' AS duracion_seg, e.ocurrido_utc
FROM eventos_telemetria e
JOIN sesiones_experimentales s ON s.id = e.sesion_id
WHERE e.tipo = 'PistaVerificada' AND NOT e.valida
ORDER BY e.ocurrido_utc DESC;

-- 3) Línea de tiempo de una sesión (reemplace el código)
SELECT e.ocurrido_utc, e.tipo, e.pista, e.posicion_seg, e.latencia_ms, e.metadatos,
       EXTRACT(MILLISECONDS FROM e.ocurrido_utc - e.cliente_utc) AS demora_red_aprox_ms
FROM eventos_telemetria e
JOIN sesiones_experimentales s ON s.id = e.sesion_id
WHERE s.codigo_participante = 'MK-XXXXXXXX'
ORDER BY e.ocurrido_utc, e.id;
