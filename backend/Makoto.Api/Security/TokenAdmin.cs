using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Makoto.Api.Security;

/// <summary>
/// T2-20 · JWT (RFC 7519) firmado con HMAC-SHA256 para el panel del administrador.
///
/// Se emite y valida con System.Security.Cryptography, sin paquetes externos: el formato es el estándar
/// (cabecera.carga.firma en Base64URL) y la clave vive solo en Jwt:Clave (Render la genera).
/// Valida: algoritmo HS256 exacto, firma en tiempo constante, emisor, audiencia, rol y vencimiento.
/// </summary>
public sealed class TokenAdmin
{
    public const string Emisor = "makoto";
    public const string Audiencia = "makoto-admin";
    public const int LargoMinimoClave = 32;
    private static readonly TimeSpan Tolerancia = TimeSpan.FromSeconds(30);   // desfase de reloj aceptado

    private readonly byte[]? _clave;
    private readonly Func<DateTimeOffset> _ahora;
    public TimeSpan Validez { get; }

    public TokenAdmin(string? clave, TimeSpan validez, Func<DateTimeOffset>? ahora = null)
    {
        _clave = string.IsNullOrEmpty(clave) || clave.Length < LargoMinimoClave ? null : Encoding.UTF8.GetBytes(clave);
        Validez = validez;
        _ahora = ahora ?? (() => DateTimeOffset.UtcNow);
    }

    public static TokenAdmin DesdeConfiguracion(IConfiguration config) =>
        new(config["Jwt:Clave"], TimeSpan.FromMinutes(config.GetValue("Jwt:MinutosValidez", 120)));

    /// <summary>¿Hay una clave válida (≥ 32 caracteres)? Sin ella nadie puede iniciar sesión.</summary>
    public bool Configurado => _clave is not null;

    public (string Token, DateTimeOffset Expira) Emitir(int id, string usuario, string rol)
    {
        if (_clave is null) throw new InvalidOperationException("Jwt:Clave no está configurada.");
        var ahora = _ahora();
        var expira = ahora.Add(Validez);
        var carga = new JsonObject
        {
            ["sub"] = id.ToString(), ["name"] = usuario, ["role"] = rol,
            ["iss"] = Emisor, ["aud"] = Audiencia,
            ["iat"] = ahora.ToUnixTimeSeconds(), ["exp"] = expira.ToUnixTimeSeconds(),
            ["jti"] = Guid.NewGuid().ToString("N"),
        };
        var sinFirma = $"{B64("""{"alg":"HS256","typ":"JWT"}"""u8)}.{B64(Encoding.UTF8.GetBytes(carga.ToJsonString()))}";
        return ($"{sinFirma}.{B64(Firmar(sinFirma))}", expira);
    }

    /// <summary>Devuelve el usuario del token o null si no es válido (firma, algoritmo, emisor, audiencia, rol o vencimiento).</summary>
    public ClaimsPrincipal? Validar(string? token)
    {
        if (_clave is null || string.IsNullOrWhiteSpace(token) || token.Length > 4096) return null;
        var partes = token.Split('.');
        if (partes.Length != 3) return null;
        try
        {
            using var cabecera = JsonDocument.Parse(DeB64(partes[0]));
            // Solo HS256: rechaza "none" y cualquier otro algoritmo (ataque de confusión de algoritmo)
            if (!cabecera.RootElement.TryGetProperty("alg", out var alg) || alg.GetString() != "HS256") return null;
            if (!CryptographicOperations.FixedTimeEquals(Firmar($"{partes[0]}.{partes[1]}"), DeB64(partes[2]))) return null;

            using var carga = JsonDocument.Parse(DeB64(partes[1]));
            var c = carga.RootElement;
            string? Texto(string n) => c.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
            if (Texto("iss") != Emisor || Texto("aud") != Audiencia || Texto("role") != "Admin") return null;
            if (!c.TryGetProperty("exp", out var exp) || !exp.TryGetInt64(out var segundos)) return null;
            if (DateTimeOffset.FromUnixTimeSeconds(segundos) + Tolerancia < _ahora()) return null;

            var identidad = new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, Texto("sub") ?? ""),
                new Claim(ClaimTypes.Name, Texto("name") ?? ""),
                new Claim(ClaimTypes.Role, "Admin"),
                new Claim("exp", segundos.ToString()),
            ], authenticationType: "Bearer");
            return new ClaimsPrincipal(identidad);
        }
        catch (Exception e) when (e is FormatException or JsonException or ArgumentException)
        {
            return null;
        }
    }

    private byte[] Firmar(string datos) => HMACSHA256.HashData(_clave!, Encoding.ASCII.GetBytes(datos));

    private static string B64(ReadOnlySpan<byte> datos) =>
        Convert.ToBase64String(datos).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static byte[] DeB64(string texto)
    {
        var s = texto.Replace('-', '+').Replace('_', '/');
        return Convert.FromBase64String(s.PadRight(s.Length + (4 - s.Length % 4) % 4, '='));
    }
}
