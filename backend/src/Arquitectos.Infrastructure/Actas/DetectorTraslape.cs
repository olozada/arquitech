using System.Globalization;
using Arquitectos.Application.Actas;
using Arquitectos.Application.Dashboard;
using Arquitectos.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Arquitectos.Infrastructure.Actas;

public sealed class DetectorTraslape : IDetectorTraslape
{
    private readonly ArquitectosDbContext _context;

    public DetectorTraslape(ArquitectosDbContext context) => _context = context;

    public async Task<IReadOnlyList<AdvertenciaActaDto>> BuscarAsync(
        int numeroActa,
        int contratistaId,
        DateOnly fechaInicial,
        DateOnly fechaFinal,
        IEnumerable<(int ConstruccionId, int ConceptoId)> combinaciones,
        CancellationToken cancellationToken)
    {
        var pares = combinaciones.Distinct().ToArray();
        if (pares.Length == 0)
        {
            return [];
        }

        var obras = pares.Select(par => par.ConstruccionId).Distinct().ToArray();
        var conceptos = pares.Select(par => par.ConceptoId).Distinct().ToArray();
        var claves = pares.ToHashSet();
        var candidatas = await _context.ActaDetalles.AsNoTracking()
            .Where(detalle => detalle.NumeroActa != numeroActa
                && detalle.Acta.ContratistaId == contratistaId
                && detalle.Aprobado != false
                && obras.Contains(detalle.ConstruccionId)
                && conceptos.Contains(detalle.ConceptoId)
                && detalle.Acta.FechaInicial <= fechaFinal
                && fechaInicial <= detalle.Acta.FechaFinal)
            .Select(detalle => new Candidata(
                detalle.Id,
                detalle.NumeroActa,
                detalle.ConstruccionId,
                detalle.ConceptoId,
                detalle.Concepto.Descripcion,
                detalle.Construccion.Descripcion,
                detalle.Acta.FechaInicial,
                detalle.Acta.FechaFinal))
            .ToListAsync(cancellationToken);

        return candidatas
            .Where(candidata => claves.Contains((candidata.ConstruccionId, candidata.ConceptoId))
                && ReglasAlertas.Traslapa(fechaInicial, fechaFinal, candidata.Inicio, candidata.Fin))
            .OrderBy(candidata => candidata.NumeroActa)
            .ThenBy(candidata => candidata.Id)
            .Select(candidata => new AdvertenciaActaDto(
                "A3",
                Mensaje(candidata),
                candidata.NumeroActa,
                candidata.Id))
            .ToList();
    }

    private static string Mensaje(Candidata candidata)
    {
        var desde = candidata.Inicio.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        var hasta = candidata.Fin.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        return $"El contratista ya cobró {candidata.Concepto} en {candidata.Obra} en el acta {candidata.NumeroActa} ({desde} a {hasta}).";
    }

    private sealed record Candidata(
        int Id,
        int NumeroActa,
        int ConstruccionId,
        int ConceptoId,
        string Concepto,
        string Obra,
        DateOnly Inicio,
        DateOnly Fin);
}
