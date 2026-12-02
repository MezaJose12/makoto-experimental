using Makoto.Api.Data;
using Makoto.Api.Models;

namespace Makoto.Api.Services;

/// <summary>T2-20 · Escribe en «accesos_admin» la auditoría del panel. Nunca guarda contraseñas.</summary>
public sealed class RegistroAccesos(MakotoDbContext db, IHttpContextAccessor http)
{
    public static class Eventos
    {
        public const string LoginOk = "LoginOk";
        public const string LoginFallido = "LoginFallido";
        public const string CuentaBloqueada = "CuentaBloqueada";
        public const string LoginEnBloqueo = "LoginEnBloqueo";
        public const string Logout = "Logout";
        public const string ContrasenaCambiada = "ContrasenaCambiada";
        public const string ContrasenaRestablecida = "ContrasenaRestablecida";
        public const string UsuarioCreado = "UsuarioCreado";
        public const string UsuarioEliminado = "UsuarioEliminado";
    }

    public async Task RegistrarAsync(string usuario, string evento, string? detalle = null, CancellationToken ct = default)
    {
        var contexto = http.HttpContext;
        db.Accesos.Add(new AccesoAdmin
        {
            FechaUtc = DateTime.UtcNow,
            Usuario = Recortar(usuario, 50) ?? "",
            Evento = evento,
            Ip = contexto?.Connection.RemoteIpAddress?.ToString(),
            Detalle = Recortar(detalle ?? contexto?.Request.Headers.UserAgent.ToString(), 200),
        });
        await db.SaveChangesAsync(ct);
    }

    private static string? Recortar(string? texto, int largo) =>
        string.IsNullOrEmpty(texto) ? null : texto.Length <= largo ? texto : texto[..largo];
}
