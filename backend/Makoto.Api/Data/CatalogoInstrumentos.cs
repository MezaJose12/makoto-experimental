namespace Makoto.Api.Data;

/// <summary>
/// T2-08 (D-06): ítems del Test, sembrados en la migración. Fuente: docs/instrumentos.md.
/// PETS: Schmidmaier et al. (2024), 10 ítems 0–100 (ER = respuesta emocional, UT = comprensión y confianza).
/// Calidez: Fiske et al. (2002), Cuddy et al. (2008), 4 adjetivos 1–7 sobre «la voz» (sustantivo femenino).
/// Si cambia un texto, cree una migración nueva: los ids no se reutilizan.
/// Perfil (02/12, D-17):
/// · INTENCION: intención de uso, 2 ítems 1–7 por voz (adaptados de Davis, 1989; Venkatesh et al., 2003).
/// · CONTROL: un ítem de atención 0–100 dentro de PETS, en una sola voz (Schmidmaier et al., 2024, también los usan).
/// · PSS4: estrés percibido (Cohen et al., 1983; versión española de Remor, 2006, en tuteo), una vez al inicio.
///   0 = Nunca … 4 = Muy a menudo; los ítems 2 y 3 se invierten; total 0–16.
/// </summary>
public static class CatalogoInstrumentos
{
    public sealed record Item(int Id, string Instrumento, string Codigo, string TextoEs, string? Factor, short EscalaMin, short EscalaMax, int Orden,
                              bool Invertido = false);

    // Qué se pregunta en cada momento
    public const string Pets = "PETS", Calidez = "CALIDEZ", Intencion = "INTENCION", Control = "CONTROL", Pss4 = "PSS4";
    /// <summary>Instrumentos del cuestionario de cada voz (el de atención solo va en una).</summary>
    public static readonly IReadOnlySet<string> PorVoz = new HashSet<string> { Pets, Calidez, Intencion };

    /// <summary>Voz (1..n) que lleva el ítem de control de atención: la del medio (3 de 6).</summary>
    public static int PistaControlAtencion(int totalPistas) => Math.Max(1, (totalPistas + 1) / 2);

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
        // D-17: intención de uso (por voz). Sin marcas de género (D-05)
        new(15, "INTENCION", "INT_1", "Me gustaría que este asistente me acompañara cuando tenga estrés por los estudios.", null, 1, 7, 15),
        new(16, "INTENCION", "INT_2", "Recomendaría este asistente a alguien que esté pasando por estrés académico.", null, 1, 7, 16),
        // D-17: control de atención (una sola voz, mezclado con PETS). Correcto: 90 o más
        new(17, "CONTROL", "ATN_1", "Para comprobar que lees con atención, mueve esta barra hasta el final (100).", null, 0, 100, 17),
        // D-17: PSS-4 al inicio. «En el último mes, ¿con qué frecuencia…»
        new(18, "PSS4", "PSS_1", "¿Te has sentido incapaz de controlar las cosas importantes de tu vida?", null, 0, 4, 18),
        new(19, "PSS4", "PSS_2", "¿Has confiado en tu capacidad para manejar tus problemas personales?", null, 0, 4, 19, Invertido: true),
        new(20, "PSS4", "PSS_3", "¿Has sentido que las cosas te van bien?", null, 0, 4, 20, Invertido: true),
        new(21, "PSS4", "PSS_4", "¿Has sentido que las dificultades se acumulan tanto que no puedes superarlas?", null, 0, 4, 21),
    ];
}
