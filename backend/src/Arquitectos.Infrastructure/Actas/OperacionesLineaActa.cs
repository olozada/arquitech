using Arquitectos.Application.Actas;
using Arquitectos.Application.Auditoria;
using Arquitectos.Application.Dashboard;
using Arquitectos.Application.Presupuestos;
using Arquitectos.Application.Usuarios;
using Arquitectos.Domain.Entidades;
using Arquitectos.Infrastructure.Auditoria;
using Arquitectos.Infrastructure.Dashboard;
using Arquitectos.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Arquitectos.Infrastructure.Actas;

public sealed class OperacionesLineaActa : IOperacionesLineaActa
{
    private readonly ArquitectosDbContext _context;
    private readonly IAuditoria _auditoria;
    private readonly IReferenciaPrecioServicio _referencias;
    private readonly IDetectorTraslape _traslapes;

    public OperacionesLineaActa(
        ArquitectosDbContext context,
        IAuditoria auditoria,
        IReferenciaPrecioServicio? referencias = null,
        IDetectorTraslape? traslapes = null)
    {
        _context = context;
        _auditoria = auditoria;
        _referencias = referencias ?? new ReferenciaPrecioServicio(context, Options.Create(new OpcionesDashboard()));
        _traslapes = traslapes ?? new DetectorTraslape(context);
    }

    public Task<ResultadoActa<LineaAplicadaDto>> AgregarAsync(
        int numeroActa,
        Guid idCliente,
        LineaActaSolicitud linea,
        ActorActa actor,
        CancellationToken cancellationToken) =>
        Ejecutar(numeroActa, actor, cancellationToken, async acta =>
        {
            if (actor.TipoUsuarioId == PerfilesUsuario.Revisor)
            {
                return ResultadoActa<LineaAplicadaDto>.Invalido(CrearActaValidador.MensajeRevisorAgrega);
            }

            if (actor.TipoUsuarioId is not (PerfilesUsuario.Arquitecto or PerfilesUsuario.Contratista))
            {
                return ResultadoActa<LineaAplicadaDto>.Invalido(CrearActaValidador.MensajeRevisorNoEdita);
            }

            var error = await ValidadorLineaActa.ValidarAsync(_context, linea, _referencias, cancellationToken);
            if (error is not null)
            {
                return ResultadoActa<LineaAplicadaDto>.Invalido(error);
            }

            if (idCliente != Guid.Empty &&
                await _context.ActaDetalles.AnyAsync(detalle => detalle.IdCliente == idCliente, cancellationToken))
            {
                return ResultadoActa<LineaAplicadaDto>.Invalido("Ya existe una línea con ese identificador.");
            }

            var detalle = LineaActaMapeo.Crear(linea, actor.TipoUsuarioId, idCliente == Guid.Empty ? null : idCliente);
            detalle.NumeroActa = acta.NumeroActa;
            acta.Detalles.Add(detalle);
            Marcar(acta);
            await _context.SaveChangesAsync(cancellationToken);
            await _context.Entry(detalle).ReloadAsync(cancellationToken);
            return ResultadoActa<LineaAplicadaDto>.Ok(Aplicada(detalle, await AvisosAsync(acta, detalle, cancellationToken)));
        });

    public Task<ResultadoActa<LineaAplicadaDto>> EditarAsync(
        int numeroActa,
        int lineaId,
        string rowVersionLinea,
        LineaActaSolicitud linea,
        ActorActa actor,
        CancellationToken cancellationToken) =>
        Ejecutar(numeroActa, actor, cancellationToken, async acta =>
        {
            var detalle = acta.Detalles.FirstOrDefault(item => item.Id == lineaId);
            if (detalle is null)
            {
                return ResultadoActa<LineaAplicadaDto>.Invalido(CrearActaValidador.MensajeItemAjeno);
            }

            var permiso = PuedeEscribir(actor, detalle);
            if (permiso is not null)
            {
                return permiso;
            }

            if (VersionDistinta(detalle.RowVersion, rowVersionLinea))
            {
                return ResultadoActa<LineaAplicadaDto>.Conflicto(CrearActaValidador.MensajeConflictoLinea);
            }

            var error = await ValidadorLineaActa.ValidarAsync(_context, linea, _referencias, cancellationToken);
            if (error is not null)
            {
                return ResultadoActa<LineaAplicadaDto>.Invalido(error);
            }

            await ReabrirSiCambiaValorAsync(_auditoria, detalle, linea, actor.UsuarioId, cancellationToken);
            LineaActaMapeo.Copiar(detalle, linea);
            Marcar(acta);
            await _context.SaveChangesAsync(cancellationToken);
            await _context.Entry(detalle).ReloadAsync(cancellationToken);
            return ResultadoActa<LineaAplicadaDto>.Ok(Aplicada(detalle, await AvisosAsync(acta, detalle, cancellationToken)));
        });

    public Task<ResultadoActa<LineaAplicadaDto>> EliminarAsync(
        int numeroActa,
        int lineaId,
        string rowVersionLinea,
        ActorActa actor,
        CancellationToken cancellationToken) =>
        Ejecutar(numeroActa, actor, cancellationToken, async acta =>
        {
            var detalle = acta.Detalles.FirstOrDefault(item => item.Id == lineaId);
            if (detalle is null)
            {
                return ResultadoActa<LineaAplicadaDto>.Invalido(CrearActaValidador.MensajeItemAjeno);
            }

            var permiso = PuedeEscribir(actor, detalle);
            if (permiso is not null)
            {
                return permiso;
            }

            if (VersionDistinta(detalle.RowVersion, rowVersionLinea))
            {
                return ResultadoActa<LineaAplicadaDto>.Conflicto(CrearActaValidador.MensajeConflictoLinea);
            }

            var aplicada = Aplicada(detalle);
            acta.Detalles.Remove(detalle);
            _context.ActaDetalles.Remove(detalle);
            Marcar(acta);
            await _context.SaveChangesAsync(cancellationToken);
            return ResultadoActa<LineaAplicadaDto>.Ok(aplicada);
        });

    public Task<ResultadoActa<LineaAplicadaDto>> RevisarAsync(
        int numeroActa,
        int lineaId,
        string rowVersionLinea,
        bool aprobado,
        ActorActa actor,
        CancellationToken cancellationToken) =>
        Ejecutar(numeroActa, actor, cancellationToken, async acta =>
        {
            if (actor.TipoUsuarioId != PerfilesUsuario.Revisor)
            {
                return ResultadoActa<LineaAplicadaDto>.Invalido(CrearActaValidador.MensajeSoloRevisor);
            }

            var detalle = acta.Detalles.FirstOrDefault(item => item.Id == lineaId);
            if (detalle is null)
            {
                return ResultadoActa<LineaAplicadaDto>.Invalido(CrearActaValidador.MensajeItemAjeno);
            }

            if (VersionDistinta(detalle.RowVersion, rowVersionLinea))
            {
                return ResultadoActa<LineaAplicadaDto>.Conflicto(CrearActaValidador.MensajeConflictoLinea);
            }

            if (detalle.Aprobado != aprobado)
            {
                await _auditoria.RegistrarAsync(
                    "ActaDetalle",
                    detalle.Id.ToString(),
                    aprobado ? AccionAuditoria.Aprobar : AccionAuditoria.Rechazar,
                    actor.UsuarioId,
                    CambiosAuditoria.Json("Aprobado", ValorAuditoria(detalle.Aprobado), ValorAuditoria(aprobado)),
                    cancellationToken);
                detalle.Aprobado = aprobado;
                detalle.RevisadaPorId = actor.UsuarioId;
                detalle.RevisadaEn = DateTime.UtcNow;
            }

            Marcar(acta);
            await _context.SaveChangesAsync(cancellationToken);
            await _context.Entry(detalle).ReloadAsync(cancellationToken);
            return ResultadoActa<LineaAplicadaDto>.Ok(Aplicada(detalle));
        }, revision: true);

    internal static async Task ReabrirSiCambiaValorAsync(
        IAuditoria auditoria,
        ActaDetalle detalle,
        LineaActaSolicitud linea,
        int usuarioId,
        CancellationToken cancellationToken)
    {
        if (detalle.Aprobado is null || !LineaActaMapeo.CambiaValor(detalle, linea))
        {
            return;
        }

        await auditoria.RegistrarAsync(
            "ActaDetalle",
            detalle.Id.ToString(),
            AccionAuditoria.Modificar,
            usuarioId,
            CambiosAuditoria.Json(
                ("Aprobado", EstadoRevisionLinea.Texto(detalle.Aprobado), "Pendiente"),
                ("Cantidad", detalle.Cantidad, linea.Cantidad),
                ("Precio", detalle.Precio, linea.Precio)),
            cancellationToken);
        detalle.Aprobado = null;
        detalle.RevisadaPorId = null;
        detalle.RevisadaEn = null;
    }

    private async Task<ResultadoActa<LineaAplicadaDto>> Ejecutar(
        int numeroActa,
        ActorActa actor,
        CancellationToken cancellationToken,
        Func<Acta, Task<ResultadoActa<LineaAplicadaDto>>> aplicar,
        bool revision = false)
    {
        try
        {
            var acta = await _context.Actas
                .Include(item => item.Detalles)
                .SingleOrDefaultAsync(item => item.NumeroActa == numeroActa, cancellationToken);
            if (acta is null || !PermisosActa.PuedeVer(
                    actor.TipoUsuarioId,
                    actor.ArquitectoId,
                    actor.ContratistaId,
                    actor.RevisorId,
                    acta.ArquitectoId,
                    acta.ContratistaId,
                    acta.RevisorId))
            {
                return ResultadoActa<LineaAplicadaDto>.NoEncontrado("No se encontró el acta.");
            }

            if (revision)
            {
                if (acta.Etapa != EtapaActa.EnRevision)
                {
                    return ResultadoActa<LineaAplicadaDto>.Invalido(CrearActaValidador.MensajeNoEnRevision);
                }
            }
            else if (acta.Etapa != EtapaActa.Borrador)
            {
                return ResultadoActa<LineaAplicadaDto>.Invalido(CrearActaValidador.MensajeNoModificar(acta.Etapa));
            }

            return await aplicar(acta);
        }
        catch (DbUpdateConcurrencyException)
        {
            return ResultadoActa<LineaAplicadaDto>.Conflicto(CrearActaValidador.MensajeConflictoLinea);
        }
    }

    private static ResultadoActa<LineaAplicadaDto>? PuedeEscribir(ActorActa actor, ActaDetalle detalle)
    {
        if (actor.TipoUsuarioId == PerfilesUsuario.Revisor)
        {
            return ResultadoActa<LineaAplicadaDto>.Invalido(CrearActaValidador.MensajeRevisorNoEdita);
        }

        if (actor.TipoUsuarioId is not (PerfilesUsuario.Arquitecto or PerfilesUsuario.Contratista))
        {
            return ResultadoActa<LineaAplicadaDto>.Invalido(CrearActaValidador.MensajeRevisorNoEdita);
        }

        if (detalle.TipoUsuarioId != actor.TipoUsuarioId)
        {
            return ResultadoActa<LineaAplicadaDto>.Invalido(CrearActaValidador.MensajeLineaAjena);
        }

        return null;
    }

    private static void Marcar(Acta acta) => acta.ModificadaEn = DateTime.UtcNow;

    private async Task<IReadOnlyList<AdvertenciaActaDto>> AvisosAsync(
        Acta acta,
        ActaDetalle detalle,
        CancellationToken cancellationToken) =>
        await _traslapes.BuscarAsync(
            acta.NumeroActa,
            acta.ContratistaId,
            acta.FechaInicial,
            acta.FechaFinal,
            [(detalle.ConstruccionId, detalle.ConceptoId)],
            cancellationToken,
            [(detalle.Id, detalle.ConstruccionId, detalle.ConceptoId)]);

    private static LineaAplicadaDto Aplicada(ActaDetalle detalle, IReadOnlyList<AdvertenciaActaDto>? advertencias = null) =>
        new(
            detalle.Id,
            detalle.IdCliente,
            Convert.ToBase64String(detalle.RowVersion ?? []),
            detalle.Subtotal,
            detalle.Aprobado)
        {
            Advertencias = advertencias ?? []
        };

    private static object ValorAuditoria(bool? aprobado) => aprobado is null ? "Pendiente" : aprobado;

    private static bool VersionDistinta(byte[]? actual, string? token) =>
        string.IsNullOrWhiteSpace(token) || ReglasPresupuesto.VersionDistinta(actual, token);
}
