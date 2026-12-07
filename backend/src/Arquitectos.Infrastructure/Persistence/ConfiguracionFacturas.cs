using Arquitectos.Domain.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Arquitectos.Infrastructure.Persistence;

public sealed class FacturaConfiguracion : IEntityTypeConfiguration<Factura>
{
    public void Configure(EntityTypeBuilder<Factura> builder)
    {
        builder.ToTable("Facturas");
        builder.Property(f => f.Numero).HasMaxLength(30).IsRequired();
        builder.Property(f => f.Fecha).HasColumnType("date");
        builder.Property(f => f.OrdenCompra).HasMaxLength(50);
        builder.Property(f => f.Origen).HasConversion<int>().HasDefaultValue(OrigenFactura.Manual);
        builder.Property(f => f.Cufe).HasMaxLength(96);
        builder.Property(f => f.FacturaElectronicaRef).HasMaxLength(100);
        builder.Property(f => f.Subtotal).HasPrecision(18, 2);
        builder.Property(f => f.Iva).HasPrecision(18, 2);
        builder.Property(f => f.Total).HasPrecision(18, 2);
        builder.Property(f => f.Estado).HasConversion<int>().HasDefaultValue(EstadoConciliacionFactura.PendienteCruce);
        builder.Property(f => f.ToleranciaAplicada).HasPrecision(18, 4);
        builder.Property(f => f.ToleranciaAplicadaValor).HasPrecision(18, 2);
        builder.Property(f => f.JustificacionAprobacion).HasMaxLength(500);
        builder.Property(f => f.AprobacionSinSegregacion).HasDefaultValue(false);
        builder.Property(f => f.SoporteRechazo).HasConversion<byte>();
        builder.Property(f => f.AprobadaEn).HasColumnType("datetime2");
        builder.Property(f => f.Observacion).HasMaxLength(1000);
        builder.HasIndex(f => f.Cufe).IsUnique().HasFilter("[Cufe] IS NOT NULL");
        builder.Property(f => f.RowVersion).IsRowVersion();
        builder.Property(f => f.ModificadaEn).HasColumnType("datetime2");
        builder.Property(f => f.FechaRegistro)
            .HasColumnType("datetime2")
            .HasDefaultValueSql("SYSUTCDATETIME()");
        builder.HasIndex(f => new { f.ProveedorId, f.Numero })
            .IsUnique()
            .HasDatabaseName("IX_Facturas_Proveedor_Numero");
        builder.HasIndex(f => new { f.Fecha, f.Id });

        builder.HasOne(f => f.Proveedor)
            .WithMany()
            .HasForeignKey(f => f.ProveedorId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(f => f.UsuarioRegistro)
            .WithMany()
            .HasForeignKey(f => f.UsuarioRegistroId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(f => f.ReemplazadaPorFactura)
            .WithMany()
            .HasForeignKey(f => f.ReemplazadaPorFacturaId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class FacturaDetalleConfiguracion : IEntityTypeConfiguration<FacturaDetalle>
{
    public void Configure(EntityTypeBuilder<FacturaDetalle> builder)
    {
        builder.ToTable("FacturaDetalles", tabla =>
        {
            tabla.HasCheckConstraint("CK_FacturaDetalles_Cantidad", "[Cantidad] > 0");
            tabla.HasCheckConstraint("CK_FacturaDetalles_Precio", "[Precio] >= 0");
        });
        builder.Property(d => d.Cantidad).HasPrecision(18, 4);
        builder.Property(d => d.Precio).HasPrecision(18, 2);
        builder.Property(d => d.Descripcion).HasMaxLength(500).IsRequired();
        builder.Property(d => d.Subtotal)
            .HasPrecision(37, 6)
            .HasComputedColumnSql("[Cantidad] * [Precio]", stored: true);
        builder.Property(d => d.ResultadoCruce).HasConversion<int>();
        builder.Property(d => d.DiferenciaPrecio).HasPrecision(18, 2);
        builder.Property(d => d.DiferenciaCantidad).HasPrecision(18, 4);
        builder.HasOne(d => d.OrdenCompraDetalle).WithMany().HasForeignKey(d => d.OrdenCompraDetalleId).OnDelete(DeleteBehavior.NoAction);
        builder.HasIndex(d => new { d.ConstruccionId, d.InsumoId });
        builder.HasIndex(d => d.FacturaId);

        builder.HasOne(d => d.Factura)
            .WithMany(f => f.Detalles)
            .HasForeignKey(d => d.FacturaId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(d => d.Construccion)
            .WithMany()
            .HasForeignKey(d => d.ConstruccionId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(d => d.Insumo)
            .WithMany()
            .HasForeignKey(d => d.InsumoId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(d => d.UnidadMedida)
            .WithMany()
            .HasForeignKey(d => d.UnidadMedidaId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
