namespace Arquitectos.Domain.Mpsi;

public sealed class ImportBatch
{
    public int Id { get; set; }

    public int SupplierId { get; set; }

    public Supplier? Supplier { get; set; }

    public string OriginalFileName { get; set; } = "";

    public string FileHash { get; set; } = "";

    public string? SheetName { get; set; }

    public int? HeaderRowNumber { get; set; }

    public string? ColumnMappingJson { get; set; }

    public DateTime ImportedAt { get; set; }

    public int ImportedBy { get; set; }

    public ImportBatchStatus Status { get; set; }

    public int TotalRows { get; set; }

    public int ValidRows { get; set; }

    public int ErrorRows { get; set; }

    public int DuplicateRows { get; set; }

    public int SkippedRows { get; set; }

    public string? ErrorSummary { get; set; }

    public string? CorrelationId { get; set; }
}

public sealed class ImportRow
{
    public int Id { get; set; }

    public int ImportBatchId { get; set; }

    public ImportBatch? ImportBatch { get; set; }

    public int RowNumber { get; set; }

    public string? RawCode { get; set; }

    public string? RawDescription { get; set; }

    public string? RawUnit { get; set; }

    public string? RawPrice { get; set; }

    public string? RawPayloadJson { get; set; }

    public ImportRowResult? Result { get; set; }
}

public sealed class ImportRowResult
{
    public int ImportRowId { get; set; }

    public ImportRow? ImportRow { get; set; }

    public ValidationStatus ValidationStatus { get; set; }

    public string? ValidationMessage { get; set; }

    public decimal? OriginalParsedPrice { get; set; }

    public decimal? ParsedPrice { get; set; }

    public bool RequiredConfirmation { get; set; }

    public ConfirmationStatus ConfirmationStatus { get; set; }

    public int? ConfirmedBy { get; set; }

    public DateTime? ConfirmedAt { get; set; }

    public string? ConfirmationReason { get; set; }

    public UnitResolutionStatus UnitResolutionStatus { get; set; }

    public int? ResolvedUnitId { get; set; }

    public UnitOfMeasure? ResolvedUnit { get; set; }

    public int? SupplierProductId { get; set; }

    public SupplierProduct? SupplierProduct { get; set; }

    public DateTime? ProcessedAt { get; set; }
}

public sealed class ProductPrice
{
    public int Id { get; set; }

    public int SupplierProductId { get; set; }

    public SupplierProduct? SupplierProduct { get; set; }

    public int ImportBatchId { get; set; }

    public ImportBatch? ImportBatch { get; set; }

    public int ImportRowId { get; set; }

    public ImportRow? ImportRow { get; set; }

    public decimal RawUnitPrice { get; set; }

    public string CurrencyCode { get; set; } = "COP";

    public string RawUnitText { get; set; } = "";

    public int? SupplierUnitId { get; set; }

    public UnitOfMeasure? SupplierUnit { get; set; }

    public PriceConfirmationStatus PriceConfirmationStatus { get; set; }

    public decimal? PackageQuantity { get; set; }

    public bool? TaxIncluded { get; set; }

    public decimal? TaxRate { get; set; }

    public decimal? FreightAmount { get; set; }

    public FreightBasis? FreightBasis { get; set; }

    public decimal? FreightReferenceQuantity { get; set; }

    public DateTime? EffectiveDate { get; set; }

    public DateTime CapturedAt { get; set; }

    public decimal? NormalizedUnitPrice { get; set; }

    public int? NormalizedUnitId { get; set; }

    public decimal? NetQuantity { get; set; }

    public string? PresentationFingerprint { get; set; }

    public NormalizationStatus NormalizationStatus { get; set; }

    public DateTime? NormalizedAt { get; set; }

    public int? NormalizationVersion { get; set; }
}

public sealed class ProcessingJob
{
    public int Id { get; set; }

    public JobType JobType { get; set; }

    public int TargetId { get; set; }

    public JobStatus Status { get; set; }

    public int Attempts { get; set; }

    public int MaxAttempts { get; set; } = 3;

    public DateTime? NextAttemptAt { get; set; }

    public string? LockedBy { get; set; }

    public DateTime? LockedAt { get; set; }

    public DateTime? LeaseExpiresAt { get; set; }

    public string? LastError { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? CompletedAt { get; set; }
}
