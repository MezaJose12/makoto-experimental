# Instrumentos del Test (D-06 · especificación para T2-08)

Orden en la PWA (D-17, 02/12):
1. **Consentimiento** (versión `v3`).
2. **Perfil anónimo:** edad, sexo, carrera, semestre y experiencia con asistentes de voz, más el **PSS-4**. Una sola vez, antes de la primera voz.
3. **Por cada voz:** PETS, Calidez, **Intención de uso** y chequeos de manipulación. En la voz del medio, un **control de atención** mezclado con PETS.
4. **Final:** ranking de las voces, **pregunta abierta** y observaciones.

Los ítems de PETS se presentan en orden aleatorio, como en la escala original.

## 1. PETS · Perceived Empathy of Technology Scale (principal)

Schmidmaier, M., Rupp, J., Cvetanova, D. y Mayer, S. (2024). *Perceived Empathy of Technology Scale (PETS): Measuring Empathy of Systems Toward the User*. CHI '24. https://doi.org/10.1145/3613904.3642035

- 10 ítems, deslizador de **0 a 100**: 0 = «Totalmente en desacuerdo», 100 = «Totalmente de acuerdo».
- «The system» se adapta como «el asistente».
- La traducción es directa, por el equipo. No hay una versión validada en español (sí en chino). Se declara como limitación; la retrotraducción queda opcional (T1-14).

| Código | Factor | Original | Español |
| --- | --- | --- | --- |
| PETS_E1 | ER | The system considered my mental state. | El asistente tuvo en cuenta mi estado mental. |
| PETS_E2 | ER | The system seemed emotionally intelligent. | El asistente parecía emocionalmente inteligente. |
| PETS_E3 | ER | The system expressed emotions. | El asistente expresó emociones. |
| PETS_E4 | ER | The system sympathized with me. | El asistente se solidarizó conmigo. |
| PETS_E5 | ER | The system showed interest in me. | El asistente mostró interés en mí. |
| PETS_E6 | ER | The system supported me in coping with an emotional situation. | El asistente me apoyó para afrontar una situación emocional. |
| PETS_U1 | UT | The system understood my goals. | El asistente entendió mis objetivos. |
| PETS_U2 | UT | The system understood my needs. | El asistente entendió mis necesidades. |
| PETS_U3 | UT | I trusted the system. | Confié en el asistente. |
| PETS_U4 | UT | The system understood my intentions. | El asistente entendió mis intenciones. |

**Puntuación:**
- PETS-ER = media de E1 a E6.
- PETS-UT = media de U1 a U4.
- PETS total = 0,6 · ER + 0,4 · UT, en un rango de 0 a 100.

Ninguno de los ítems es invertido.

## 2. Calidez percibida

Adjetivos de la dimensión de calidez del modelo de contenido de estereotipos: Fiske, Cuddy, Glick y Xu (2002); Cuddy, Fiske y Glick (2008).

- Escala de **1 a 7**: 1 = «Nada», 7 = «Totalmente».
- Pregunta: «La voz del asistente me pareció…»
- Se usa «la voz», sustantivo femenino en español, para todas las condiciones. Así el adjetivo no cambia según el género de la voz.

| Código | Ítem |
| --- | --- |
| CAL_1 | cálida |
| CAL_2 | amigable |
| CAL_3 | bien intencionada |
| CAL_4 | sincera |

**Puntuación:** media de los 4 ítems.

## 3. Chequeos de manipulación

Se registran para comprobar que la manipulación se percibió. No entran en el índice de empatía.

| Código | Pregunta | Respuesta |
| --- | --- | --- |
| CHK_GENERO | La voz que escuchaste era… | Femenina / Masculina / No sabría decir |
| CHK_TONO | El tono de la voz era… | 1 = Muy grave … 7 = Muy agudo |
| CHK_NATURALIDAD | ¿Qué tan natural sonó la voz? | 1 = Nada natural … 7 = Totalmente natural (`evaluaciones.naturalidad`) |
| CHK_ESCUCHA | ¿Pudiste escuchar el audio completo y con claridad? | Sí / No. Si es No, la sesión se excluye del análisis |

## 4. Perfil anónimo al inicio (covariables, D-17)

Sin datos identificativos: no se piden nombre, correo ni cédula, y no se crea ninguna cuenta. Se guarda en `datos_participante` (endpoint `POST /api/sesiones/{id}/perfil`).

| Campo | Respuesta | Columna |
| --- | --- | --- |
| Edad | Número entre 18 y 99 | `edad` |
| Sexo | Femenino / Masculino / Prefiero no decir | `genero` (desde D-17 guarda el sexo; antes también admitía «Otro») |
| Carrera | Texto libre, opcional (80 caracteres) | `carrera` |
| Semestre | 1 a 10, opcional | `semestre` |
| Experiencia con asistentes de voz | 1 = Nunca … 5 = A diario | `experiencia_voz` |

El sexo del participante permite analizar la **congruencia de género** entre la voz y quien escucha.

## 5. PSS-4 · Estrés percibido (covariable, al inicio)

- **Fuente:** Cohen, S., Kamarck, T. y Mermelstein, R. (1983). A global measure of perceived stress. *Journal of Health and Social Behavior, 24*(4), 385–396.
- **Versión en español:** la redacción de Remor (2006), adaptada al tuteo y sin marcas de género («¿Has confiado…?» en lugar de «¿Te has sentido seguro…?»).
- **Validaciones de referencia:**
  - Vallejo et al. (2018), *Frontiers in Psychology, 9*, 37 (α = 0,74 en muestra española);
  - Sanabria-Mazo et al. (2024), *Revista Latinoamericana de Psicología, 56*, 24–34 (muestra colombiana).
- **Escala:** consigna «En el último mes, ¿con qué frecuencia…». 0 = Nunca, 1 = Casi nunca, 2 = De vez en cuando, 3 = A menudo, 4 = Muy a menudo.

| Código | Ítem | Invertido |
| --- | --- | --- |
| PSS_1 | ¿Te has sentido incapaz de controlar las cosas importantes de tu vida? | No |
| PSS_2 | ¿Has confiado en tu capacidad para manejar tus problemas personales? | Sí |
| PSS_3 | ¿Has sentido que las cosas te van bien? | Sí |
| PSS_4 | ¿Has sentido que las dificultades se acumulan tanto que no puedes superarlas? | No |

**Puntuación:** suma de los 4 ítems, con PSS_2 y PSS_3 invertidos (4 − valor). Rango 0–16; más alto = más estrés. La calcula el servidor (`pss_total`) y guarda también las respuestas sin invertir (`pss`).

**Uso en el análisis:** covariable o moderador (¿un estudiante más estresado percibe más o menos empatía?). No es un diagnóstico.

## 6. Intención de uso (por voz)

Adaptado de la intención conductual del TAM (Davis, 1989) y de UTAUT (Venkatesh et al., 2003). Escala 1–7: 1 = Totalmente en desacuerdo, 7 = Totalmente de acuerdo. Encabezado: «Si tuvieras estrés académico…».

| Código | Ítem |
| --- | --- |
| INT_1 | Me gustaría que este asistente me acompañara cuando tenga estrés por los estudios. |
| INT_2 | Recomendaría este asistente a alguien que esté pasando por estrés académico. |

**Puntuación:** media de los 2 ítems. Se espera que se relacione con PETS (validez convergente) y aporta el «¿lo usaría?» que interesa a un chatbot de apoyo.

## 7. Control de atención

| Código | Ítem | Correcto |
| --- | --- | --- |
| ATN_1 | Para comprobar que lees con atención, mueve esta barra hasta el final (100). | 90 o más |

- Se mezcla con los ítems de PETS, en orden aleatorio, solo en la **voz del medio** (la 3.ª de 6). Lo decide `CatalogoInstrumentos.PistaControlAtencion`.
- El artículo original de PETS también usó controles de atención.
- **Criterio de exclusión,** decidido antes de recoger datos: si ATN_1 < 90, la sesión completa se excluye del análisis principal. Se informa cuántas se excluyeron.

## 8. Pregunta abierta (final)

«¿Qué hizo que una voz te pareciera más empática que otra?» Es opcional, de hasta 1000 caracteres, y se guarda en `datos_participante.pregunta_abierta`. Sirve para un análisis temático breve (tono, calidez, velocidad, naturalidad) que complementa el ranking.
