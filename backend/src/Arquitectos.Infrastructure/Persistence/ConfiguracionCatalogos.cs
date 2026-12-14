using Arquitectos.Domain.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Arquitectos.Infrastructure.Persistence;

public sealed class ArquitectoConfiguracion : IEntityTypeConfiguration<Arquitecto>
{
    public void Configure(EntityTypeBuilder<Arquitecto> builder)
    {
        builder.ToTable("Arquitectos");
        builder.Property(a => a.Nombre).HasMaxLength(150).IsRequired();
        builder.Property(a => a.Cedula).HasMaxLength(20);
        builder.Property(a => a.Activo).HasDefaultValue(true);
        builder.HasIndex(a => a.Nombre).IsUnique();
        builder.HasIndex(a => a.Cedula).IsUnique().HasFilter("[Cedula] IS NOT NULL");
    }
}

public sealed class RevisorConfiguracion : IEntityTypeConfiguration<Revisor>
{
    public void Configure(EntityTypeBuilder<Revisor> builder)
    {
        builder.ToTable("Revisores");
        builder.Property(r => r.Nombre).HasMaxLength(150).IsRequired();
        builder.Property(r => r.Cedula).HasMaxLength(20);
        builder.Property(r => r.Activo).HasDefaultValue(true);
        builder.HasIndex(r => r.Nombre).IsUnique();
        builder.HasIndex(r => r.Cedula).IsUnique().HasFilter("[Cedula] IS NOT NULL");
    }
}

public sealed class ContratistaConfiguracion : IEntityTypeConfiguration<Contratista>
{
    public void Configure(EntityTypeBuilder<Contratista> builder)
    {
        builder.ToTable("Contratistas");
        builder.Property(c => c.Nombre).HasMaxLength(150).IsRequired();
        builder.Property(c => c.Cedula).HasMaxLength(20);
        builder.Property(c => c.Activo).HasDefaultValue(true);
        builder.HasIndex(c => c.Nombre).IsUnique();
        builder.HasIndex(c => c.Cedula).IsUnique().HasFilter("[Cedula] IS NOT NULL");
    }
}

public sealed class ProveedorConfiguracion : IEntityTypeConfiguration<Proveedor>
{
    public void Configure(EntityTypeBuilder<Proveedor> builder)
    {
        builder.ToTable("Proveedores");
        builder.Property(p => p.Nombre).HasMaxLength(150).IsRequired();
        builder.Property(p => p.Nit).HasMaxLength(20);
        builder.Property(p => p.MapeoProductos).HasMaxLength(2000);
        builder.Property(p => p.Activo).HasDefaultValue(true);
        builder.HasIndex(p => p.Nombre).IsUnique();
        builder.HasIndex(p => p.Nit).IsUnique().HasFilter("[Nit] IS NOT NULL");
    }
}

public sealed class ConstruccionConfiguracion : IEntityTypeConfiguration<Construccion>
{
    public void Configure(EntityTypeBuilder<Construccion> builder)
    {
        builder.ToTable("Construcciones");
        builder.Property(c => c.Descripcion).HasMaxLength(200).IsRequired();
        builder.Property(c => c.Propietario).HasMaxLength(150);
        builder.Property(c => c.Activo).HasDefaultValue(true);
        builder.HasIndex(c => c.Descripcion).IsUnique();
    }
}

public sealed class UnidadMedidaConfiguracion : IEntityTypeConfiguration<UnidadMedida>
{
    public void Configure(EntityTypeBuilder<UnidadMedida> builder)
    {
        builder.ToTable("UnidadesMedida");
        builder.Property(u => u.Nombre).HasMaxLength(20).IsRequired();
        builder.Property(u => u.Descripcion).HasMaxLength(100);
        builder.Property(u => u.Activo).HasDefaultValue(true);
        builder.HasIndex(u => u.Nombre).IsUnique();
    }
}

public sealed class ConceptoConfiguracion : IEntityTypeConfiguration<Concepto>
{
    public void Configure(EntityTypeBuilder<Concepto> builder)
    {
        builder.ToTable("Conceptos");
        builder.Property(c => c.Codigo).HasMaxLength(30);
        builder.Property(c => c.Descripcion).HasMaxLength(200).IsRequired();
        builder.Property(c => c.Unidad).HasMaxLength(20);
        builder.Property(c => c.Activo).HasDefaultValue(true);
        builder.HasIndex(c => c.Descripcion).IsUnique();
        builder.HasOne(c => c.UnidadMedida).WithMany().HasForeignKey(c => c.UnidadMedidaId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ProveedorMaterialConfiguracion : IEntityTypeConfiguration<ProveedorMaterial>
{
    public void Configure(EntityTypeBuilder<ProveedorMaterial> builder)
    {
        builder.ToTable("ProveedorMateriales", tabla =>
        {
            tabla.HasCheckConstraint("CK_ProveedorMateriales_Precio", "[Precio] > 0");
        });
        builder.HasKey(p => new { p.ProveedorId, p.InsumoId });
        builder.Property(p => p.Precio).HasPrecision(18, 2);
        builder.Property(p => p.CodigoProveedor).HasMaxLength(60);
        builder.Property(p => p.Activo).HasDefaultValue(true);
        builder.Property(p => p.FechaPrecio).HasColumnType("datetime2");
        builder.HasIndex(p => new { p.ProveedorId, p.CodigoProveedor })
            .IsUnique()
            .HasFilter("[CodigoProveedor] IS NOT NULL")
            .HasDatabaseName("UX_ProveedorMateriales_Proveedor_CodigoProveedor");
        builder.HasOne(p => p.Proveedor)
            .WithMany(p => p.Materiales)
            .HasForeignKey(p => p.ProveedorId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(p => p.Insumo)
            .WithMany()
            .HasForeignKey(p => p.InsumoId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
