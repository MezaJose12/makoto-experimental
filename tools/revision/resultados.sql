-- T2-08 · Resultados por participante y voz (formato largo, listo para el análisis intra-sujeto).
-- Puntuaciones según docs/instrumentos.md:
--   PETS-ER = media E1–E6 · PETS-UT = media U1–U4 · PETS total = 0,6·ER + 0,4·UT (0–100)
--   Calidez = media de los 4 adjetivos (1–7)
--   D-17: Intención = media de INT_1 e INT_2 (1–7) · PSS-4 total (0–16, calculado al guardar el perfil)
-- Excluye: sesiones no completadas, voces que el servidor no verificó como escuchadas completas (T2-10)
-- y, desde D-17, sesiones que fallaron el control de atención (ATN_1 < 90).

WITH puntajes AS (
    SELECT r.evaluacion_id,
           AVG(r.valor) FILTER (WHERE i.instrumento = 'PETS' AND i.factor = 'ER') AS pets_er,
           AVG(r.valor) FILTER (WHERE i.instrumento = 'PETS' AND i.factor = 'UT') AS pets_ut,
           AVG(r.valor) FILTER (WHERE i.instrumento = 'CALIDEZ')                  AS calidez,
           AVG(r.valor) FILTER (WHERE i.instrumento = 'INTENCION')                AS intencion
    FROM respuestas_item r
    JOIN instrumento_items i ON i.id = r.item_id
    GROUP BY r.evaluacion_id
),
atencion AS (   -- D-17: una fila por sesión con el valor del control de atención
    SELECT e.sesion_id, MIN(r.valor) AS atn_1
    FROM respuestas_item r
    JOIN instrumento_items i ON i.id = r.item_id AND i.codigo = 'ATN_1'
    JOIN evaluaciones e      ON e.id = r.evaluacion_id
    GROUP BY e.sesion_id
),
verificadas AS (
    SELECT sesion_id, pista, bool_or(valida) AS valida
    FROM eventos_telemetria
    WHERE tipo = 'PistaVerificada'
    GROUP BY sesion_id, pista
)
SELECT s.codigo_participante                          AS participante,
       e.pista                                        AS posicion,          -- 1.ª, 2.ª… voz escuchada
       c.codigo                                       AS voz,
       c.genero, c.nivel, c.f0_medido_hz,
       ROUND(p.pets_er, 2)                            AS pets_er,
       ROUND(p.pets_ut, 2)                            AS pets_ut,
       ROUND(0.6 * p.pets_er + 0.4 * p.pets_ut, 2)    AS pets_total,
       ROUND(p.calidez, 2)                            AS calidez,
       ROUND(p.intencion, 2)                          AS intencion,
       e.genero_percibido, e.tono, e.naturalidad, e.escucha_completa,
       array_position(s.ranking_condiciones, c.id)    AS puesto_ranking,    -- 1 = la que más empatía transmitió
       d.edad, d.genero                               AS sexo_participante, d.carrera, d.semestre, d.experiencia_voz,
       d.pss_total,
       CASE WHEN d.genero IN ('Femenino', 'Masculino')
            THEN (c.genero = 'Femenino') = (d.genero = 'Femenino') END AS congruencia_genero,   -- D-17: mismo sexo (NULL si prefirió no decir)
       a.atn_1,
       e.comentario, d.pregunta_abierta
FROM evaluaciones e
JOIN sesiones_experimentales s ON s.id = e.sesion_id
JOIN condiciones_vocales c     ON c.id = e.condicion_vocal_id
JOIN puntajes p                ON p.evaluacion_id = e.id
LEFT JOIN datos_participante d ON d.sesion_id = s.id
LEFT JOIN verificadas v        ON v.sesion_id = e.sesion_id AND v.pista = e.pista
LEFT JOIN atencion a           ON a.sesion_id = s.id
WHERE s.estado = 'Completada'
  AND COALESCE(v.valida, false)
  AND e.escucha_completa
  AND (a.atn_1 IS NULL OR a.atn_1 >= 90)          -- D-17: NULL solo en sesiones anteriores al control
ORDER BY s.inicio_utc, e.pista;
