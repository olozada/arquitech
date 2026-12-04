using Arquitectos.Application.Actas;
using Arquitectos.Application.Usuarios;
using Arquitectos.Domain.Entidades;
using Arquitectos.Infrastructure.Auditoria;
using Microsoft.EntityFrameworkCore;

namespace Arquitectos.Infrastructure.Actas;

public sealed partial class ActaServicio
{
    public Task<ResultadoActa<ActaDto>> EnviarRevisionAsync(
        int numeroActa,
        int usuarioId,
        CancellationToken cancellationToken,
        string? rowVersion = null) =>
        CambiarEtapaAsync(numeroActa, usuarioId, rowVersion, cancellationToken, async (acta, actor) =>
        {
            if (!PuedeEnviar(acta, actor))
            {
                return "Solo el arquitecto o el contratista del acta puede enviarla a revisión.";
            }

            if (acta.Etapa != EtapaActa.Borrador)
            {
                return "Solo se envía a revisión un acta en borrador.";
            }

            if (!await _context.ActaDetalles.AnyAsync(detalle => detalle.NumeroActa == acta.NumeroActa, cancellationToken))
            {
                return CrearActaValidador.MensajeSinItems;
            }

            await RegistrarEtapaAsync(acta, EtapaActa.EnRevision, usuarioId, cancellationToken);
            acta.Etapa = EtapaActa.EnRevision;
            acta.ComentarioDevolucion = null;
            return null;
        });

    public Task<ResultadoActa<ActaDto>> DevolverAsync(
        int numeroActa,
        string comentario,
        int usuarioId,
        CancellationToken cancellationToken,
        string? rowVersion = null) =>
        CambiarEtapaAsync(numeroActa, usuarioId, rowVersion, cancellationToken, (acta, actor) =>
        {
            if (!PuedeDevolver(acta, actor))
            {
                return Task.FromResult<string?>("Solo el revisor del acta o el administrador puede devolverla.");
            }

            var texto = comentario.Trim();
            if (texto.Length < 10)
            {
                return Task.FromResult<string?>(CrearActaValidador.MensajeComentario);
            }

            if (texto.Length > 500)
            {
                return Task.FromResult<string?>("El comentario no puede superar 500 caracteres.");
            }

            if (acta.Etapa is not (EtapaActa.EnRevision or EtapaActa.Revisada))
            {
                return Task.FromResult<string?>("Solo se devuelve un acta en revisión o revisada.");
            }

            return DevolverInternoAsync(acta, texto, usuarioId, cancellationToken);
        });

    public Task<ResultadoActa<ActaDto>> TerminarRevisionAsync(
        int numeroActa,
        int usuarioId,
        CancellationToken cancellationToken,
        string? rowVersion = null) =>
        CambiarEtapaAsync(numeroActa, usuarioId, rowVersion, cancellationToken, async (acta, actor) =>
        {
            if (actor.TipoUsuarioId != PerfilesUsuario.Revisor || actor.RevisorId != acta.RevisorId)
            {
                return "Solo el revisor puede terminar la revisión.";
            }

            if (acta.Etapa != EtapaActa.EnRevision)
            {
                return CrearActaValidador.MensajeNoEnRevision;
            }

            var pendientes = await _context.ActaDetalles.CountAsync(
                detalle => detalle.NumeroActa == acta.NumeroActa && detalle.Aprobado == null,
                cancellationToken);
            if (pendientes > 0)
            {
                return CrearActaValidador.MensajePendientes(pendientes);
            }

            await RegistrarEtapaAsync(acta, EtapaActa.Revisada, usuarioId, cancellationToken);
            acta.Etapa = EtapaActa.Revisada;
            return null;
        });

    public async Task<ResultadoActa<ActaDto>> CambiarCierreAsync(
        int numeroActa,
        bool cerrada,
        int usuarioId,
        CancellationToken cancellationToken,
        string? rowVersion = null)
    {
        var actor = await CargarActorAsync(usuarioId, cancellationToken);
        if (actor is null || actor.TipoUsuarioId != PerfilesUsuario.Administrador)
        {
            return ResultadoActa<ActaDto>.Invalido("Solo el administrador puede cerrar o abrir el acta.");
        }

        return await CambiarEtapaAsync(numeroActa, usuarioId, rowVersion, cancellationToken, async (acta, _) =>
        {
            if (cerrada)
            {
                if (acta.Etapa != EtapaActa.Revisada)
                {
                    return CrearActaValidador.MensajeSoloRevisada;
                }

                await RegistrarEtapaAsync(acta, EtapaActa.Cerrada, usuarioId, cancellationToken);
                acta.Etapa = EtapaActa.Cerrada;
                return null;
            }

            if (acta.Etapa != EtapaActa.Cerrada)
            {
                return "Solo se reabre un acta cerrada.";
            }

            await RegistrarEtapaAsync(acta, EtapaActa.Revisada, usuarioId, cancellationToken);
            acta.Etapa = EtapaActa.Revisada;
            return null;
        });
    }

    private async Task<string?> DevolverInternoAsync(
        Acta acta,
        string comentario,
        int usuarioId,
        CancellationToken cancellationToken)
    {
        await _auditoria.RegistrarAsync(
            "Acta",
            acta.NumeroActa.ToString(System.Globalization.CultureInfo.InvariantCulture),
            AccionAuditoria.CambiarEtapa,
            usuarioId,
            CambiosAuditoria.Json(
                ("Etapa", acta.Etapa.ToString(), EtapaActa.Borrador.ToString()),
                ("ComentarioDevolucion", acta.ComentarioDevolucion, comentario)),
            cancellationToken);
        acta.Etapa = EtapaActa.Borrador;
        acta.ComentarioDevolucion = comentario;
        acta.ModificadaEn = DateTime.UtcNow;
        return null;
    }

    private async Task<ResultadoActa<ActaDto>> CambiarEtapaAsync(
        int numeroActa,
        int usuarioId,
        string? rowVersion,
        CancellationToken cancellationToken,
        Func<Acta, ActorActa, Task<string?>> aplicar)
    {
        var actor = await CargarActorAsync(usuarioId, cancellationToken);
        if (actor is null)
        {
            return ResultadoActa<ActaDto>.Invalido("No se encontró el usuario.");
        }

        var acta = await _context.Actas
            .SingleOrDefaultAsync(item => item.NumeroActa == numeroActa, cancellationToken);
        if (acta is null || !PuedeVer(acta, actor))
        {
            return ResultadoActa<ActaDto>.NoEncontrado("No se encontró el acta.");
        }

        if (VersionDistinta(acta.RowVersion, rowVersion))
        {
            return ResultadoActa<ActaDto>.Conflicto("Otra persona modificó esta acta.");
        }

        var error = await aplicar(acta, actor);
        if (error is not null)
        {
            return ResultadoActa<ActaDto>.Invalido(error);
        }

        var conflicto = await GuardarAsync(cancellationToken);
        if (conflicto is not null)
        {
            return ResultadoActa<ActaDto>.Conflicto(conflicto);
        }

        return ResultadoActa<ActaDto>.Ok((await CargarAsync(numeroActa, cancellationToken))!);
    }

    private async Task RegistrarEtapaAsync(
        Acta acta,
        EtapaActa destino,
        int usuarioId,
        CancellationToken cancellationToken)
    {
        await _auditoria.RegistrarAsync(
            "Acta",
            acta.NumeroActa.ToString(System.Globalization.CultureInfo.InvariantCulture),
            AccionAuditoria.CambiarEtapa,
            usuarioId,
            CambiosAuditoria.Json("Etapa", acta.Etapa.ToString(), destino.ToString()),
            cancellationToken);
        acta.ModificadaEn = DateTime.UtcNow;
    }

    private static bool PuedeEnviar(Acta acta, ActorActa actor) =>
        actor.TipoUsuarioId == PerfilesUsuario.Administrador
        || (actor.TipoUsuarioId == PerfilesUsuario.Arquitecto && actor.ArquitectoId == acta.ArquitectoId)
        || (actor.TipoUsuarioId == PerfilesUsuario.Contratista && actor.ContratistaId == acta.ContratistaId);

    private static bool PuedeDevolver(Acta acta, ActorActa actor) =>
        actor.TipoUsuarioId == PerfilesUsuario.Administrador
        || (actor.TipoUsuarioId == PerfilesUsuario.Revisor && actor.RevisorId == acta.RevisorId);
}
