using System.Net.Http.Json;
using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Makoto.Tests;

/// <summary>
/// Levanta la API en memoria, en modo Production, con una base de datos inexistente.
/// Comprueba lo que REV-TEC 01 exige sin necesitar PostgreSQL.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    public const string OrigenPermitido = "http://localhost:5173";

    public ApiFactory()
    {
        Environment.SetEnvironmentVariable("DATABASE_URL", null);
        Environment.SetEnvironmentVariable("ConnectionStrings__Default",
            "Host=127.0.0.1;Port=1;Database=inexistente;Username=x;Password=x");
        Environment.SetEnvironmentVariable("Cors__Origenes__0", OrigenPermitido);
        Environment.SetEnvironmentVariable("Database__AplicarMigraciones", "false");
        // T2-20: el panel usa JWT; las pruebas firman sus tokens con esta misma clave
        Environment.SetEnvironmentVariable("Jwt__Clave", ClaveJwt);
        // T2-20 (Identity): sin base de datos no se puede comparar el sello de seguridad del token
        Environment.SetEnvironmentVariable("Seguridad__VerificarSelloSesion", "false");
        // T2-05: con un código de estudio configurado, iniciar sesión sin él debe rechazarse
        Environment.SetEnvironmentVariable("Estudio__CodigoAcceso", CodigoEstudio);
    }

    public const string CodigoEstudio = "codigo-de-prueba";

    public const string ClaveJwt = "clave-jwt-de-prueba-con-mas-de-32-caracteres";

    /// <summary>T2-20: token válido de administrador (firmado con la clave de las pruebas).</summary>
    public static string TokenAdmin(string rol = "Admin") =>
        new Makoto.Api.Security.TokenAdmin(ClaveJwt, TimeSpan.FromMinutes(5)).Emitir("1", "admin", rol, "sello").Token;

    protected override void ConfigureWebHost(IWebHostBuilder builder) => builder.UseEnvironment("Production");
}

public class ApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Health_Responde200_SinTocarLaBaseDeDatos()
    {
        var response = await factory.CreateClient().GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    // T2-18: cabeceras de seguridad en producción (Render)
    [Fact]
    public async Task Produccion_EnviaCabecerasDeSeguridad()
    {
        var response = await factory.CreateClient().GetAsync("/health");

        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
        Assert.Contains("frame-ancestors 'none'", response.Headers.GetValues("Content-Security-Policy").Single());
    }

    [Fact]
    public async Task OpenApi_NoSeExpone_EnProduccion()
    {
        var response = await factory.CreateClient().GetAsync("/openapi/v1.json");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Cors_PermiteLaPwa_YRechazaOtrosOrigenes()
    {
        var client = factory.CreateClient();

        var permitida = new HttpRequestMessage(HttpMethod.Get, "/health");
        permitida.Headers.Add("Origin", ApiFactory.OrigenPermitido);
        var ok = await client.SendAsync(permitida);

        var ajena = new HttpRequestMessage(HttpMethod.Get, "/health");
        ajena.Headers.Add("Origin", "https://sitio-ajeno.example");
        var rechazada = await client.SendAsync(ajena);

        Assert.Equal(ApiFactory.OrigenPermitido,
            ok.Headers.GetValues("Access-Control-Allow-Origin").Single());
        Assert.False(rechazada.Headers.Contains("Access-Control-Allow-Origin"));
    }

    // T2-20: sin token, con un token falso o con la antigua clave temporal, el panel responde 401
    [Theory]
    [InlineData(null)]
    [InlineData("Bearer abc.def.ghi")]
    [InlineData("Bearer eyJhbGciOiJub25lIn0.eyJyb2xlIjoiQWRtaW4ifQ.")]
    [InlineData("X-Admin-Key")]
    public async Task Admin_SinTokenValido_Responde401(string? autorizacion)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/admin/cuotas");
        if (autorizacion == "X-Admin-Key") request.Headers.Add("X-Admin-Key", "clave-de-prueba");
        else if (autorizacion is not null) request.Headers.TryAddWithoutValidation("Authorization", autorizacion);

        var response = await factory.CreateClient().SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("Bearer", response.Headers.WwwAuthenticate.Single().Scheme);
    }

    // T2-20: el login valida los datos antes de consultar la base
    [Fact]
    public async Task Login_SinDatos_Responde400()
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/api/auth/login", new { usuario = "", contrasena = "" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task SesionAdmin_ConTokenValido_DevuelveElUsuario()
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/auth/sesion");
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", ApiFactory.TokenAdmin());

        var response = await factory.CreateClient().SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("\"usuario\":\"admin\"", await response.Content.ReadAsStringAsync());
    }

    // T2-08: ya no quedan endpoints 501. Los errores de validación también salen como ProblemDetails.
    [Fact]
    public async Task ErroresDeValidacion_SalenComoProblemDetails()
    {
        var response = await factory.CreateClient().PostAsync($"/api/sesiones/{Guid.NewGuid()}/finalizar",
            new StringContent("""{"ranking":[],"edad":15,"genero":"x","experienciaVoz":9}""",
                System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    // T2-08: el cuestionario de una voz se valida antes de tocar la base de datos
    [Theory]
    [InlineData("""{"generoPercibido":"Robot","tono":4,"naturalidad":4,"escuchaCompleta":true,"respuestas":[{"itemId":1,"valor":50}]}""")]
    [InlineData("""{"generoPercibido":"Femenina","tono":9,"naturalidad":4,"escuchaCompleta":true,"respuestas":[{"itemId":1,"valor":50}]}""")]
    [InlineData("""{"generoPercibido":"Femenina","tono":4,"naturalidad":0,"escuchaCompleta":true,"respuestas":[{"itemId":1,"valor":50}]}""")]
    [InlineData("""{"generoPercibido":"Femenina","tono":4,"naturalidad":4,"respuestas":[{"itemId":1,"valor":50}]}""")]
    [InlineData("""{"generoPercibido":"Femenina","tono":4,"naturalidad":4,"escuchaCompleta":true,"respuestas":[]}""")]
    public async Task EvaluacionDeVoz_ConDatosInvalidos_Responde400(string cuerpo)
    {
        var response = await factory.CreateClient().PostAsync($"/api/sesiones/{Guid.NewGuid()}/pistas/1/evaluacion",
            new StringContent(cuerpo, System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // D-17: el cierre solo lleva el ranking, la pregunta abierta y las observaciones
    [Theory]
    [InlineData("""{"ranking":[]}""")]
    [InlineData("""{"preguntaAbierta":"x"}""")]
    public async Task Finalizar_ConDatosInvalidos_Responde400(string cuerpo)
    {
        var response = await factory.CreateClient().PostAsync($"/api/sesiones/{Guid.NewGuid()}/finalizar",
            new StringContent(cuerpo, System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // D-17: el perfil anónimo del inicio rechaza menores de 18 y valores fuera de escala antes de tocar la base
    [Theory]
    [InlineData("""{"edad":17,"sexo":"Femenino","experienciaVoz":3,"pss":[{"itemId":18,"valor":1}]}""")]
    [InlineData("""{"edad":20,"sexo":"Otro","experienciaVoz":3,"pss":[{"itemId":18,"valor":1}]}""")]
    [InlineData("""{"edad":20,"sexo":"Masculino","experienciaVoz":6,"pss":[{"itemId":18,"valor":1}]}""")]
    [InlineData("""{"edad":20,"sexo":"Masculino","semestre":13,"experienciaVoz":3,"pss":[{"itemId":18,"valor":1}]}""")]
    [InlineData("""{"edad":20,"sexo":"Masculino","experienciaVoz":3,"pss":[]}""")]
    public async Task Perfil_ConDatosInvalidos_Responde400(string cuerpo)
    {
        var response = await factory.CreateClient().PostAsync($"/api/sesiones/{Guid.NewGuid()}/perfil",
            new StringContent(cuerpo, System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Validacion_RechazaDatosInvalidos_Con400()
    {
        var response = await factory.CreateClient().PostAsync("/api/sesiones",
            new StringContent("""{"consentimientoVersion":""}""", System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // T2-05: sin consentimiento no se crea la sesión (se valida antes de tocar la base de datos)
    [Fact]
    public async Task Iniciar_SinConsentimiento_Responde400()
    {
        var response = await factory.CreateClient().PostAsync("/api/sesiones", new StringContent(
            $$"""{"consentimientoAceptado":false,"consentimientoVersion":"v1","codigoAcceso":"{{ApiFactory.CodigoEstudio}}"}""",
            System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // T2-05: con código de estudio configurado, un código incorrecto o ausente responde 403
    [Theory]
    [InlineData(null)]
    [InlineData("otro-codigo")]
    public async Task Iniciar_SinCodigoDelEstudio_Responde403(string? codigo)
    {
        var cuerpo = codigo is null
            ? """{"consentimientoAceptado":true,"consentimientoVersion":"v1"}"""
            : $$"""{"consentimientoAceptado":true,"consentimientoVersion":"v1","codigoAcceso":"{{codigo}}"}""";

        var response = await factory.CreateClient().PostAsync("/api/sesiones",
            new StringContent(cuerpo, System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    // T2-10: la telemetría valida los datos antes de tocar la base de datos
    [Theory]
    [InlineData("""{"tipo":"NoExiste"}""")]
    [InlineData("""{"tipo":"AudioStart","pista":0}""")]
    [InlineData("""{"tipo":"AudioPause","posicionSeg":-1}""")]
    [InlineData("""{"tipo":"AudioStart","latenciaMs":-5}""")]
    public async Task Eventos_ConDatosInvalidos_Responde400(string cuerpo)
    {
        var response = await factory.CreateClient().PostAsync($"/api/sesiones/{Guid.NewGuid()}/eventos",
            new StringContent(cuerpo, System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // T2-10: la telemetría del panel exige la clave del administrador
    [Fact]
    public async Task TelemetriaAdmin_SinClave_Responde401()
    {
        var response = await factory.CreateClient().GetAsync("/api/admin/telemetria");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // D-15: el puente con Voice Studio exige la clave del panel (la de Colab nunca sale del servidor)
    [Theory]
    [InlineData("GET", "/api/admin/voice-studio/estado")]
    [InlineData("GET", "/api/admin/voice-studio/voces")]
    [InlineData("DELETE", "/api/admin/voice-studio/voces/0123456789ab")]
    [InlineData("POST", "/api/admin/voice-studio/sintesis")]
    public async Task VoiceStudio_SinClave_Responde401(string metodo, string ruta)
    {
        var response = await factory.CreateClient().SendAsync(new HttpRequestMessage(new HttpMethod(metodo), ruta));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // D-15: en producción solo se acepta una URL https sin credenciales ni parámetros (se valida antes de guardar)
    [Theory]
    [InlineData("http://abc.trycloudflare.com")]
    [InlineData("https://usuario:clave@abc.trycloudflare.com")]
    [InlineData("https://abc.trycloudflare.com/?x=1")]
    [InlineData("no-es-una-url")]
    public async Task VoiceStudio_UrlNoValida_Responde400(string url)
    {
        var request = new HttpRequestMessage(HttpMethod.Put, "/api/admin/voice-studio/conexion")
        {
            Content = new StringContent($$"""{"url":"{{url}}"}""", System.Text.Encoding.UTF8, "application/json")
        };
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", ApiFactory.TokenAdmin());

        var response = await factory.CreateClient().SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // D-15: el panel escucha las voces como blob: (descargadas con la clave), la CSP debe permitirlo
    [Fact]
    public async Task Csp_PermiteAudioBlob()
    {
        var response = await factory.CreateClient().GetAsync("/health");

        Assert.Contains("media-src 'self' blob:", response.Headers.GetValues("Content-Security-Policy").Single());
    }

    // T2-20 (Identity): el rol Investigador es de solo lectura; Voice Studio y las cuentas son solo de Admin
    [Theory]
    [InlineData("GET", "/api/admin/voice-studio/estado")]
    [InlineData("GET", "/api/admin/usuarios")]
    [InlineData("GET", "/api/admin/accesos")]
    public async Task Investigador_EnRutasDeAdmin_Responde403(string metodo, string ruta)
    {
        var request = new HttpRequestMessage(new HttpMethod(metodo), ruta);
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", ApiFactory.TokenAdmin("Investigador"));

        var response = await factory.CreateClient().SendAsync(request);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task CrearUsuario_ConContrasenaCorta_Responde400()
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/admin/usuarios")
        {
            Content = JsonContent.Create(new { usuario = "tutor", contrasena = "corta", rol = "Investigador" })
        };
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", ApiFactory.TokenAdmin());

        var response = await factory.CreateClient().SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // T2-12: los datos del Dashboard y el CSV exigen sesión del panel
    [Theory]
    [InlineData("/api/admin/resumen")]
    [InlineData("/api/admin/balance")]
    [InlineData("/api/admin/exportar.csv")]
    public async Task DashboardYCsv_SinSesion_Responde401(string ruta)
    {
        var response = await factory.CreateClient().GetAsync(ruta);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // D-16: la pantalla A2 exige sesión; subir y cambiar el conjunto de voces es solo del rol Admin
    [Theory]
    [InlineData("/api/admin/voces")]
    [InlineData("/api/admin/voces/1/audio")]
    public async Task Voces_SinSesion_Responde401(string ruta)
    {
        var response = await factory.CreateClient().GetAsync(ruta);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Voces_Investigador_NoPuedeCambiarElConjunto()
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", ApiFactory.TokenAdmin("Investigador"));

        var cambiar = await client.PutAsJsonAsync("/api/admin/voces/conjunto", new { orden = new[] { 1 }, activas = new[] { 1 } });
        var eliminar = await client.DeleteAsync("/api/admin/voces/1");
        // D-16 fase 2: analizar una grabación (A4) también es solo de Admin
        var analizar = await client.PostAsync("/api/admin/voces/analizar", new MultipartFormDataContent());

        Assert.Equal(HttpStatusCode.Forbidden, cambiar.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, eliminar.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, analizar.StatusCode);
    }
}
