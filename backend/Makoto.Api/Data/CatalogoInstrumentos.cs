namespace Makoto.Api.Data;

/// <summary>
/// T2-08 (D-06): ítems del Test, sembrados en la migración. Fuente: docs/instrumentos.md.
/// PETS: Schmidmaier et al. (2024), 10 ítems 0–100 (ER = respuesta emocional, UT = comprensión y confianza).
/// Calidez: Fiske et al. (2002), Cuddy et al. (2008), 4 adjetivos 1–7 sobre «la voz» (sustantivo femenino).
/// Si cambia un texto, cree una migración nueva: los ids no se reutilizan.
/// </summary>
public static class CatalogoInstrumentos
{
    public sealed record Item(int Id, string Instrumento, string Codigo, string TextoEs, string? Factor, short EscalaMin, short EscalaMax, int Orden);

    public static readonly IReadOnlyList<Item> Items =
    [
        new(1,  "PETS", "PETS_E1", "El asistente tuvo en cuenta mi estado mental.", "ER", 0, 100, 1),
        new(2,  "PETS", "PETS_E2", "El asistente parecía emocionalmente inteligente.", "ER", 0, 100, 2),
        new(3,  "PETS", "PETS_E3", "El asistente expresó emociones.", "ER", 0, 100, 3),
        new(4,  "PETS", "PETS_E4", "El asistente se solidarizó conmigo.", "ER", 0, 100, 4),
        new(5,  "PETS", "PETS_E5", "El asistente mostró interés en mí.", "ER", 0, 100, 5),
        new(6,  "PETS", "PETS_E6", "El asistente me apoyó para afrontar una situación emocional.", "ER", 0, 100, 6),
        new(7,  "PETS", "PETS_U1", "El asistente entendió mis objetivos.", "UT", 0, 100, 7),
        new(8,  "PETS", "PETS_U2", "El asistente entendió mis necesidades.", "UT", 0, 100, 8),
        new(9,  "PETS", "PETS_U3", "Confié en el asistente.", "UT", 0, 100, 9),
        new(10, "PETS", "PETS_U4", "El asistente entendió mis intenciones.", "UT", 0, 100, 10),
        new(11, "CALIDEZ", "CAL_1", "cálida", null, 1, 7, 11),
        new(12, "CALIDEZ", "CAL_2", "amigable", null, 1, 7, 12),
        new(13, "CALIDEZ", "CAL_3", "bien intencionada", null, 1, 7, 13),
        new(14, "CALIDEZ", "CAL_4", "sincera", null, 1, 7, 14),
    ];
}
