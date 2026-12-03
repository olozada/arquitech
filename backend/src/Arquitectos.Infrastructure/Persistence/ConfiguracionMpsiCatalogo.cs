using Arquitectos.Domain.Mpsi;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Arquitectos.Infrastructure.Persistence;

public sealed class ProductCategoryConfiguracion : IEntityTypeConfiguration<ProductCategory>
{
    public void Configure(EntityTypeBuilder<ProductCategory> builder)
    {
        MpsiTabla.En(builder, "ProductCategory");
        builder.Property(c => c.Name).HasMaxLength(80).IsRequired();
        builder.Property(c => c.Code).HasMaxLength(40);
        builder.Property(c => c.UnitIsIdentity).HasDefaultValue(false);
        builder.Property(c => c.IsActive).HasDefaultValue(true);
        builder.HasIndex(c => c.Code).IsUnique().HasFilter("[Code] IS NOT NULL");
        builder.HasOne(c => c.Parent).WithMany(c => c.Children).HasForeignKey(c => c.ParentCategoryId).OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class UnitOfMeasureConfiguracion : IEntityTypeConfiguration<UnitOfMeasure>
{
    public void Configure(EntityTypeBuilder<UnitOfMeasure> builder)
    {
        MpsiTabla.En(builder, "UnitOfMeasure");
        builder.Property(u => u.Code).HasMaxLength(20).IsRequired();
        builder.Property(u => u.Name).HasMaxLength(80).IsRequired();
        builder.Property(u => u.Dimension).HasConversion<int>();
        builder.Property(u => u.IsActive).HasDefaultValue(true);
        builder.HasIndex(u => u.Code).IsUnique();
    }
}

public sealed class UnitAliasConfiguracion : IEntityTypeConfiguration<UnitAlias>
{
    public void Configure(EntityTypeBuilder<UnitAlias> builder)
    {
        MpsiTabla.En(builder, "UnitAlias");
        builder.Property(a => a.Alias).HasMaxLength(40).IsRequired();
        builder.HasIndex(a => a.Alias).IsUnique();
        builder.HasOne(a => a.Unit).WithMany().HasForeignKey(a => a.UnitId).OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class UnitConversionConfiguracion : IEntityTypeConfiguration<UnitConversion>
{
    public void Configure(EntityTypeBuilder<UnitConversion> builder)
    {
        MpsiTabla.En(builder, "UnitConversion", tabla =>
        {
            tabla.HasCheckConstraint("CK_UnitConversion_Distintas", "[FromUnitId] <> [ToUnitId]");
            tabla.HasCheckConstraint("CK_UnitConversion_Factor", "[Factor] > 0");
            tabla.HasCheckConstraint(
                "CK_UnitConversion_Alcance",
                "NOT ([CategoryId] IS NOT NULL AND [ProductId] IS NOT NULL)");
        });
        builder.Property(c => c.Factor).HasPrecision(18, 6);
        builder.Property(c => c.IsActive).HasDefaultValue(true);
        builder.HasIndex(c => new { c.FromUnitId, c.ToUnitId })
            .IsUnique()
            .HasFilter("[CategoryId] IS NULL AND [ProductId] IS NULL AND [IsActive] = 1")
            .HasDatabaseName("IX_UnitConversion_Global");
        builder.HasIndex(c => new { c.FromUnitId, c.ToUnitId, c.CategoryId })
            .IsUnique()
            .HasFilter("[CategoryId] IS NOT NULL AND [IsActive] = 1")
            .HasDatabaseName("IX_UnitConversion_Categoria");
        builder.HasIndex(c => new { c.FromUnitId, c.ToUnitId, c.ProductId })
            .IsUnique()
            .HasFilter("[ProductId] IS NOT NULL AND [IsActive] = 1")
            .HasDatabaseName("IX_UnitConversion_Producto");
        builder.HasOne(c => c.FromUnit).WithMany().HasForeignKey(c => c.FromUnitId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne(c => c.ToUnit).WithMany().HasForeignKey(c => c.ToUnitId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne(c => c.Category).WithMany().HasForeignKey(c => c.CategoryId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne(c => c.Product).WithMany().HasForeignKey(c => c.ProductId).OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class CategoryAllowedDimensionConfiguracion : IEntityTypeConfiguration<CategoryAllowedDimension>
{
    public void Configure(EntityTypeBuilder<CategoryAllowedDimension> builder)
    {
        MpsiTabla.En(builder, "CategoryAllowedDimension");
        builder.HasKey(d => new { d.CategoryId, d.Dimension });
        builder.Property(d => d.Dimension).HasConversion<int>();
        builder.Property(d => d.IsActive).HasDefaultValue(true);
        builder.HasOne(d => d.Category).WithMany().HasForeignKey(d => d.CategoryId).OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class CatalogStateConfiguracion : IEntityTypeConfiguration<CatalogState>
{
    public void Configure(EntityTypeBuilder<CatalogState> builder)
    {
        MpsiTabla.En(builder, "CatalogState", tabla =>
            tabla.HasCheckConstraint("CK_CatalogState_Unica", "[Id] = 1"));
        builder.Property(s => s.RowVersion).IsRowVersion();
    }
}

public sealed class ProductAttributeDefinitionConfiguracion : IEntityTypeConfiguration<ProductAttributeDefinition>
{
    public void Configure(EntityTypeBuilder<ProductAttributeDefinition> builder)
    {
        MpsiTabla.En(builder, "ProductAttributeDefinition", tabla =>
        {
            tabla.HasCheckConstraint("CK_ProductAttributeDefinition_Peso", "[MatchingWeight] > 0");
            tabla.HasCheckConstraint(
                "CK_ProductAttributeDefinition_Variante",
                "NOT ([IsCritical] = 1 AND [AllowsVariant] = 1)");
            tabla.HasCheckConstraint(
                "CK_ProductAttributeDefinition_Economico",
                "([IsEconomicInput] = 0 OR [EconomicDimension] IS NOT NULL)");
        });
        builder.Property(a => a.Code).HasMaxLength(40).IsRequired();
        builder.Property(a => a.Name).HasMaxLength(120).IsRequired();
        builder.Property(a => a.DataType).HasConversion<int>();
        builder.Property(a => a.Role).HasConversion<int>();
        builder.Property(a => a.MatchingWeight).HasPrecision(5, 2).HasDefaultValue(1m);
        builder.Property(a => a.AllowsVariant).HasDefaultValue(false);
        builder.Property(a => a.EconomicDimension).HasConversion<int>();
        builder.Property(a => a.IsActive).HasDefaultValue(true);
        builder.HasIndex(a => new { a.CategoryId, a.Code }).IsUnique();
        builder.HasOne(a => a.Category).WithMany().HasForeignKey(a => a.CategoryId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne(a => a.Unit).WithMany().HasForeignKey(a => a.UnitId).OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class ProductConfiguracion : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        var estados = $"{(int)ProductStatus.Draft}, {(int)ProductStatus.PendingApproval}, {(int)ProductStatus.Active}, {(int)ProductStatus.Deprecated}";
        MpsiTabla.En(builder, "Product", tabla =>
            tabla.HasCheckConstraint("CK_Product_Status", $"[Status] IN ({estados})"));
        builder.Property(p => p.OfficialCode).HasMaxLength(20).IsRequired();
        builder.Property(p => p.Name).HasMaxLength(200).IsRequired();
        builder.Property(p => p.Description).HasMaxLength(1000);
        builder.Property(p => p.Status).HasConversion<int>();
        builder.Property(p => p.RowVersion).IsRowVersion();
        builder.Property(p => p.CreatedAt).HasColumnType("datetime2");
        builder.Property(p => p.UpdatedAt).HasColumnType("datetime2");
        builder.HasIndex(p => p.OfficialCode).IsUnique();
        builder.HasIndex(p => p.CategoryId);
        builder.HasOne(p => p.Category).WithMany().HasForeignKey(p => p.CategoryId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne(p => p.BaseUnit).WithMany().HasForeignKey(p => p.BaseUnitId).OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class ProductAttributeValueConfiguracion : IEntityTypeConfiguration<ProductAttributeValue>
{
    public void Configure(EntityTypeBuilder<ProductAttributeValue> builder)
    {
        MpsiTabla.En(builder, "ProductAttributeValue", tabla =>
            tabla.HasCheckConstraint(
                "CK_ProductAttributeValue_UnValor",
                "(CASE WHEN [ValueText] IS NOT NULL THEN 1 ELSE 0 END + CASE WHEN [ValueDecimal] IS NOT NULL THEN 1 ELSE 0 END + CASE WHEN [ValueInteger] IS NOT NULL THEN 1 ELSE 0 END + CASE WHEN [ValueBoolean] IS NOT NULL THEN 1 ELSE 0 END) = 1"));
        builder.HasKey(v => new { v.ProductId, v.AttributeId });
        builder.Property(v => v.ValueText).HasMaxLength(200);
        builder.Property(v => v.ValueDecimal).HasPrecision(18, 6);
        builder.HasOne(v => v.Product).WithMany(p => p.Attributes).HasForeignKey(v => v.ProductId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne(v => v.Attribute).WithMany().HasForeignKey(v => v.AttributeId).OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class SupplierConfiguracion : IEntityTypeConfiguration<Supplier>
{
    public void Configure(EntityTypeBuilder<Supplier> builder)
    {
        MpsiTabla.En(builder, "Supplier");
        builder.Property(s => s.Code).HasMaxLength(10).IsRequired();
        builder.Property(s => s.Name).HasMaxLength(150).IsRequired();
        builder.Property(s => s.TaxId).HasMaxLength(20);
        builder.Property(s => s.IsActive).HasDefaultValue(true);
        builder.Property(s => s.CreatedAt).HasColumnType("datetime2");
        builder.HasIndex(s => s.Code).IsUnique();
    }
}
