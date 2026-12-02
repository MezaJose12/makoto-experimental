using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Makoto.Api.Models;

namespace Makoto.Api.Services.Audios;

/// <summary>Python o procesar.py no están en el servidor (p. ej. «dotnet run» sin el entorno de Python).</summary>
public sealed class ProcesadorNoDisponibleException(string mensaje) : Exception(mensaje);

/// <summary>El audio no se pudo procesar; el mensaje se muestra tal cual al administrador.</summary>
public sealed class AudioInvalidoException(string mensaje) : Exception(mensaje);

/// <summary>
/// D-16: puente con tools/audio-pipeline/procesar.py (Praat vía Parselmouth + ffmpeg). Se usa Python y no
/// una librería de .NET para medir EXACTAMENTE igual que la certificación de T2-04: el F0 que se informa en la
/// tesis sale siempre del mismo algoritmo de Praat.
///
/// En Render, Dockerfile.render instala Python en /opt/audio-venv y copia el script a /app/audio-pipeline.
/// Un solo proceso a la vez: el plan gratuito tiene 512 MB y cada análisis usa ~100 MB.
/// </summary>
public sealed class ProcesadorAudio(IConfiguration config, IHostEnvironment env, ILogger<ProcesadorAudio> log)
{
    private static readonly SemaphoreSlim Turno = new(1, 1);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public string Python => config["Pipeline:Python"] is { Length: > 0 } p ? p : "python3";

    /// <summary>Ruta de procesar.py: Pipeline:Script, o la del repositorio al ejecutar en desarrollo.</summary>
    public string Script
    {
        get
        {
            var configurado = config["Pipeline:Script"];
            if (!string.IsNullOrWhiteSpace(configurado))
                return Path.IsPathRooted(configurado) ? configurado : Path.GetFullPath(Path.Combine(env.ContentRootPath, configurado));
            return Path.GetFullPath(Path.Combine(env.ContentRootPath, "..", "..", "tools", "audio-pipeline", "procesar.py"));
        }
    }

    public bool Disponible => File.Exists(Script);

    public sealed record Medicion(decimal F0MedioHz, decimal F0DesviacionHz, decimal F0MinimoHz, decimal F0MaximoHz,
                                  decimal DuracionS, decimal IntensidadDb);

    public sealed record Resultado(bool Ok, string? Error, Medicion? Original, Medicion? Final, bool Psola,
                                   decimal? PicoNormalizado, string? Sha256, long? Bytes,
                                   IReadOnlyList<string>? Observaciones, JsonElement? AjusteF0, JsonElement? Herramientas);

    /// <summary>Mide una pista sin modificarla (A4: análisis antes de certificar).</summary>
    public async Task<Medicion> AnalizarAsync(string entrada, GeneroVocal genero, CancellationToken ct)
    {
        var r = await EjecutarAsync(["analizar", "--entrada", entrada, "--genero", genero.ToString()], ct);
        return r.Original!;
    }

    /// <summary>
    /// Certifica una pista: PSOLA opcional hasta <paramref name="f0Objetivo"/>, intensidad, MP3 y medición del MP3.
    /// </summary>
    public async Task<Resultado> CertificarAsync(string entrada, string salida, GeneroVocal genero, decimal? f0Objetivo,
                                                 ParametrosPipeline p, CancellationToken ct)
    {
        string F(decimal x) => x.ToString(CultureInfo.InvariantCulture);
        List<string> args = ["certificar", "--entrada", entrada, "--salida", salida, "--genero", genero.ToString(),
            "--intensidad", F(p.IntensidadDb), "--kbps", p.Mp3Kbps.ToString(CultureInfo.InvariantCulture),
            "--precision", F(p.PrecisionHz), "--intentos", Math.Clamp(p.MaxIntentos, 1, 10).ToString(CultureInfo.InvariantCulture)];
        if (f0Objetivo is { } f0)
            args.AddRange(["--f0-objetivo", F(f0)]);
        return await EjecutarAsync(args, ct);
    }

    private async Task<Resultado> EjecutarAsync(IReadOnlyList<string> argumentos, CancellationToken ct)
    {
        if (!Disponible)
            throw new ProcesadorNoDisponibleException("El procesador de audio no está instalado en el servidor (procesar.py).");

        var inicio = new ProcessStartInfo(Python)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        inicio.ArgumentList.Add(Script);
        foreach (var a in argumentos) inicio.ArgumentList.Add(a);   // sin shell: nada se interpreta

        using var limite = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limite.CancelAfter(TimeSpan.FromSeconds(config.GetValue("Pipeline:TiempoMaximoSegundos", 180)));

        await Turno.WaitAsync(limite.Token);
        try
        {
            using var proceso = new Process { StartInfo = inicio };
            try { proceso.Start(); }
            catch (Win32Exception e)
            {
                log.LogError(e, "No se pudo iniciar {Python}.", Python);
                throw new ProcesadorNoDisponibleException("Python no está instalado en el servidor.");
            }

            var salida = proceso.StandardOutput.ReadToEndAsync(limite.Token);
            var errores = proceso.StandardError.ReadToEndAsync(limite.Token);
            try { await proceso.WaitForExitAsync(limite.Token); }
            catch (OperationCanceledException)
            {
                proceso.Kill(entireProcessTree: true);
                if (ct.IsCancellationRequested) throw;
                throw new AudioInvalidoException("El procesamiento tardó demasiado. Pruebe con un audio más corto.");
            }

            var stderr = await errores;
            if (!string.IsNullOrWhiteSpace(stderr))
                log.LogWarning("procesar.py ({Codigo}): {Stderr}", proceso.ExitCode, stderr.Trim());

            var linea = (await salida).Split('\n', StringSplitOptions.RemoveEmptyEntries).LastOrDefault();
            Resultado? r = null;
            try { r = linea is null ? null : JsonSerializer.Deserialize<Resultado>(linea, Json); }
            catch (JsonException e) { log.LogError(e, "Respuesta inválida de procesar.py: {Linea}", linea); }

            if (r is null)
                throw new AudioInvalidoException("Error interno al procesar el audio.");
            if (!r.Ok)
                throw new AudioInvalidoException(r.Error ?? "No se pudo procesar el audio.");
            return r;
        }
        finally
        {
            Turno.Release();
        }
    }
}
