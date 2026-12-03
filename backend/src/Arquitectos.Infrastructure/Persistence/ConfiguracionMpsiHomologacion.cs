using Arquitectos.Domain.Mpsi;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Arquitectos.Infrastructure.Persistence;

public sealed class ProductMappingConfiguracion : IEntityTypeConfiguration<ProductMapping>
{
    public void Configure(EntityTypeBuilder<ProductMapping> builder)
    {
        var aprobado = (int)MappingStatus.Approved;
        var humano = (int)DecisionSource.Human;
        var exacto = (int)MappingType.Exact;
        var variante = (int)MappingType.Variant;
        MpsiTabla.En(builder, "ProductMapping", tabla =>
        {
            tabla.HasCheckConstraint(
                "CK_ProductMapping_Aprobado",
                $"([MappingStatus] <> {aprobado} OR ([ApprovedBy] IS NOT NULL AND [ApprovedAt] IS NOT NULL AND [DecisionSource] = {humano}))");
            tabla.HasCheckConstraint("CK_ProductMapping_Tipo", $"[MappingType] IN ({exacto}, {variante})");
        });
        builder.Property(m => m.MappingStatus).HasConversion<int>();
        builder.Property(m => m.MappingType).HasConversion<int>();
        builder.Property(m => m.Score).HasPrecision(6, 2);
        builder.Property(m => m.DecisionSource).HasConversion<int>();
        builder.Property(m => m.ApprovedAt).HasColumnType("datetime2");
        builder.Property(m => m.Reason).HasMaxLength(500);
        builder.Property(m => m.RowVersion).IsRowVersion();
        builder.Property(m => m.CreatedAt).HasColumnType("datetime2");
        builder.HasIndex(m => m.SupplierProductId)
            .IsUnique()
            .HasFilter($"[MappingStatus] = {aprobado}")
            .HasDatabaseName("IX_ProductMapping_Aprobado");
        builder.HasOne(m => m.SupplierProduct).WithMany().HasForeignKey(m => m.SupplierProductId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne(m => m.Product).WithMany().HasForeignKey(m => m.ProductId).OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class ProductRelationshipConfiguracion : IEntityTypeConfiguration<ProductRelationship>
{
    public void Configure(EntityTypeBuilder<ProductRelationship> builder)
    {
        MpsiTabla.En(builder, "ProductRelationship", tabla =>
            tabla.HasCheckConstraint("CK_ProductRelationship_Distintos", "[ProductId] <> [RelatedProductId]"));
        builder.Property(r => r.RelationType).HasConversion<int>();
        builder.Property(r => r.Reason).HasMaxLength(500);
        builder.Property(r => r.ApprovedAt).HasColumnType("datetime2");
        builder.Property(r => r.Status).HasConversion<int>();
        builder.Property(r => r.CreatedAt).HasColumnType("datetime2");
        builder.HasIndex(r => new { r.ProductId, r.RelatedProductId, r.RelationType }).IsUnique();
        builder.HasOne(r => r.Product).WithMany().HasForeignKey(r => r.ProductId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne(r => r.RelatedProduct).WithMany().HasForeignKey(r => r.RelatedProductId).OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class MatchRunConfiguracion : IEntityTypeConfiguration<MatchRun>
{
    public void Configure(EntityTypeBuilder<MatchRun> builder)
    {
        var corriendo = (int)MatchRunStatus.Running;
        MpsiTabla.En(builder, "MatchRun");
        builder.Property(r => r.StartedAt).HasColumnType("datetime2");
        builder.Property(r => r.CompletedAt).HasColumnType("datetime2");
        builder.Property(r => r.Scope).HasMaxLength(200).IsRequired();
        builder.Property(r => r.ThresholdsJson).IsRequired();
        builder.Property(r => r.WeightsJson).IsRequired();
        builder.Property(r => r.Status).HasConversion<int>();
        builder.HasIndex(r => r.Status)
            .IsUnique()
            .HasFilter($"[Status] = {corriendo}")
            .HasDatabaseName("IX_MatchRun_Activa");
    }
}

public sealed class MatchCandidateConfiguracion : IEntityTypeConfiguration<MatchCandidate>
{
    public void Configure(EntityTypeBuilder<MatchCandidate> builder)
    {
        MpsiTabla.En(builder, "MatchCandidate", tabla =>
        {
            tabla.HasCheckConstraint(
                "CK_MatchCandidate_UnDestino",
                "([CandidateProductId] IS NOT NULL AND [CandidateSupplierProductId] IS NULL) OR ([CandidateProductId] IS NULL AND [CandidateSupplierProductId] IS NOT NULL)");
            tabla.HasCheckConstraint(
                "CK_MatchCandidate_ParCanonico",
                "[CandidateSupplierProductId] IS NULL OR [CandidateSupplierProductId] > [SupplierProductId]");
        });
        builder.Property(c => c.TextScore).HasPrecision(6, 2);
        builder.Property(c => c.AttributeScore).HasPrecision(6, 2);
        builder.Property(c => c.FinalScore).HasPrecision(6, 2);
        builder.Property(c => c.CriticalCompatibility).HasConversion<int>();
        builder.Property(c => c.PairCompatibility).HasConversion<int>();
        builder.Property(c => c.SuggestedRelation).HasConversion<int>();
        builder.Property(c => c.ConfidenceBand).HasConversion<int>();
        builder.Property(c => c.ExplanationJson).IsRequired();
        builder.Property(c => c.Status).HasConversion<int>();
        builder.Property(c => c.EvaluationReason).HasConversion<int>();
        builder.Property(c => c.GeneratedAt).HasColumnType("datetime2");
        builder.HasIndex(c => new { c.MatchRunId, c.SupplierProductId, c.CandidateProductId })
            .IsUnique()
            .HasFilter("[CandidateProductId] IS NOT NULL")
            .HasDatabaseName("IX_MatchCandidate_ModoB");
        builder.HasIndex(c => new { c.MatchRunId, c.SupplierProductId, c.CandidateSupplierProductId })
            .IsUnique()
            .HasFilter("[CandidateSupplierProductId] IS NOT NULL")
            .HasDatabaseName("IX_MatchCandidate_ModoA");
        builder.HasIndex(c => new { c.MatchRunId, c.Status });
        builder.HasOne(c => c.MatchRun).WithMany().HasForeignKey(c => c.MatchRunId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne(c => c.SupplierProduct).WithMany().HasForeignKey(c => c.SupplierProductId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne(c => c.CandidateProduct).WithMany().HasForeignKey(c => c.CandidateProductId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne(c => c.CandidateSupplierProduct).WithMany().HasForeignKey(c => c.CandidateSupplierProductId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne(c => c.MatchCluster).WithMany().HasForeignKey(c => c.MatchClusterId).OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class MatchClusterConfiguracion : IEntityTypeConfiguration<MatchCluster>
{
    public void Configure(EntityTypeBuilder<MatchCluster> builder)
    {
        MpsiTabla.En(builder, "MatchCluster");
        builder.Property(c => c.ProposedName).HasMaxLength(200);
        builder.Property(c => c.ProposedAttributesJson).IsRequired();
        builder.Property(c => c.ClusterKind).HasConversion<int>();
        builder.Property(c => c.MinPairScore).HasPrecision(6, 2);
        builder.Property(c => c.CompatibilityMatrixJson).IsRequired();
        builder.Property(c => c.Status).HasConversion<int>();
        builder.Property(c => c.ReviewedAt).HasColumnType("datetime2");
        builder.Property(c => c.RowVersion).IsRowVersion();
        builder.HasOne(c => c.MatchRun).WithMany().HasForeignKey(c => c.MatchRunId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne(c => c.Category).WithMany().HasForeignKey(c => c.CategoryId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne(c => c.ResultProduct).WithMany().HasForeignKey(c => c.ResultProductId).OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class MatchClusterMemberConfiguracion : IEntityTypeConfiguration<MatchClusterMember>
{
    public void Configure(EntityTypeBuilder<MatchClusterMember> builder)
    {
        MpsiTabla.En(builder, "MatchClusterMember");
        builder.HasKey(m => new { m.MatchClusterId, m.SupplierProductId });
        builder.Property(m => m.MemberStatus).HasConversion<int>();
        builder.HasIndex(m => new { m.MatchClusterId, m.SupplierId }).IsUnique();
        builder.HasIndex(m => m.SupplierProductId)
            .IsUnique()
            .HasFilter("[IsOpen] = 1")
            .HasDatabaseName("IX_MatchClusterMember_Abierto");
        builder.HasOne(m => m.MatchCluster).WithMany(c => c.Members).HasForeignKey(m => m.MatchClusterId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne(m => m.SupplierProduct).WithMany().HasForeignKey(m => m.SupplierProductId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne(m => m.Supplier).WithMany().HasForeignKey(m => m.SupplierId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne(m => m.AlternativeCluster).WithMany().HasForeignKey(m => m.AlternativeClusterId).OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class MatchRejectionConfiguracion : IEntityTypeConfiguration<MatchRejection>
{
    public void Configure(EntityTypeBuilder<MatchRejection> builder)
    {
        MpsiTabla.En(builder, "MatchRejection", tabla =>
        {
            tabla.HasCheckConstraint(
                "CK_MatchRejection_UnDestino",
                "([TargetProductId] IS NOT NULL AND [TargetSupplierProductId] IS NULL) OR ([TargetProductId] IS NULL AND [TargetSupplierProductId] IS NOT NULL)");
            tabla.HasCheckConstraint(
                "CK_MatchRejection_ParCanonico",
                "[TargetSupplierProductId] IS NULL OR [SupplierProductId] < [TargetSupplierProductId]");
        });
        builder.Property(r => r.SourceApprovalFingerprint).HasMaxLength(64).IsRequired();
        builder.Property(r => r.TargetApprovalFingerprint).HasMaxLength(64).IsRequired();
        builder.Property(r => r.RejectedAt).HasColumnType("datetime2");
        builder.Property(r => r.Reason).HasMaxLength(500).IsRequired();
        builder.HasIndex(r => new { r.SupplierProductId, r.TargetProductId })
            .IsUnique()
            .HasFilter("[TargetProductId] IS NOT NULL")
            .HasDatabaseName("IX_MatchRejection_Producto");
        builder.HasIndex(r => new { r.SupplierProductId, r.TargetSupplierProductId })
            .IsUnique()
            .HasFilter("[TargetSupplierProductId] IS NOT NULL")
            .HasDatabaseName("IX_MatchRejection_Referencia");
        builder.HasOne(r => r.SupplierProduct).WithMany().HasForeignKey(r => r.SupplierProductId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne(r => r.TargetProduct).WithMany().HasForeignKey(r => r.TargetProductId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne(r => r.TargetSupplierProduct).WithMany().HasForeignKey(r => r.TargetSupplierProductId).OnDelete(DeleteBehavior.NoAction);
    }
}
