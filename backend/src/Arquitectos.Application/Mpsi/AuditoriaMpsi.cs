using System.Text.Json;
using Arquitectos.Domain.Entidades;

namespace Arquitectos.Application.Mpsi;

/// <summary>
/// Operaciones de §5.19. Van dentro de CambiosJson, no en <c>Auditoria.Accion</c>,
/// porque esa columna sigue siendo <c>nvarchar(20)</c> y varios nombres no caben.
/// </summary>
public static class OperacionMpsi
{
    public const string AprobarMapping = "AprobarMapping";
    public const string RechazarMapping = "RechazarMapping";
    public const string CrearProducto = "CrearProducto";
    public const string ActivarProducto = "ActivarProducto";
    public const string DeprecarProducto = "DeprecarProducto";
    public const string CambioIdentidad = "CambioIdentidad";
    public const string ImportacionForzada = "ImportacionForzada";
    public const string CambioConfigMatching = "CambioConfigMatching";
    public const string ReintentoManual = "ReintentoManual";

    public static readonly string[] Todas =
    [
        AprobarMapping,
        RechazarMapping,
        CrearProducto,
        ActivarProducto,
        DeprecarProducto,
        CambioIdentidad,
        ImportacionForzada,
        CambioConfigMatching,
        ReintentoManual
    ];
}

public static class AuditoriaMpsi
{
    public const string PropiedadOperacion = "operacion";
    public const string PropiedadCorrelationId = "correlationId";

    public static AccionAuditoria Accion(string operacion) => operacion switch
    {
        OperacionMpsi.AprobarMapping => AccionAuditoria.Aprobar,
        OperacionMpsi.RechazarMapping => AccionAuditoria.Rechazar,
        OperacionMpsi.CrearProducto => AccionAuditoria.Crear,
        OperacionMpsi.ImportacionForzada => AccionAuditoria.Importar,
        OperacionMpsi.ActivarProducto or OperacionMpsi.DeprecarProducto
            or OperacionMpsi.CambioIdentidad or OperacionMpsi.CambioConfigMatching
            or OperacionMpsi.ReintentoManual => AccionAuditoria.Modificar,
        _ => throw new ArgumentException("La operación no está en la lista de §5.19.", nameof(operacion))
    };

    public static string Cambios(string operacion, string correlationId)
    {
        if (!OperacionMpsi.Todas.Contains(operacion, StringComparer.Ordinal))
        {
            throw new ArgumentException("La operación no está en la lista de §5.19.", nameof(operacion));
        }

        if (string.IsNullOrWhiteSpace(correlationId) || correlationId.Length > 64)
        {
            throw new ArgumentException("El id de correlación es obligatorio y de hasta 64 caracteres.", nameof(correlationId));
        }

        return JsonSerializer.Serialize(new Dictionary<string, string>
        {
            [PropiedadOperacion] = operacion,
            [PropiedadCorrelationId] = correlationId
        });
    }
}
