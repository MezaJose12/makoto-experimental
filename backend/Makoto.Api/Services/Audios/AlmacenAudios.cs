using Makoto.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace Makoto.Api.Services.Audios;

/// <summary>
/// D-16: entrega el MP3 de una voz desde Neon (tabla audios_voz). Guarda los bytes en memoria por su huella:
/// con 60 participantes a la vez no se lee el mismo MP3 (~600 kB) de la base en cada reproducción, y si la
/// voz se vuelve a certificar la huella cambia y se lee el audio nuevo.
/// </summary>
public sealed class AlmacenAudios(MakotoDbContext db, IMemoryCache cache)
{
    public sealed record Audio(byte[] Mp3, string Sha256);

    public async Task<Audio?> ObtenerAsync(int condicionId, CancellationToken ct)
    {
        var sha = await db.AudiosVoz.AsNoTracking()
            .Where(a => a.CondicionVocalId == condicionId).Select(a => a.Sha256).SingleOrDefaultAsync(ct);
        if (sha is null)
            return null;

        var mp3 = await cache.GetOrCreateAsync($"audio-voz:{condicionId}:{sha}", async e =>
        {
            e.SlidingExpiration = TimeSpan.FromHours(2);
            return await db.AudiosVoz.AsNoTracking()
                .Where(a => a.CondicionVocalId == condicionId).Select(a => a.Mp3).SingleAsync(ct);
        });
        return new Audio(mp3!, sha);
    }
}
