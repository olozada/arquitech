using Arquitectos.Application.Actas;
using Arquitectos.Application.Dashboard;
using Arquitectos.Application.Usuarios;
using Arquitectos.Domain.Entidades;
using Arquitectos.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Arquitectos.Infrastructure.Dashboard;

public sealed class ReferenciaPrecioServicio : IReferenciaPrecioServicio
{
    private readonly ArquitectosDbContext _context;
    private readonly OpcionesDashboard _opciones;
    private readonly TimeZoneInfo _zona;

    public ReferenciaPrecioServicio(ArquitectosDbContext context, IOptions<OpcionesDashboard> opciones)
    {
        _context = context;
        _opciones = opciones.Value;
        _zona = ZonaHorariaDashboard.Resolver(_opciones.ZonaHoraria);
    }

    public async Task<ReferenciaPrecioDto> ConsultarParaUsuarioAsync(
        int usuarioId,
        ConsultaReferenciaPrecio consulta,
        CancellationToken cancellationToken)
    {
        var tipo = await _context.Usuarios.AsNoTracking()
            .Where(usuario => usuario.Id == usuarioId)
            .Select(usuario => usuario.TipoUsuarioId)
            .FirstOrDefaultAsync(cancellationToken);
        return await ConsultarAsync(consulta, tipo == PerfilesUsuario.Contratista, cancellationToken);
    }

    public async Task<ReferenciaPrecioDto> ConsultarAsync(
        ConsultaReferenciaPrecio consulta,
        bool ocultarDesglose,
        CancellationToken cancellationToken)
    {
        var presupuesto = await PrecioPresupuestoAsync(consulta, cancellationToken);
        var promedio = await PromedioAsync(consulta, cancellationToken);
        var lista = await MinimoListaAsync(consulta.InsumoId, cancellationToken);
        var referencia = CalculoReferenciaPrecio.Elegir(presupuesto, promedio, lista);
        var umbral = CalculoReferenciaPrecio.UmbralPct(
            CalculoReferenciaPrecio.UsaPresupuesto(presupuesto, referencia),
            _opciones);
        var dto = new ReferenciaPrecioDto(presupuesto, lista, promedio, referencia, umbral);
        return ocultarDesglose ? dto.ParaPerfil(PerfilesUsuario.Contratista) : dto;
    }

    public decimal? PromedioReciente(LineaParaAlerta linea, IReadOnlyList<LineaParaAlerta> historico) =>
        CalculoReferenciaPrecio.PromedioReciente(linea, historico, _opciones);

    public async Task<IReadOnlyList<PrecioProveedor>> ListasAsync(CancellationToken cancellationToken)
    {
        var listas = await _context.ProveedorMateriales.AsNoTracking()
            .Select(precio => new PrecioListaFila(precio.InsumoId, precio.Precio, precio.Proveedor.Nombre))
            .ToListAsync(cancellationToken);
        return CalculoReferenciaPrecio.MinimosLista(listas);
    }

    public async Task<IReadOnlyList<ReferenciaPaqueteFila>> ParaPaqueteAsync(
        IReadOnlyList<ConsultaReferenciaPrecio> consultas,
        CancellationToken cancellationToken)
    {
        var filas = new List<ReferenciaPaqueteFila>();
        var vistas = new HashSet<string>();
        foreach (var consulta in consultas)
        {
            var clave = $"{consulta.ConstruccionId}|{consulta.ConceptoId}|{consulta.InsumoId}|{consulta.PresupuestoItemId}|{consulta.UnidadMedidaId}";
            if (!vistas.Add(clave))
            {
                continue;
            }

            var dto = await ConsultarAsync(consulta, false, cancellationToken);
            if (dto.Referencia is not decimal referencia)
            {
                continue;
            }

            filas.Add(new ReferenciaPaqueteFila(
                consulta.ConstruccionId,
                consulta.ConceptoId,
                consulta.InsumoId,
                consulta.PresupuestoItemId,
                referencia,
                dto.UmbralPct));
        }

        return filas;
    }

    private async Task<decimal?> PrecioPresupuestoAsync(ConsultaReferenciaPrecio consulta, CancellationToken cancellationToken)
    {
        if (consulta.PresupuestoItemId is not int itemId)
        {
            return null;
        }

        var item = await _context.Set<PresupuestoItem>().AsNoTracking()
            .Where(candidato => candidato.Id == itemId
                && candidato.Capitulo.Presupuesto.ConstruccionId == consulta.ConstruccionId
                && candidato.Capitulo.Presupuesto.Estado == EstadoPresupuesto.Aprobado
                && !candidato.Capitulo.Presupuesto.EsPlantilla)
            .Select(candidato => new { candidato.ValorMaterialUnitario, candidato.ValorManoObraUnitario })
            .FirstOrDefaultAsync(cancellationToken);
        return item is null
            ? null
            : CalculoReferenciaPrecio.PrecioPresupuesto(item.ValorMaterialUnitario, item.ValorManoObraUnitario);
    }

    private async Task<decimal?> PromedioAsync(ConsultaReferenciaPrecio consulta, CancellationToken cancellationToken)
    {
        var fecha = consulta.FechaFinal ?? ZonaHorariaDashboard.FechaLocal(DateTime.UtcNow, _zona);
        var desde = fecha.AddDays(-_opciones.VentanaReferenciaDias);
        var historico = await _context.ActaDetalles.AsNoTracking()
            .Where(detalle => detalle.ConceptoId == consulta.ConceptoId
                && detalle.UnidadMedidaId == consulta.UnidadMedidaId
                && detalle.InsumoId == consulta.InsumoId
                && detalle.Acta.FechaFinal < fecha
                && detalle.Acta.FechaFinal >= desde
                && (consulta.ExcluirDetalleId == null || detalle.Id != consulta.ExcluirDetalleId))
            .Select(detalle => new LineaParaAlerta(
                detalle.Id,
                detalle.NumeroActa,
                detalle.Acta.FechaInicial,
                detalle.Acta.FechaFinal,
                detalle.Acta.ContratistaId,
                detalle.Acta.Contratista.Nombre,
                detalle.ConstruccionId,
                detalle.Construccion.Descripcion,
                detalle.ConceptoId,
                detalle.Concepto.Descripcion,
                detalle.UnidadMedidaId,
                detalle.InsumoId,
                detalle.Insumo != null ? detalle.Insumo.Descripcion : null,
                detalle.Cantidad,
                detalle.Precio,
                detalle.Subtotal))
            .ToListAsync(cancellationToken);
        var linea = new LineaParaAlerta(
            consulta.ExcluirDetalleId ?? 0,
            0,
            fecha,
            fecha,
            0,
            "",
            consulta.ConstruccionId,
            "",
            consulta.ConceptoId,
            "",
            consulta.UnidadMedidaId,
            consulta.InsumoId,
            null,
            0,
            0,
            0);
        return CalculoReferenciaPrecio.PromedioReciente(linea, historico, _opciones);
    }

    private async Task<decimal?> MinimoListaAsync(int? insumoId, CancellationToken cancellationToken)
    {
        if (insumoId is not int id)
        {
            return null;
        }

        var listas = await ListasAsync(cancellationToken);
        return listas.FirstOrDefault(lista => lista.InsumoId == id)?.PrecioMinimo;
    }
}
