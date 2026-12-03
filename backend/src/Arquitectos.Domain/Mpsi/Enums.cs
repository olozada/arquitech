namespace Arquitectos.Domain.Mpsi;

public enum ProductStatus
{
    Draft = 1,
    PendingApproval = 2,
    Active = 3,
    Deprecated = 4
}

public enum UnitDimension
{
    Count = 1,
    Mass = 2,
    Length = 3,
    Volume = 4,
    Package = 5
}

public enum EconomicDimension
{
    Mass = 1,
    Length = 2,
    Volume = 3,
    Count = 4
}

public enum AttributeDataType
{
    Text = 1,
    Decimal = 2,
    Integer = 3,
    Boolean = 4
}

public enum AttributeRole
{
    Identity = 1,
    Presentation = 2
}

public enum CategorySource
{
    Rule = 1,
    Human = 2,
    None = 3
}

public enum IdentityStatus
{
    Stable = 1,
    IdentityChanged = 2
}

public enum ImportBatchStatus
{
    Uploaded = 1,
    Validating = 2,
    Ready = 3,
    Processing = 4,
    Completed = 5,
    Failed = 6,
    Duplicate = 7,
    Cancelled = 8
}

public enum ValidationStatus
{
    Valid = 1,
    Invalid = 2,
    Duplicate = 3,
    Skipped = 4
}

public enum ConfirmationStatus
{
    NotRequired = 1,
    Pending = 2,
    Confirmed = 3,
    Corrected = 4
}

public enum UnitResolutionStatus
{
    Pending = 1,
    Resolved = 2
}

public enum MappingStatus
{
    Suggested = 1,
    Approved = 2,
    Rejected = 3,
    Superseded = 4
}

public enum MappingType
{
    Exact = 1,
    Variant = 2
}

public enum DecisionSource
{
    Human = 1,
    Rule = 2
}

public enum RelationType
{
    Substitute = 1,
    Compatible = 2
}

public enum RelationshipStatus
{
    Active = 1,
    Inactive = 2
}

public enum MatchRunStatus
{
    Running = 1,
    Completed = 2,
    Failed = 3
}

public enum CriticalCompatibility
{
    Compatible = 1,
    Conflict = 2,
    Unknown = 3
}

public enum PairCompatibility
{
    Compatible = 1,
    Variant = 2,
    Unknown = 3,
    Conflict = 4
}

public enum SuggestedRelation
{
    Exact = 1,
    Variant = 2,
    Substitute = 3,
    Compatible = 4,
    None = 5
}

public enum ConfidenceBand
{
    High = 1,
    Review = 2,
    Low = 3
}

public enum CandidateStatus
{
    Pending = 1,
    Accepted = 2,
    Rejected = 3,
    Expired = 4,
    Suppressed = 5
}

public enum EvaluationReason
{
    TopN = 1,
    ClusterCheck = 2
}

public enum ClusterKind
{
    Single = 1,
    Multi = 2
}

public enum ClusterStatus
{
    Pending = 1,
    Approved = 2,
    Rejected = 3,
    Expired = 4
}

public enum MemberStatus
{
    Proposed = 1,
    Accepted = 2,
    Removed = 3
}

public enum PriceConfirmationStatus
{
    NotRequired = 1,
    Confirmed = 2,
    Corrected = 3
}

public enum FreightBasis
{
    PerPurchaseUnit = 1,
    PerOrder = 2,
    PerBaseUnit = 3
}

public enum NormalizationStatus
{
    Normalized = 1,
    NotConvertible = 2,
    MissingEconomicAttribute = 3,
    PendingUnit = 4,
    NotMapped = 5
}

public enum AttributeSource
{
    Extracted = 1,
    Human = 2
}

public enum IdentifierType
{
    Gtin = 1,
    Mpn = 2
}

public enum JobType
{
    ImportBatch = 1,
    MatchRun = 2,
    UnitReprocess = 3,
    RulesRecompute = 4
}

public enum JobStatus
{
    Queued = 1,
    Running = 2,
    Succeeded = 3,
    FailedRetryable = 4,
    FailedFatal = 5
}
