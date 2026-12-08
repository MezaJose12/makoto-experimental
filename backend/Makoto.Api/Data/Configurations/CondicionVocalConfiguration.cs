using Makoto.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Makoto.Api.Data.Configurations;

public class CondicionVocalConfiguration : IEntityTypeConfiguration<CondicionVocal>
{
    public void Configure(EntityTypeBuilder<CondicionVocal> b)
    {
        b.ToTable("condiciones_vocales");
        b.HasKey(c => c.Id);
        b.Property(c => c.Id).ValueGeneratedNever();
        b.Property(c => c.Codigo).HasMaxLength(20).IsRequired();
        b.HasIndex(c => c.Codigo).IsUnique();
        b.Property(c => c.F0ObjetivoHz).HasPrecision(5, 1);
        b.Property(c => c.F0MedidoHz).HasPrecision(5, 1);
        b.Property(c => c.DuracionSegundos).HasPrecision(5, 2);
        b.Property(c => c.Archivo).HasMaxLength(100).IsRequired();
        b.Property(c => c.Sha256).HasMaxLength(64);
        b.Property(c => c.VozTts).HasMaxLength(100);

        // D-16: voces dinámicas
        b.Property(c => c.Nombre).HasMaxLength(80);
        b.Property(c => c.Origen).HasMaxLength(20).IsRequired();
        // D-25: voz del agente conversacional
        b.Property(c => c.AgenteProveedor).HasMaxLength(20);
        b.Property(c => c.AgenteVozId).HasMaxLength(100);
        b.Property(c => c.AgenteVozNombre).HasMaxLength(100);
        b.Property(c => c.AgenteEnGrupo).HasDefaultValue(false);
        b.Property(c => c.IntensidadDb).HasPrecision(5, 2);
        b.Property(c => c.Observaciones).HasMaxLength(500);
        b.HasIndex(c => new { c.Activa, c.Orden });
        b.HasOne(c => c.Audio).WithOne()
         .HasForeignKey<AudioVoz>(a => a.CondicionVocalId)
         .OnDelete(DeleteBehavior.Cascade);

        // Semilla: las 6 celdas del diseño 2×3 (objetos anónimos: HasData no admite navegaciones).
        // D-16: activas y en su orden de siempre, para que el estudio siga igual tras la migración.
        b.HasData(CatalogoCondiciones.Celdas.Select(c => new
        {
            c.Id, c.Codigo, c.Genero, Nivel = (NivelFrecuencia?)c.Nivel, F0ObjetivoHz = (decimal?)c.F0ObjetivoHz, c.Archivo,
            Origen = OrigenVoz.Azure, Activa = true, Orden = c.Id
        }));
    }
}

// D-16: MP3 certificados en Neon (bytea)
public class AudioVozConfiguration : IEntityTypeConfiguration<AudioVoz>
{
    public void Configure(EntityTypeBuilder<AudioVoz> b)
    {
        b.ToTable("audios_voz");
        b.HasKey(a => a.CondicionVocalId);
        b.Property(a => a.Mp3).IsRequired();
        b.Property(a => a.Sha256).HasMaxLength(64).IsRequired();
    }
}
