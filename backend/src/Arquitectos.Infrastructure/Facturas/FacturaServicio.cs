using System.Text.Json;
using Arquitectos.Application;
using Arquitectos.Application.Auditoria;
using Arquitectos.Application.Compras;
using Arquitectos.Application.Facturas;
using Arquitectos.Application.Presupuestos;
using Arquitectos.Application.Usuarios;
using Arquitectos.Domain.Entidades;
using Arquitectos.Infrastructure.Auditoria;
using Arquitectos.Infrastructure.Compras;
using Arquitectos.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace Arquitectos.Infrastructure.Facturas;

public sealed class FacturaServicio : IFacturaServicio
{
    private readonly ArquitectosDbContext _context;
    private readonly IAuditoria _auditoria;

    public FacturaServicio(ArquitectosDbContext context, IAuditoria? auditoria = null)
    {
        _context = context;
        _auditoria = auditoria ?? new AuditoriaServicio(context, new HttpContextAccessor());
    }

    public async Task<ResultadoFactura<ConsultaFacturasDto>> ConsultarAsync(
        DateOnly? desde,
        DateOnly? hasta,
        int? proveedorId,
        int? construccionId,
        string? numero,
        string? nombreProveedor,
        int pagina,
        int tamano,
        CancellationToken cancellationToken,
        int? estado = null,
        bool? sinSegregacion = null,
        byte? soporteRechazo = null)
    {
        if (desde is not null && hasta is not null && hasta < desde)
        {
            return ResultadoFactura<ConsultaFacturasDto>.Invalido("La fecha final debe ser mayor o igual que la fecha inicial.");
        }

        var (paginaNormal, tamanoNormal) = Paginacion.Normalizar(pagina, tamano);
        var consulta = Filtrar(desde, hasta, proveedorId, construccionId, numero, nombreProveedor, estado, sinSegregacion, soporteRechazo);
        var total = await consulta.CountAsync(cancellationToken);
        var totalGeneral = await consulta
            .SelectMany(factura => factura.Detalles)
            .SumAsync(detalle => (decimal?)detalle.Subtotal, cancellationToken) ?? 0;
        var (_, _, redondeo) = await LecturaParametrosCompras.ToleranciasAsync(_context, cancellationToken);
        var filas = await consulta
            .OrderByDescending(factura => factura.Fecha)
            .ThenByDescending(factura => factura.Id)
            .Skip((paginaNormal - 1) * tamanoNormal)
            .Take(tamanoNormal)
            .Select(factura => new
            {
                factura.Id,
                factura.Numero,
                factura.Fecha,
                Proveedor = factura.Proveedor.Nombre,
                factura.OrdenCompra,
                factura.Observacion,
                Total = factura.Detalles.Sum(detalle => detalle.Subtotal),
                Estado = factura.Estado.ToString(),
                EstadoValor = factura.Estado,
                Origen = factura.Origen.ToString(),
                factura.SoporteRechazo,
                TotalDocumento = factura.Total,
                TotalConIva = factura.Detalles.Sum(detalle => detalle.Subtotal) + factura.Iva,
                TieneNotas = factura.NotasCredito.Any(),
                TotalNotas = factura.NotasCredito.Sum(nota => (decimal?)nota.Total) ?? 0m,
            })
            .ToListAsync(cancellationToken);
        var items = filas
            .Select(factura => new FacturaResumenDto(
                factura.Id,
                factura.Numero,
                factura.Fecha,
                factura.Proveedor,
                factura.OrdenCompra,
                factura.Observacion,
                factura.Total,
                factura.Estado,
                factura.Origen,
                factura.SoporteRechazo?.ToString(),
                EsNotaTotalSobreAprobada(
                    factura.EstadoValor,
                    factura.TieneNotas,
                    factura.TotalDocumento,
                    factura.TotalConIva,
                    factura.TotalNotas,
                    redondeo)))
            .ToList();

        return ResultadoFactura<ConsultaFacturasDto>.Ok(
            new ConsultaFacturasDto(items, total, paginaNormal, tamanoNormal, totalGeneral));
    }

    public async Task<ResultadoFactura<FacturaDto>> ObtenerAsync(
        int id,
        CancellationToken cancellationToken,
        int? usuarioId = null)
    {
        var factura = await CargarAsync(id, cancellationToken, usuarioId);
        return factura is null
            ? ResultadoFactura<FacturaDto>.NoEncontrado(CrearFacturaValidador.MensajeNoDisponible)
            : ResultadoFactura<FacturaDto>.Ok(factura);
    }

    public async Task<ResultadoFactura<FacturaDto>> CrearAsync(
        CrearFacturaSolicitud solicitud,
        int usuarioId,
        CancellationToken cancellationToken)
    {
        var error = ValidarForma(solicitud) ?? await ValidarReferenciasAsync(solicitud, cancellationToken);
        if (error is not null)
        {
            return ResultadoFactura<FacturaDto>.Invalido(error);
        }

        if (await NumeroRepetidoAsync(0, solicitud, cancellationToken))
        {
            return ResultadoFactura<FacturaDto>.Invalido(CrearFacturaValidador.MensajeDuplicada);
        }

        var unidades = await UnidadesDeMaterialesAsync(solicitud, cancellationToken);
        var ahora = DateTime.UtcNow;
        var factura = new Factura
        {
            Numero = solicitud.Numero.Trim(),
            Fecha = solicitud.Fecha,
            ProveedorId = solicitud.ProveedorId,
            OrdenCompra = Texto(solicitud.OrdenCompra),
            Observacion = Texto(solicitud.Observacion),
            FechaRegistro = ahora,
            ModificadaEn = ahora,
            UsuarioRegistroId = usuarioId
        };
        foreach (var linea in solicitud.Detalles)
        {
            factura.Detalles.Add(CrearDetalle(linea, unidades));
        }

        var documento = await AplicarDocumentoAsync(factura, solicitud, cancellationToken);
        if (documento is not null)
        {
            return ResultadoFactura<FacturaDto>.Invalido(documento);
        }

        _context.Facturas.Add(factura);
        await _context.SaveChangesAsync(cancellationToken);
        return ResultadoFactura<FacturaDto>.Ok((await CargarAsync(factura.Id, cancellationToken))!);
    }

    public async Task<ResultadoFactura<FacturaDto>> ActualizarAsync(
        int id,
        CrearFacturaSolicitud solicitud,
        CancellationToken cancellationToken)
    {
        var factura = await _context.Facturas
            .Include(item => item.Detalles)
            .Include(item => item.OrdenesCompra)
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (factura is null)
        {
            return ResultadoFactura<FacturaDto>.NoEncontrado(CrearFacturaValidador.MensajeNoDisponible);
        }

        if (factura.Estado is EstadoConciliacionFactura.Aprobada or EstadoConciliacionFactura.Conciliada or EstadoConciliacionFactura.Rechazada)
        {
            return ResultadoFactura<FacturaDto>.Invalido("Esta factura ya no se puede editar.");
        }

        if (ReglasPresupuesto.VersionDistinta(factura.RowVersion, solicitud.RowVersion))
        {
            return ResultadoFactura<FacturaDto>.Conflicto(CrearFacturaValidador.MensajeConflicto);
        }

        var error = ValidarForma(solicitud) ?? await ValidarReferenciasAsync(solicitud, cancellationToken);
        if (error is not null)
        {
            return ResultadoFactura<FacturaDto>.Invalido(error);
        }

        if (await NumeroRepetidoAsync(id, solicitud, cancellationToken))
        {
            return ResultadoFactura<FacturaDto>.Invalido(CrearFacturaValidador.MensajeDuplicada);
        }

        factura.Numero = solicitud.Numero.Trim();
        factura.Fecha = solicitud.Fecha;
        factura.ProveedorId = solicitud.ProveedorId;
        factura.OrdenCompra = Texto(solicitud.OrdenCompra);
        factura.Observacion = Texto(solicitud.Observacion);
        factura.ModificadaEn = DateTime.UtcNow;
        var unidades = await UnidadesDeMaterialesAsync(solicitud, cancellationToken);
        _context.FacturaDetalles.RemoveRange(factura.Detalles);
        factura.Detalles.Clear();
        foreach (var linea in solicitud.Detalles)
        {
            factura.Detalles.Add(CrearDetalle(linea, unidades));
        }

        var documento = await AplicarDocumentoAsync(factura, solicitud, cancellationToken);
        if (documento is not null)
        {
            return ResultadoFactura<FacturaDto>.Invalido(documento);
        }

        await _context.SaveChangesAsync(cancellationToken);
        return ResultadoFactura<FacturaDto>.Ok((await CargarAsync(id, cancellationToken))!);
    }

    public async Task<ResultadoFactura<bool>> EliminarAsync(int id, CancellationToken cancellationToken)
    {
        var factura = await _context.Facturas.SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (factura is null)
        {
            return ResultadoFactura<bool>.NoEncontrado(CrearFacturaValidador.MensajeNoDisponible);
        }

        _context.Facturas.Remove(factura);
        await _context.SaveChangesAsync(cancellationToken);
        return ResultadoFactura<bool>.Ok(true);
    }

    public async Task<ResultadoFactura<byte[]>> PdfAsync(int id, CancellationToken cancellationToken)
    {
        var factura = await CargarAsync(id, cancellationToken);
        return factura is null
            ? ResultadoFactura<byte[]>.NoEncontrado(CrearFacturaValidador.MensajeNoDisponible)
            : ResultadoFactura<byte[]>.Ok(GeneradorPdfFactura.Generar(factura));
    }

    public Task<ResultadoFactura<InformeFacturasDto>> ConsultarItemsAsync(
        DateOnly? desde,
        DateOnly? hasta,
        int? proveedorId,
        int? construccionId,
        bool agrupado,
        int pagina,
        int tamano,
        bool todo,
        CancellationToken cancellationToken) =>
        ArmarInformeAsync(desde, hasta, proveedorId, construccionId, agrupado, pagina, tamano, todo, cancellationToken);

    public async Task<ResultadoFactura<byte[]>> ExcelItemsAsync(
        DateOnly? desde,
        DateOnly? hasta,
        int? proveedorId,
        int? construccionId,
        bool agrupado,
        CancellationToken cancellationToken)
    {
        var informe = await ArmarInformeAsync(desde, hasta, proveedorId, construccionId, agrupado, 1, 1, true, cancellationToken);
        return informe.Estado == EstadoFactura.Ok
            ? ResultadoFactura<byte[]>.Ok(GeneradorExcelFacturas.Generar(informe.Valor!))
            : ResultadoFactura<byte[]>.Invalido(informe.Mensaje ?? "");
    }

    public async Task<ResultadoFactura<byte[]>> PdfItemsAsync(
        DateOnly? desde,
        DateOnly? hasta,
        int? proveedorId,
        int? construccionId,
        bool agrupado,
        CancellationToken cancellationToken)
    {
        var informe = await ArmarInformeAsync(desde, hasta, proveedorId, construccionId, agrupado, 1, 1, true, cancellationToken);
        if (informe.Estado != EstadoFactura.Ok)
        {
            return ResultadoFactura<byte[]>.Invalido(informe.Mensaje ?? "");
        }

        return ResultadoFactura<byte[]>.Ok(GeneradorPdfFactura.GenerarInforme(informe.Valor!));
    }

    private async Task<ResultadoFactura<InformeFacturasDto>> ArmarInformeAsync(
        DateOnly? desde,
        DateOnly? hasta,
        int? proveedorId,
        int? construccionId,
        bool agrupado,
        int pagina,
        int tamano,
        bool todo,
        CancellationToken cancellationToken)
    {
        if (desde is not null && hasta is not null && hasta < desde)
        {
            return ResultadoFactura<InformeFacturasDto>.Invalido("La fecha final debe ser mayor o igual que la fecha inicial.");
        }

        var (paginaNormal, tamanoNormal) = Paginacion.Normalizar(pagina, tamano);
        var lineas = FiltrarLineas(desde, hasta, proveedorId, construccionId);
        var totalValor = await lineas.SumAsync(detalle => (decimal?)detalle.Subtotal, cancellationToken) ?? 0;
        var encabezado = await EncabezadoAsync(desde, hasta, proveedorId, construccionId, cancellationToken);
        List<ItemFacturaInformeDto> items;
        int cantidad;
        if (agrupado)
        {
            var grupos = lineas.GroupBy(detalle => new
            {
                Construccion = detalle.Construccion.Descripcion,
                Codigo = detalle.Insumo.Codigo ?? "",
                Insumo = detalle.Insumo.Descripcion,
                Unidad = detalle.UnidadMedida != null ? detalle.UnidadMedida.Nombre : detalle.Insumo.UnidadCompra
            });
            cantidad = await grupos.CountAsync(cancellationToken);
            var consulta = grupos
                .Select(grupo => new
                {
                    grupo.Key.Construccion,
                    grupo.Key.Codigo,
                    grupo.Key.Insumo,
                    grupo.Key.Unidad,
                    Cantidad = grupo.Sum(detalle => detalle.Cantidad),
                    Subtotal = grupo.Sum(detalle => detalle.Subtotal)
                })
                .OrderByDescending(grupo => grupo.Subtotal)
                .ThenBy(grupo => grupo.Insumo);
            var filas = todo
                ? await consulta.ToListAsync(cancellationToken)
                : await consulta.Skip((paginaNormal - 1) * tamanoNormal).Take(tamanoNormal).ToListAsync(cancellationToken);
            items = filas.Select(fila => new ItemFacturaInformeDto(
                null,
                null,
                null,
                fila.Construccion,
                fila.Codigo,
                fila.Insumo,
                "",
                fila.Unidad,
                fila.Cantidad,
                fila.Cantidad == 0 ? 0 : decimal.Round(fila.Subtotal / fila.Cantidad, 2, MidpointRounding.AwayFromZero),
                fila.Subtotal)).ToList();
        }
        else
        {
            cantidad = await lineas.CountAsync(cancellationToken);
            var consulta = lineas
                .OrderByDescending(detalle => detalle.Factura.Fecha)
                .ThenByDescending(detalle => detalle.FacturaId)
                .ThenBy(detalle => detalle.Id)
                .Select(detalle => new ItemFacturaInformeDto(
                    detalle.FacturaId,
                    detalle.Factura.Numero,
                    detalle.Factura.Fecha,
                    detalle.Construccion.Descripcion,
                    detalle.Insumo.Codigo ?? "",
                    detalle.Insumo.Descripcion,
                    detalle.Descripcion,
                    detalle.UnidadMedida != null ? detalle.UnidadMedida.Nombre : detalle.Insumo.UnidadCompra,
                    detalle.Cantidad,
                    detalle.Precio,
                    detalle.Subtotal));
            items = todo
                ? await consulta.ToListAsync(cancellationToken)
                : await consulta.Skip((paginaNormal - 1) * tamanoNormal).Take(tamanoNormal).ToListAsync(cancellationToken);
        }

        return ResultadoFactura<InformeFacturasDto>.Ok(new InformeFacturasDto(
            agrupado,
            desde,
            hasta,
            items,
            totalValor,
            encabezado,
            cantidad,
            todo ? 1 : paginaNormal,
            todo ? cantidad : tamanoNormal));
    }

    private IQueryable<Factura> Filtrar(
        DateOnly? desde,
        DateOnly? hasta,
        int? proveedorId,
        int? construccionId,
        string? numero,
        string? nombreProveedor,
        int? estado = null,
        bool? sinSegregacion = null,
        byte? soporteRechazo = null)
    {
        var consulta = _context.Facturas.AsNoTracking();
        if (estado is > 0)
        {
            var valor = (EstadoConciliacionFactura)estado.Value;
            consulta = consulta.Where(factura => factura.Estado == valor);
        }

        if (soporteRechazo is > 0)
        {
            var valor = (SoporteRechazo)soporteRechazo.Value;
            consulta = consulta.Where(factura => factura.SoporteRechazo == valor);
        }

        if (sinSegregacion == true)
        {
            consulta = consulta.Where(factura => factura.AprobacionSinSegregacion);
        }
        if (desde is not null)
        {
            consulta = consulta.Where(factura => factura.Fecha >= desde);
        }

        if (hasta is not null)
        {
            consulta = consulta.Where(factura => factura.Fecha <= hasta);
        }

        if (proveedorId is > 0)
        {
            consulta = consulta.Where(factura => factura.ProveedorId == proveedorId);
        }

        if (construccionId is > 0)
        {
            consulta = consulta.Where(factura => factura.Detalles.Any(detalle => detalle.ConstruccionId == construccionId));
        }

        var textoNumero = numero?.Trim();
        if (!string.IsNullOrEmpty(textoNumero))
        {
            consulta = consulta.Where(factura => factura.Numero.Contains(textoNumero));
        }

        var textoProveedor = nombreProveedor?.Trim();
        if (!string.IsNullOrEmpty(textoProveedor))
        {
            consulta = consulta.Where(factura => factura.Proveedor.Nombre.Contains(textoProveedor));
        }

        return consulta;
    }

    private IQueryable<FacturaDetalle> FiltrarLineas(
        DateOnly? desde,
        DateOnly? hasta,
        int? proveedorId,
        int? construccionId)
    {
        var consulta = _context.FacturaDetalles.AsNoTracking()
            .Where(detalle => detalle.Factura.Estado == EstadoConciliacionFactura.Conciliada
                || detalle.Factura.Estado == EstadoConciliacionFactura.Aprobada);
        if (desde is not null)
        {
            consulta = consulta.Where(detalle => detalle.Factura.Fecha >= desde);
        }

        if (hasta is not null)
        {
            consulta = consulta.Where(detalle => detalle.Factura.Fecha <= hasta);
        }

        if (proveedorId is > 0)
        {
            consulta = consulta.Where(detalle => detalle.Factura.ProveedorId == proveedorId);
        }

        if (construccionId is > 0)
        {
            consulta = consulta.Where(detalle => detalle.ConstruccionId == construccionId);
        }

        return consulta;
    }

    private async Task<IReadOnlyList<string>> EncabezadoAsync(
        DateOnly? desde,
        DateOnly? hasta,
        int? proveedorId,
        int? construccionId,
        CancellationToken cancellationToken)
    {
        var lineas = new List<string>();
        if (desde is not null && hasta is not null)
        {
            lineas.Add($"Del {desde:dd/MM/yyyy} al {hasta:dd/MM/yyyy}");
        }
        else if (desde is not null)
        {
            lineas.Add($"Desde {desde:dd/MM/yyyy}");
        }
        else if (hasta is not null)
        {
            lineas.Add($"Hasta {hasta:dd/MM/yyyy}");
        }

        if (construccionId is > 0)
        {
            var nombre = await _context.Construcciones
                .Where(item => item.Id == construccionId)
                .Select(item => item.Descripcion)
                .FirstOrDefaultAsync(cancellationToken);
            if (!string.IsNullOrWhiteSpace(nombre))
            {
                lineas.Add($"Construcción: {nombre}");
            }
        }

        if (proveedorId is > 0)
        {
            var nombre = await _context.Proveedores
                .Where(item => item.Id == proveedorId)
                .Select(item => item.Nombre)
                .FirstOrDefaultAsync(cancellationToken);
            if (!string.IsNullOrWhiteSpace(nombre))
            {
                lineas.Add($"Proveedor: {nombre}");
            }
        }

        return lineas;
    }

    private async Task<string?> ValidarReferenciasAsync(CrearFacturaSolicitud solicitud, CancellationToken cancellationToken)
    {
        var proveedorOk = await _context.Proveedores
            .AnyAsync(proveedor => proveedor.Id == solicitud.ProveedorId && proveedor.Activo, cancellationToken);
        if (!proveedorOk)
        {
            return CrearFacturaValidador.MensajeProveedor;
        }

        var construcciones = solicitud.Detalles.Select(linea => linea.ConstruccionId).Distinct().ToList();
        var construccionesOk = await _context.Construcciones
            .CountAsync(obra => construcciones.Contains(obra.Id) && obra.Activo, cancellationToken);
        if (construccionesOk != construcciones.Count)
        {
            return CrearFacturaValidador.MensajeConstruccion;
        }

        var insumos = solicitud.Detalles.Select(linea => linea.InsumoId).Distinct().ToList();
        var insumosOk = await _context.Insumos
            .CountAsync(insumo => insumos.Contains(insumo.Id) && insumo.Activo, cancellationToken);
        if (insumosOk != insumos.Count)
        {
            return CrearFacturaValidador.MensajeInsumo;
        }

        return null;
    }

    private async Task<Dictionary<int, int?>> UnidadesDeMaterialesAsync(
        CrearFacturaSolicitud solicitud,
        CancellationToken cancellationToken)
    {
        var ids = solicitud.Detalles.Select(linea => linea.InsumoId).Distinct().ToList();
        var materiales = await _context.Insumos
            .Where(insumo => ids.Contains(insumo.Id))
            .Select(insumo => new { insumo.Id, insumo.UnidadCompra, insumo.UnidadUso })
            .ToListAsync(cancellationToken);
        var catalogo = await _context.UnidadesMedida
            .Where(unidad => unidad.Activo)
            .Select(unidad => new { unidad.Id, unidad.Nombre })
            .ToListAsync(cancellationToken);
        var resultado = new Dictionary<int, int?>();
        foreach (var material in materiales)
        {
            var texto = string.IsNullOrWhiteSpace(material.UnidadCompra) ? material.UnidadUso : material.UnidadCompra;
            var coincidencia = catalogo.FirstOrDefault(unidad =>
                string.Equals(unidad.Nombre.Trim(), texto.Trim(), StringComparison.OrdinalIgnoreCase));
            resultado[material.Id] = coincidencia?.Id;
        }

        return resultado;
    }

    private Task<bool> NumeroRepetidoAsync(int id, CrearFacturaSolicitud solicitud, CancellationToken cancellationToken)
    {
        var numero = solicitud.Numero.Trim().ToLower();
        return _context.Facturas.AnyAsync(
            factura => factura.Id != id
                && factura.ProveedorId == solicitud.ProveedorId
                && factura.Numero.ToLower() == numero,
            cancellationToken);
    }

    private async Task<FacturaDto?> CargarAsync(int id, CancellationToken cancellationToken, int? usuarioId = null)
    {
        var factura = await _context.Facturas
            .AsNoTracking()
            .AsSplitQuery()
            .Include(item => item.Proveedor)
            .Include(item => item.UsuarioRegistro)
            .Include(item => item.Detalles).ThenInclude(detalle => detalle.Construccion)
            .Include(item => item.Detalles).ThenInclude(detalle => detalle.Insumo)
            .Include(item => item.Detalles).ThenInclude(detalle => detalle.UnidadMedida)
            .Include(item => item.Detalles).ThenInclude(detalle => detalle.OrdenCompraDetalle)
            .Include(item => item.OrdenesCompra).ThenInclude(item => item.OrdenCompra)
            .Include(item => item.NotasCredito)
            .Include(item => item.ReemplazadaPorFactura)
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (factura is null)
        {
            return null;
        }

        var detalles = factura.Detalles
            .OrderBy(detalle => detalle.Construccion.Descripcion)
            .ThenBy(detalle => detalle.Id)
            .Select(detalle => new LineaFacturaDto(
                detalle.Id,
                detalle.ConstruccionId,
                detalle.Construccion.Descripcion,
                detalle.InsumoId,
                detalle.Insumo.Codigo,
                detalle.Insumo.Descripcion,
                detalle.UnidadMedidaId,
                detalle.UnidadMedida?.Nombre ?? detalle.Insumo.UnidadCompra,
                detalle.Cantidad,
                detalle.Precio,
                detalle.Descripcion,
                detalle.Subtotal,
                detalle.OrdenCompraDetalleId,
                detalle.ResultadoCruce?.ToString(),
                detalle.DiferenciaPrecio,
                detalle.DiferenciaCantidad))
            .ToList();

        var decision = usuarioId is int actual
            ? await DecidirAsync(factura, actual, cancellationToken)
            : new DecisionAprobacion(false, null, factura.AprobacionSinSegregacion, await DiferenciaDeAsync(factura, cancellationToken), 0);

        var notas = factura.NotasCredito
            .OrderByDescending(item => item.FechaRegistro)
            .Select(item => new NotaCreditoResumenDto(
                item.Id,
                item.Numero,
                item.Fecha,
                item.Total,
                item.Origen.ToString()))
            .ToList();
        FacturaReemplazoDto? reemplazo = factura.ReemplazadaPorFacturaId is int nuevaId
            ? new FacturaReemplazoDto(nuevaId, factura.ReemplazadaPorFactura?.Numero ?? "")
            : null;
        var anuladaPorNota = await NotaCreditoTotalSobreAprobadaAsync(factura, cancellationToken);

        return new FacturaDto(
            factura.Id,
            factura.Numero,
            factura.Fecha,
            factura.ProveedorId,
            factura.Proveedor.Nombre,
            factura.OrdenCompra,
            factura.Observacion,
            factura.FechaRegistro,
            factura.UsuarioRegistroId,
            detalles.Sum(detalle => detalle.Subtotal),
            detalles,
            Convert.ToBase64String(factura.RowVersion ?? []),
            factura.Subtotal,
            factura.Iva,
            factura.Estado.ToString(),
            factura.Origen.ToString(),
            factura.JustificacionAprobacion,
            factura.OrdenesCompra.Select(item => item.OrdenCompraId).ToList(),
            decision.Diferencia,
            factura.UsuarioRegistro?.Nombre,
            factura.AprobacionSinSegregacion,
            decision.Puede,
            decision.Motivo,
            factura.SoporteRechazo?.ToString(),
            notas,
            reemplazo,
            anuladaPorNota,
            factura.ToleranciaAplicada,
            factura.ToleranciaAplicadaValor);
    }

    private async Task<bool> NotaCreditoTotalSobreAprobadaAsync(Factura factura, CancellationToken cancellationToken)
    {
        if (factura.Estado is not (EstadoConciliacionFactura.Aprobada or EstadoConciliacionFactura.Conciliada))
        {
            return false;
        }

        if (factura.NotasCredito.Count == 0)
        {
            return false;
        }

        var (_, _, redondeo) = await LecturaParametrosCompras.ToleranciasAsync(_context, cancellationToken);
        var totalLineas = factura.Detalles.Sum(detalle =>
            detalle.Subtotal > 0
                ? detalle.Subtotal
                : decimal.Round(detalle.Cantidad * detalle.Precio, 2, MidpointRounding.AwayFromZero))
            + factura.Iva;
        return EsNotaTotalSobreAprobada(
            factura.Estado,
            factura.NotasCredito.Count > 0,
            factura.Total,
            totalLineas,
            factura.NotasCredito.Sum(nota => nota.Total),
            redondeo);
    }

    private static bool EsNotaTotalSobreAprobada(
        EstadoConciliacionFactura estado,
        bool tieneNotas,
        decimal totalDocumento,
        decimal totalLineasConIva,
        decimal totalNotas,
        decimal redondeo)
    {
        if (estado is not (EstadoConciliacionFactura.Aprobada or EstadoConciliacionFactura.Conciliada) || !tieneNotas)
        {
            return false;
        }

        var totalFactura = totalDocumento > 0 ? totalDocumento : totalLineasConIva;
        return Math.Abs(totalNotas - totalFactura) <= redondeo;
    }

    private static FacturaDetalle CrearDetalle(LineaFacturaSolicitud linea, IReadOnlyDictionary<int, int?> unidades) =>
        new()
        {
            ConstruccionId = linea.ConstruccionId,
            InsumoId = linea.InsumoId,
            UnidadMedidaId = unidades.TryGetValue(linea.InsumoId, out var unidadId) ? unidadId : null,
            Cantidad = decimal.Round(linea.Cantidad, 4, MidpointRounding.AwayFromZero),
            Precio = decimal.Round(linea.Precio, 2, MidpointRounding.AwayFromZero),
            Descripcion = (linea.Descripcion ?? "").Trim(),
            OrdenCompraDetalleId = linea.OrdenCompraDetalleId
        };

    public async Task<ResultadoFactura<IReadOnlyList<PrecargaFacturaDto>>> PrecargaAsync(
        IReadOnlyList<int> ordenesCompraIds,
        CancellationToken cancellationToken)
    {
        var saldos = new List<PrecargaFacturaDto>();
        foreach (var ordenId in ordenesCompraIds.Distinct())
        {
            var detalles = await _context.OrdenCompraDetalles.AsNoTracking()
                .Where(item => item.OrdenCompraId == ordenId)
                .ToListAsync(cancellationToken);
            var recibido = await _context.RecepcionDetalles.AsNoTracking()
                .Where(item => item.Recepcion.OrdenCompraId == ordenId && item.OrdenCompraDetalleId != null)
                .GroupBy(item => item.OrdenCompraDetalleId!.Value)
                .Select(grupo => new { Id = grupo.Key, Cantidad = grupo.Sum(item => item.CantidadConforme) })
                .ToListAsync(cancellationToken);
            var facturado = await FacturadoOrdenCompraConsulta.CantidadesNetasPorDetalleAsync(
                _context,
                detalles.Select(item => item.Id).ToArray(),
                null,
                cancellationToken);
            foreach (var detalle in detalles)
            {
                var conforme = recibido.FirstOrDefault(item => item.Id == detalle.Id)?.Cantidad ?? 0;
                var ya = facturado.TryGetValue(detalle.Id, out var cantidad) ? cantidad : 0;
                var pendiente = conforme - ya;
                if (pendiente <= 0)
                {
                    continue;
                }

                saldos.Add(new PrecargaFacturaDto(
                    detalle.Id, ordenId, detalle.ConstruccionId, detalle.InsumoId, detalle.Descripcion, pendiente, detalle.PrecioPactado));
            }
        }

        return ResultadoFactura<IReadOnlyList<PrecargaFacturaDto>>.Ok(saldos);
    }

    public async Task<ResultadoFactura<FacturaDto>> CruzarAsync(int id, CancellationToken cancellationToken)
    {
        var factura = await _context.Facturas.Include(item => item.Detalles).Include(item => item.OrdenesCompra)
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (factura is null)
        {
            return ResultadoFactura<FacturaDto>.NoEncontrado(CrearFacturaValidador.MensajeNoDisponible);
        }

        if (factura.Estado is not (EstadoConciliacionFactura.PendienteCruce or EstadoConciliacionFactura.ConDiferencias))
        {
            return ResultadoFactura<FacturaDto>.Invalido("Esta factura no se vuelve a cruzar.");
        }

        await EjecutarCruceAsync(factura, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
        return ResultadoFactura<FacturaDto>.Ok((await CargarAsync(id, cancellationToken))!);
    }

    public async Task<ResultadoFactura<FacturaDto>> AprobarAsync(
        int id, string justificacion, int usuarioId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(justificacion) || justificacion.Trim().Length < 10)
        {
            return ResultadoFactura<FacturaDto>.Invalido("La justificación debe tener al menos 10 caracteres.");
        }

        var factura = await FacturaParaDecisionAsync(id, cancellationToken);
        if (factura is null)
        {
            return ResultadoFactura<FacturaDto>.NoEncontrado(CrearFacturaValidador.MensajeNoDisponible);
        }

        if (factura.Estado != EstadoConciliacionFactura.ConDiferencias)
        {
            return ResultadoFactura<FacturaDto>.Invalido("Solo se aprueba una factura con diferencias.");
        }

        var decision = await DecidirAsync(factura, usuarioId, cancellationToken);
        if (!decision.Puede)
        {
            return ResultadoFactura<FacturaDto>.Invalido(decision.Motivo ?? "No puede aprobar esta factura.");
        }

        var texto = justificacion.Trim();
        factura.Estado = EstadoConciliacionFactura.Aprobada;
        factura.JustificacionAprobacion = texto;
        factura.AprobadaPorId = usuarioId;
        factura.AprobadaEn = DateTime.UtcNow;
        factura.AprobacionSinSegregacion = decision.SinSegregacion;
        await AuditarAsync(
            factura.Id, AccionAuditoria.Aprobar, usuarioId, decision.Diferencia, decision.Umbral, texto, decision.SinSegregacion, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
        return ResultadoFactura<FacturaDto>.Ok((await CargarAsync(id, cancellationToken, usuarioId))!);
    }

    public async Task<ResultadoFactura<FacturaDto>> RechazarAsync(
        int id, string motivo, int usuarioId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(motivo))
        {
            return ResultadoFactura<FacturaDto>.Invalido("Debe indicar el motivo del rechazo.");
        }

        var factura = await FacturaParaDecisionAsync(id, cancellationToken);
        if (factura is null)
        {
            return ResultadoFactura<FacturaDto>.NoEncontrado(CrearFacturaValidador.MensajeNoDisponible);
        }

        if (factura.Estado != EstadoConciliacionFactura.ConDiferencias)
        {
            return ResultadoFactura<FacturaDto>.Invalido("Solo se rechaza una factura con diferencias.");
        }

        var texto = motivo.Trim();
        var diferencia = await DiferenciaDeAsync(factura, cancellationToken);
        var umbral = await LecturaParametrosCompras.UmbralAprobacionAsync(_context, cancellationToken);
        factura.Estado = EstadoConciliacionFactura.Rechazada;
        factura.SoporteRechazo = SoporteRechazo.Pendiente;
        factura.JustificacionAprobacion = texto;
        factura.AprobadaPorId = usuarioId;
        factura.AprobadaEn = DateTime.UtcNow;
        await AuditarAsync(
            factura.Id, AccionAuditoria.Rechazar, usuarioId, diferencia, umbral, texto, factura.AprobacionSinSegregacion, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
        return ResultadoFactura<FacturaDto>.Ok((await CargarAsync(id, cancellationToken, usuarioId))!);
    }

    private Task<Factura?> FacturaParaDecisionAsync(int id, CancellationToken cancellationToken) =>
        _context.Facturas
            .Include(item => item.Detalles).ThenInclude(detalle => detalle.OrdenCompraDetalle)
            .Include(item => item.OrdenesCompra).ThenInclude(item => item.OrdenCompra)
            .Include(item => item.NotasCredito)
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);

    private async Task<DecisionAprobacion> DecidirAsync(Factura factura, int usuarioId, CancellationToken cancellationToken)
    {
        var diferencia = await DiferenciaDeAsync(factura, cancellationToken);
        var umbral = await LecturaParametrosCompras.UmbralAprobacionAsync(_context, cancellationToken);
        if (factura.Estado != EstadoConciliacionFactura.ConDiferencias)
        {
            return new DecisionAprobacion(false, "Solo se aprueba una factura con diferencias.", factura.AprobacionSinSegregacion, diferencia, umbral);
        }

        var administradores = await _context.Usuarios.CountAsync(
            usuario => usuario.Activo && usuario.TipoUsuarioId == PerfilesUsuario.Administrador,
            cancellationToken);
        if (administradores <= 1)
        {
            return new DecisionAprobacion(true, null, true, diferencia, umbral);
        }

        var emitio = factura.OrdenesCompra.Any(enlace => enlace.OrdenCompra.EmitidaPorId == usuarioId);
        var registroNota = factura.NotasCredito.Any(nota => nota.UsuarioRegistroId == usuarioId);
        if (usuarioId == factura.UsuarioRegistroId || emitio || registroNota)
        {
            return new DecisionAprobacion(false, DiferenciaAprobacionFactura.MensajeMismoResponsable, false, diferencia, umbral);
        }

        var puede = await _context.Usuarios.AsNoTracking()
            .Where(usuario => usuario.Id == usuarioId)
            .Select(usuario => usuario.PuedeAprobarCompras)
            .SingleOrDefaultAsync(cancellationToken);
        if (diferencia >= umbral && !puede)
        {
            return new DecisionAprobacion(
                false,
                DiferenciaAprobacionFactura.MensajeSuperaUmbral(diferencia, umbral),
                false,
                diferencia,
                umbral);
        }

        return new DecisionAprobacion(true, null, false, diferencia, umbral);
    }

    private async Task<decimal> DiferenciaDeAsync(Factura factura, CancellationToken cancellationToken)
    {
        var (_, _, redondeo) = await LecturaParametrosCompras.ToleranciasAsync(_context, cancellationToken);
        return DiferenciaAprobacionFactura.Calcular(
            factura.Detalles.Select(detalle => new LineaDiferenciaAprobacion(
                detalle.Cantidad,
                detalle.DiferenciaPrecio,
                detalle.DiferenciaCantidad,
                detalle.OrdenCompraDetalle?.PrecioPactado ?? 0,
                detalle.ResultadoCruce,
                detalle.Precio,
                detalle.Subtotal)),
            factura.Subtotal,
            factura.Iva,
            factura.Total,
            redondeo);
    }

    private Task AuditarAsync(
        int facturaId,
        AccionAuditoria accion,
        int usuarioId,
        decimal diferencia,
        decimal umbral,
        string justificacion,
        bool sinSegregacion,
        CancellationToken cancellationToken) =>
        _auditoria.RegistrarAsync(
            "Factura",
            facturaId.ToString(),
            accion,
            usuarioId,
            JsonSerializer.Serialize(new { diferencia, umbral, justificacion, sinSegregacion }),
            cancellationToken);

    private sealed record DecisionAprobacion(
        bool Puede,
        string? Motivo,
        bool SinSegregacion,
        decimal Diferencia,
        decimal Umbral);

    private async Task<string?> AplicarDocumentoAsync(
        Factura factura, CrearFacturaSolicitud solicitud, CancellationToken cancellationToken)
    {
        var suma = factura.Detalles.Sum(detalle => decimal.Round(detalle.Cantidad * detalle.Precio, 2));
        var electronica = solicitud.Origen == OrigenFactura.Electronica || factura.Origen == OrigenFactura.Electronica;
        factura.Origen = electronica ? OrigenFactura.Electronica : OrigenFactura.Manual;
        factura.Iva = solicitud.Iva;
        if (electronica)
        {
            factura.Subtotal = solicitud.Subtotal == 0 ? suma : solicitud.Subtotal;
            factura.Total = solicitud.Total == 0 ? factura.Subtotal + factura.Iva : solicitud.Total;
        }
        else
        {
            if (solicitud.Subtotal <= 0 || solicitud.Total <= 0 || solicitud.Iva < 0)
            {
                return "Indique el subtotal, el IVA y el total de la factura.";
            }

            factura.Subtotal = solicitud.Subtotal;
            factura.Total = solicitud.Total;
        }

        factura.OrdenesCompra.Clear();
        if (solicitud.OrdenesCompraIds.Count > 0)
        {
            var ids = solicitud.OrdenesCompraIds.Distinct().ToArray();
            var ordenes = await _context.OrdenesCompra.Where(item => ids.Contains(item.Id)).ToListAsync(cancellationToken);
            if (ordenes.Count != ids.Length)
            {
                return "Hay órdenes de compra que no existen.";
            }

            if (ordenes.Any(item => item.ProveedorId != solicitud.ProveedorId))
            {
                return "Todas las órdenes deben ser del mismo proveedor de la factura.";
            }

            if (ordenes.Any(item => item.Estado is not (EstadoOrdenCompra.Emitida or EstadoOrdenCompra.RecibidaParcial or EstadoOrdenCompra.Recibida)))
            {
                return "La orden de compra no está disponible para facturar.";
            }

            foreach (var orden in ordenes)
            {
                factura.OrdenesCompra.Add(new FacturaOrdenCompra { OrdenCompraId = orden.Id, OrdenCompra = orden });
            }
        }

        await EjecutarCruceAsync(factura, cancellationToken);
        return null;
    }

    private Task EjecutarCruceAsync(Factura factura, CancellationToken cancellationToken) =>
        FacturaCruceEjecutor.EjecutarAsync(_context, factura, null, cancellationToken);

    private static string? ValidarForma(CrearFacturaSolicitud solicitud)
    {
        var resultado = new CrearFacturaValidador().Validate(solicitud);
        return resultado.IsValid ? null : resultado.Errors[0].ErrorMessage;
    }

    private static string? Texto(string? valor)
    {
        var limpio = valor?.Trim();
        return string.IsNullOrEmpty(limpio) ? null : limpio;
    }
}
