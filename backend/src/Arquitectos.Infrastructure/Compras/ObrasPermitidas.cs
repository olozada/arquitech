using Arquitectos.Application.Usuarios;
using Arquitectos.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Arquitectos.Infrastructure.Compras;

public static class ObrasPermitidas
{
    public static async Task<int[]?> IdsAsync(ArquitectosDbContext context, int usuarioId, CancellationToken cancellationToken)
    {
        var tipo = await context.Usuarios.AsNoTracking()
            .Where(usuario => usuario.Id == usuarioId)
            .Select(usuario => (int?)usuario.TipoUsuarioId)
            .FirstOrDefaultAsync(cancellationToken);
        if (tipo is null)
        {
            return [];
        }

        if (tipo == PerfilesUsuario.Administrador)
        {
            return null;
        }

        if (tipo is PerfilesUsuario.Almacenista or PerfilesUsuario.Arquitecto or PerfilesUsuario.Revisor)
        {
            return await context.UsuarioConstrucciones.AsNoTracking()
                .Where(item => item.UsuarioId == usuarioId)
                .Select(item => item.ConstruccionId)
                .ToArrayAsync(cancellationToken);
        }

        return [];
    }

    public static async Task<bool> PuedeVerOrdenAsync(
        ArquitectosDbContext context,
        int usuarioId,
        int ordenId,
        CancellationToken cancellationToken)
    {
        var obras = await IdsAsync(context, usuarioId, cancellationToken);
        if (obras is null)
        {
            return true;
        }

        var obra = await context.OrdenesCompra.AsNoTracking()
            .Where(item => item.Id == ordenId)
            .Select(item => (int?)item.ConstruccionId)
            .FirstOrDefaultAsync(cancellationToken);
        return obra is not null && obras.Contains(obra.Value);
    }
}
