namespace Arquitectos.Domain.Mpsi;

public sealed class Supplier
{
    public int Id { get; set; }

    public string Code { get; set; } = "";

    public string Name { get; set; } = "";

    public string? TaxId { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; }

    public int? CreatedBy { get; set; }
}

public sealed class SupplierProduct
{
    public int Id { get; set; }

    public int SupplierId { get; set; }

    public Supplier? Supplier { get; set; }

    public string SupplierCode { get; set; } = "";

    public string OriginalDescription { get; set; } = "";

    public string? NormalizedDescription { get; set; }

    public string DescriptionHash { get; set; } = "";

    public string? IdentityFingerprint { get; set; }

    public string? ApprovalIdentityFingerprint { get; set; }

    public string? VariantFingerprint { get; set; }

    public string? PresentationFingerprint { get; set; }

    public int? CategoryId { get; set; }

    public ProductCategory? Category { get; set; }

    public CategorySource CategorySource { get; set; } = CategorySource.None;

    public string? CategoryRuleId { get; set; }

    public int? SupplierUnitId { get; set; }

    public UnitOfMeasure? SupplierUnit { get; set; }

    public IdentityStatus IdentityStatus { get; set; } = IdentityStatus.Stable;

    public int NormalizationVersion { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }
}

public sealed class SupplierProductHistory
{
    public int Id { get; set; }

    public int SupplierProductId { get; set; }

    public SupplierProduct? SupplierProduct { get; set; }

    public string OriginalDescription { get; set; } = "";

    public string DescriptionHash { get; set; } = "";

    public string? IdentityFingerprint { get; set; }

    public string? PresentationFingerprint { get; set; }

    public int? SupplierUnitId { get; set; }

    public string? AttributesSnapshotJson { get; set; }

    public int NormalizationVersion { get; set; }

    public int ImportBatchId { get; set; }

    public ImportBatch? ImportBatch { get; set; }

    public DateTime ValidFrom { get; set; }

    public DateTime? ValidTo { get; set; }
}

public sealed class SupplierProductAttribute
{
    public int SupplierProductId { get; set; }

    public SupplierProduct? SupplierProduct { get; set; }

    public int AttributeId { get; set; }

    public ProductAttributeDefinition? Attribute { get; set; }

    public string? ValueText { get; set; }

    public decimal? ValueDecimal { get; set; }

    public int? ValueInteger { get; set; }

    public bool? ValueBoolean { get; set; }

    public string? RawFragment { get; set; }

    public string? ExtractionRule { get; set; }

    public decimal Confidence { get; set; }

    public bool IsUnknown { get; set; }

    public AttributeSource Source { get; set; }

    public int? SetBy { get; set; }

    public DateTime? SetAt { get; set; }

    public int NormalizationVersion { get; set; }
}

public sealed class SupplierProductIdentifier
{
    public int SupplierProductId { get; set; }

    public SupplierProduct? SupplierProduct { get; set; }

    public IdentifierType Type { get; set; }

    public string Value { get; set; } = "";

    public string? Brand { get; set; }

    public string? SourceColumn { get; set; }

    public bool IsValid { get; set; }

    public string? ValidationMessage { get; set; }
}
