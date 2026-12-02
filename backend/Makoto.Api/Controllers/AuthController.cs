using System.Security.Claims;
using Makoto.Api.Contracts;
using Makoto.Api.Data;
using Makoto.Api.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace Makoto.Api.Controllers;

/// <summary>
/// T2-20 · Login del administrador (Figma A0). Devuelve un JWT de 2 horas para «Authorization: Bearer».
/// Tras 5 intentos fallidos la cuenta se bloquea 1 minuto. El mensaje de error es el mismo si el usuario
/// no existe o si la contraseña es incorrecta (no revela qué usuarios hay).
/// </summary>
[ApiController]
[Route("api/auth")]
[Produces("application/json")]
public class AuthController(MakotoDbContext db, TokenAdmin tokens, IConfiguration config,
                            ILogger<AuthController> log) : ControllerBase
{
    private const string Incorrecto = "Usuario o contraseña incorrectos.";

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

        var intentosMax = config.GetValue("Seguridad:LoginIntentosMaximos", 5);
        var bloqueo = TimeSpan.FromSeconds(config.GetValue("Seguridad:LoginBloqueoSegundos", 60));
        var usuario = req.Usuario.Trim().ToLowerInvariant();
        var admin = await db.Administradores.FirstOrDefaultAsync(a => a.Usuario == usuario, ct);
        var ahora = DateTime.UtcNow;

        if (admin is null)
        {
            Contrasenas.Verificar(req.Contrasena, Contrasenas.HashFicticio);   // mismo tiempo de respuesta
            return Problem(title: "Acceso denegado", detail: Incorrecto, statusCode: 401);
        }
        if (admin.BloqueadoHastaUtc > ahora)
        {
            var segundos = (int)Math.Ceiling((admin.BloqueadoHastaUtc.Value - ahora).TotalSeconds);
            Response.Headers.RetryAfter = segundos.ToString();
            return Problem(title: "Cuenta bloqueada",
                detail: $"Demasiados intentos fallidos. Intente de nuevo en {segundos} s.", statusCode: 423);
        }
        if (!Contrasenas.Verificar(req.Contrasena, admin.PasswordHash))
        {
            admin.IntentosFallidos++;
            var restantes = intentosMax - admin.IntentosFallidos;
            if (restantes <= 0)
            {
                admin.IntentosFallidos = 0;
                admin.BloqueadoHastaUtc = ahora + bloqueo;
                log.LogWarning("Login: cuenta {Usuario} bloqueada {Segundos} s tras {Intentos} intentos fallidos",
                    admin.Usuario, bloqueo.TotalSeconds, intentosMax);
            }
            await db.SaveChangesAsync(ct);
            return restantes <= 0
                ? Problem(title: "Cuenta bloqueada", detail: $"Demasiados intentos fallidos. Intente de nuevo en {bloqueo.TotalSeconds:0} s.", statusCode: 423)
                : Problem(title: "Acceso denegado",
                    detail: $"{Incorrecto} {(restantes == 1 ? "Queda 1 intento" : $"Quedan {restantes} intentos")}.", statusCode: 401);
        }

        admin.IntentosFallidos = 0;
        admin.BloqueadoHastaUtc = null;
        await db.SaveChangesAsync(ct);
        var (token, expira) = tokens.Emitir(admin.Id, admin.Usuario, admin.Rol);
        log.LogInformation("Login: {Usuario} inició sesión", admin.Usuario);
        return Ok(new LoginResponse(token, expira, admin.Usuario, admin.Rol));
    }

    /// <summary>¿La sesión sigue vigente? La PWA lo consulta al abrir el panel.</summary>
    [HttpGet("sesion")]
    [AdminAutenticado]
    [ProducesResponseType<SesionAdminResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public SesionAdminResponse Sesion() => new(
        User.Identity?.Name ?? "", "Admin",
        DateTimeOffset.FromUnixTimeSeconds(long.Parse(User.FindFirstValue("exp") ?? "0")));
}
