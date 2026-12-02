using System.Security.Claims;
using Makoto.Api.Contracts;
using Makoto.Api.Data;
using Makoto.Api.Models;
using Makoto.Api.Security;
using Makoto.Api.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Makoto.Api.Controllers;

/// <summary>
/// T2-20 · Cuentas del panel (solo rol Admin): listar, crear (Admin o Investigador), eliminar,
/// y el registro de accesos. No hay registro público: las cuentas las crea un administrador.
/// </summary>
[ApiController]
[Route("api/admin")]
[Produces("application/json")]
[AdminAutenticado]
public class UsuariosController(UserManager<UsuarioAdmin> usuarios, MakotoDbContext db, RegistroAccesos registro) : ControllerBase
{
    [HttpGet("usuarios")]
    public async Task<IReadOnlyList<UsuarioPanelResponse>> Listar(CancellationToken ct)
    {
        var lista = await usuarios.Users.OrderBy(u => u.UserName).ToListAsync(ct);
        var resultado = new List<UsuarioPanelResponse>(lista.Count);
        foreach (var u in lista)
        {
            var rol = (await usuarios.GetRolesAsync(u)).FirstOrDefault() ?? "";
            var bloqueo = u.LockoutEnd > DateTimeOffset.UtcNow ? u.LockoutEnd : null;
            resultado.Add(new UsuarioPanelResponse(u.Id, u.UserName!, rol, u.CreadoUtc, bloqueo, u.AccessFailedCount));
        }
        return resultado;
    }

    [HttpPost("usuarios")]
    [ProducesResponseType<UsuarioPanelResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Crear(CrearUsuarioRequest req, CancellationToken ct)
    {
        if (await usuarios.FindByNameAsync(req.Usuario) is not null)
            return Problem(title: "Ya existe", detail: $"El usuario «{req.Usuario}» ya existe.", statusCode: 409);

        var nuevo = new UsuarioAdmin { UserName = req.Usuario, CreadoUtc = DateTime.UtcNow, LockoutEnabled = true };
        var r = await usuarios.CreateAsync(nuevo, req.Contrasena);
        if (r.Succeeded) r = await usuarios.AddToRoleAsync(nuevo, req.Rol);
        if (!r.Succeeded)
            return Problem(title: "No se creó el usuario", detail: string.Join(" ", r.Errors.Select(e => e.Description)), statusCode: 400);

        await registro.RegistrarAsync(Actual(), RegistroAccesos.Eventos.UsuarioCreado, $"{req.Usuario} ({req.Rol})", ct);
        return StatusCode(201, new UsuarioPanelResponse(nuevo.Id, nuevo.UserName!, req.Rol, nuevo.CreadoUtc, null, 0));
    }

    [HttpDelete("usuarios/{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Eliminar(string id, CancellationToken ct)
    {
        if (id == User.FindFirstValue(ClaimTypes.NameIdentifier))
            return Problem(title: "No permitido", detail: "No puede eliminar su propia cuenta.", statusCode: 409);
        var usuario = await usuarios.FindByIdAsync(id);
        if (usuario is null) return Problem(title: "No existe", detail: "El usuario no existe.", statusCode: 404);

        await usuarios.DeleteAsync(usuario);   // sus tokens dejan de valer: el filtro ya no lo encuentra
        await registro.RegistrarAsync(Actual(), RegistroAccesos.Eventos.UsuarioEliminado, usuario.UserName, ct);
        return NoContent();
    }

    /// <summary>Últimos accesos al panel (por defecto 100, máximo 500).</summary>
    [HttpGet("accesos")]
    public async Task<IReadOnlyList<AccesoAdminResponse>> Accesos([FromQuery] int limite = 100, CancellationToken ct = default) =>
        await db.Accesos.AsNoTracking()
            .OrderByDescending(a => a.FechaUtc)
            .Take(Math.Clamp(limite, 1, 500))
            .Select(a => new AccesoAdminResponse(a.FechaUtc, a.Usuario, a.Evento, a.Ip, a.Detalle))
            .ToListAsync(ct);

    private string Actual() => User.Identity?.Name ?? "";
}
