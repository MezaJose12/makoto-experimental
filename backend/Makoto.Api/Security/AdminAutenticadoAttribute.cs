using Makoto.Api.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Makoto.Api.Security;

/// <summary>
/// T2-20 · Exige un JWT válido del panel en «Authorization: Bearer …».
/// · Sin token, vencido, alterado o revocado → 401 (WWW-Authenticate: Bearer).
/// · Con un rol que no está en <see cref="Roles"/> → 403.
/// · Revocación (Identity): el sello de seguridad del token debe ser el actual del usuario. Cerrar sesión,
///   cambiar la contraseña o el rol, o eliminar el usuario cambia el sello e invalida sus tokens.
///   Seguridad:VerificarSelloSesion = false lo omite (solo pruebas sin base de datos).
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class AdminAutenticadoAttribute : Attribute, IAsyncAuthorizationFilter
{
    /// <summary>Roles permitidos separados por coma. Por defecto solo «Admin».</summary>
    public string Roles { get; set; } = Security.Roles.Admin;

    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var http = context.HttpContext;
        var cabecera = http.Request.Headers.Authorization.ToString();
        var token = cabecera.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? cabecera[7..].Trim() : null;
        var principal = http.RequestServices.GetRequiredService<TokenAdmin>().Validar(token);
        if (principal is null) { NoAutorizado(context, "Inicie sesión en el panel (la sesión dura 2 horas)."); return; }

        var config = http.RequestServices.GetRequiredService<IConfiguration>();
        if (config.GetValue("Seguridad:VerificarSelloSesion", true))
        {
            var usuarios = http.RequestServices.GetRequiredService<UserManager<UsuarioAdmin>>();
            var usuario = await usuarios.FindByIdAsync(principal.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "");
            if (usuario is null || usuario.SecurityStamp != principal.FindFirst(TokenAdmin.ClaimSello)?.Value)
            {
                NoAutorizado(context, "La sesión se cerró o la contraseña cambió. Vuelva a iniciar sesión.");
                return;
            }
        }

        var permitidos = Roles.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (!permitidos.Any(principal.IsInRole))
        {
            context.Result = new ObjectResult(new ProblemDetails
            {
                Status = StatusCodes.Status403Forbidden,
                Title = "Sin permiso",
                Detail = "Su rol no permite esta acción (solo lectura).",
            }) { StatusCode = StatusCodes.Status403Forbidden };
            return;
        }
        http.User = principal;
    }

    private static void NoAutorizado(AuthorizationFilterContext context, string detalle)
    {
        context.HttpContext.Response.Headers.WWWAuthenticate = "Bearer";
        context.Result = new ObjectResult(new ProblemDetails
        {
            Status = StatusCodes.Status401Unauthorized,
            Title = "Sesión requerida",
            Detail = detalle,
        }) { StatusCode = StatusCodes.Status401Unauthorized };
    }
}
