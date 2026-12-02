using Makoto.Api.Data;
using Makoto.Api.Models;
using Makoto.Api.Security;
using Microsoft.EntityFrameworkCore;

namespace Makoto.Api.Services;

/// <summary>
/// T2-20 · Crea la cuenta del panel al arrancar, con la contraseña de Admin:ContrasenaInicial (Render →
/// Environment). La contraseña nunca se guarda en el repositorio ni en texto plano: solo su hash PBKDF2.
///
/// · Si no hay ningún administrador: crea Admin:Usuario (por defecto «admin»).
/// · Si Admin:RestablecerContrasena = true: vuelve a poner la contraseña inicial y quita el bloqueo
///   (para cuando se olvida). Después hay que volver a ponerla en false.
/// </summary>
public static class SembradorAdministrador
{
    public static async Task SembrarAsync(MakotoDbContext db, IConfiguration config, ILogger log)
    {
        var usuario = (config["Admin:Usuario"] ?? "admin").Trim().ToLowerInvariant();
        var contrasena = config["Admin:ContrasenaInicial"];
        var restablecer = config.GetValue("Admin:RestablecerContrasena", false);

        if (string.IsNullOrEmpty(contrasena))
        {
            if (!await db.Administradores.AnyAsync())
                log.LogWarning("No hay administradores y Admin:ContrasenaInicial está vacía: nadie puede entrar al panel.");
            return;
        }
        if (contrasena.Length < Contrasenas.LargoMinimo)
        {
            log.LogWarning("Admin:ContrasenaInicial tiene menos de {Minimo} caracteres: no se usa.", Contrasenas.LargoMinimo);
            return;
        }

        var admin = await db.Administradores.FirstOrDefaultAsync(a => a.Usuario == usuario);
        if (admin is null && !await db.Administradores.AnyAsync())
        {
            db.Administradores.Add(new Administrador { Usuario = usuario, PasswordHash = Contrasenas.Hash(contrasena), Rol = "Admin" });
            await db.SaveChangesAsync();
            log.LogInformation("Administrador «{Usuario}» creado con Admin:ContrasenaInicial.", usuario);
        }
        else if (admin is not null && restablecer)
        {
            admin.PasswordHash = Contrasenas.Hash(contrasena);
            admin.IntentosFallidos = 0;
            admin.BloqueadoHastaUtc = null;
            await db.SaveChangesAsync();
            log.LogWarning("Contraseña de «{Usuario}» restablecida. Ponga Admin__RestablecerContrasena en false.", usuario);
        }
    }
}
