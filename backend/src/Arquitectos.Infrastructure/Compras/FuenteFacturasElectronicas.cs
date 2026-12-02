using Arquitectos.Application.Compras;
using Arquitectos.Domain.Entidades;
using Arquitectos.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Arquitectos.Infrastructure.Compras;

public sealed class FuenteFacturasElectronicas : IFuenteFacturasElectronicas
{
    private readonly ArquitectosDbContext _context;

    public FuenteFacturasElectronicas(ArquitectosDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<FacturaElectronicaVista>> ListarAsync(CancellationToken cancellationToken) =>
        await _context.FacturasElectronicasVista.AsNoTracking().ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<FacturaElectronicaDetalleVista>> DetalleAsync(string referencia, CancellationToken cancellationToken) =>
        await _context.FacturasElectronicasDetalleVista.AsNoTracking()
            .Where(item => item.Referencia == referencia)
            .OrderBy(item => item.Linea)
            .ToListAsync(cancellationToken);
}
