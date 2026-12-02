using System.Globalization;
using System.Text;

namespace Makoto.Api.Services;

/// <summary>
/// T2-12 · Dataset anonimizado en CSV (formato largo: una fila por participante y voz), listo para R, SPSS,
/// Python o Excel. No incluye ids internos de sesión, IP ni marcas de tiempo exactas del participante.
///
/// · Separador «,» y punto decimal (estándar para análisis). Excel en español: Datos → Desde texto/CSV.
/// · UTF-8 con BOM para que Excel muestre bien las tildes.
/// · Protección contra inyección de fórmulas: un texto que empieza con = + - @ (o tab/retorno) se antepone
///   con un apóstrofo (OWASP «CSV Injection»): los comentarios los escriben los participantes.
/// </summary>
public static class ExportadorCsv
{
    /// <summary>Una fila del dataset. Valores ya calculados; null = vacío.</summary>
    public sealed record Fila(IReadOnlyDictionary<string, object?> Valores);

    public static string Generar(IReadOnlyList<string> columnas, IEnumerable<Fila> filas)
    {
        var sb = new StringBuilder();
        sb.Append(string.Join(',', columnas.Select(Campo))).Append("\r\n");
        foreach (var f in filas)
            sb.Append(string.Join(',', columnas.Select(c => Campo(f.Valores.TryGetValue(c, out var v) ? v : null)))).Append("\r\n");
        return sb.ToString();
    }

    public static byte[] ComoBytes(string csv) => [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(csv)];

    /// <summary>Convierte un valor a texto CSV (RFC 4180) con cultura invariante y sin fórmulas.</summary>
    public static string Campo(object? valor)
    {
        var texto = valor switch
        {
            null => "",
            bool b => b ? "1" : "0",
            DateTime d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            double d => Math.Round(d, 3).ToString(CultureInfo.InvariantCulture),
            decimal m => Math.Round(m, 3).ToString(CultureInfo.InvariantCulture),
            IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
            _ => valor.ToString() ?? "",
        };
        if (valor is string && texto.Length > 0 && "=+-@\t\r".Contains(texto[0]))
            texto = "'" + texto;
        return texto.IndexOfAny([',', '"', '\n', '\r']) >= 0 ? $"\"{texto.Replace("\"", "\"\"")}\"" : texto;
    }
}
