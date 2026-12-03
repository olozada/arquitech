using Arquitectos.Domain.Mpsi;

namespace Arquitectos.Application.Mpsi;

public sealed record ResultadoHoja(bool Aceptado, string? Codigo, bool Equivalente);

/// <summary>
/// Reglas de §5.14: compatibilidad entre referencias/productos y aprobación de mappings.
/// </summary>
public static class MappingRules
{
    public const string CategoryMismatch = "CATEGORY_MISMATCH";
    public const string SinCategoria = "SIN_CATEGORIA";
    public const string CriticalConflict = "CRITICAL_CONFLICT";
    public const string CriticalUnknown = "CRITICAL_UNKNOWN";
    public const string NoncriticalBlockingDiff = "NONCRITICAL_BLOCKING_DIFF";
    public const string MappingTypeMismatch = "MAPPING_TYPE_MISMATCH";

    public static bool EsHoja(int categoriaId, IEnumerable<ProductCategory> categorias) =>
        categorias.All(categoria => categoria.ParentCategoryId != categoriaId);

    public static void ExigirHoja(int categoriaId, IEnumerable<ProductCategory> categorias)
    {
        if (!EsHoja(categoriaId, categorias))
        {
            throw new InvalidOperationException("El producto solo puede pertenecer a una categoría hoja.");
        }
    }

    public static ResultadoHoja CandidatoEntreHojas(int? categoriaA, int? categoriaB)
    {
        if (categoriaA is null || categoriaB is null)
        {
            return new ResultadoHoja(false, SinCategoria, false);
        }

        if (categoriaA != categoriaB)
        {
            return new ResultadoHoja(false, CategoryMismatch, false);
        }

        return new ResultadoHoja(true, null, true);
    }

    public static ResultadoCompatibilidad ValidatePairCompatibility(
        LadoHomologacion referenciaA,
        LadoHomologacion referenciaB,
        IEnumerable<SupplierProductIdentifier>? identificadoresA = null,
        IEnumerable<SupplierProductIdentifier>? identificadoresB = null)
    {
        var nucleo = EvaluarNucleo(referenciaA, referenciaB, out var critico, out var tipoPermitido, out var rechazo, out var faltantesCriticos, out var faltantes);
        var coincidenciaFuerte = false;
        string? advertencia = null;
        if (identificadoresA is not null && identificadoresB is not null
            && IdentificadoresFuertesMpsi.CoincidenIdentificadoresFuertes(identificadoresA, identificadoresB, out _))
        {
            coincidenciaFuerte = true;
            if (nucleo == PairCompatibility.Conflict)
            {
                advertencia = IdentificadoresFuertesMpsi.ContradiccionIdentificador;
            }
        }

        return new ResultadoCompatibilidad(
            nucleo,
            critico,
            rechazo,
            tipoPermitido,
            faltantesCriticos,
            faltantes,
            coincidenciaFuerte,
            advertencia);
    }

    public static ResultadoAprobacion ValidateMappingApproval(
        LadoHomologacion referencia,
        LadoHomologacion producto,
        MappingType tipoSolicitado)
    {
        var compatibilidad = ValidatePairCompatibility(referencia, producto);
        if (compatibilidad.CodigoRechazo is string codigo)
        {
            return new ResultadoAprobacion(false, codigo, compatibilidad.TipoPermitido, compatibilidad.AtributosCriticosFaltantes);
        }

        if (compatibilidad.TipoPermitido is not { } permitido || tipoSolicitado != permitido)
        {
            return new ResultadoAprobacion(false, MappingTypeMismatch, compatibilidad.TipoPermitido, compatibilidad.AtributosCriticosFaltantes);
        }

        return new ResultadoAprobacion(true, null, permitido, []);
    }

    public static LadoHomologacion DesdeAtributosExtraidos(int? categoryId, IEnumerable<AtributoExtraido> atributos, IEnumerable<ProductAttributeDefinition> definiciones)
    {
        var defsCategoria = DefinicionesDeCategoria(categoryId, definiciones);
        return new LadoHomologacion(categoryId, AtributosDesdeExtraidos(atributos, definiciones, categoryId), defsCategoria);
    }

    public static LadoHomologacion DesdeProducto(int categoryId, IEnumerable<ProductAttributeValue> valores, IEnumerable<ProductAttributeDefinition> definiciones)
    {
        var mapa = definiciones.Where(item => item.CategoryId == categoryId).ToDictionary(item => item.Code, item => item, StringComparer.OrdinalIgnoreCase);
        var lista = new List<ValorAtributoHomologacion>();
        foreach (var valor in valores)
        {
            if (valor.Attribute is null || !mapa.TryGetValue(valor.Attribute.Code, out var definicion))
            {
                continue;
            }

            lista.Add(new ValorAtributoHomologacion(
                definicion.Code,
                definicion.Role,
                definicion.IsCritical,
                definicion.AllowsVariant,
                definicion.MatchingWeight,
                valor.ValueText,
                valor.ValueDecimal,
                valor.ValueInteger,
                valor.ValueBoolean,
                false));
        }

        return new LadoHomologacion(categoryId, lista, DefinicionesDeCategoria(categoryId, definiciones));
    }

    private static IReadOnlyList<ProductAttributeDefinition> DefinicionesDeCategoria(int? categoryId, IEnumerable<ProductAttributeDefinition> definiciones) =>
        categoryId is int categoria
            ? definiciones.Where(item => item.CategoryId == categoria && item.IsActive).ToList()
            : [];

    private static IReadOnlyList<ValorAtributoHomologacion> AtributosDesdeExtraidos(
        IEnumerable<AtributoExtraido> atributos,
        IEnumerable<ProductAttributeDefinition> definiciones,
        int? categoryId)
    {
        var alcance = categoryId is int categoria
            ? definiciones.Where(item => item.CategoryId == categoria)
            : definiciones;
        var mapa = alcance.ToDictionary(item => item.Code, item => item, StringComparer.OrdinalIgnoreCase);
        var lista = new List<ValorAtributoHomologacion>();
        foreach (var atributo in atributos.Where(item => item.Role == AttributeRole.Identity))
        {
            if (!mapa.TryGetValue(atributo.Codigo, out var definicion))
            {
                continue;
            }

            lista.Add(new ValorAtributoHomologacion(
                definicion.Code,
                definicion.Role,
                definicion.IsCritical,
                definicion.AllowsVariant,
                definicion.MatchingWeight,
                atributo.ValueText,
                atributo.ValueDecimal,
                null,
                null,
                atributo.IsUnknown));
        }

        return lista;
    }

    private static PairCompatibility EvaluarNucleo(
        LadoHomologacion izquierda,
        LadoHomologacion derecha,
        out CriticalCompatibility critico,
        out MappingType? tipoPermitido,
        out string? codigoRechazo,
        out IReadOnlyList<string> faltantesCriticos,
        out IReadOnlyList<string> faltantes)
    {
        critico = CriticalCompatibility.Compatible;
        tipoPermitido = null;
        codigoRechazo = null;
        faltantesCriticos = [];
        faltantes = [];

        var hoja = CandidatoEntreHojas(izquierda.CategoryId, derecha.CategoryId);
        if (!hoja.Aceptado)
        {
            codigoRechazo = hoja.Codigo;
            critico = CriticalCompatibility.Conflict;
            return PairCompatibility.Conflict;
        }

        var identidadIzq = izquierda.Attributes.Where(item => item.Role == AttributeRole.Identity)
            .ToDictionary(item => item.Code, StringComparer.OrdinalIgnoreCase);
        var identidadDer = derecha.Attributes.Where(item => item.Role == AttributeRole.Identity)
            .ToDictionary(item => item.Code, StringComparer.OrdinalIgnoreCase);
        var definiciones = DefinicionesCompatibilidad(izquierda, derecha);
        var criticas = definiciones.Where(item => item.IsCritical && item.Role == AttributeRole.Identity).ToList();
        var marcaVariante = false;

        foreach (var definicion in criticas)
        {
            identidadIzq.TryGetValue(definicion.Code, out var a);
            identidadDer.TryGetValue(definicion.Code, out var b);
            var evaluableA = EsEvaluable(a);
            var evaluableB = EsEvaluable(b);
            if (!evaluableA || !evaluableB)
            {
                faltantesCriticos = faltantesCriticos.Append(definicion.Code).ToArray();
                continue;
            }

            if (!ValoresIguales(a!, b!))
            {
                codigoRechazo = CriticalConflict;
                critico = CriticalCompatibility.Conflict;
                return PairCompatibility.Conflict;
            }
        }

        var codigosNoCriticos = identidadIzq.Keys
            .Union(identidadDer.Keys, StringComparer.OrdinalIgnoreCase)
            .Where(codigo => !criticas.Any(item => item.Code.Equals(codigo, StringComparison.OrdinalIgnoreCase)))
            .ToList();

        foreach (var codigo in codigosNoCriticos)
        {
            identidadIzq.TryGetValue(codigo, out var a);
            identidadDer.TryGetValue(codigo, out var b);
            var criticoAtributo = a?.IsCritical == true || b?.IsCritical == true;
            if (criticoAtributo)
            {
                continue;
            }

            var evaluableA = EsEvaluable(a);
            var evaluableB = EsEvaluable(b);
            if (!evaluableA || !evaluableB)
            {
                if (!evaluableA ^ !evaluableB)
                {
                    faltantes = faltantes.Append(codigo).ToArray();
                }

                continue;
            }

            if (!ValoresIguales(a!, b!))
            {
                var permiteVariante = a!.AllowsVariant && b!.AllowsVariant;
                if (!permiteVariante)
                {
                    codigoRechazo = NoncriticalBlockingDiff;
                    critico = CriticalCompatibility.Conflict;
                    return PairCompatibility.Conflict;
                }

                marcaVariante = true;
            }
        }

        if (faltantesCriticos.Count > 0)
        {
            codigoRechazo = CriticalUnknown;
            critico = CriticalCompatibility.Unknown;
            return PairCompatibility.Unknown;
        }

        critico = CriticalCompatibility.Compatible;
        tipoPermitido = marcaVariante ? MappingType.Variant : MappingType.Exact;
        return marcaVariante ? PairCompatibility.Variant : PairCompatibility.Compatible;
    }

    private static IReadOnlyList<ProductAttributeDefinition> DefinicionesCompatibilidad(LadoHomologacion izquierda, LadoHomologacion derecha) =>
        izquierda.DefinicionesCategoria.Count > 0
            ? izquierda.DefinicionesCategoria
            : derecha.DefinicionesCategoria;

    private static bool EsEvaluable(ValorAtributoHomologacion? valor) =>
        valor is not null && !valor.IsUnknown && (valor.ValueText is not null || valor.ValueDecimal is not null || valor.ValueInteger is not null || valor.ValueBoolean is not null);

    private static bool ValoresIguales(ValorAtributoHomologacion a, ValorAtributoHomologacion b)
    {
        if (a.ValueText is not null || b.ValueText is not null)
        {
            return string.Equals(NormalizarTexto(a.ValueText), NormalizarTexto(b.ValueText), StringComparison.Ordinal);
        }

        if (a.ValueDecimal is not null || b.ValueDecimal is not null)
        {
            return a.ValueDecimal == b.ValueDecimal;
        }

        if (a.ValueInteger is not null || b.ValueInteger is not null)
        {
            return a.ValueInteger == b.ValueInteger;
        }

        return a.ValueBoolean == b.ValueBoolean;
    }

    private static string? NormalizarTexto(string? texto) =>
        string.IsNullOrWhiteSpace(texto) ? null : texto.Trim().ToLowerInvariant();
}