using Arquitectos.Domain.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Arquitectos.Infrastructure.Persistence;

public sealed class CotizacionPricingConfiguracion : IEntityTypeConfiguration<CotizacionPricing>
{
    public void Configure(EntityTypeBuilder<CotizacionPricing> builder)
    {
        builder.ToTable("CotizacionesPricing");
        builder.Property(c => c.Nombre).HasMaxLength(120).IsRequired();
        builder.Property(c => c.CreadaEn).HasColumnType("datetime2");
        builder.HasIndex(c => c.Numero).IsUnique();
        builder.HasOne(c => c.Usuario).WithMany().HasForeignKey(c => c.UsuarioId).OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class CotizacionPricingDetalleConfiguracion : IEntityTypeConfiguration<CotizacionPricingDetalle>
{
    public void Configure(EntityTypeBuilder<CotizacionPricingDetalle> builder)
    {
        builder.ToTable("CotizacionPricingDetalles");
        builder.Property(d => d.Ean).HasMaxLength(40).IsRequired();
        builder.Property(d => d.Nombre).HasMaxLength(200).IsRequired();
        builder.Property(d => d.Marca).HasMaxLength(80);
        builder.Property(d => d.Ciudad).HasMaxLength(40).IsRequired();
        builder.Property(d => d.Precio).HasPrecision(18, 2);
        builder.Property(d => d.Cantidad).HasPrecision(18, 4);
        builder.Property(d => d.Subtotal).HasPrecision(18, 2);
        builder.Property(d => d.FechaDato).HasColumnType("date");
        builder.Property(d => d.Enlace).HasMaxLength(500);
        builder.HasOne(d => d.Cotizacion)
            .WithMany(c => c.Detalles)
            .HasForeignKey(d => d.CotizacionPricingId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
