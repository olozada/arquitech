using System.Linq.Expressions;
using Arquitectos.Domain.Entidades;

namespace Arquitectos.Application.Actas;

public static class EstadoRevisionLinea
{
    public static readonly Expression<Func<ActaDetalle, bool>> Cuenta = detalle => detalle.Aprobado == true;

    public static string Texto(bool? aprobado) => aprobado switch
    {
        true => "Aprobada",
        false => "Rechazada",
        _ => "Pendiente"
    };
}
