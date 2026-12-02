using Makoto.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Makoto.Api.Data.Configurations;

// T2-20: auditoría de accesos al panel
public class AccesoAdminConfiguration : IEntityTypeConfiguration<AccesoAdmin>
{
    public void Configure(EntityTypeBuilder<AccesoAdmin> b)
    {
        b.ToTable("accesos_admin");
        b.HasKey(a => a.Id);
        b.Property(a => a.Usuario).HasMaxLength(50).IsRequired();
        b.Property(a => a.Evento).HasMaxLength(30).IsRequired();
        b.Property(a => a.Ip).HasMaxLength(45);
        b.Property(a => a.Detalle).HasMaxLength(200);
        b.HasIndex(a => a.FechaUtc);
    }
}
