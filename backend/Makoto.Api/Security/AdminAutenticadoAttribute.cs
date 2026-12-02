using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Makoto.Api.Security;

/// <summary>
/// T2-20 · Exige un JWT de administrador válido en «Authorization: Bearer …» (reemplaza a la clave temporal
/// X-Admin-Key). Sin token, con token vencido o alterado: 401 con WWW-Authenticate: Bearer.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class AdminAutenticadoAttribute : Attribute, IAuthorizationFilter
{
    public void OnAuthorization(AuthorizationFilterContext context)
    {
        var http = context.HttpContext;
        var cabecera = http.Request.Headers.Authorization.ToString();
        var token = cabecera.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? cabecera[7..].Trim() : null;
        var usuario = http.RequestServices.GetRequiredService<TokenAdmin>().Validar(token);
        if (usuario is null)
        {
            http.Response.Headers.WWWAuthenticate = "Bearer";
            context.Result = new ObjectResult(new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "Sesión requerida",
                Detail = "Inicie sesión como administrador (la sesión dura 2 horas).",
            }) { StatusCode = StatusCodes.Status401Unauthorized };
            return;
        }
        http.User = usuario;
    }
}
