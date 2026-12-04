using Arquitectos.Application.Actas;
using Arquitectos.Domain.Entidades;
using Arquitectos.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Arquitectos.Infrastructure.Actas;

internal static class ValidadorLineaActa
{
    public static async Task<string?> ValidarAsync(
        ArquitectosDbContext context,
        LineaActaSolicitud linea,
        CancellationToken cancellationToken)
    {
        if (!await Activo(context.Construcciones, linea.ConstruccionId, cancellationToken))
        {
            return CrearActaValidador.MensajeConstruccion;
        }

        if (!await Activo(context.Conceptos, linea.ConceptoId, cancellationToken))
        {
            return CrearActaValidador.MensajeConcepto;
        }

        if (linea.UnidadMedidaId is > 0 &&
            !await Activo(context.UnidadesMedida, linea.UnidadMedidaId.Value, cancellationToken))
        {
            return CrearActaValidador.MensajeUnidad;
        }

        if (linea.InsumoId is > 0 &&
            !await Activo(context.Insumos, linea.InsumoId.Value, cancellationToken))
        {
            return CrearActaValidador.MensajeInsumo;
        }

        if (linea.PresupuestoItemId is > 0)
        {
            var item = await context.Set<PresupuestoItem>()
                .Where(candidato => candidato.Id == linea.PresupuestoItemId)
                .Select(candidato => new
                {
                    candidato.Capitulo.Presupuesto.Estado,
                    candidato.Capitulo.Presupuesto.ConstruccionId
                })
                .FirstOrDefaultAsync(cancellationToken);
            var mismaObra = item is not null && item.ConstruccionId == linea.ConstruccionId;
            var aprobado = mismaObra && item!.Estado == EstadoPresupuesto.Aprobado;
            var cerradoSinCambiar = mismaObra
                && item!.Estado == EstadoPresupuesto.Cerrado
                && linea.Id is > 0
                && await context.ActaDetalles.AnyAsync(
                    detalle => detalle.Id == linea.Id && detalle.PresupuestoItemId == linea.PresupuestoItemId,
                    cancellationToken);
            if (!aprobado && !cerradoSinCambiar)
            {
                return CrearActaValidador.MensajePresupuesto;
            }
        }

        if (decimal.Round(linea.Cantidad, 4, MidpointRounding.AwayFromZero) <= 0)
        {
            return CrearActaValidador.MensajeCantidad;
        }

        if (decimal.Round(linea.Precio, 2, MidpointRounding.AwayFromZero) < 0)
        {
            return CrearActaValidador.MensajePrecio;
        }

        if ((linea.Descripcion ?? "").Trim().Length > 500)
        {
            return CrearActaValidador.MensajeDescripcionLarga;
        }

        return null;
    }

    private static Task<bool> Activo<TEntidad>(IQueryable<TEntidad> consulta, int id, CancellationToken cancellationToken)
        where TEntidad : class, ICatalogo =>
        consulta.AnyAsync(entidad => entidad.Id == id && entidad.Activo, cancellationToken);
}
