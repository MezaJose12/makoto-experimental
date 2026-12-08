using System.Text;
using Makoto.Api.Data.Configurations;
using Makoto.Api.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Makoto.Api.Data;

/// <summary>
/// Contexto de EF Core: la única puerta entre el back-end y PostgreSQL.
/// Tablas y columnas en snake_case para poder consultarlas en SQL sin comillas.
/// T2-20: hereda de IdentityDbContext (usuarios y roles del panel con ASP.NET Core Identity).
/// </summary>
public class MakotoDbContext(DbContextOptions<MakotoDbContext> options) : IdentityDbContext<UsuarioAdmin>(options)
{
    public DbSet<CondicionVocal> Condiciones => Set<CondicionVocal>();
    public DbSet<SesionExperimental> Sesiones => Set<SesionExperimental>();
    public DbSet<DatosParticipante> DatosParticipantes => Set<DatosParticipante>();
    public DbSet<EventoTelemetria> Eventos => Set<EventoTelemetria>();
    public DbSet<Evaluacion> Evaluaciones => Set<Evaluacion>();
    public DbSet<InstrumentoItem> InstrumentoItems => Set<InstrumentoItem>();
    public DbSet<RespuestaItem> Respuestas => Set<RespuestaItem>();
    // T2-20: los usuarios del panel están en Users/Roles de Identity (antes «administradores»)
    public DbSet<AccesoAdmin> Accesos => Set<AccesoAdmin>();
    // D-15: ajustes editables desde el panel (URL de Voice Studio)
    public DbSet<Ajuste> Ajustes => Set<Ajuste>();
    // D-16: MP3 certificados de cada voz (el disco de Render no persiste entre despliegues)
    public DbSet<AudioVoz> AudiosVoz => Set<AudioVoz>();
    // D-25: agente conversacional de apoyo emocional (después del estudio)
    public DbSet<ConversacionAgente> Conversaciones => Set<ConversacionAgente>();
    public DbSet<MensajeAgente> MensajesAgente => Set<MensajeAgente>();

    protected override void ConfigureConventions(ModelConfigurationBuilder b)
    {
        // Enums guardados como texto legible (p. ej. 'Completada'), no como números
        b.Properties<GeneroVocal>().HaveConversion<string>().HaveMaxLength(20);
        b.Properties<NivelFrecuencia>().HaveConversion<string>().HaveMaxLength(20);
        b.Properties<EstadoSesion>().HaveConversion<string>().HaveMaxLength(20);
        b.Properties<TipoEvento>().HaveConversion<string>().HaveMaxLength(20);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);           // T2-20: tablas de Identity
        IdentityConfiguration.Aplicar(modelBuilder);  // T2-20: con nombres identity_* en snake_case
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(MakotoDbContext).Assembly);

        foreach (var entidad in modelBuilder.Model.GetEntityTypes())
            foreach (var propiedad in entidad.GetProperties())
                propiedad.SetColumnName(ASnakeCase(propiedad.Name));
    }

    /// <summary>CondicionVocalId → condicion_vocal_id</summary>
    public static string ASnakeCase(string nombre)
    {
        var sb = new StringBuilder(nombre.Length + 8);
        for (var i = 0; i < nombre.Length; i++)
        {
            var c = nombre[i];
            if (char.IsUpper(c) && i > 0 && (char.IsLower(nombre[i - 1]) || char.IsDigit(nombre[i - 1]) ||
                (i + 1 < nombre.Length && char.IsLower(nombre[i + 1]))))
                sb.Append('_');
            sb.Append(char.ToLowerInvariant(c));
        }
        return sb.ToString();
    }
}
