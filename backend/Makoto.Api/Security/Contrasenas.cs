using System.Security.Cryptography;
using System.Text;

namespace Makoto.Api.Security;

/// <summary>
/// T2-20 · Hash de contraseñas con PBKDF2-SHA256 (sal aleatoria de 16 bytes, 100 000 iteraciones).
/// Formato guardado: «pbkdf2-sha256$iteraciones$sal$hash» (Base64). Las iteraciones quedan en el hash,
/// así que se pueden subir más adelante sin invalidar las contraseñas existentes.
/// </summary>
public static class Contrasenas
{
    private const string Prefijo = "pbkdf2-sha256";
    private const int Iteraciones = 100_000;   // ~0,1–0,5 s en la CPU del plan gratuito de Render
    private const int LargoSal = 16, LargoHash = 32;
    public const int LargoMinimo = 12;

    public static string Hash(string contrasena)
    {
        var sal = RandomNumberGenerator.GetBytes(LargoSal);
        var hash = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(contrasena), sal, Iteraciones, HashAlgorithmName.SHA256, LargoHash);
        return $"{Prefijo}${Iteraciones}${Convert.ToBase64String(sal)}${Convert.ToBase64String(hash)}";
    }

    /// <summary>Compara en tiempo constante. Un hash con otro formato nunca coincide.</summary>
    public static bool Verificar(string contrasena, string? guardado)
    {
        var p = (guardado ?? "").Split('$');
        if (p.Length != 4 || p[0] != Prefijo || !int.TryParse(p[1], out var iteraciones) || iteraciones < 10_000) return false;
        try
        {
            var sal = Convert.FromBase64String(p[2]);
            var esperado = Convert.FromBase64String(p[3]);
            var calculado = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(contrasena), sal, iteraciones, HashAlgorithmName.SHA256, esperado.Length);
            return CryptographicOperations.FixedTimeEquals(calculado, esperado);
        }
        catch (FormatException) { return false; }
    }

    /// <summary>Hash fijo para gastar el mismo tiempo cuando el usuario no existe (no revela qué usuarios hay).</summary>
    public static readonly string HashFicticio = Hash(Convert.ToBase64String(RandomNumberGenerator.GetBytes(18)));
}
