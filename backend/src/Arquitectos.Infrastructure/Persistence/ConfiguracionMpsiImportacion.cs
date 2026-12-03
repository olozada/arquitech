using Arquitectos.Domain.Mpsi;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Arquitectos.Infrastructure.Persistence;

public sealed class SupplierProductConfiguracion : IEntityTypeConfiguration<SupplierProduct>
{
    public void Configure(EntityTypeBuilder<SupplierProduct> builder)
    {
        MpsiTabla.En(builder, "SupplierProduct");
        builder.Property(p => p.SupplierCode).HasMaxLength(60).IsRequired();
        builder.Property(p => p.OriginalDescription).HasMaxLength(1000).IsRequired();
        builder.Property(p => p.NormalizedDescription).HasMaxLength(1000);
        builder.Property(p => p.DescriptionHash).HasMaxLength(64).IsRequired();
        builder.Property(p => p.IdentityFingerprint).HasMaxLength(64);
        builder.Property(p => p.ApprovalIdentityFingerprint).HasMaxLength(64);
        builder.Property(p => p.VariantFingerprint).HasMaxLength(64);
        builder.Property(p => p.PresentationFingerprint).HasMaxLength(64);
        builder.Property(p => p.CategorySource).HasConversion<int>();
        builder.Property(p => p.CategoryRuleId).HasMaxLength(80);
        builder.Property(p => p.IdentityStatus).HasConversion<int>();
        builder.Property(p => p.IsActive).HasDefaultValue(true);
        builder.Property(p => p.CreatedAt).HasColumnType("datetime2");
        builder.Property(p => p.UpdatedAt).HasColumnType("datetime2");
        builder.HasIndex(p => new { p.SupplierId, p.SupplierCode }).IsUnique();
        builder.HasIndex(p => p.CategoryId);
        builder.HasOne(p => p.Supplier).WithMany().HasForeignKey(p => p.SupplierId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne(p => p.Category).WithMany().HasForeignKey(p => p.CategoryId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne(p => p.SupplierUnit).WithMany().HasForeignKey(p => p.SupplierUnitId).OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class SupplierProductHistoryConfiguracion : IEntityTypeConfiguration<SupplierProductHistory>
{
    public void Configure(EntityTypeBuilder<SupplierProductHistory> builder)
    {
        MpsiTabla.En(builder, "SupplierProductHistory");
        builder.Property(h => h.OriginalDescription).HasMaxLength(1000).IsRequired();
        builder.Property(h => h.DescriptionHash).HasMaxLength(64).IsRequired();
        builder.Property(h => h.IdentityFingerprint).HasMaxLength(64);
        builder.Property(h => h.PresentationFingerprint).HasMaxLength(64);
        builder.Property(h => h.ValidFrom).HasColumnType("datetime2");
        builder.Property(h => h.ValidTo).HasColumnType("datetime2");
        builder.HasIndex(h => h.SupplierProductId);
        builder.HasOne(h => h.SupplierProduct).WithMany().HasForeignKey(h => h.SupplierProductId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne(h => h.ImportBatch).WithMany().HasForeignKey(h => h.ImportBatchId).OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class SupplierProductAttributeConfiguracion : IEntityTypeConfiguration<SupplierProductAttribute>
{
    public void Configure(EntityTypeBuilder<SupplierProductAttribute> builder)
    {
        MpsiTabla.En(builder, "SupplierProductAttribute", tabla =>
            tabla.HasCheckConstraint("CK_SupplierProductAttribute_Confianza", "[Confidence] >= 0 AND [Confidence] <= 1"));
        builder.HasKey(a => new { a.SupplierProductId, a.AttributeId });
        builder.Property(a => a.ValueText).HasMaxLength(200);
        builder.Property(a => a.ValueDecimal).HasPrecision(18, 6);
        builder.Property(a => a.RawFragment).HasMaxLength(200);
        builder.Property(a => a.ExtractionRule).HasMaxLength(80);
        builder.Property(a => a.Confidence).HasPrecision(5, 4);
        builder.Property(a => a.Source).HasConversion<int>();
        builder.Property(a => a.SetAt).HasColumnType("datetime2");
        builder.HasOne(a => a.SupplierProduct).WithMany().HasForeignKey(a => a.SupplierProductId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne(a => a.Attribute).WithMany().HasForeignKey(a => a.AttributeId).OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class SupplierProductIdentifierConfiguracion : IEntityTypeConfiguration<SupplierProductIdentifier>
{
    public void Configure(EntityTypeBuilder<SupplierProductIdentifier> builder)
    {
        MpsiTabla.En(builder, "SupplierProductIdentifier");
        builder.HasKey(i => new { i.SupplierProductId, i.Type });
        builder.Property(i => i.Type).HasConversion<int>();
        builder.Property(i => i.Value).HasMaxLength(40).IsRequired();
        builder.Property(i => i.Brand).HasMaxLength(80);
        builder.Property(i => i.SourceColumn).HasMaxLength(80);
        builder.Property(i => i.ValidationMessage).HasMaxLength(200);
        builder.HasOne(i => i.SupplierProduct).WithMany().HasForeignKey(i => i.SupplierProductId).OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class ImportBatchConfiguracion : IEntityTypeConfiguration<ImportBatch>
{
    public void Configure(EntityTypeBuilder<ImportBatch> builder)
    {
        var duplicado = (int)ImportBatchStatus.Duplicate;
        var cancelado = (int)ImportBatchStatus.Cancelled;
        var procesando = (int)ImportBatchStatus.Processing;
        MpsiTabla.En(builder, "ImportBatch");
        builder.Property(b => b.OriginalFileName).HasMaxLength(260).IsRequired();
        builder.Property(b => b.FileHash).HasMaxLength(64).IsRequired();
        builder.Property(b => b.SheetName).HasMaxLength(128);
        builder.Property(b => b.ImportedAt).HasColumnType("datetime2");
        builder.Property(b => b.Status).HasConversion<int>();
        builder.Property(b => b.ErrorSummary).HasMaxLength(1000);
        builder.Property(b => b.CorrelationId).HasMaxLength(64);
        builder.HasIndex(b => new { b.SupplierId, b.FileHash })
            .IsUnique()
            .HasFilter($"[Status] <> {duplicado} AND [Status] <> {cancelado}")
            .HasDatabaseName("IX_ImportBatch_Archivo");
        builder.HasIndex(b => b.SupplierId)
            .IsUnique()
            .HasFilter($"[Status] = {procesando}")
            .HasDatabaseName("IX_ImportBatch_Procesando");
        builder.HasOne(b => b.Supplier).WithMany().HasForeignKey(b => b.SupplierId).OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class ImportRowConfiguracion : IEntityTypeConfiguration<ImportRow>
{
    public void Configure(EntityTypeBuilder<ImportRow> builder)
    {
        MpsiTabla.En(builder, "ImportRow");
        builder.Property(f => f.RawCode).HasMaxLength(60);
        builder.Property(f => f.RawDescription).HasMaxLength(1000);
        builder.Property(f => f.RawUnit).HasMaxLength(40);
        builder.Property(f => f.RawPrice).HasMaxLength(40);
        builder.HasIndex(f => new { f.ImportBatchId, f.RowNumber }).IsUnique();
        builder.HasOne(f => f.ImportBatch).WithMany().HasForeignKey(f => f.ImportBatchId).OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class ImportRowResultConfiguracion : IEntityTypeConfiguration<ImportRowResult>
{
    public void Configure(EntityTypeBuilder<ImportRowResult> builder)
    {
        var noRequiere = (int)ConfirmationStatus.NotRequired;
        var pendiente = (int)UnitResolutionStatus.Pending;
        var resuelta = (int)UnitResolutionStatus.Resolved;
        MpsiTabla.En(builder, "ImportRowResult", tabla =>
        {
            tabla.HasCheckConstraint(
                "CK_ImportRowResult_Confirmacion",
                $"(([RequiredConfirmation] = 1 AND [ConfirmationStatus] <> {noRequiere}) OR ([RequiredConfirmation] = 0 AND [ConfirmationStatus] = {noRequiere}))");
            tabla.HasCheckConstraint(
                "CK_ImportRowResult_Unidad",
                $"(([ResolvedUnitId] IS NULL AND [UnitResolutionStatus] = {pendiente}) OR ([ResolvedUnitId] IS NOT NULL AND [UnitResolutionStatus] = {resuelta}))");
        });
        builder.HasKey(r => r.ImportRowId);
        builder.Property(r => r.ValidationStatus).HasConversion<int>();
        builder.Property(r => r.ValidationMessage).HasMaxLength(500);
        builder.Property(r => r.OriginalParsedPrice).HasPrecision(18, 4);
        builder.Property(r => r.ParsedPrice).HasPrecision(18, 4);
        builder.Property(r => r.ConfirmationStatus).HasConversion<int>();
        builder.Property(r => r.ConfirmedAt).HasColumnType("datetime2");
        builder.Property(r => r.ConfirmationReason).HasMaxLength(500);
        builder.Property(r => r.UnitResolutionStatus).HasConversion<int>();
        builder.Property(r => r.ProcessedAt).HasColumnType("datetime2");
        builder.HasOne(r => r.ImportRow).WithOne(f => f.Result).HasForeignKey<ImportRowResult>(r => r.ImportRowId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne(r => r.ResolvedUnit).WithMany().HasForeignKey(r => r.ResolvedUnitId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne(r => r.SupplierProduct).WithMany().HasForeignKey(r => r.SupplierProductId).OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class ProductPriceConfiguracion : IEntityTypeConfiguration<ProductPrice>
{
    public void Configure(EntityTypeBuilder<ProductPrice> builder)
    {
        var pendiente = (int)NormalizationStatus.PendingUnit;
        var porPedido = (int)FreightBasis.PerOrder;
        MpsiTabla.En(builder, "ProductPrice", tabla =>
        {
            tabla.HasCheckConstraint(
                "CK_ProductPrice_UnidadPendiente",
                $"(([SupplierUnitId] IS NULL AND [NormalizationStatus] = {pendiente}) OR ([SupplierUnitId] IS NOT NULL AND [NormalizationStatus] <> {pendiente}))");
            tabla.HasCheckConstraint("CK_ProductPrice_Iva", "[TaxRate] IS NULL OR ([TaxRate] >= 0 AND [TaxRate] < 1)");
            tabla.HasCheckConstraint("CK_ProductPrice_IvaIncluido", "[TaxIncluded] IS NULL OR [TaxIncluded] = 0 OR [TaxRate] IS NOT NULL");
            tabla.HasCheckConstraint(
                "CK_ProductPrice_Flete",
                "([FreightBasis] IS NULL AND [FreightAmount] IS NULL) OR ([FreightBasis] IS NOT NULL AND [FreightAmount] IS NOT NULL)");
            tabla.HasCheckConstraint("CK_ProductPrice_FleteNoNegativo", "[FreightAmount] IS NULL OR [FreightAmount] >= 0");
            tabla.HasCheckConstraint(
                "CK_ProductPrice_FletePedido",
                $"([FreightBasis] IS NULL OR [FreightBasis] <> {porPedido} OR [FreightReferenceQuantity] > 0)");
        });
        builder.Property(p => p.RawUnitPrice).HasPrecision(18, 4);
        builder.Property(p => p.CurrencyCode).HasMaxLength(3).IsRequired();
        builder.Property(p => p.RawUnitText).HasMaxLength(40).IsRequired();
        builder.Property(p => p.PriceConfirmationStatus).HasConversion<int>();
        builder.Property(p => p.PackageQuantity).HasPrecision(18, 4);
        builder.Property(p => p.TaxRate).HasPrecision(9, 6);
        builder.Property(p => p.FreightAmount).HasPrecision(18, 4);
        builder.Property(p => p.FreightBasis).HasConversion<int>();
        builder.Property(p => p.FreightReferenceQuantity).HasPrecision(18, 4);
        builder.Property(p => p.EffectiveDate).HasColumnType("date");
        builder.Property(p => p.CapturedAt).HasColumnType("datetime2");
        builder.Property(p => p.NormalizedUnitPrice).HasPrecision(18, 4);
        builder.Property(p => p.NetQuantity).HasPrecision(18, 6);
        builder.Property(p => p.PresentationFingerprint).HasMaxLength(64);
        builder.Property(p => p.NormalizationStatus).HasConversion<int>();
        builder.Property(p => p.NormalizedAt).HasColumnType("datetime2");
        builder.HasIndex(p => p.ImportRowId).IsUnique();
        builder.HasIndex(p => new { p.SupplierProductId, p.CapturedAt });
        builder.HasOne(p => p.SupplierProduct).WithMany().HasForeignKey(p => p.SupplierProductId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne(p => p.ImportBatch).WithMany().HasForeignKey(p => p.ImportBatchId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne(p => p.ImportRow).WithMany().HasForeignKey(p => p.ImportRowId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne(p => p.SupplierUnit).WithMany().HasForeignKey(p => p.SupplierUnitId).OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class ProcessingJobConfiguracion : IEntityTypeConfiguration<ProcessingJob>
{
    public void Configure(EntityTypeBuilder<ProcessingJob> builder)
    {
        MpsiTabla.En(builder, "ProcessingJob");
        builder.Property(j => j.JobType).HasConversion<int>();
        builder.Property(j => j.Status).HasConversion<int>();
        builder.Property(j => j.MaxAttempts).HasDefaultValue(3);
        builder.Property(j => j.NextAttemptAt).HasColumnType("datetime2");
        builder.Property(j => j.LockedBy).HasMaxLength(64);
        builder.Property(j => j.LockedAt).HasColumnType("datetime2");
        builder.Property(j => j.LeaseExpiresAt).HasColumnType("datetime2");
        builder.Property(j => j.LastError).HasMaxLength(500);
        builder.Property(j => j.CreatedAt).HasColumnType("datetime2");
        builder.Property(j => j.CompletedAt).HasColumnType("datetime2");
        builder.HasIndex(j => new { j.Status, j.NextAttemptAt });
        var encolado = (int)JobStatus.Queued;
        var corriendo = (int)JobStatus.Running;
        builder.HasIndex(j => new { j.JobType, j.TargetId })
            .IsUnique()
            .HasFilter($"[Status] IN ({encolado}, {corriendo})")
            .HasDatabaseName("IX_ProcessingJob_Activo");
    }
}
