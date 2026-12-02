using Makoto.Api.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Makoto.Api.Data.Configurations;

/// <summary>
/// T2-20 · Nombres en español y snake_case para las tablas de ASP.NET Core Identity
/// (en lugar de AspNetUsers, AspNetRoles…), igual que el resto de la base.
/// </summary>
public static class IdentityConfiguration
{
    public static void Aplicar(ModelBuilder b)
    {
        b.Entity<UsuarioAdmin>(e =>
        {
            e.ToTable("identity_usuarios");
            e.Property(u => u.CreadoUtc).IsRequired();
        });
        b.Entity<IdentityRole>().ToTable("identity_roles");
        b.Entity<IdentityUserRole<string>>().ToTable("identity_usuarios_roles");
        b.Entity<IdentityUserClaim<string>>().ToTable("identity_usuarios_claims");
        b.Entity<IdentityUserLogin<string>>().ToTable("identity_usuarios_logins");
        b.Entity<IdentityUserToken<string>>().ToTable("identity_usuarios_tokens");
        b.Entity<IdentityRoleClaim<string>>().ToTable("identity_roles_claims");
    }
}
