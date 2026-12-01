using Makoto.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Makoto.Api.Data.Configurations;

public class EvaluacionConfiguration : IEntityTypeConfiguration<Evaluacion>
{
    public void Configure(EntityTypeBuilder<Evaluacion> b)
    {
        b.ToTable("evaluaciones", t =>
        {
            t.HasCheckConstraint("ck_evaluaciones_naturalidad", "naturalidad BETWEEN 1 AND 7");
            // T2-08: tono percibido en escala 1–7 y pista válida
            t.HasCheckConstraint("ck_evaluaciones_tono", "tono BETWEEN 1 AND 7");
            t.HasCheckConstraint("ck_evaluaciones_pista", "pista >= 1");
        });
        b.HasKey(e => e.Id);
        b.Property(e => e.GeneroPercibido).HasMaxLength(20).IsRequired();
        b.Property(e => e.Comentario).HasMaxLength(1000);

        // T2-08: 1:N — una evaluación por voz. Una misma pista no se puede evaluar dos veces (índice único).
        b.HasOne(e => e.Sesion)
         .WithMany(s => s.Evaluaciones)
         .HasForeignKey(e => e.SesionId)
         .OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(e => new { e.SesionId, e.Pista }).IsUnique();

        // T2-08: la voz evaluada, para analizar por condición sin reconstruir el orden de cada sesión
        b.HasOne<CondicionVocal>()
         .WithMany()
         .HasForeignKey(e => e.CondicionVocalId)
         .OnDelete(DeleteBehavior.Restrict);
    }
}
