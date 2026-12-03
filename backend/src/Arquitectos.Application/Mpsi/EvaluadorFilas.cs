using Arquitectos.Domain.Mpsi;

namespace Arquitectos.Application.Mpsi;

public sealed record FilaEntrada(
    int Numero,
    string? Codigo,
    string? Descripcion,
    string? Unidad,
    string? PrecioTexto,
    decimal? PrecioNativo,
    string? PayloadJson,
    bool FormulaSinValor,
    bool TieneFormula);

public sealed record FilaEvaluada(
    int Numero,
    string? Codigo,
    string? Descripcion,
    string? Unidad,
    string? PrecioTexto,
    string? PayloadJson,
    ValidationStatus Estado,
    string? Mensaje,
    decimal? PrecioOriginal,
    decimal? PrecioVigente,
    bool RequiereConfirmacion,
    ConfirmationStatus Confirmacion,
    UnitResolutionStatus UnidadEstado,
    int? UnidadId);

public static class EvaluadorFilas
{
    public static IReadOnlyList<FilaEvaluada> Evaluar(
        IReadOnlyList<FilaEntrada> filas,
        IReadOnlyDictionary<string, int> unidades)
    {
        var vistos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var resultado = new List<FilaEvaluada>(filas.Count);
        foreach (var fila in filas)
        {
            resultado.Add(EvaluarUna(fila, unidades, vistos));
        }

        return resultado;
    }

    private static FilaEvaluada EvaluarUna(
        FilaEntrada fila,
        IReadOnlyDictionary<string, int> unidades,
        HashSet<string> vistos)
    {
        if (Vacia(fila))
        {
            return Cerrar(fila, ValidationStatus.Skipped, null, null, false, ConfirmationStatus.NotRequired, UnitResolutionStatus.Pending, null);
        }

        if (fila.FormulaSinValor)
        {
            return Cerrar(fila, ValidationStatus.Invalid, "FORMULA_WITHOUT_VALUE", null, false, ConfirmationStatus.NotRequired, UnitResolutionStatus.Pending, null);
        }

        if (string.IsNullOrWhiteSpace(fila.Codigo) || string.IsNullOrWhiteSpace(fila.Descripcion))
        {
            return Cerrar(fila, ValidationStatus.Invalid, "Código y descripción son obligatorios.", null, false, ConfirmationStatus.NotRequired, UnitResolutionStatus.Pending, null);
        }

        var precio = fila.PrecioNativo is decimal nativo ? PrecioEsCo.LeerNativo(nativo) : PrecioEsCo.Leer(fila.PrecioTexto);
        if (precio.Clase == ClasePrecio.Invalido)
        {
            return Cerrar(fila, ValidationStatus.Invalid, "El precio no es un número válido.", null, false, ConfirmationStatus.NotRequired, UnitResolutionStatus.Pending, null);
        }

        var codigo = fila.Codigo.Trim();
        if (!vistos.Add(codigo))
        {
            return Cerrar(fila, ValidationStatus.Duplicate, "Código repetido en el archivo.", precio.Valor, false, ConfirmationStatus.NotRequired, UnitResolutionStatus.Pending, null);
        }

        var (unidadId, pendiente) = Resolver(fila.Unidad, unidades);
        var aviso = precio.Aviso;
        if (fila.TieneFormula)
        {
            aviso = aviso is null ? "FORMULA_CELL" : aviso + ";FORMULA_CELL";
        }

        var ambigua = precio.Clase == ClasePrecio.Ambiguo;
        return Cerrar(
            fila,
            ValidationStatus.Valid,
            aviso,
            precio.Valor,
            ambigua,
            ambigua ? ConfirmationStatus.Pending : ConfirmationStatus.NotRequired,
            pendiente ? UnitResolutionStatus.Pending : UnitResolutionStatus.Resolved,
            unidadId);
    }

    public static (int? UnidadId, bool Pendiente) Resolver(string? texto, IReadOnlyDictionary<string, int> unidades)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            return (null, true);
        }

        var clave = texto.Trim().ToLowerInvariant();
        return unidades.TryGetValue(clave, out var id) ? (id, false) : (null, true);
    }

    private static bool Vacia(FilaEntrada fila) =>
        string.IsNullOrWhiteSpace(fila.Codigo)
        && string.IsNullOrWhiteSpace(fila.Descripcion)
        && string.IsNullOrWhiteSpace(fila.Unidad)
        && string.IsNullOrWhiteSpace(fila.PrecioTexto)
        && fila.PrecioNativo is null;

    private static FilaEvaluada Cerrar(
        FilaEntrada fila,
        ValidationStatus estado,
        string? mensaje,
        decimal? precio,
        bool confirmar,
        ConfirmationStatus confirmacion,
        UnitResolutionStatus unidadEstado,
        int? unidadId) =>
        new(
            fila.Numero,
            fila.Codigo?.Trim(),
            fila.Descripcion?.Trim(),
            fila.Unidad?.Trim(),
            fila.PrecioTexto,
            fila.PayloadJson,
            estado,
            mensaje,
            precio,
            precio,
            confirmar,
            confirmacion,
            unidadEstado,
            unidadId);
}
