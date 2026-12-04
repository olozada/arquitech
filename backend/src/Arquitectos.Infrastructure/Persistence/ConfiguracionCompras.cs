using Arquitectos.Domain.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Arquitectos.Infrastructure.Persistence;

public sealed class ListaPrecioProveedorConfiguracion : IEntityTypeConfiguration<ListaPrecioProveedor>
{
    public void Configure(EntityTypeBuilder<ListaPrecioProveedor> builder)
    {
        builder.ToTable("ListasPrecioProveedor");
        builder.Property(l => l.VigenteDesde).HasColumnType("date");
        builder.Property(l => l.Archivo).HasMaxLength(260).IsRequired();
        builder.Property(l => l.FechaRegistro).HasColumnType("datetime2");
        builder.HasOne(l => l.Proveedor).WithMany().HasForeignKey(l => l.ProveedorId).OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class ProveedorMaterialHistorialConfiguracion : IEntityTypeConfiguration<ProveedorMaterialHistorial>
{
    public void Configure(EntityTypeBuilder<ProveedorMaterialHistorial> builder)
    {
        builder.ToTable("ProveedorMaterialHistorial");
        builder.Property(h => h.PrecioAnterior).HasPrecision(18, 2);
        builder.Property(h => h.PrecioNuevo).HasPrecision(18, 2);
        builder.Property(h => h.Fecha).HasColumnType("datetime2");
        builder.HasOne(h => h.Lista).WithMany().HasForeignKey(h => h.ListaPrecioProveedorId).OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class OrdenCompraConfiguracion : IEntityTypeConfiguration<OrdenCompra>
{
    public void Configure(EntityTypeBuilder<OrdenCompra> builder)
    {
        builder.ToTable("OrdenesCompra");
        builder.Property(o => o.Fecha).HasColumnType("date");
        builder.Property(o => o.FechaEntrega).HasColumnType("date");
        builder.Property(o => o.LugarEntrega).HasMaxLength(200);
        builder.Property(o => o.Observacion).HasMaxLength(1000);
        builder.Property(o => o.MotivoAnulacion).HasMaxLength(500);
        builder.Property(o => o.Estado).HasConversion<int>();
        builder.Property(o => o.RowVersion).IsRowVersion();
        builder.Property(o => o.FechaRegistro).HasColumnType("datetime2");
        builder.Property(o => o.EmitidaEn).HasColumnType("datetime2");
        builder.Property(o => o.ModificadaEn).HasColumnType("datetime2");
        builder.HasIndex(o => o.Numero).IsUnique();
        builder.HasOne(o => o.Proveedor).WithMany().HasForeignKey(o => o.ProveedorId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne(o => o.Construccion).WithMany().HasForeignKey(o => o.ConstruccionId).OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class OrdenCompraDetalleConfiguracion : IEntityTypeConfiguration<OrdenCompraDetalle>
{
    public void Configure(EntityTypeBuilder<OrdenCompraDetalle> builder)
    {
        builder.ToTable("OrdenCompraDetalles", tabla =>
        {
            tabla.HasCheckConstraint("CK_OrdenCompraDetalles_Cantidad", "[Cantidad] > 0");
            tabla.HasCheckConstraint("CK_OrdenCompraDetalles_Precio", "[PrecioPactado] >= 0");
        });
        builder.Property(d => d.Cantidad).HasPrecision(18, 4);
        builder.Property(d => d.PrecioPactado).HasPrecision(18, 2);
        builder.Property(d => d.PrecioLista).HasPrecision(18, 2);
        builder.Property(d => d.Subtotal).HasPrecision(18, 2);
        builder.Property(d => d.MotivoPrecio).HasMaxLength(300);
        builder.Property(d => d.MotivoNoPresupuestado).HasMaxLength(300);
        builder.Property(d => d.Descripcion).HasMaxLength(500).IsRequired();
        builder.HasOne(d => d.OrdenCompra).WithMany(o => o.Detalles).HasForeignKey(d => d.OrdenCompraId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(d => d.Construccion).WithMany().HasForeignKey(d => d.ConstruccionId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne(d => d.Insumo).WithMany().HasForeignKey(d => d.InsumoId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne(d => d.UnidadMedida).WithMany().HasForeignKey(d => d.UnidadMedidaId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne(d => d.PresupuestoItem).WithMany().HasForeignKey(d => d.PresupuestoItemId).OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class RecepcionConfiguracion : IEntityTypeConfiguration<Recepcion>
{
    public void Configure(EntityTypeBuilder<Recepcion> builder)
    {
        builder.ToTable("Recepciones");
        builder.Property(r => r.NumeroSoporte).HasMaxLength(40).IsRequired();
        builder.Property(r => r.FechaSoporte).HasColumnType("date");
        builder.Property(r => r.Adjunto).HasMaxLength(300);
        builder.Property(r => r.Observacion).HasMaxLength(1000);
        builder.Property(r => r.FechaRegistro).HasColumnType("datetime2");
        builder.Property(r => r.TipoSoporte).HasConversion<int>();
        builder.HasIndex(r => r.IdCliente).IsUnique().HasFilter("[IdCliente] IS NOT NULL");
        builder.HasOne(r => r.OrdenCompra).WithMany(o => o.Recepciones).HasForeignKey(r => r.OrdenCompraId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne(r => r.Usuario).WithMany().HasForeignKey(r => r.UsuarioId).OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class RecepcionDetalleConfiguracion : IEntityTypeConfiguration<RecepcionDetalle>
{
    public void Configure(EntityTypeBuilder<RecepcionDetalle> builder)
    {
        builder.ToTable("RecepcionDetalles");
        builder.Property(d => d.CantidadConforme).HasPrecision(18, 4);
        builder.Property(d => d.CantidadRechazada).HasPrecision(18, 4);
        builder.Property(d => d.MotivoRechazo).HasConversion<int>();
        builder.Property(d => d.Observacion).HasMaxLength(300);
        builder.HasOne(d => d.Recepcion).WithMany(r => r.Detalles).HasForeignKey(d => d.RecepcionId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(d => d.OrdenCompraDetalle).WithMany().HasForeignKey(d => d.OrdenCompraDetalleId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne(d => d.Insumo).WithMany().HasForeignKey(d => d.InsumoId).OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class FacturaOrdenCompraConfiguracion : IEntityTypeConfiguration<FacturaOrdenCompra>
{
    public void Configure(EntityTypeBuilder<FacturaOrdenCompra> builder)
    {
        builder.ToTable("FacturaOrdenesCompra");
        builder.HasKey(f => new { f.FacturaId, f.OrdenCompraId });
        builder.HasOne(f => f.Factura).WithMany(f => f.OrdenesCompra).HasForeignKey(f => f.FacturaId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(f => f.OrdenCompra).WithMany().HasForeignKey(f => f.OrdenCompraId).OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class ParametroComprasConfiguracion : IEntityTypeConfiguration<ParametroCompras>
{
    public void Configure(EntityTypeBuilder<ParametroCompras> builder)
    {
        builder.ToTable("ParametroCompras");
        builder.HasKey(p => p.Clave);
        builder.Property(p => p.Clave).HasMaxLength(40);
        builder.Property(p => p.Valor).HasPrecision(18, 4);
        builder.Property(p => p.Descripcion).HasMaxLength(200).IsRequired();
        builder.Property(p => p.ModificadoEn).HasColumnType("datetime2");
        builder.Property(p => p.RowVersion).IsRowVersion();
    }
}

public sealed class UsuarioConstruccionConfiguracion : IEntityTypeConfiguration<UsuarioConstruccion>
{
    public void Configure(EntityTypeBuilder<UsuarioConstruccion> builder)
    {
        builder.ToTable("UsuarioConstrucciones");
        builder.HasKey(u => new { u.UsuarioId, u.ConstruccionId });
        builder.HasOne(u => u.Usuario).WithMany().HasForeignKey(u => u.UsuarioId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(u => u.Construccion).WithMany().HasForeignKey(u => u.ConstruccionId).OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class FacturaElectronicaVistaConfiguracion : IEntityTypeConfiguration<FacturaElectronicaVista>
{
    public void Configure(EntityTypeBuilder<FacturaElectronicaVista> builder)
    {
        builder.HasNoKey();
        builder.ToView("vw_FacturasElectronicas");
    }
}

public sealed class FacturaElectronicaDetalleVistaConfiguracion : IEntityTypeConfiguration<FacturaElectronicaDetalleVista>
{
    public void Configure(EntityTypeBuilder<FacturaElectronicaDetalleVista> builder)
    {
        builder.HasNoKey();
        builder.ToView("vw_FacturasElectronicasDetalle");
    }
}
