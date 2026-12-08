using Makoto.Api.Contracts;
using Makoto.Api.Data;
using Makoto.Api.Security;
using Makoto.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Makoto.Api.Controllers;

/// <summary>
/// D-22 · Pantalla «Estudio» del panel: código de acceso de los participantes, código de las sesiones de
/// prueba (demo, piloto) y meta de participantes. Se cambian sin volver a desplegar en Render.
/// Leer: Admin e Investigador (el tutor puede ver el enlace y el QR). Cambiar: solo Admin.
/// </summary>
[ApiController]
[Route("api/admin/estudio")]
[Produces("application/json")]
[AdminAutenticado(Roles = Roles.Lectura)]
[EnableRateLimiting("admin")]
public class EstudioController(MakotoDbContext db, AjustesEstudio ajustes) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<EstudioResponse>(StatusCodes.Status200OK)]
    public EstudioResponse Obtener() =>
        new(ajustes.CodigoAcceso, ajustes.CodigoPrueba, ajustes.MetaParticipantes, ajustes.DesdePanel);

    [HttpPut]
    [AdminAutenticado(Roles = Roles.Admin)]
    [ProducesResponseType<EstudioResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<EstudioResponse>> Guardar(EstudioRequest request, CancellationToken ct)
    {
        var prueba = request.CodigoPrueba?.Trim() ?? "";
        if (string.Equals(prueba, request.CodigoAcceso.Trim(), StringComparison.Ordinal))
            return Problem(title: "Códigos iguales", detail: "El código de prueba debe ser distinto del código del estudio.",
                statusCode: StatusCodes.Status400BadRequest);

        await ajustes.GuardarAsync(db, request.CodigoAcceso.Trim(), prueba, request.MetaParticipantes, ct);
        return Obtener();
    }
}
