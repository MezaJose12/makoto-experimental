using Makoto.Api.Models;
using Makoto.Api.Security;
using Microsoft.AspNetCore.Identity;

namespace Makoto.Api.Services;

/// <summary>
/// T2-20 (Identity) · Al arrancar: crea los roles «Admin» e «Investigador» y, si no hay ningún usuario,
/// la cuenta Admin:Usuario (por defecto «admin») con Admin:ContrasenaInicial (Render → Environment).
/// La contraseña nunca se guarda en el repositorio ni en texto plano: Identity guarda solo su hash.
/// Con Admin:RestablecerContrasena = true vuelve a poner la contraseña inicial y quita el bloqueo.
/// </summary>
public static class SembradorAdministrador
{
    public static async Task SembrarAsync(IServiceProvider servicios, IConfiguration config, ILogger log)
    {
        var roles = servicios.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var rol in new[] { Roles.Admin, Roles.Investigador })
            if (!await roles.RoleExistsAsync(rol))
                await roles.CreateAsync(new IdentityRole(rol));

        var usuarios = servicios.GetRequiredService<UserManager<UsuarioAdmin>>();
        var nombre = (config["Admin:Usuario"] ?? "admin").Trim().ToLowerInvariant();
        var contrasena = config["Admin:ContrasenaInicial"];
        var hayUsuarios = usuarios.Users.Any();

        if (string.IsNullOrEmpty(contrasena) || contrasena.Length < 12)
        {
            if (!hayUsuarios)
                log.LogWarning("No hay usuarios del panel y Admin:ContrasenaInicial falta o tiene menos de 12 caracteres: nadie puede entrar.");
            return;
        }

        var admin = await usuarios.FindByNameAsync(nombre);
        if (admin is null && !hayUsuarios)
        {
            admin = new UsuarioAdmin { UserName = nombre, CreadoUtc = DateTime.UtcNow, LockoutEnabled = true };
            var r = await usuarios.CreateAsync(admin, contrasena);
            if (r.Succeeded) r = await usuarios.AddToRoleAsync(admin, Roles.Admin);
            if (r.Succeeded) log.LogInformation("Administrador «{Usuario}» creado con Admin:ContrasenaInicial.", nombre);
            else log.LogError("No se pudo crear «{Usuario}»: {Errores}", nombre, string.Join(" ", r.Errors.Select(e => e.Description)));
        }
        else if (admin is not null && config.GetValue("Admin:RestablecerContrasena", false))
        {
            await usuarios.RemovePasswordAsync(admin);
            var r = await usuarios.AddPasswordAsync(admin, contrasena);   // también cambia el sello: cierra sus sesiones
            await usuarios.SetLockoutEndDateAsync(admin, null);
            await usuarios.ResetAccessFailedCountAsync(admin);
            if (!await usuarios.IsInRoleAsync(admin, Roles.Admin)) await usuarios.AddToRoleAsync(admin, Roles.Admin);
            if (r.Succeeded)
                log.LogWarning("Contraseña de «{Usuario}» restablecida. Ponga Admin__RestablecerContrasena en false.", nombre);
            else
                log.LogError("No se pudo restablecer «{Usuario}»: {Errores}", nombre, string.Join(" ", r.Errors.Select(e => e.Description)));
        }
    }
}
