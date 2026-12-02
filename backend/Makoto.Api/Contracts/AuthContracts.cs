using System.ComponentModel.DataAnnotations;

namespace Makoto.Api.Contracts;

// ── T2-20 · Login del panel con ASP.NET Core Identity (pantalla A0) y gestión de cuentas ──

public sealed record LoginRequest(
    [Required, StringLength(50, MinimumLength = 1)] string Usuario,
    [Required, StringLength(200, MinimumLength = 1)] string Contrasena);

/// <summary>Token para «Authorization: Bearer …», cuándo vence (UTC) y el rol (Admin o Investigador).</summary>
public sealed record LoginResponse(string Token, DateTimeOffset ExpiraUtc, string Usuario, string Rol);

public sealed record SesionAdminResponse(string Usuario, string Rol, DateTimeOffset ExpiraUtc);

public sealed record CambiarContrasenaRequest(
    [Required, StringLength(200, MinimumLength = 1)] string Actual,
    [Required, StringLength(200, MinimumLength = 12, ErrorMessage = "La contraseña nueva debe tener entre 12 y 200 caracteres.")] string Nueva);

public sealed record CrearUsuarioRequest(
    [Required, RegularExpression("^[a-z0-9._-]{3,50}$", ErrorMessage = "Usuario de 3 a 50 caracteres: minúsculas, números, punto, guion o guion bajo.")] string Usuario,
    [Required, StringLength(200, MinimumLength = 12, ErrorMessage = "La contraseña debe tener entre 12 y 200 caracteres.")] string Contrasena,
    [Required, RegularExpression("^(Admin|Investigador)$", ErrorMessage = "El rol debe ser Admin o Investigador.")] string Rol);

public sealed record UsuarioPanelResponse(string Id, string Usuario, string Rol, DateTime CreadoUtc,
                                          DateTimeOffset? BloqueadoHastaUtc, int IntentosFallidos);

public sealed record AccesoAdminResponse(DateTime FechaUtc, string Usuario, string Evento, string? Ip, string? Detalle);
