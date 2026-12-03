namespace Arquitectos.Domain.Mpsi;

public sealed class ProductCategory
{
    public int Id { get; set; }

    public int? ParentCategoryId { get; set; }

    public ProductCategory? Parent { get; set; }

    public string Name { get; set; } = "";

    public string? Code { get; set; }

    public bool UnitIsIdentity { get; set; }

    public bool IsActive { get; set; } = true;

    public ICollection<ProductCategory> Children { get; } = [];
}

public sealed class UnitOfMeasure
{
    public int Id { get; set; }

    public string Code { get; set; } = "";

    public string Name { get; set; } = "";

    public UnitDimension Dimension { get; set; }

    public bool IsActive { get; set; } = true;
}

public sealed class UnitAlias
{
    public int Id { get; set; }

    public string Alias { get; set; } = "";

    public int UnitId { get; set; }

    public UnitOfMeasure? Unit { get; set; }
}

public sealed class UnitConversion
{
    public int Id { get; set; }

    public int FromUnitId { get; set; }

    public UnitOfMeasure? FromUnit { get; set; }

    public int ToUnitId { get; set; }

    public UnitOfMeasure? ToUnit { get; set; }

    public decimal Factor { get; set; }

    public int? CategoryId { get; set; }

    public ProductCategory? Category { get; set; }

    public int? ProductId { get; set; }

    public Product? Product { get; set; }

    public bool IsActive { get; set; } = true;
}

public sealed class CategoryAllowedDimension
{
    public int CategoryId { get; set; }

    public ProductCategory? Category { get; set; }

    public UnitDimension Dimension { get; set; }

    public bool IsActive { get; set; } = true;
}

public sealed class CatalogState
{
    public int Id { get; set; }

    public int ConfigVersion { get; set; }

    public int NormalizationVersion { get; set; }

    public byte[] RowVersion { get; set; } = [];
}

public sealed class ProductAttributeDefinition
{
    public int Id { get; set; }

    public int CategoryId { get; set; }

    public ProductCategory? Category { get; set; }

    public string Code { get; set; } = "";

    public string Name { get; set; } = "";

    public AttributeDataType DataType { get; set; }

    public int? UnitId { get; set; }

    public UnitOfMeasure? Unit { get; set; }

    public AttributeRole Role { get; set; }

    public bool IsCritical { get; set; }

    public decimal MatchingWeight { get; set; } = 1;

    public bool AllowsVariant { get; set; }

    public bool IsEconomicInput { get; set; }

    public EconomicDimension? EconomicDimension { get; set; }

    public bool IsRequiredForApproval { get; set; }

    public string? AllowedValuesJson { get; set; }

    public bool IsActive { get; set; } = true;
}

public sealed class Product
{
    public int Id { get; set; }

    public string OfficialCode { get; set; } = "";

    public string Name { get; set; } = "";

    public string? Description { get; set; }

    public int CategoryId { get; set; }

    public ProductCategory? Category { get; set; }

    public int BaseUnitId { get; set; }

    public UnitOfMeasure? BaseUnit { get; set; }

    public ProductStatus Status { get; set; }

    public byte[] RowVersion { get; set; } = [];

    public DateTime CreatedAt { get; set; }

    public int CreatedBy { get; set; }

    public DateTime? UpdatedAt { get; set; }

    public int? UpdatedBy { get; set; }

    public ICollection<ProductAttributeValue> Attributes { get; } = [];
}

public sealed class ProductAttributeValue
{
    public int ProductId { get; set; }

    public Product? Product { get; set; }

    public int AttributeId { get; set; }

    public ProductAttributeDefinition? Attribute { get; set; }

    public string? ValueText { get; set; }

    public decimal? ValueDecimal { get; set; }

    public int? ValueInteger { get; set; }

    public bool? ValueBoolean { get; set; }
}
