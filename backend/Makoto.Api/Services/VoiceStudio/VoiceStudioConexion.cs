using Makoto.Api.Data;
using Makoto.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace Makoto.Api.Services.VoiceStudio;

/// <summary>
/// D-15 · Dónde está Voice Studio (Modulo_Extraccion) y con qué clave se le habla.
///
/// · URL: la del túnel de Colab cambia en cada sesión, así que el administrador la pega desde el
///   panel y se guarda en la tabla «ajustes». Si no hay ninguna, se usa VoiceStudio:Url (Render → Environment).
/// · Clave: SOLO en configuración (VoiceStudio__ApiKey en Render). Nunca llega al navegador ni a la base.
///   Debe ser igual a API_KEY del cuaderno de Colab.
/// </summary>
public sealed class VoiceStudioConexion(MakotoDbContext db, IConfiguration config, IHostEnvironment env)
{
    public const string ClaveUrl = "voice_studio.url";
    public const string NombreCliente = "voice-studio";

    public string? ApiKey => string.IsNullOrWhiteSpace(config["VoiceStudio:ApiKey"]) ? null : config["VoiceStudio:ApiKey"];

    public sealed record Destino(string? Url, string Origen, DateTime? ActualizadoUtc);

    public async Task<Destino> ObtenerAsync(CancellationToken ct)
    {
        var ajuste = await db.Ajustes.AsNoTracking().FirstOrDefaultAsync(a => a.Clave == ClaveUrl, ct);
        if (ajuste is not null && !string.IsNullOrWhiteSpace(ajuste.Valor))
            return new Destino(ajuste.Valor, "panel", ajuste.ActualizadoUtc);

        var porDefecto = config["VoiceStudio:Url"];
        return string.IsNullOrWhiteSpace(porDefecto)
            ? new Destino(null, "ninguno", null)
            : new Destino(Normalizar(porDefecto), "configuracion", null);
    }

    public async Task GuardarAsync(string url, CancellationToken ct)
    {
        var ajuste = await db.Ajustes.FirstOrDefaultAsync(a => a.Clave == ClaveUrl, ct);
        if (ajuste is null)
            db.Ajustes.Add(ajuste = new Ajuste { Clave = ClaveUrl });
        ajuste.Valor = url;
        ajuste.ActualizadoUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Valida la URL que pega el administrador. Solo https (el túnel de Colab lo es); http solo en desarrollo
    /// (Voice Studio en la misma PC). Sin usuario, contraseña, consulta ni fragmento. Devuelve null si no sirve.
    /// </summary>
    public string? Validar(string? url)
    {
        if (string.IsNullOrWhiteSpace(url) || url.Length > 300) return null;
        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)) return null;
        var esquemaValido = uri.Scheme == Uri.UriSchemeHttps || (uri.Scheme == Uri.UriSchemeHttp && env.IsDevelopment());
        if (!esquemaValido || !string.IsNullOrEmpty(uri.UserInfo) || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment))
            return null;
        return Normalizar(uri.GetLeftPart(UriPartial.Path));
    }

    private static string Normalizar(string url) => url.Trim().TrimEnd('/');
}
