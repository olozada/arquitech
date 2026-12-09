using System.ComponentModel.DataAnnotations;

namespace Arquitectos.Application.Almacenamiento;

public sealed class OpcionesAlmacenamiento
{
    public const string Seccion = "Almacenamiento";

    [Required]
    public string RutaBase { get; set; } = "datos";
}