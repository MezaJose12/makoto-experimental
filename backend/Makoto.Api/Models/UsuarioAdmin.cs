using Microsoft.AspNetCore.Identity;

namespace Makoto.Api.Models;

/// <summary>
/// T2-20 (Identity) · Usuario del panel. ASP.NET Core Identity guarda el nombre, el hash de la contraseña
/// (PBKDF2-HMAC-SHA512, 100 000 iteraciones), el bloqueo y el sello de seguridad (revoca sesiones).
/// Roles: «Admin» (todo) e «Investigador» (solo lectura: cuotas, telemetría y CSV).
/// Los participantes NO tienen cuenta: su perfil es anónimo (DatosParticipante).
/// </summary>
public class UsuarioAdmin : IdentityUser
{
    public DateTime CreadoUtc { get; set; }
}
