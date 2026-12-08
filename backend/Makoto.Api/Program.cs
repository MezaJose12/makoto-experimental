using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Makoto.Api.Data;
using Makoto.Api.Health;
using Makoto.Api.Models;
using Makoto.Api.Security;
using Makoto.Api.Services;
using Makoto.Api.Services.Audios;
using Makoto.Api.Services.VoiceStudio;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// ── Puerto ───────────────────────────────────────────────────────────────
// Docker usa 8080 (ASPNETCORE_HTTP_PORTS). Si la plataforma define PORT (Render), se respeta.
var port = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrWhiteSpace(port))
    builder.WebHost.UseUrls($"http://0.0.0.0:{port}");

// ── Base de datos ────────────────────────────────────────────────────────
// DATABASE_URL (Neon) tiene prioridad; si no existe, ConnectionStrings:Default (Docker Compose).
var connectionString = ConnectionStringResolver.Resolve(
    Environment.GetEnvironmentVariable("DATABASE_URL"),
    builder.Configuration.GetConnectionString("Default"));

builder.Services.AddDbContext<MakotoDbContext>(options =>
    options.UseNpgsql(connectionString, npgsql =>
        npgsql.EnableRetryOnFailure(maxRetryCount: 5, maxRetryDelay: TimeSpan.FromSeconds(10), errorCodesToAdd: null)));

// ── Audios ───────────────────────────────────────────────────────────────
var rutaAudios = builder.Configuration["Audios:Ruta"] ?? "datos/audios";
if (!Path.IsPathRooted(rutaAudios))
    rutaAudios = Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, rutaAudios));
builder.Services.AddSingleton(new AudiosOptions(rutaAudios));

// T2-05: Asignador de condiciones (balanceo 2×3 con candado de PostgreSQL), uno por solicitud
builder.Services.AddScoped<AsignadorCondiciones>();
// D-22: códigos del estudio y de prueba y meta, editables desde el panel (en memoria; se cargan al arrancar)
builder.Services.AddSingleton<AjustesEstudio>();

// D-16: voces dinámicas (pantallas A2–A4). Los MP3 viven en Neon y se guardan en memoria por su huella;
// las pistas subidas se miden y certifican con tools/audio-pipeline/procesar.py (Python + Praat).
builder.Services.AddMemoryCache();
builder.Services.AddScoped<AlmacenAudios>();
builder.Services.AddSingleton<ProcesadorAudio>();

// T2-20: JWT del administrador (clave en Jwt:Clave, ≥ 32 caracteres; Render la genera)
builder.Services.AddSingleton(TokenAdmin.DesdeConfiguracion(builder.Configuration));

// T2-20: ASP.NET Core Identity (solo núcleo, sin páginas Razor ni cookies): usuarios y roles del panel,
// hash PBKDF2-HMAC-SHA512, bloqueo tras 5 fallos y sello de seguridad para revocar sesiones.
// La PWA sigue usando su propia pantalla A0 y el JWT; no hay registro público de cuentas.
builder.Services.AddIdentityCore<UsuarioAdmin>(o =>
    {
        o.User.AllowedUserNameCharacters = "abcdefghijklmnopqrstuvwxyz0123456789._-";
        o.User.RequireUniqueEmail = false;
        o.Password.RequiredLength = 12;              // largo antes que símbolos (NIST 800-63B)
        o.Password.RequireDigit = false;
        o.Password.RequireLowercase = false;
        o.Password.RequireUppercase = false;
        o.Password.RequireNonAlphanumeric = false;
        o.Lockout.AllowedForNewUsers = true;
        o.Lockout.MaxFailedAccessAttempts = builder.Configuration.GetValue("Seguridad:LoginIntentosMaximos", 5);
        o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromSeconds(builder.Configuration.GetValue("Seguridad:LoginBloqueoSegundos", 60));
    })
    .AddRoles<IdentityRole>()
    .AddErrorDescriber<IdentityErroresEs>()
    .AddEntityFrameworkStores<MakotoDbContext>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<RegistroAccesos>();

// D-15: Voice Studio (Modulo_Extraccion en Colab o en una PC). Makoto le reenvía las solicitudes del panel
// con VoiceStudio:ApiKey; la URL del túnel se guarda desde el panel (tabla «ajustes»).
// 10 min de tiempo máximo: subir un video de 100 MB por el túnel puede tardar.
builder.Services.AddScoped<VoiceStudioConexion>();
builder.Services.AddHttpClient(VoiceStudioConexion.NombreCliente, c => c.Timeout = TimeSpan.FromMinutes(10));
// D-19: voces con IA desde el panel. Claves solo en Render (ElevenLabs__ApiKey, GoogleAI__ApiKey).
builder.Services.AddHttpClient(Makoto.Api.Services.VocesIA.ElevenLabsProveedor.NombreCliente, c =>
{
    c.BaseAddress = new Uri("https://api.elevenlabs.io/");
    c.Timeout = TimeSpan.FromMinutes(2);
});
builder.Services.AddHttpClient(Makoto.Api.Services.VocesIA.GeminiProveedor.NombreCliente, c =>
{
    c.BaseAddress = new Uri("https://generativelanguage.googleapis.com/");
    c.Timeout = TimeSpan.FromMinutes(2);
});
builder.Services.AddSingleton<Makoto.Api.Services.VocesIA.IProveedorVoz, Makoto.Api.Services.VocesIA.ElevenLabsProveedor>();
builder.Services.AddSingleton<Makoto.Api.Services.VocesIA.IProveedorVoz, Makoto.Api.Services.VocesIA.GeminiProveedor>();
// D-25: agente conversacional de apoyo emocional (Gemini para el texto, ElevenLabs Scribe para la voz del participante)
builder.Services.AddSingleton<Makoto.Api.Services.Agente.AjustesAgente>();
builder.Services.AddSingleton<Makoto.Api.Services.Agente.IModeloConversacion, Makoto.Api.Services.Agente.GeminiConversacion>();
builder.Services.AddSingleton<Makoto.Api.Services.Agente.ITranscriptor, Makoto.Api.Services.Agente.ElevenLabsTranscriptor>();
builder.Services.AddScoped<Makoto.Api.Services.Agente.AgenteApoyo>();

// ── CORS: solo los orígenes configurados (la PWA) ────────────────────────
var origenes = builder.Configuration.GetSection("Cors:Origenes").Get<string[]>() ?? [];
builder.Services.AddCors(o => o.AddPolicy("FrontendPwa", p =>
    p.WithOrigins(origenes).WithMethods("GET", "POST", "PUT", "DELETE").AllowAnyHeader()));   // D-15: PUT/DELETE del panel de voces

// ── Salud ────────────────────────────────────────────────────────────────
builder.Services.AddHealthChecks()
    .AddCheck<DatabaseHealthCheck>("postgresql", tags: ["ready"], timeout: TimeSpan.FromSeconds(15))
    .AddCheck<AudiosHealthCheck>("audios", tags: ["ready"]);

// T2-18: en Render la clave del panel queda expuesta a internet. Se limitan las solicitudes al panel
// por IP (por defecto 30 por minuto) para que nadie pueda probar claves por fuerza bruta.
// Solo el panel: los estudiantes de un laboratorio comparten IP y no deben bloquearse entre sí.
var adminPorMinuto = builder.Configuration.GetValue("Seguridad:AdminSolicitudesPorMinuto", 30);
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy("admin", http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "sin-ip",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = adminPorMinuto,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        }));
    // T2-20: login: 10 intentos por minuto y por IP (además del bloqueo de la cuenta tras 5 fallos)
    o.AddPolicy("login", http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "sin-ip",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = builder.Configuration.GetValue("Seguridad:LoginSolicitudesPorMinuto", 10),
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        }));
    // D-15: el panel de voces consulta el avance cada 2 s (30/min no alcanza). La clave sigue siendo obligatoria.
    o.AddPolicy("voice-studio", http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "sin-ip",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = builder.Configuration.GetValue("Seguridad:VoiceStudioSolicitudesPorMinuto", 120),
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        }));
    // D-25: el agente se limita POR SESIÓN (el laboratorio comparte IP): 12 mensajes por minuto bastan para conversar
    o.AddPolicy("agente", http => RateLimitPartition.GetFixedWindowLimiter(
        "agente:" + (http.Request.RouteValues["id"]?.ToString() ?? http.Connection.RemoteIpAddress?.ToString() ?? "sin-ip"),
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = builder.Configuration.GetValue("Seguridad:AgenteSolicitudesPorMinuto", 12),
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        }));
});

// T2-35: los errores salen como application/problem+json aunque el controlador declare [Produces("application/json")]
builder.Services.AddControllers(o => o.Filters.Add(new Makoto.Api.Controllers.TipoProblemDetailsFilter()))
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();   // errores en formato estándar, sin detalles internos

var app = builder.Build();

// ── Migraciones y certificación de audios (local, Docker y Neon) ──
if (app.Configuration.GetValue("Database:AplicarMigraciones", true))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<MakotoDbContext>();
    await db.Database.MigrateAsync();
    await SincronizadorCertificacion.SincronizarAsync(db, rutaAudios, app.Logger);
    // T2-20: crea (o restablece) la cuenta del panel con Admin:ContrasenaInicial
    await SembradorAdministrador.SembrarAsync(scope.ServiceProvider, app.Configuration, app.Logger);
    // D-22: ajustes del estudio guardados desde el panel (si no hay, valen los de Render)
    await app.Services.GetRequiredService<AjustesEstudio>().CargarAsync(db);
    // D-25: ajustes del agente guardados desde el panel
    await app.Services.GetRequiredService<Makoto.Api.Services.Agente.AjustesAgente>().CargarAsync(db);
}

if (app.Environment.IsDevelopment())
    app.MapOpenApi();                    // /openapi/v1.json solo en desarrollo
else
{
    app.UseExceptionHandler();
    // T2-18: el navegador recordará usar solo HTTPS con este dominio (Render ya redirige HTTP → HTTPS)
    app.UseHsts();

    // T2-18: avisos en el log de Render si la configuración deja el estudio abierto
    if (string.IsNullOrEmpty(app.Services.GetRequiredService<AjustesEstudio>().CodigoAcceso))
        app.Logger.LogWarning("Estudio:CodigoAcceso está vacío: cualquiera que tenga la URL puede crear sesiones y llenar las cuotas.");
    // T2-20: sin Jwt:Clave nadie puede iniciar sesión en el panel
    if (!app.Services.GetRequiredService<TokenAdmin>().Configurado)
        app.Logger.LogWarning("Jwt:Clave falta o tiene menos de 32 caracteres: el login del panel no funcionará.");
}

// T2-18: cabeceras de seguridad en todas las respuestas (API y PWA).
// CSP: solo se cargan scripts, audios y llamadas del propio dominio; la página no se puede incrustar.
// D-15: media-src admite blob: para escuchar en el panel las voces de Voice Studio (se descargan con la clave).
app.Use(async (context, next) =>
{
    var h = context.Response.Headers;
    h["X-Content-Type-Options"] = "nosniff";
    h["X-Frame-Options"] = "DENY";
    h["Referrer-Policy"] = "no-referrer";
    // D-25: el micrófono se permite solo al propio dominio (mensajes hablados al agente)
    h["Permissions-Policy"] = "camera=(), microphone=(self), geolocation=()";
    h["Content-Security-Policy"] =
        "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; " +
        "media-src 'self' blob:; connect-src 'self'; frame-ancestors 'none'; base-uri 'self'; form-action 'self'";
    await next();
});

// T2-18: la PWA compilada viaja en wwwroot (Dockerfile.render) y se sirve desde el mismo origen.
// index.html y el service worker no se guardan en caché (así cada despliegue llega de inmediato);
// los archivos de /assets llevan huella en el nombre y pueden guardarse un año.
var opcionesPwa = new StaticFileOptions
{
    OnPrepareResponse = ctx =>
    {
        var nombre = ctx.File.Name;
        if (nombre is "index.html" or "sw.js" or "registerSW.js" or "manifest.webmanifest")
            ctx.Context.Response.Headers.CacheControl = "no-cache";
        else if (ctx.Context.Request.Path.StartsWithSegments("/assets"))
            ctx.Context.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
    }
};
app.UseDefaultFiles();
app.UseStaticFiles(opcionesPwa);

app.UseCors("FrontendPwa");
app.UseRateLimiter();   // T2-18: aplica la política "admin" al AdminController
app.UseAuthorization();
app.MapControllers();

// T2-18: rutas de la PWA (/test, /admin…) devuelven index.html para que React Router las resuelva.
// Una ruta /api inexistente sigue respondiendo 404 (no la página de la PWA).
// Solo si la imagen trae la PWA: en Docker Compose y en las pruebas no hay wwwroot.
if (File.Exists(Path.Combine(app.Environment.WebRootPath ?? "", "index.html")))
{
    app.MapFallback("/api/{**resto}", () => Results.NotFound());
    app.MapFallbackToFile("index.html", opcionesPwa);
}

// /health: el proceso está vivo. No toca la base de datos (Render lo usa como health check
// y así Neon puede apagarse por inactividad).
app.MapHealthChecks("/health", new HealthCheckOptions { Predicate = _ => false });

// /health/ready: diagnóstico de PostgreSQL y audios. Solo estados, nunca mensajes internos.
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready"),
    ResponseWriter = async (context, report) =>
    {
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsync(JsonSerializer.Serialize(new
        {
            estado = report.Status.ToString(),
            componentes = report.Entries.ToDictionary(e => e.Key, e => e.Value.Status.ToString())
        }));
    }
});

app.Run();

// Permite que las pruebas de integración creen la aplicación (WebApplicationFactory).
public partial class Program;
