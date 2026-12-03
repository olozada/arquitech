using System.Text.Json.Serialization;
using Arquitectos.Domain.Mpsi;

namespace Arquitectos.Api.Configuracion;

public static class MpsiJson
{
    public static void Registrar(System.Text.Json.JsonSerializerOptions opciones)
    {
        opciones.Converters.Add(new JsonStringEnumConverter<ProductStatus>());
        opciones.Converters.Add(new JsonStringEnumConverter<UnitDimension>());
        opciones.Converters.Add(new JsonStringEnumConverter<EconomicDimension>());
        opciones.Converters.Add(new JsonStringEnumConverter<AttributeDataType>());
        opciones.Converters.Add(new JsonStringEnumConverter<AttributeRole>());
        opciones.Converters.Add(new JsonStringEnumConverter<CategorySource>());
        opciones.Converters.Add(new JsonStringEnumConverter<IdentityStatus>());
        opciones.Converters.Add(new JsonStringEnumConverter<ImportBatchStatus>());
        opciones.Converters.Add(new JsonStringEnumConverter<ValidationStatus>());
        opciones.Converters.Add(new JsonStringEnumConverter<ConfirmationStatus>());
        opciones.Converters.Add(new JsonStringEnumConverter<UnitResolutionStatus>());
        opciones.Converters.Add(new JsonStringEnumConverter<MappingStatus>());
        opciones.Converters.Add(new JsonStringEnumConverter<MappingType>());
        opciones.Converters.Add(new JsonStringEnumConverter<DecisionSource>());
        opciones.Converters.Add(new JsonStringEnumConverter<RelationType>());
        opciones.Converters.Add(new JsonStringEnumConverter<RelationshipStatus>());
        opciones.Converters.Add(new JsonStringEnumConverter<MatchRunStatus>());
        opciones.Converters.Add(new JsonStringEnumConverter<CriticalCompatibility>());
        opciones.Converters.Add(new JsonStringEnumConverter<PairCompatibility>());
        opciones.Converters.Add(new JsonStringEnumConverter<SuggestedRelation>());
        opciones.Converters.Add(new JsonStringEnumConverter<ConfidenceBand>());
        opciones.Converters.Add(new JsonStringEnumConverter<CandidateStatus>());
        opciones.Converters.Add(new JsonStringEnumConverter<EvaluationReason>());
        opciones.Converters.Add(new JsonStringEnumConverter<ClusterKind>());
        opciones.Converters.Add(new JsonStringEnumConverter<ClusterStatus>());
        opciones.Converters.Add(new JsonStringEnumConverter<MemberStatus>());
        opciones.Converters.Add(new JsonStringEnumConverter<PriceConfirmationStatus>());
        opciones.Converters.Add(new JsonStringEnumConverter<FreightBasis>());
        opciones.Converters.Add(new JsonStringEnumConverter<NormalizationStatus>());
        opciones.Converters.Add(new JsonStringEnumConverter<AttributeSource>());
        opciones.Converters.Add(new JsonStringEnumConverter<IdentifierType>());
        opciones.Converters.Add(new JsonStringEnumConverter<JobType>());
        opciones.Converters.Add(new JsonStringEnumConverter<JobStatus>());
    }
}
