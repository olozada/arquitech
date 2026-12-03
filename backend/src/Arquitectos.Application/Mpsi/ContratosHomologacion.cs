using Arquitectos.Domain.Mpsi;

namespace Arquitectos.Application.Mpsi;

public sealed record AvisoNormalizacion(string Codigo, string Mensaje);

public sealed record AtributoExtraido(
    string Codigo,
    AttributeRole Role,
    string? ValueText,
    decimal? ValueDecimal,
    string? RawFragment,
    string? ExtractionRule,
    decimal Confidence,
    bool IsUnknown);

public sealed record ResultadoNormalizacion(
    string OriginalDescription,
    string SearchForm,
    string NormalizedDescription,
    IReadOnlyList<AvisoNormalizacion> Avisos,
    int? CategoryId,
    CategorySource CategorySource,
    string? CategoryRuleId,
    IReadOnlyList<AtributoExtraido> Attributes);

public sealed record ValorAtributoHomologacion(
    string Code,
    AttributeRole Role,
    bool IsCritical,
    bool AllowsVariant,
    decimal MatchingWeight,
    string? ValueText,
    decimal? ValueDecimal,
    int? ValueInteger,
    bool? ValueBoolean,
    bool IsUnknown);

public sealed record LadoHomologacion(
    int? CategoryId,
    IReadOnlyList<ValorAtributoHomologacion> Attributes,
    IReadOnlyList<ProductAttributeDefinition> DefinicionesCategoria);

public sealed record ResultadoCompatibilidad(
    PairCompatibility Compatibility,
    CriticalCompatibility CriticalCompatibility,
    string? CodigoRechazo,
    MappingType? TipoPermitido,
    IReadOnlyList<string> AtributosCriticosFaltantes,
    IReadOnlyList<string> AtributosFaltantes,
    bool CoincidenciaIdentificadorFuerte,
    string? AdvertenciaIdentificador);

public sealed record ResultadoAprobacion(
    bool Aceptado,
    string? CodigoRechazo,
    MappingType? TipoPermitido,
    IReadOnlyList<string> AtributosCriticosFaltantes);