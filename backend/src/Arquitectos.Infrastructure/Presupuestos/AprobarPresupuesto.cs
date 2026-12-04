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
    public async Task<ResultadoOperacion<PresupuestoDetalleDto>> AprobarAsync(int id, int usuarioId, CancellationToken cancellationToken, bool confirmarCantidadesCero = false)
    {
        if (!await EsAdministradorAsync(usuarioId, cancellationToken))
        {
            return ResultadoOperacion<PresupuestoDetalleDto>.Prohibido("Solo el administrador puede aprobar.");
        }

        var presupuesto = await CargarAsync(id, cancellationToken);
        if (presupuesto is null)
        {
            return ResultadoOperacion<PresupuestoDetalleDto>.NoEncontrado("No se encontró el presupuesto.");
        }

        if (presupuesto.EsPlantilla)
        {
            return ResultadoOperacion<PresupuestoDetalleDto>.Validacion("Una plantilla no se aprueba.");
        }

        if (presupuesto.Estado != EstadoPresupuesto.Borrador)
        {
            return ResultadoOperacion<PresupuestoDetalleDto>.Validacion("Solo se aprueba un presupuesto en borrador.");
        }

        var validacion = await ValidarInternoAsync(presupuesto, cancellationToken);
        var bloqueos = validacion.Where(aviso => aviso.Tipo != "CantidadCero").ToList();
        if (bloqueos.Count > 0)
        {
            return ResultadoOperacion<PresupuestoDetalleDto>.Validacion(string.Join(" ", bloqueos.Select(aviso => aviso.Mensaje)));
        }

        if (validacion.Any(aviso => aviso.Tipo == "CantidadCero") && !confirmarCantidadesCero)
        {
            return ResultadoOperacion<PresupuestoDetalleDto>.Validacion("Hay cantidades en cero. Confirme para aprobar.");
        }

        await using var transaccion = await _context.Database.BeginTransactionAsync(cancellationToken);
        var anteriores = await _context.Presupuestos
            .Where(item => item.ConstruccionId == presupuesto.ConstruccionId && item.Estado == EstadoPresupuesto.Aprobado && item.Id != id)
            .ToListAsync(cancellationToken);
        foreach (var anterior in anteriores)
        {
            await _auditoria.RegistrarAsync(
                "Presupuesto",
                anterior.Id.ToString(),
                AccionAuditoria.Cerrar,
                usuarioId,
                CambiosAuditoria.Json("Estado", anterior.Estado.ToString(), EstadoPresupuesto.Cerrado.ToString()),
                cancellationToken);
            anterior.Estado = EstadoPresupuesto.Cerrado;
        }

        await _context.SaveChangesAsync(cancellationToken);
        await AplicarCalculoAsync(presupuesto, true, cancellationToken);
        var contexto = await _motor.CargarAsync(cancellationToken);
        foreach (var item in presupuesto.Capitulos.SelectMany(capitulo => capitulo.Items))
        {
            if (item.ApuId is int apuId && MotorCostos.Calcular(apuId, contexto) is ResultadoApu resultado)
            {
                item.DesgloseApuJson = JsonSerializer.Serialize(new { resultado.Total, resultado.Grupos });
            }
        }

        var reasignacion = await ReasignarLineasAsync(presupuesto, cancellationToken);
        await _auditoria.RegistrarAsync(
            "Presupuesto",
            presupuesto.Id.ToString(),
            AccionAuditoria.Aprobar,
            usuarioId,
            CambiosAuditoria.Json(
                ("Estado", presupuesto.Estado.ToString(), EstadoPresupuesto.Aprobado.ToString()),
                ("Reasignacion", null, reasignacion)),
            cancellationToken);
        presupuesto.Estado = EstadoPresupuesto.Aprobado;
        presupuesto.FechaAprobacion = DateTime.UtcNow;
        presupuesto.UsuarioAprobacionId = usuarioId;
        await _context.SaveChangesAsync(cancellationToken);
        await transaccion.CommitAsync(cancellationToken);
        return await ObtenerAsync(id, usuarioId, cancellationToken);
    }

    private async Task<string> ReasignarLineasAsync(Presupuesto presupuesto, CancellationToken cancellationToken)
    {
        var pares = await _context.Set<PresupuestoItem>().AsNoTracking()
            .Where(item => item.Capitulo.PresupuestoId == presupuesto.Id && item.ItemOrigenId != null)
            .Select(item => new
            {
                OrigenId = item.ItemOrigenId!.Value,
                item.Id,
                Version = item.ItemOrigen!.Capitulo.Presupuesto.Version
            })
            .ToListAsync(cancellationToken);
        var mapa = pares.ToDictionary(par => par.OrigenId, par => par.Id);
        var actas = 0;
        var ordenes = 0;
        foreach (var par in pares)
        {
            actas += await _context.ActaDetalles
                .Where(detalle => detalle.PresupuestoItemId == par.OrigenId)
                .ExecuteUpdateAsync(detalle => detalle.SetProperty(item => item.PresupuestoItemId, par.Id), cancellationToken);
            ordenes += await _context.OrdenCompraDetalles
                .Where(detalle => detalle.PresupuestoItemId == par.OrigenId)
                .ExecuteUpdateAsync(detalle => detalle.SetProperty(item => item.PresupuestoItemId, par.Id), cancellationToken);
        }

        foreach (var entrada in _context.ChangeTracker.Entries<ActaDetalle>().ToList())
        {
            if (entrada.Entity.PresupuestoItemId is int origen && mapa.TryGetValue(origen, out var nuevo))
            {
                entrada.Property(item => item.PresupuestoItemId).CurrentValue = nuevo;
                entrada.Property(item => item.PresupuestoItemId).OriginalValue = nuevo;
                entrada.Property(item => item.PresupuestoItemId).IsModified = false;
            }
        }

        foreach (var entrada in _context.ChangeTracker.Entries<OrdenCompraDetalle>().ToList())
        {
            if (entrada.Entity.PresupuestoItemId is int origen && mapa.TryGetValue(origen, out var nuevo))
            {
                entrada.Property(item => item.PresupuestoItemId).CurrentValue = nuevo;
                entrada.Property(item => item.PresupuestoItemId).OriginalValue = nuevo;
                entrada.Property(item => item.PresupuestoItemId).IsModified = false;
            }
        }

        var versionOrigen = pares.Count == 0 ? presupuesto.Version - 1 : pares.Max(par => par.Version);
        return $"Reasignadas {actas} líneas de acta y {ordenes} de OC de la v{versionOrigen} a la v{presupuesto.Version}";
    }


    public async Task<ResultadoOperacion<PresupuestoDetalleDto>> CerrarAsync(int id, int usuarioId, CancellationToken cancellationToken)
    {
        if (!await EsAdministradorAsync(usuarioId, cancellationToken))
        {
            return ResultadoOperacion<PresupuestoDetalleDto>.Prohibido("Solo el administrador puede cerrar un presupuesto.");
        }

        var presupuesto = await _context.Presupuestos.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (presupuesto is null)
        {
            return ResultadoOperacion<PresupuestoDetalleDto>.NoEncontrado("No se encontró el presupuesto.");
        }

        await _auditoria.RegistrarAsync(
            "Presupuesto",
            presupuesto.Id.ToString(),
            AccionAuditoria.Cerrar,
            usuarioId,
            CambiosAuditoria.Json("Estado", presupuesto.Estado.ToString(), EstadoPresupuesto.Cerrado.ToString()),
            cancellationToken);
        presupuesto.Estado = EstadoPresupuesto.Cerrado;
        await _context.SaveChangesAsync(cancellationToken);
        return await ObtenerAsync(id, usuarioId, cancellationToken);
    }


}
