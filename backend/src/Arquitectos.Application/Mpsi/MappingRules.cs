using Arquitectos.Domain.Mpsi;

namespace Arquitectos.Application.Mpsi;

public sealed record ResultadoHoja(bool Aceptado, string? Codigo, bool Equivalente);

/// <summary>
/// Paso 1 de §5.14: solo se comparan referencias de la misma categoría hoja.
/// Hojas distintas son rechazo duro, no una relación de equivalentes.
/// </summary>
public static class MappingRules
{
    public const string CategoryMismatch = "CATEGORY_MISMATCH";
    public const string SinCategoria = "SIN_CATEGORIA";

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
}
