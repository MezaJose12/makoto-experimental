using Makoto.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Makoto.Api.Data.Configurations;

public class InstrumentoItemConfiguration : IEntityTypeConfiguration<InstrumentoItem>
{
    public void Configure(EntityTypeBuilder<InstrumentoItem> b)
    {
        b.ToTable("instrumento_items", t =>
            t.HasCheckConstraint("ck_instrumento_items_escala", "escala_min < escala_max"));
        b.HasKey(i => i.Id);
        b.Property(i => i.Instrumento).HasMaxLength(20).IsRequired();
        b.Property(i => i.Codigo).HasMaxLength(30).IsRequired();
        b.HasIndex(i => i.Codigo).IsUnique();
        b.Property(i => i.TextoEs).HasMaxLength(500).IsRequired();
        b.Property(i => i.Factor).HasMaxLength(50);
        // T2-08 (D-06): siembra de PETS (10) y Calidez (4). Textos en Data/CatalogoInstrumentos.cs
        // D-17: + intención de uso (2), control de atención (1) y PSS-4 (4, con 2 ítems invertidos)
        b.HasData(CatalogoInstrumentos.Items.Select(i => new
        {
            i.Id, i.Instrumento, i.Codigo, i.TextoEs, i.Factor, i.EscalaMin, i.EscalaMax, i.Orden,
            i.Invertido, Activo = true,
        }));
    }
}
