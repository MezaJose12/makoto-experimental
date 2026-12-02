using System.Text.Json;
using Makoto.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Makoto.Api.Services.Audios;

/// <summary>
/// D-16: criterios de certificación de las pistas (los de tools/audio-pipeline/config.json, T2-03 y T2-04).
/// Valores por defecto en appsettings.json → «Pipeline». La pantalla A3 podrá cambiarlos y se guardan en la
/// tabla «ajustes» (clave pipeline.parametros), sin volver a desplegar.
/// </summary>
public sealed record ParametrosPipeline(
    decimal ToleranciaHz = 5m,
    decimal BandaAmbiguaMinHz = 145m,
    decimal BandaAmbiguaMaxHz = 165m,
    decimal IntensidadDb = 70m,
    decimal MaxDiferenciaDuracionS = 1m,
    int Mp3Kbps = 128,
    int MaxIntentos = 5,
    decimal PrecisionHz = 2m)
{
    public const string ClaveAjuste = "pipeline.parametros";

    /// <summary>El F0 medido (± tolerancia) toca la banda donde el género de la voz se vuelve ambiguo.</summary>
    public bool TocaBandaAmbigua(decimal f0) => f0 + ToleranciaHz >= BandaAmbiguaMinHz && f0 - ToleranciaHz <= BandaAmbiguaMaxHz;

    public static async Task<ParametrosPipeline> CargarAsync(MakotoDbContext db, IConfiguration config, CancellationToken ct)
    {
        var porDefecto = config.GetSection("Pipeline").Get<ParametrosPipeline>() ?? new ParametrosPipeline();
        var ajuste = await db.Ajustes.AsNoTracking().Where(a => a.Clave == ClaveAjuste).Select(a => a.Valor).SingleOrDefaultAsync(ct);
        if (string.IsNullOrWhiteSpace(ajuste))
            return porDefecto;
        try
        {
            return JsonSerializer.Deserialize<ParametrosPipeline>(ajuste, new JsonSerializerOptions(JsonSerializerDefaults.Web)) ?? porDefecto;
        }
        catch (JsonException)
        {
            return porDefecto;   // un ajuste dañado no debe impedir usar el panel
        }
    }
}
