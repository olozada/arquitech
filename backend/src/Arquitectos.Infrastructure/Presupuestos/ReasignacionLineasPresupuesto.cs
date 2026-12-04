using Arquitectos.Application.Presupuestos;
using Arquitectos.Domain.Entidades;
using Arquitectos.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Arquitectos.Infrastructure.Presupuestos;

internal static class ReasignacionLineasPresupuesto
{
    public static async Task ReasignarVersionesCerradasAsync(ArquitectosDbContext contexto, CancellationToken cancellationToken)
    {
        var aprobados = await contexto.Presupuestos.AsNoTracking()
            .Where(presupuesto => presupuesto.Estado == EstadoPresupuesto.Aprobado && presupuesto.ConstruccionId != null)
            .Select(presupuesto => new { presupuesto.Id, presupuesto.ConstruccionId, presupuesto.Version })
            .ToListAsync(cancellationToken);
        foreach (var vigente in aprobados
            .GroupBy(presupuesto => presupuesto.ConstruccionId)
            .Select(grupo => grupo.OrderByDescending(presupuesto => presupuesto.Version).ThenByDescending(presupuesto => presupuesto.Id).First()))
        {
            var mapa = await MapaHaciaAsync(contexto, vigente.Id, cancellationToken);
            await AplicarAsync(contexto, mapa, cancellationToken);
        }
    }

    public static async Task<Dictionary<int, int>> MapaHaciaAsync(
        ArquitectosDbContext contexto,
        int presupuestoDestinoId,
        CancellationToken cancellationToken)
    {
        var obraId = await contexto.Presupuestos.AsNoTracking()
            .Where(presupuesto => presupuesto.Id == presupuestoDestinoId)
            .Select(presupuesto => presupuesto.ConstruccionId)
            .FirstAsync(cancellationToken);
        var destinos = await contexto.Set<PresupuestoItem>().AsNoTracking()
            .Where(item => item.Capitulo.PresupuestoId == presupuestoDestinoId && item.ItemOrigenId != null)
            .Select(item => new { item.Id, OrigenId = item.ItemOrigenId!.Value })
            .ToListAsync(cancellationToken);
        var origenDe = await contexto.Set<PresupuestoItem>().AsNoTracking()
            .Where(item => item.Capitulo.Presupuesto.ConstruccionId == obraId)
            .Select(item => new { item.Id, item.ItemOrigenId })
            .ToDictionaryAsync(item => item.Id, item => item.ItemOrigenId, cancellationToken);
        var mapa = new Dictionary<int, int>();
        foreach (var destino in destinos)
        {
            var vistos = new HashSet<int>();
            var cursor = (int?)destino.OrigenId;
            while (cursor is int origen && vistos.Add(origen))
            {
                mapa[origen] = destino.Id;
                cursor = origenDe.TryGetValue(origen, out var siguiente) ? siguiente : null;
            }
        }

        return mapa;
    }

    public static async Task<IReadOnlyList<LineaSinReasignarDto>> LineasSinReasignarAsync(
        ArquitectosDbContext contexto,
        int obraId,
        CancellationToken cancellationToken)
    {
        var hayAprobado = await contexto.Presupuestos.AsNoTracking()
            .AnyAsync(presupuesto => presupuesto.ConstruccionId == obraId && presupuesto.Estado == EstadoPresupuesto.Aprobado, cancellationToken);
        if (!hayAprobado)
        {
            return [];
        }

        var actas = await contexto.ActaDetalles.AsNoTracking()
            .Where(detalle => detalle.ConstruccionId == obraId
                && detalle.PresupuestoItemId != null
                && detalle.PresupuestoItem!.Capitulo.Presupuesto.ConstruccionId == obraId
                && detalle.PresupuestoItem.Capitulo.Presupuesto.Estado == EstadoPresupuesto.Cerrado)
            .Select(detalle => new LineaSinReasignarDto(
                "Acta",
                detalle.Id,
                detalle.NumeroActa,
                detalle.PresupuestoItemId!.Value,
                detalle.PresupuestoItem!.Codigo,
                detalle.PresupuestoItem!.Descripcion,
                detalle.PresupuestoItem!.Capitulo.Presupuesto.Version,
                detalle.Cantidad,
                detalle.Subtotal))
            .ToListAsync(cancellationToken);
        var ordenes = await contexto.OrdenCompraDetalles.AsNoTracking()
            .Where(detalle => detalle.ConstruccionId == obraId
                && detalle.PresupuestoItemId != null
                && detalle.PresupuestoItem!.Capitulo.Presupuesto.ConstruccionId == obraId
                && detalle.PresupuestoItem.Capitulo.Presupuesto.Estado == EstadoPresupuesto.Cerrado)
            .Select(detalle => new LineaSinReasignarDto(
                "OrdenCompra",
                detalle.Id,
                detalle.OrdenCompraId,
                detalle.PresupuestoItemId!.Value,
                detalle.PresupuestoItem!.Codigo,
                detalle.PresupuestoItem!.Descripcion,
                detalle.PresupuestoItem!.Capitulo.Presupuesto.Version,
                detalle.Cantidad,
                detalle.Subtotal))
            .ToListAsync(cancellationToken);
        return actas.Concat(ordenes).OrderBy(linea => linea.Tipo).ThenBy(linea => linea.LineaId).ToList();
    }

    public static async Task<(int Actas, int Ordenes)> AplicarAsync(
        ArquitectosDbContext contexto,
        IReadOnlyDictionary<int, int> mapa,
        CancellationToken cancellationToken)
    {
        var actas = 0;
        var ordenes = 0;
        var sqlite = contexto.Database.ProviderName == "Microsoft.EntityFrameworkCore.Sqlite";
        foreach (var par in mapa)
        {
            var lineas = await contexto.ActaDetalles
                .Where(detalle => detalle.PresupuestoItemId == par.Key
                    && detalle.PresupuestoItem!.Capitulo.Presupuesto.Estado == EstadoPresupuesto.Cerrado)
                .Select(detalle => detalle.Id)
                .ToListAsync(cancellationToken);
            if (lineas.Count > 0)
            {
                actas += await contexto.ActaDetalles
                    .Where(detalle => lineas.Contains(detalle.Id))
                    .ExecuteUpdateAsync(detalle => detalle.SetProperty(item => item.PresupuestoItemId, par.Value), cancellationToken);
                if (sqlite)
                {
                    var version = Guid.NewGuid().ToByteArray();
                    await contexto.ActaDetalles
                        .Where(detalle => lineas.Contains(detalle.Id))
                        .ExecuteUpdateAsync(detalle => detalle.SetProperty(item => item.RowVersion, version), cancellationToken);
                }
            }

            var compras = await contexto.OrdenCompraDetalles
                .Where(detalle => detalle.PresupuestoItemId == par.Key
                    && detalle.PresupuestoItem!.Capitulo.Presupuesto.Estado == EstadoPresupuesto.Cerrado)
                .Select(detalle => detalle.Id)
                .ToListAsync(cancellationToken);
            if (compras.Count > 0)
            {
                ordenes += await contexto.OrdenCompraDetalles
                    .Where(detalle => compras.Contains(detalle.Id))
                    .ExecuteUpdateAsync(detalle => detalle.SetProperty(item => item.PresupuestoItemId, par.Value), cancellationToken);
            }
        }

        SincronizarRastreador(contexto, mapa);
        return (actas, ordenes);
    }

    private static void SincronizarRastreador(ArquitectosDbContext contexto, IReadOnlyDictionary<int, int> mapa)
    {
        foreach (var entrada in contexto.ChangeTracker.Entries<ActaDetalle>().ToList())
        {
            if (entrada.Entity.PresupuestoItemId is int origen && mapa.TryGetValue(origen, out var nuevo))
            {
                entrada.Property(item => item.PresupuestoItemId).CurrentValue = nuevo;
                entrada.Property(item => item.PresupuestoItemId).OriginalValue = nuevo;
                entrada.Property(item => item.PresupuestoItemId).IsModified = false;
            }
        }

        foreach (var entrada in contexto.ChangeTracker.Entries<OrdenCompraDetalle>().ToList())
        {
            if (entrada.Entity.PresupuestoItemId is int origen && mapa.TryGetValue(origen, out var nuevo))
            {
                entrada.Property(item => item.PresupuestoItemId).CurrentValue = nuevo;
                entrada.Property(item => item.PresupuestoItemId).OriginalValue = nuevo;
                entrada.Property(item => item.PresupuestoItemId).IsModified = false;
            }
        }
    }
}
