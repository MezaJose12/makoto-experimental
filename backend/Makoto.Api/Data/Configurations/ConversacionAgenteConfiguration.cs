using Makoto.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Makoto.Api.Data.Configurations;

// D-25: conversaciones con el agente (se borran con la sesión)
public class ConversacionAgenteConfiguration : IEntityTypeConfiguration<ConversacionAgente>
{
    public void Configure(EntityTypeBuilder<ConversacionAgente> b)
    {
        b.ToTable("conversaciones_agente");
        b.HasKey(c => c.Id);
        b.Property(c => c.MotivoVoz).HasMaxLength(20);
        b.Property(c => c.Proveedor).HasMaxLength(20);
        // D-26: voz adaptativa
        b.Property(c => c.CondicionAdaptacion).HasMaxLength(10).HasDefaultValue("");
        b.Property(c => c.TonoInicial).HasMaxLength(12).HasDefaultValue("");
        b.Property(c => c.Autorreporte).HasMaxLength(12).HasDefaultValue("");
        b.Property(c => c.TonoActual).HasMaxLength(12).HasDefaultValue("");
        b.Property(c => c.Evaluacion).HasColumnType("jsonb");
        b.HasIndex(c => c.SesionId).IsUnique();
        b.HasOne(c => c.Sesion).WithMany().HasForeignKey(c => c.SesionId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(c => c.CondicionVocal).WithMany().HasForeignKey(c => c.CondicionVocalId).OnDelete(DeleteBehavior.SetNull);
    }
}

public class MensajeAgenteConfiguration : IEntityTypeConfiguration<MensajeAgente>
{
    public void Configure(EntityTypeBuilder<MensajeAgente> b)
    {
        b.ToTable("mensajes_agente");
        b.HasKey(m => m.Id);
        b.Property(m => m.Id).UseIdentityAlwaysColumn();
        b.Property(m => m.Rol).HasMaxLength(20);
        b.Property(m => m.Entrada).HasMaxLength(10);
        b.Property(m => m.Texto).HasMaxLength(2000);
        b.Property(m => m.Tono).HasMaxLength(12);          // D-26
        b.Property(m => m.EstiloVoz).HasMaxLength(10);     // D-26
        b.HasOne(m => m.Conversacion).WithMany(c => c.Mensajes).HasForeignKey(m => m.ConversacionId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(m => new { m.ConversacionId, m.CreadoUtc });
    }
}
