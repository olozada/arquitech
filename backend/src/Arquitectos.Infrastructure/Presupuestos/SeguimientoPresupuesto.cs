using System.Text.Json;
using Arquitectos.Application.Auditoria;
using Arquitectos.Application.Presupuestos;
using Arquitectos.Application.Usuarios;
using Arquitectos.Domain.Entidades;
using Arquitectos.Infrastructure.Auditoria;
using Arquitectos.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Arquitectos.Infrastructure.Presupuestos;

public sealed partial class PresupuestoServicio
{
    public async Task<ResultadoOperacion<SeguimientoDto>> SeguimientoAsync(int id, int usuarioId, CancellationToken cancellationToken)
    {
        var presupuesto = await CargarAsync(id, cancellationToken);
        if (presupuesto is null)
        {
            return ResultadoOperacion<SeguimientoDto>.NoEncontrado("No se encontró el presupuesto.");
        }

        if (presupuesto.EsPlantilla)
        {
            return ResultadoOperacion<SeguimientoDto>.Validacion("Una plantilla no tiene seguimiento.");
        }

        if (!await PuedeVerAsync(usuarioId, presupuesto.ConstruccionId, cancellationToken))
        {
            return ResultadoOperacion<SeguimientoDto>.Prohibido("No tiene acceso a este presupuesto.");
        }

        var items = presupuesto.Capitulos.SelectMany(capitulo => capitulo.Items).ToList();
        var ejecutado = await _context.ActaDetalles.AsNoTracking()
            .Where(detalle => detalle.Aprobado == true && detalle.PresupuestoItemId != null && items.Select(item => item.Id).Contains(detalle.PresupuestoItemId!.Value))
            .Select(detalle => new { detalle.PresupuestoItemId, detalle.Cantidad, detalle.Subtotal, detalle.Acta.FechaFinal })
            .ToListAsync(cancellationToken);
        var porItem = ejecutado.GroupBy(linea => linea.PresupuestoItemId!.Value)
            .ToDictionary(grupo => grupo.Key, grupo => (Cantidad: grupo.Sum(linea => linea.Cantidad), Valor: grupo.Sum(linea => linea.Subtotal)));
        var idsActuales = items.Select(item => item.Id).ToList();
        var mapa = await ReasignacionLineasPresupuesto.MapaHaciaAsync(_context, presupuesto.Id, cancellationToken);
        var fueraDeVersion = await _context.ActaDetalles.AsNoTracking()
            .Where(detalle => detalle.Aprobado == true
                && detalle.PresupuestoItemId != null
                && detalle.ConstruccionId == presupuesto.ConstruccionId
                && !idsActuales.Contains(detalle.PresupuestoItemId.Value))
            .Select(detalle => new
            {
                detalle.PresupuestoItemId,
                detalle.Cantidad,
                detalle.Subtotal,
                detalle.Precio,
                detalle.Acta.FechaFinal,
                Codigo = detalle.PresupuestoItem!.Codigo,
                Descripcion = detalle.PresupuestoItem.Descripcion,
                Unidad = detalle.PresupuestoItem.Unidad
            })
            .ToListAsync(cancellationToken);
        var heredadas = new List<(int DestinoId, decimal Cantidad, decimal Subtotal, DateOnly FechaFinal)>();
        var lineasRetiradas = new List<(int? PresupuestoItemId, decimal Cantidad, decimal Subtotal, decimal Precio, DateOnly FechaFinal, string Codigo, string Descripcion, string Unidad)>();
        foreach (var linea in fueraDeVersion)
        {
            if (mapa.TryGetValue(linea.PresupuestoItemId!.Value, out var destino) && idsActuales.Contains(destino))
            {
                heredadas.Add((destino, linea.Cantidad, linea.Subtotal, linea.FechaFinal));
                continue;
            }

            lineasRetiradas.Add((linea.PresupuestoItemId, linea.Cantidad, linea.Subtotal, linea.Precio, linea.FechaFinal, linea.Codigo, linea.Descripcion, linea.Unidad));
        }

        foreach (var grupo in heredadas.GroupBy(linea => linea.DestinoId))
        {
            var actual = porItem.GetValueOrDefault(grupo.Key);
            porItem[grupo.Key] = (actual.Cantidad + grupo.Sum(linea => linea.Cantidad), actual.Valor + grupo.Sum(linea => linea.Subtotal));
        }

        var recibidoPorItem = new Dictionary<int, decimal>();
        var sueltosRecepcion = new List<(int? ItemId, string Codigo, string Descripcion, string Unidad, decimal Valor)>();
        if (presupuesto.ConstruccionId is int obraId)
        {
            var filasRecepcion = await _context.Set<RecepcionDetalle>().AsNoTracking()
                .Where(detalle => detalle.OrdenCompraDetalleId != null
                    && detalle.OrdenCompraDetalle!.ConstruccionId == obraId
                    && detalle.OrdenCompraDetalle.OrdenCompra.Estado != EstadoOrdenCompra.Anulada)
                .Select(detalle => new
                {
                    detalle.OrdenCompraDetalle!.PresupuestoItemId,
                    Valor = detalle.CantidadConforme * detalle.OrdenCompraDetalle.PrecioPactado,
                    Codigo = detalle.OrdenCompraDetalle.PresupuestoItem != null ? detalle.OrdenCompraDetalle.PresupuestoItem.Codigo : "",
                    Descripcion = detalle.OrdenCompraDetalle.Descripcion,
                    Unidad = detalle.OrdenCompraDetalle.PresupuestoItem != null ? detalle.OrdenCompraDetalle.PresupuestoItem.Unidad : ""
                })
                .ToListAsync(cancellationToken);
            foreach (var fila in filasRecepcion)
            {
                var destino = DestinoRecibido(fila.PresupuestoItemId, idsActuales, mapa);
                if (destino is int itemId)
                {
                    recibidoPorItem[itemId] = recibidoPorItem.GetValueOrDefault(itemId) + fila.Valor;
                    continue;
                }

                sueltosRecepcion.Add((fila.PresupuestoItemId, fila.Codigo, fila.Descripcion, fila.Unidad, fila.Valor));
            }
        }

        var filas = new List<SeguimientoFilaDto>();
        var capitulos = new List<SeguimientoFilaDto>();
        foreach (var capitulo in presupuesto.Capitulos.OrderBy(item => item.Orden))
        {
            decimal cantidadPres = 0, cantidadEje = 0, valorPres = 0, valorEje = 0, proyeccion = 0, material = 0;
            foreach (var item in capitulo.Items.OrderBy(fila => fila.Orden))
            {
                var eje = porItem.GetValueOrDefault(item.Id);
                var seguimiento = CalculadoraPresupuesto.Seguimiento(
                    item.Cantidad,
                    item.ValorMaterialUnitario + item.ValorManoObraUnitario,
                    eje.Cantidad,
                    eje.Valor);
                var materialItem = recibidoPorItem.GetValueOrDefault(item.Id);
                filas.Add(Fila(item.Id, capitulo.Id, capitulo.Nombre, item.Codigo, item.Descripcion, item.Unidad, seguimiento, materialItem));
                cantidadPres += seguimiento.CantidadPresupuestada;
                cantidadEje += seguimiento.CantidadEjecutada;
                valorPres += seguimiento.ValorPresupuestado;
                valorEje += seguimiento.ValorEjecutado;
                proyeccion += seguimiento.ProyeccionCierre;
                material += materialItem;
            }

            capitulos.Add(new SeguimientoFilaDto(
                null,
                capitulo.Id,
                capitulo.Nombre,
                capitulo.Numero.ToString(),
                capitulo.Nombre,
                "",
                cantidadPres,
                cantidadEje,
                cantidadPres == 0 ? 0 : cantidadEje / cantidadPres,
                valorPres,
                valorEje,
                valorPres == 0 ? 0 : valorEje / valorPres,
                valorPres - valorEje,
                0,
                cantidadEje == 0 ? 0 : valorEje / cantidadEje,
                proyeccion,
                material));
        }

        var sueltos = await _context.ActaDetalles.AsNoTracking()
            .Where(detalle => detalle.Aprobado == true && detalle.PresupuestoItemId == null && detalle.ConstruccionId == presupuesto.ConstruccionId)
            .Select(detalle => new { detalle.Concepto.Descripcion, detalle.Cantidad, detalle.Precio, detalle.Subtotal, detalle.Acta.FechaFinal, detalle.NumeroActa, detalle.MotivoNoPresupuestado })
            .ToListAsync(cancellationToken);
        var retirados = lineasRetiradas
            .GroupBy(linea => linea.PresupuestoItemId!.Value)
            .Select(grupo =>
            {
                var cantidad = grupo.Sum(linea => linea.Cantidad);
                var valor = grupo.Sum(linea => linea.Subtotal);
                var primero = grupo.First();
                return new SeguimientoFilaDto(
                    grupo.Key,
                    null,
                    "Ejecutado de ítems retirados",
                    primero.Codigo,
                    primero.Descripcion,
                    primero.Unidad,
                    0,
                    cantidad,
                    0,
                    0,
                    valor,
                    0,
                    -valor,
                    0,
                    cantidad == 0 ? 0 : valor / cantidad,
                    valor);
            })
            .ToList();

        var noPresupuestados = sueltos.Select(linea => new SeguimientoFilaDto(
            null,
            null,
            "",
            linea.NumeroActa.ToString(),
            linea.Descripcion,
            "",
            0,
            linea.Cantidad,
            0,
            0,
            linea.Subtotal,
            0,
            -linea.Subtotal,
            0,
            linea.Precio,
            linea.Subtotal,
            MotivoNoPresupuestado: linea.MotivoNoPresupuestado)).ToList();
        var recibidoSinItem = sueltosRecepcion
            .GroupBy(fila => (fila.ItemId, fila.Codigo, fila.Descripcion, fila.Unidad))
            .Select(grupo => new SeguimientoFilaDto(
                grupo.Key.ItemId,
                null,
                "Recibido sin ítem",
                grupo.Key.Codigo,
                grupo.Key.Descripcion,
                grupo.Key.Unidad,
                0,
                0,
                0,
                0,
                0,
                0,
                0,
                0,
                0,
                0,
                grupo.Sum(fila => fila.Valor)))
            .ToList();

        var meses = ejecutado
            .Select(linea => (linea.FechaFinal.Year, linea.FechaFinal.Month, linea.Subtotal))
            .Concat(heredadas.Select(linea => (linea.FechaFinal.Year, linea.FechaFinal.Month, linea.Subtotal)))
            .Concat(lineasRetiradas.Select(linea => (linea.FechaFinal.Year, linea.FechaFinal.Month, linea.Subtotal)))
            .GroupBy(linea => (linea.Year, linea.Month))
            .OrderBy(grupo => grupo.Key.Year)
            .ThenBy(grupo => grupo.Key.Month)
            .ToList();
        decimal acumulado = 0;
        var puntos = new List<PuntoEjecucionDto>();
        foreach (var mes in meses)
        {
            var valor = mes.Sum(linea => linea.Subtotal);
            acumulado += valor;
            puntos.Add(new PuntoEjecucionDto(mes.Key.Year, mes.Key.Month, valor, acumulado));
        }

        return ResultadoOperacion<SeguimientoDto>.Ok(new SeguimientoDto(
            presupuesto.Id,
            presupuesto.Construccion?.Descripcion ?? "",
            CostoDe(presupuesto),
            filas.Sum(fila => fila.ValorEjecutado) + retirados.Sum(fila => fila.ValorEjecutado),
            filas.Sum(fila => fila.ProyeccionCierre),
            noPresupuestados.Sum(fila => fila.ValorEjecutado),
            capitulos,
            filas,
            noPresupuestados,
            puntos,
            retirados)
        {
            MaterialRecibido = filas.Sum(fila => fila.MaterialRecibido) + recibidoSinItem.Sum(fila => fila.MaterialRecibido),
            RecibidoSinItem = recibidoSinItem
        });
    }

    private static int? DestinoRecibido(int? origen, IReadOnlyCollection<int> idsActuales, IReadOnlyDictionary<int, int> mapa)
    {
        if (origen is not int itemId)
        {
            return null;
        }

        if (idsActuales.Contains(itemId))
        {
            return itemId;
        }

        return mapa.TryGetValue(itemId, out var destino) && idsActuales.Contains(destino) ? destino : null;
    }

    public async Task<ResultadoOperacion<IReadOnlyList<LineaSinReasignarDto>>> LineasSinReasignarAsync(int id, int usuarioId, CancellationToken cancellationToken)
    {
        if (!await EsAdministradorAsync(usuarioId, cancellationToken))
        {
            return ResultadoOperacion<IReadOnlyList<LineaSinReasignarDto>>.Prohibido("Solo el administrador puede ver las líneas sin reasignar.");
        }

        var presupuesto = await _context.Presupuestos.AsNoTracking().FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (presupuesto is null)
        {
            return ResultadoOperacion<IReadOnlyList<LineaSinReasignarDto>>.NoEncontrado("No se encontró el presupuesto.");
        }

        if (presupuesto.ConstruccionId is not int obraId)
        {
            return ResultadoOperacion<IReadOnlyList<LineaSinReasignarDto>>.Ok([]);
        }

        var lineas = await ReasignacionLineasPresupuesto.LineasSinReasignarAsync(_context, obraId, cancellationToken);
        return ResultadoOperacion<IReadOnlyList<LineaSinReasignarDto>>.Ok(lineas);
    }


    private static SeguimientoFilaDto Fila(int id, int capituloId, string capitulo, string codigo, string descripcion, string unidad, SeguimientoCalculado seguimiento, decimal materialRecibido) =>
        new(
            id,
            capituloId,
            capitulo,
            codigo,
            descripcion,
            unidad,
            seguimiento.CantidadPresupuestada,
            seguimiento.CantidadEjecutada,
            seguimiento.AvanceFisico,
            seguimiento.ValorPresupuestado,
            seguimiento.ValorEjecutado,
            seguimiento.AvanceFinanciero,
            seguimiento.Saldo,
            seguimiento.PrecioPresupuestado,
            seguimiento.PrecioActas,
            seguimiento.ProyeccionCierre,
            materialRecibido);

    private async Task<Dictionary<int, decimal>> EjecutadoPorItemAsync(IReadOnlyCollection<int> items, CancellationToken cancellationToken)
    {
        if (items.Count == 0)
        {
            return [];
        }

        var lineas = await _context.ActaDetalles.AsNoTracking()
            .Where(detalle => detalle.Aprobado == true && detalle.PresupuestoItemId != null && items.Contains(detalle.PresupuestoItemId.Value))
            .Select(detalle => new { detalle.PresupuestoItemId, detalle.Subtotal })
            .ToListAsync(cancellationToken);
        return lineas.GroupBy(linea => linea.PresupuestoItemId!.Value).ToDictionary(grupo => grupo.Key, grupo => grupo.Sum(linea => linea.Subtotal));
    }

}
