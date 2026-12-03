namespace Arquitectos.Domain.Mpsi;

public sealed class ProductMapping
{
    public int Id { get; set; }

    public int SupplierProductId { get; set; }

    public SupplierProduct? SupplierProduct { get; set; }

    public int ProductId { get; set; }

    public Product? Product { get; set; }

    public MappingStatus MappingStatus { get; set; }

    public MappingType MappingType { get; set; }

    public string? PresentationJson { get; set; }

    public decimal? Score { get; set; }

    public int? SourceMatchCandidateId { get; set; }

    public DecisionSource DecisionSource { get; set; }

    public int? ApprovedBy { get; set; }

    public DateTime? ApprovedAt { get; set; }

    public string? Reason { get; set; }

    public byte[] RowVersion { get; set; } = [];

    public DateTime CreatedAt { get; set; }
}

public sealed class ProductRelationship
{
    public int Id { get; set; }

    public int ProductId { get; set; }

    public Product? Product { get; set; }

    public int RelatedProductId { get; set; }

    public Product? RelatedProduct { get; set; }

    public RelationType RelationType { get; set; }

    public bool IsBidirectional { get; set; }

    public string? Reason { get; set; }

    public int ApprovedBy { get; set; }

    public DateTime ApprovedAt { get; set; }

    public RelationshipStatus Status { get; set; }

    public DateTime CreatedAt { get; set; }
}

public sealed class MatchRun
{
    public int Id { get; set; }

    public DateTime StartedAt { get; set; }

    public DateTime? CompletedAt { get; set; }

    public int TriggeredBy { get; set; }

    public string Scope { get; set; } = "";

    public int ConfigVersion { get; set; }

    public int NormalizationVersion { get; set; }

    public string ThresholdsJson { get; set; } = "";

    public string WeightsJson { get; set; } = "";

    public MatchRunStatus Status { get; set; }
}

public sealed class MatchCandidate
{
    public int Id { get; set; }

    public int MatchRunId { get; set; }

    public MatchRun? MatchRun { get; set; }

    public int SupplierProductId { get; set; }

    public SupplierProduct? SupplierProduct { get; set; }

    public int? CandidateProductId { get; set; }

    public Product? CandidateProduct { get; set; }

    public int? CandidateSupplierProductId { get; set; }

    public SupplierProduct? CandidateSupplierProduct { get; set; }

    public int? MatchClusterId { get; set; }

    public MatchCluster? MatchCluster { get; set; }

    public int RankFromSource { get; set; }

    public int? RankFromCandidate { get; set; }

    public decimal TextScore { get; set; }

    public decimal? AttributeScore { get; set; }

    public decimal FinalScore { get; set; }

    public CriticalCompatibility CriticalCompatibility { get; set; }

    public PairCompatibility PairCompatibility { get; set; }

    public SuggestedRelation SuggestedRelation { get; set; }

    public ConfidenceBand ConfidenceBand { get; set; }

    public string ExplanationJson { get; set; } = "";

    public CandidateStatus Status { get; set; }

    public EvaluationReason EvaluationReason { get; set; }

    public bool InboxVisibleFromSource { get; set; }

    public bool InboxVisibleFromCandidate { get; set; }

    public DateTime GeneratedAt { get; set; }
}

public sealed class MatchCluster
{
    public int Id { get; set; }

    public int MatchRunId { get; set; }

    public MatchRun? MatchRun { get; set; }

    public int CategoryId { get; set; }

    public ProductCategory? Category { get; set; }

    public string? ProposedName { get; set; }

    public string ProposedAttributesJson { get; set; } = "[]";

    public ClusterKind ClusterKind { get; set; }

    public decimal? MinPairScore { get; set; }

    public string CompatibilityMatrixJson { get; set; } = "[]";

    public ClusterStatus Status { get; set; }

    public int? ResultProductId { get; set; }

    public Product? ResultProduct { get; set; }

    public int? ReviewedBy { get; set; }

    public DateTime? ReviewedAt { get; set; }

    public byte[] RowVersion { get; set; } = [];

    public ICollection<MatchClusterMember> Members { get; } = [];
}

public sealed class MatchClusterMember
{
    public int MatchClusterId { get; set; }

    public MatchCluster? MatchCluster { get; set; }

    public int SupplierProductId { get; set; }

    public SupplierProduct? SupplierProduct { get; set; }

    public int SupplierId { get; set; }

    public Supplier? Supplier { get; set; }

    public MemberStatus MemberStatus { get; set; }

    public int? AlternativeClusterId { get; set; }

    public MatchCluster? AlternativeCluster { get; set; }

    public bool IsOpen { get; set; }
}

public sealed class MatchRejection
{
    public int Id { get; set; }

    public int SupplierProductId { get; set; }

    public SupplierProduct? SupplierProduct { get; set; }

    public int? TargetProductId { get; set; }

    public Product? TargetProduct { get; set; }

    public int? TargetSupplierProductId { get; set; }

    public SupplierProduct? TargetSupplierProduct { get; set; }

    public string SourceApprovalFingerprint { get; set; } = "";

    public string TargetApprovalFingerprint { get; set; } = "";

    public int NormalizationVersion { get; set; }

    public int RejectedBy { get; set; }

    public DateTime RejectedAt { get; set; }

    public string Reason { get; set; } = "";
}
