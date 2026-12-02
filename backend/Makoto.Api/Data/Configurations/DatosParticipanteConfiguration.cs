using Makoto.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Makoto.Api.Data.Configurations;

public class DatosParticipanteConfiguration : IEntityTypeConfiguration<DatosParticipante>
{
    public void Configure(EntityTypeBuilder<DatosParticipante> b)
    {
        b.ToTable("datos_participante", t =>
        {
            // T2-08: solo mayores de edad (consentimiento) y experiencia en escala 1–5
            t.HasCheckConstraint("ck_datos_participante_edad", "edad BETWEEN 18 AND 99");
            t.HasCheckConstraint("ck_datos_participante_experiencia", "experiencia_voz BETWEEN 1 AND 5");
            // D-17: perfil al inicio
            t.HasCheckConstraint("ck_datos_participante_semestre", "semestre IS NULL OR semestre BETWEEN 1 AND 12");
            t.HasCheckConstraint("ck_datos_participante_pss", "pss_total IS NULL OR pss_total BETWEEN 0 AND 16");
        });
        b.HasKey(d => d.SesionId);
        b.Property(d => d.Genero).HasMaxLength(30).IsRequired();
        b.Property(d => d.Observaciones).HasMaxLength(2000);
        b.Property(d => d.Carrera).HasMaxLength(80);
        b.Property(d => d.PreguntaAbierta).HasMaxLength(1000);

        b.HasOne(d => d.Sesion)
         .WithOne(s => s.DatosParticipante)
         .HasForeignKey<DatosParticipante>(d => d.SesionId)
         .OnDelete(DeleteBehavior.Cascade);
    }
}
