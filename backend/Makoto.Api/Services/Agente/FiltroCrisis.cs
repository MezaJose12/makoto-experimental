using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Makoto.Api.Services.Agente;

/// <summary>
/// D-25 · Filtro de riesgo ANTES de llamar al modelo de lenguaje. Si el mensaje del participante habla de
/// suicidio, autolesión o de un peligro inmediato, Makoto NO deja que el modelo improvise: responde con un
/// mensaje fijo que da los recursos de ayuda y cierra la conversación (además el modelo puede marcar [CRISIS]).
///
/// Es una red de seguridad deliberadamente amplia (prefiere un falso positivo a un falso negativo). Las
/// expresiones se comparan sin tildes y en minúsculas. No sustituye a una persona: el protocolo del piloto
/// (PROTOCOLO_PILOTO.md) indica qué hace el investigador presente.
/// </summary>
public static partial class FiltroCrisis
{
    // Raíces y frases frecuentes en el español de Ecuador y Latinoamérica (sin tildes)
    [GeneratedRegex(
        @"\b(suicid\w*|matarme|me\s+quiero\s+matar|quitarme\s+la\s+vida|me\s+quitare\s+la\s+vida|acabar\s+con\s+mi\s+vida|" +
        @"no\s+quiero\s+(vivir|seguir\s+viviendo|despertar)|quiero\s+morir(me)?|desear(ia)?\s+estar\s+muert[oa]|ojala\s+(me\s+muera|estuviera\s+muert[oa])|" +
        @"mejor\s+(estaria|estar)\s+muert[oa]|(estaria|estaria[ns]?|estar)\s+mejor\s+muert[oa]s?|hacerme\s+dano|lastimarme|(cortarme|me\s+corto)\s+(los\s+brazos|las\s+venas|las\s+munecas|la\s+piel)|autolesi\w*|" +
        @"tirarme\s+(de|del|por)|colgarme|ahorcarme|tomarme\s+(todas\s+)?las\s+pastillas|sobredosis|" +
        @"no\s+vale\s+la\s+pena\s+vivir|sin\s+razon(es)?\s+para\s+vivir|despedirme\s+de\s+todos|" +
        @"me\s+(estan|esta)\s+(pegando|golpeando|abusando)|me\s+van\s+a\s+matar)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Riesgo();

    /// <summary>Marca que el modelo añade al final si detecta riesgo (lo pide el prompt del sistema).</summary>
    public const string MarcaModelo = "[CRISIS]";

    public static bool HayRiesgo(string? texto) => !string.IsNullOrWhiteSpace(texto) && Riesgo().IsMatch(Normalizar(texto));

    /// <summary>Minúsculas y sin tildes («daño» → «dano», «razón» → «razon»).</summary>
    public static string Normalizar(string texto)
    {
        var descompuesto = texto.ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(descompuesto.Length);
        foreach (var c in descompuesto)
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(c);
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    /// <summary>Respuesta fija (no la escribe el modelo). contacto = ajuste «agente.contacto_ayuda».</summary>
    public static string MensajeCrisis(string contacto) =>
        "Gracias por contármelo; lo que sientes importa y no tienes que pasarlo solo. " +
        "Yo soy un programa y no puedo darte la ayuda que mereces en este momento, pero hay personas que sí pueden. " +
        $"Por favor, comunícate ahora con: {contacto}. " +
        "Si estás en peligro inmediato, llama al 911. También puedes avisar a la persona que coordina esta sesión, que está cerca.";
}
