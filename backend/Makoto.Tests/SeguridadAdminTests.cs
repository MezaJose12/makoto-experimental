using System.Security.Claims;
using System.Text;
using Makoto.Api.Security;

namespace Makoto.Tests;

/// <summary>T2-20 · JWT del administrador y hash de contraseñas (sin base de datos).</summary>
public class SeguridadAdminTests
{
    private const string Clave = "clave-jwt-de-prueba-con-mas-de-32-caracteres";
    private static readonly DateTimeOffset Ahora = new(2026, 12, 2, 12, 0, 0, TimeSpan.Zero);

    private static TokenAdmin Tokens(DateTimeOffset? ahora = null, string clave = Clave) =>
        new(clave, TimeSpan.FromHours(2), () => ahora ?? Ahora);

    [Fact]
    public void TokenEmitido_SeValida_YLlevaElUsuario()
    {
        var (token, expira) = Tokens().Emitir(7, "admin", "Admin");

        var usuario = Tokens().Validar(token);

        Assert.NotNull(usuario);
        Assert.Equal("admin", usuario.Identity?.Name);
        Assert.True(usuario.IsInRole("Admin"));
        Assert.Equal("7", usuario.FindFirstValue(ClaimTypes.NameIdentifier));
        Assert.Equal(Ahora.AddHours(2), expira);
    }

    [Fact]
    public void TokenVencido_SeRechaza()
    {
        var (token, _) = Tokens().Emitir(1, "admin", "Admin");

        Assert.NotNull(Tokens(Ahora.AddHours(2)).Validar(token));                    // dentro de la tolerancia
        Assert.Null(Tokens(Ahora.AddHours(2).AddMinutes(1)).Validar(token));          // vencido
    }

    [Fact]
    public void TokenFirmadoConOtraClave_SeRechaza()
    {
        var (token, _) = Tokens(clave: "otra-clave-distinta-tambien-de-mas-de-32-caracteres").Emitir(1, "admin", "Admin");

        Assert.Null(Tokens().Validar(token));
    }

    [Fact]
    public void TokenAlterado_SeRechaza()
    {
        var (token, _) = Tokens().Emitir(1, "admin", "Admin");
        var partes = token.Split('.');
        var carga = Encoding.UTF8.GetString(Convert.FromBase64String(Relleno(partes[1]))).Replace("\"admin\"", "\"otro\"");
        var alterado = $"{partes[0]}.{B64(carga)}.{partes[2]}";

        Assert.Null(Tokens().Validar(alterado));
    }

    [Theory]
    [InlineData("""{"alg":"none","typ":"JWT"}""")]
    [InlineData("""{"alg":"HS512","typ":"JWT"}""")]
    public void TokenConOtroAlgoritmo_SeRechaza(string cabecera)
    {
        var (token, _) = Tokens().Emitir(1, "admin", "Admin");
        var partes = token.Split('.');

        Assert.Null(Tokens().Validar($"{B64(cabecera)}.{partes[1]}.{partes[2]}"));
        Assert.Null(Tokens().Validar($"{B64(cabecera)}.{partes[1]}."));
    }

    [Fact]
    public void TokenDeOtroRol_SeRechaza()
    {
        var (token, _) = Tokens().Emitir(1, "lector", "Lector");

        Assert.Null(Tokens().Validar(token));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("no-es-un-token")]
    [InlineData("a.b.c")]
    public void TokenMalFormado_SeRechazaSinExcepcion(string? token) => Assert.Null(Tokens().Validar(token));

    [Fact]
    public void ClaveCorta_NoPermiteEmitirNiValidar()
    {
        var tokens = new TokenAdmin("corta", TimeSpan.FromHours(2));

        Assert.False(tokens.Configurado);
        Assert.Throws<InvalidOperationException>(() => tokens.Emitir(1, "admin", "Admin"));
        Assert.Null(tokens.Validar(Tokens().Emitir(1, "admin", "Admin").Token));
    }

    [Fact]
    public void Contrasena_SeVerifica_YCadaHashEsDistinto()
    {
        var h1 = Contrasenas.Hash("Contraseña-segura-1");
        var h2 = Contrasenas.Hash("Contraseña-segura-1");

        Assert.NotEqual(h1, h2);                                   // sal aleatoria
        Assert.StartsWith("pbkdf2-sha256$100000$", h1);
        Assert.DoesNotContain("Contraseña", h1);
        Assert.True(Contrasenas.Verificar("Contraseña-segura-1", h1));
        Assert.False(Contrasenas.Verificar("contraseña-segura-1", h1));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("texto-plano")]
    [InlineData("pbkdf2-sha256$5$AAAA$AAAA")]        // muy pocas iteraciones
    [InlineData("pbkdf2-sha256$100000$%%%$AAAA")]    // Base64 inválido
    public void HashInvalido_NuncaCoincide(string? guardado) => Assert.False(Contrasenas.Verificar("cualquiera", guardado));

    private static string B64(string texto) =>
        Convert.ToBase64String(Encoding.UTF8.GetBytes(texto)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static string Relleno(string b64)
    {
        var s = b64.Replace('-', '+').Replace('_', '/');
        return s.PadRight(s.Length + (4 - s.Length % 4) % 4, '=');
    }
}
