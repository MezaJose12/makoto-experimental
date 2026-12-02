using Makoto.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace Makoto.Api.Data;

/// <summary>
/// Al arrancar, copia a condiciones_vocales el F0 medido, la duración, la huella y la voz de cada
/// audio certificado. Si un audio falta, cambió o no se aprobó, su condición queda como pendiente.
///
/// D-16: los audios pasan a vivir en Neon (tabla audios_voz). Este sincronizador solo atiende a las voces
/// que todavía NO tienen su audio en la base (las 6 celdas de T2-04 que viajan en la imagen): si su MP3 es
/// válido, lo importa una sola vez. Desde entonces la base manda y el panel (A2–A4) las administra.
/// Las voces creadas desde el panel siempre tienen su audio en la base y aquí no se tocan.
/// </summary>
public static class SincronizadorCertificacion
{
    public static async Task<int> SincronizarAsync(MakotoDbContext db, string rutaAudios, ILogger logger,
                                                   CancellationToken ct = default)
    {
        var conAudio = (await db.AudiosVoz.AsNoTracking().Select(a => a.CondicionVocalId).ToListAsync(ct)).ToHashSet();
        var pendientes = await db.Condiciones.Where(c => !conAudio.Contains(c.Id)).ToListAsync(ct);
        if (pendientes.Count == 0)
        {
            logger.LogInformation("Audios: las {Total} voces tienen su audio en la base de datos.", conAudio.Count);
            return 0;
        }

        var verificadas = CertificacionAudios.Cargar(rutaAudios);
        if (verificadas.Count == 0)
            logger.LogWarning("No hay certificación de audios en {Ruta}: {N} voces quedan pendientes.", rutaAudios, pendientes.Count);

        var importadas = 0;
        foreach (var condicion in pendientes)
        {
            var v = verificadas.FirstOrDefault(x => x.Celda.Codigo == condicion.Codigo);
            var valida = v is { Valida: true } &&
                         string.Equals(Path.GetFileName(v.Celda.Archivo), condicion.Archivo, StringComparison.OrdinalIgnoreCase);

            if (v is not null && !valida)
                logger.LogWarning("Audio {Codigo} no certificado (aprobado: {Aprobada}, existe: {Existe}, huella correcta: {Huella}).",
                    condicion.Codigo, v.Celda.Aprobada, v.ArchivoExiste, v.HuellaCoincide);

            condicion.F0MedidoHz = valida ? Math.Round(v!.Celda.F0MedioHz, 1) : null;
            condicion.DuracionSegundos = valida ? Math.Round(v!.Celda.DuracionS, 2) : null;
            condicion.Sha256 = valida ? v!.Celda.Sha256.ToLowerInvariant() : null;
            condicion.VozTts = valida ? v!.Celda.Voz : null;
            if (!valida) continue;

            // D-16: importa el MP3 a Neon (una sola vez) con los valores medidos por certificar.py
            var ruta = Path.Combine(rutaAudios, CertificacionAudios.Carpeta, Path.GetFileName(condicion.Archivo));
            condicion.IntensidadDb = v!.Celda.IntensidadDb is { } i ? Math.Round(i, 2) : null;
            condicion.CertificadoUtc = DateTime.UtcNow;
            condicion.Observaciones = null;
            db.AudiosVoz.Add(new AudioVoz
            {
                CondicionVocalId = condicion.Id,
                Mp3 = await File.ReadAllBytesAsync(ruta, ct),
                Sha256 = condicion.Sha256!,
                CreadoUtc = DateTime.UtcNow,
            });
            importadas++;
        }

        await db.SaveChangesAsync(ct);
        logger.LogInformation("Audios importados a la base de datos: {Importadas} de {Pendientes} pendientes.", importadas, pendientes.Count);
        return importadas;
    }
}
