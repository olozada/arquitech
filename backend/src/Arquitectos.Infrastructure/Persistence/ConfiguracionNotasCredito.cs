using Arquitectos.Domain.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Arquitectos.Infrastructure.Persistence;

public sealed class NotaCreditoConfiguracion : IEntityTypeConfiguration<NotaCredito>
{
    public void Configure(EntityTypeBuilder<NotaCredito> builder)
    {
        builder.ToTable("NotasCredito");
        builder.Property(item => item.Numero).HasMaxLength(40).IsRequired();
        builder.Property(item => item.Fecha).HasColumnType("date");
        builder.Property(item => item.Cufe).HasMaxLength(96);
        builder.Property(item => item.Origen).HasConversion<int>();
        builder.Property(item => item.Subtotal).HasPrecision(18, 2);
        builder.Property(item => item.Iva).HasPrecision(18, 2);
        builder.Property(item => item.Total).HasPrecision(18, 2);
        builder.Property(item => item.FechaRegistro)
            .HasColumnType("datetime2")
            .HasDefaultValueSql("SYSUTCDATETIME()");
        builder.Property(item => item.RowVersion).IsRowVersion();
        builder.HasIndex(item => item.Cufe).IsUnique().HasFilter("[Cufe] IS NOT NULL");
        builder.HasIndex(item => new { item.ProveedorId, item.Numero })
            .IsUnique()
            .HasDatabaseName("IX_NotasCredito_Proveedor_Numero");
        builder.HasOne(item => item.Factura)
            .WithMany(factura => factura.NotasCredito)
            .HasForeignKey(item => item.FacturaId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(item => item.UsuarioRegistro)
            .WithMany()
            .HasForeignKey(item => item.UsuarioRegistroId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class NotaCreditoDetalleConfiguracion : IEntityTypeConfiguration<NotaCreditoDetalle>
{
    public void Configure(EntityTypeBuilder<NotaCreditoDetalle> builder)
    {
        builder.ToTable("NotaCreditoDetalles", tabla =>
        {
            tabla.HasCheckConstraint("CK_NotaCreditoDetalles_Cantidad", "[Cantidad] >= 0");
            tabla.HasCheckConstraint("CK_NotaCreditoDetalles_Valor", "[Valor] >= 0");
        });
        builder.Property(item => item.Cantidad).HasPrecision(18, 4);
        builder.Property(item => item.Valor).HasPrecision(18, 2);
        builder.HasOne(item => item.NotaCredito)
            .WithMany(nota => nota.Detalles)
            .HasForeignKey(item => item.NotaCreditoId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(item => item.FacturaDetalle)
            .WithMany()
            .HasForeignKey(item => item.FacturaDetalleId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(item => new { item.NotaCreditoId, item.FacturaDetalleId }).IsUnique();
    }
}