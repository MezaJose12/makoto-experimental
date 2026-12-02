using System.Security.Claims;
using Makoto.Api.Contracts;
using Makoto.Api.Models;
using Makoto.Api.Security;
using Makoto.Api.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Makoto.Api.Controllers;

/// <summary>
/// T2-20 · Login del panel (Figma A0) con ASP.NET Core Identity. Devuelve un JWT de 2 horas.
/// · Identity verifica la contraseña (PBKDF2-HMAC-SHA512) y bloquea la cuenta 1 min tras 5 fallos.
/// · El mismo mensaje si el usuario no existe o si la contraseña es incorrecta.
/// · Cada intento queda en «accesos_admin».
/// </summary>
[ApiController]
[Route("api/auth")]
[Produces("application/json")]
public class AuthController(UserManager<UsuarioAdmin> usuarios, TokenAdmin tokens, RegistroAccesos registro,
                            ILogger<AuthController> log) : ControllerBase
{
    private const string Incorrecto = "Usuario o contraseña incorrectos.";
    private static readonly Lazy<string> HashFicticio = new(() =>
        new PasswordHasher<UsuarioAdmin>().HashPassword(new UsuarioAdmin(), Guid.NewGuid().ToString()));

    [HttpPost("login")]
    [EnableRateLimiting("login")]
    [ProducesResponseType<LoginResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status423Locked)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Login(LoginRequest req, CancellationToken ct)
    {
        if (!tokens.Configurado)
            return Problem(title: "Login no configurado",
                detail: "Falta Jwt__Clave (mínimo 32 caracteres) en Render → Environment.", statusCode: 503);

        var nombre = req.Usuario.Trim().ToLowerInvariant();
        var usuario = await usuarios.FindByNameAsync(nombre);
        if (usuario is null)
        {
            // Mismo tiempo de respuesta que con un usuario real: no revela qué cuentas existen
            usuarios.PasswordHasher.VerifyHashedPassword(new UsuarioAdmin(), HashFicticio.Value, req.Contrasena);
            await registro.RegistrarAsync(nombre, RegistroAccesos.Eventos.LoginFallido, "usuario inexistente", ct);
            return Problem(title: "Acceso denegado", detail: Incorrecto, statusCode: 401);
        }

        if (await usuarios.IsLockedOutAsync(usuario))
        {
            await registro.RegistrarAsync(nombre, RegistroAccesos.Eventos.LoginEnBloqueo, ct: ct);
            return Bloqueada(usuario);
        }

        if (!await usuarios.CheckPasswordAsync(usuario, req.Contrasena))
        {
            await usuarios.AccessFailedAsync(usuario);   // al 5.º fallo Identity fija LockoutEnd
            if (await usuarios.IsLockedOutAsync(usuario))
            {
                log.LogWarning("Login: cuenta {Usuario} bloqueada tras varios intentos fallidos", nombre);
                await registro.RegistrarAsync(nombre, RegistroAccesos.Eventos.CuentaBloqueada, ct: ct);
                return Bloqueada(usuario);
            }
            var restantes = usuarios.Options.Lockout.MaxFailedAccessAttempts - await usuarios.GetAccessFailedCountAsync(usuario);
            await registro.RegistrarAsync(nombre, RegistroAccesos.Eventos.LoginFallido, ct: ct);
            return Problem(title: "Acceso denegado",
                detail: $"{Incorrecto} {(restantes == 1 ? "Queda 1 intento" : $"Quedan {restantes} intentos")}.", statusCode: 401);
        }

        await usuarios.ResetAccessFailedCountAsync(usuario);
        var rol = (await usuarios.GetRolesAsync(usuario)).FirstOrDefault(TokenAdmin.RolesValidos.Contains);
        if (rol is null)
            return Problem(title: "Sin rol", detail: "La cuenta no tiene un rol del panel (Admin o Investigador).", statusCode: 403);

        var (token, expira) = tokens.Emitir(usuario.Id, usuario.UserName!, rol, await usuarios.GetSecurityStampAsync(usuario));
        await registro.RegistrarAsync(nombre, RegistroAccesos.Eventos.LoginOk, ct: ct);
        log.LogInformation("Login: {Usuario} ({Rol}) inició sesión", nombre, rol);
        return Ok(new LoginResponse(token, expira, usuario.UserName!, rol));
    }

    /// <summary>¿La sesión sigue vigente? (también comprueba que no fue revocada).</summary>
    [HttpGet("sesion")]
    [AdminAutenticado(Roles = Roles.Lectura)]
    public SesionAdminResponse Sesion() => new(
        User.Identity?.Name ?? "", User.FindFirstValue(ClaimTypes.Role) ?? "",
        DateTimeOffset.FromUnixTimeSeconds(long.Parse(User.FindFirstValue("exp") ?? "0")));

    /// <summary>Cierra la sesión en el servidor: cambia el sello de seguridad y revoca TODOS los tokens del usuario.</summary>
    [HttpPost("logout")]
    [AdminAutenticado(Roles = Roles.Lectura)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        var usuario = await usuarios.FindByIdAsync(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "");
        if (usuario is not null)
        {
            await usuarios.UpdateSecurityStampAsync(usuario);
            await registro.RegistrarAsync(usuario.UserName!, RegistroAccesos.Eventos.Logout, ct: ct);
        }
        return NoContent();
    }

    /// <summary>Cambia la contraseña propia (mínimo 12). Revoca las demás sesiones y devuelve un token nuevo.</summary>
    [HttpPost("contrasena")]
    [AdminAutenticado(Roles = Roles.Lectura)]
    [ProducesResponseType<LoginResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CambiarContrasena(CambiarContrasenaRequest req, CancellationToken ct)
    {
        var usuario = await usuarios.FindByIdAsync(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "");
        if (usuario is null) return Problem(title: "Sesión requerida", statusCode: 401);

        var r = await usuarios.ChangePasswordAsync(usuario, req.Actual, req.Nueva);
        if (!r.Succeeded)
            return Problem(title: "No se cambió la contraseña", statusCode: 400,
                detail: r.Errors.Any(e => e.Code == "PasswordMismatch") ? "La contraseña actual no es correcta."
                      : string.Join(" ", r.Errors.Select(e => e.Description)));

        await registro.RegistrarAsync(usuario.UserName!, RegistroAccesos.Eventos.ContrasenaCambiada, ct: ct);
        var rol = User.FindFirstValue(ClaimTypes.Role)!;
        var (token, expira) = tokens.Emitir(usuario.Id, usuario.UserName!, rol, await usuarios.GetSecurityStampAsync(usuario));
        return Ok(new LoginResponse(token, expira, usuario.UserName!, rol));
    }

    private ObjectResult Bloqueada(UsuarioAdmin usuario)
    {
        var segundos = Math.Max(1, (int)Math.Ceiling(((usuario.LockoutEnd ?? DateTimeOffset.UtcNow) - DateTimeOffset.UtcNow).TotalSeconds));
        Response.Headers.RetryAfter = segundos.ToString();
        return Problem(title: "Cuenta bloqueada",
            detail: $"Demasiados intentos fallidos. Intente de nuevo en {segundos} s.", statusCode: 423);
    }
}
