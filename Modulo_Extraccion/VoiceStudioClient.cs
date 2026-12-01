using System.Net.Http.Json;
using System.Text.Json;

// D-15: cliente de referencia. En el paso de integración (pantalla A5) se copia a
// backend/Makoto.Api/Services/ y se registra en Program.cs. Aquí documenta el contrato.
namespace Makoto.Api.Services;

public record VoiceDto(string Id, string Name, double Duration,
    // D-15: trazabilidad de la muestra
    string? Origin, string? SourceFile, string? SourceSha256, bool? Isolated, string? SampleSha256, string? Created,
    SegmentDto? Segment = null);

/// Equipo (01/12): tramo del archivo original usado como muestra.
public record SegmentDto(double Start, double Duration);

/// D-15: metadatos de una pista generada (GET api/audio/{job}/meta).
public record SpeechMetaDto(string JobId, string Engine, string Model, string VoiceId, string? VoiceName,
    string? VoiceOrigin, string? SampleSha256, string Text, string TextSha256, string Language, int Seed,
    double Speed, int Chunks, int SampleRate, string Device, double Duration, string AudioSha256, string Created);
public record JobStarted(string JobId, string? VoiceId);
public record JobDto(string Id, string Status, JsonElement? Result, string? Error);

/// Cliente tipado para la API de Voice Studio.
/// Registro en Program.cs:
///   builder.Services.AddHttpClient<VoiceStudioClient>(c =>
///   {
///       c.BaseAddress = new Uri(builder.Configuration["VoiceStudio:Url"]!);   // p. ej. http://localhost:8000/
///       c.Timeout = TimeSpan.FromMinutes(10);
///       c.DefaultRequestHeaders.Add("X-API-Key", builder.Configuration["VoiceStudio:Key"]);
///   });
/// Tu React llama a tus controladores de ASP.NET y estos usan este cliente,
/// así la API key nunca llega al navegador.
public class VoiceStudioClient(HttpClient http)
{
    static readonly JsonSerializerOptions J = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true
    };

    public Task<List<VoiceDto>?> GetVoicesAsync(CancellationToken ct = default) =>
        http.GetFromJsonAsync<List<VoiceDto>>("api/voices", J, ct);

    /// consent debe reflejar la confirmación real del usuario final.
    public async Task<JobStarted> CreateVoiceAsync(Stream file, string fileName, string name,
        bool consent, bool isolate = true, string origin = "",
        // Equipo (01/12): tramo de la muestra en segundos (la API lo acota a 5–90 s)
        double start = 0, double duration = 90, CancellationToken ct = default)
    {
        using var form = new MultipartFormDataContent
        {
            { new StreamContent(file), "file", fileName },
            { new StringContent(name), "name" },
            { new StringContent(consent.ToString().ToLowerInvariant()), "consent" },
            { new StringContent(isolate.ToString().ToLowerInvariant()), "isolate" },
            // D-15: de dónde sale la muestra (se guarda en meta.json)
            { new StringContent(origin), "origin" },
            { new StringContent(start.ToString(System.Globalization.CultureInfo.InvariantCulture)), "start" },
            { new StringContent(duration.ToString(System.Globalization.CultureInfo.InvariantCulture)), "duration" }
        };
        var r = await http.PostAsync("api/voices", form, ct);
        r.EnsureSuccessStatusCode();
        return (await r.Content.ReadFromJsonAsync<JobStarted>(J, ct))!;
    }

    /// D-15: seed fija = audio reproducible; speed iguala la duración con las demás voces.
    public async Task<JobStarted> SpeakAsync(string voiceId, string text, string language = "es",
        int seed = 42, double speed = 1.0, CancellationToken ct = default)
    {
        var r = await http.PostAsJsonAsync("api/speech", new { voice_id = voiceId, text, language, seed, speed }, ct);
        r.EnsureSuccessStatusCode();
        return (await r.Content.ReadFromJsonAsync<JobStarted>(J, ct))!;
    }

    public Task<JobDto?> GetJobAsync(string jobId, CancellationToken ct = default) =>
        http.GetFromJsonAsync<JobDto>($"api/jobs/{jobId}", J, ct);

    public Task<Stream> GetAudioAsync(string jobId, CancellationToken ct = default) =>
        http.GetStreamAsync($"api/audio/{jobId}", ct);

    // D-15: metadatos de la pista (semilla, velocidad, origen de la voz, versiones y SHA-256)
    public Task<SpeechMetaDto?> GetAudioMetaAsync(string jobId, CancellationToken ct = default) =>
        http.GetFromJsonAsync<SpeechMetaDto>($"api/audio/{jobId}/meta", J, ct);

    public Task DeleteVoiceAsync(string voiceId, CancellationToken ct = default) =>
        http.DeleteAsync($"api/voices/{voiceId}", ct);
}
