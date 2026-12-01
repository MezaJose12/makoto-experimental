using Makoto.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Makoto.Api.Data.Configurations;

// D-15: tabla clave/valor para ajustes que cambian sin desplegar (URL de Voice Studio)
public class AjusteConfiguration : IEntityTypeConfiguration<Ajuste>
{
    public void Configure(EntityTypeBuilder<Ajuste> b)
    {
        b.ToTable("ajustes");
        b.HasKey(a => a.Clave);
        b.Property(a => a.Clave).HasMaxLength(64);
        b.Property(a => a.Valor).HasMaxLength(500).IsRequired();
        b.Property(a => a.ActualizadoUtc).IsRequired();
    }
}
