using Arquitectos.Application.Compras;
using Arquitectos.Application.Presupuestos;
using Arquitectos.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace Arquitectos.Infrastructure.Compras;

public sealed class ParametroComprasServicio : IParametroComprasServicio
{
    private const string Cache = "parametros-compras";

    private readonly ArquitectosDbContext _context;
    private readonly IMemoryCache _cache;

    public ParametroComprasServicio(ArquitectosDbContext context, IMemoryCache cache)
    {
        _context = context;
        _cache = cache;
    }

    public async Task<IReadOnlyList<ParametroComprasDto>> ListarAsync(CancellationToken cancellationToken)
    {
        var filas = await _context.ParametrosCompras.AsNoTracking().OrderBy(item => item.Clave).ToListAsync(cancellationToken);
        var usuarios = await _context.Usuarios.AsNoTracking()
            .Where(item => filas.Select(fila => fila.ModificadoPorId).Contains(item.Id))
            .ToDictionaryAsync(item => item.Id, item => item.Nombre, cancellationToken);
        return filas.Select(fila => new ParametroComprasDto(
            fila.Clave,
            fila.Valor,
            fila.Descripcion,
            fila.ModificadoPorId is int id && usuarios.TryGetValue(id, out var nombre) ? nombre : null,
            fila.ModificadoEn,
            Convert.ToBase64String(fila.RowVersion ?? []))).ToList();
    }

    public async Task<ResultadoCompra<ParametroComprasDto>> GuardarAsync(
        string clave, decimal valor, string rowVersion, int usuarioId, CancellationToken cancellationToken)
    {
        var fila = await _context.ParametrosCompras.SingleOrDefaultAsync(item => item.Clave == clave, cancellationToken);
        if (fila is null)
        {
            return ResultadoCompra<ParametroComprasDto>.NoEncontrado("El parámetro no existe.");
        }

        if (ReglasPresupuesto.VersionDistinta(fila.RowVersion, rowVersion))
        {
            return ResultadoCompra<ParametroComprasDto>.Conflicto("Otra persona modificó este parámetro.");
        }

        var error = ValidarValor(clave, valor);
        if (error is not null)
        {
            return ResultadoCompra<ParametroComprasDto>.Invalido(error);
        }

        fila.Valor = valor;
        fila.ModificadoPorId = usuarioId;
        fila.ModificadoEn = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);
        _cache.Remove(Cache);
        var lista = await ListarAsync(cancellationToken);
        return ResultadoCompra<ParametroComprasDto>.Ok(lista.Single(item => item.Clave == clave));
    }

    public async Task<(decimal Precio, decimal PrecioValor, decimal Redondeo)> ToleranciasAsync(CancellationToken cancellationToken)
    {
        if (_cache.TryGetValue(Cache, out (decimal Precio, decimal PrecioValor, decimal Redondeo) guardado))
        {
            return guardado;
        }

        var valor = await LecturaParametrosCompras.ToleranciasAsync(_context, cancellationToken);
        _cache.Set(Cache, valor, TimeSpan.FromMinutes(10));
        return valor;
    }

    private static string? ValidarValor(string clave, decimal valor) => clave switch
    {
        LecturaParametrosCompras.UmbralAprobacionDiferencia when valor < 0 => "El umbral no puede ser negativo.",
        LecturaParametrosCompras.ToleranciaPrecio or LecturaParametrosCompras.ToleranciaRedondeo
            when valor is < 0 or > 100 => "La tolerancia debe estar entre 0 y 100.",
        LecturaParametrosCompras.ToleranciaPrecioValor
            when valor is < 0 or > 100_000 => "La tolerancia en pesos debe estar entre 0 y 100.000.",
        "DiasOcSinRecibir" or "DiasRecibidoSinFacturar" when valor is < 1 or > 365 => "Los días deben estar entre 1 y 365.",
        _ => null
    };
}