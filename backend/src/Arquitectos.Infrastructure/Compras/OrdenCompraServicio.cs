using System.Data;
using Arquitectos.Application;
using Arquitectos.Application.Actas;
using Arquitectos.Application.Compras;
using Arquitectos.Application.Presupuestos;
using Arquitectos.Domain.Entidades;
using Arquitectos.Infrastructure.Informes;
using Arquitectos.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;

namespace Arquitectos.Infrastructure.Compras;

public sealed class OrdenCompraServicio : IOrdenCompraServicio
{
    private readonly ArquitectosDbContext _context;

    public OrdenCompraServicio(ArquitectosDbContext context)
    {
        _context = context;
    }

    public async Task<ResultadoCompra<ConsultaOrdenesDto>> ConsultarAsync(
        int? proveedorId, int? construccionId, EstadoOrdenCompra? estado, DateOnly? desde, DateOnly? hasta,
        int pagina, int tamano, int usuarioId, bool verPrecios, CancellationToken cancellationToken)
    {
        var obras = await ObrasPermitidas.IdsAsync(_context, usuarioId, cancellationToken);
        var (paginaNormal, tamanoNormal) = Paginacion.Normalizar(pagina, tamano);
        var consulta = _context.OrdenesCompra.AsNoTracking().AsQueryable();
        if (obras is not null)
        {
            consulta = consulta.Where(item => obras.Contains(item.ConstruccionId));
        }

        if (proveedorId is > 0)
        {
            consulta = consulta.Where(item => item.ProveedorId == proveedorId);
        }

        if (construccionId is > 0)
        {
            consulta = consulta.Where(item => item.ConstruccionId == construccionId);
        }

        if (estado is not null)
        {
            consulta = consulta.Where(item => item.Estado == estado);
        }

        if (desde is not null)
        {
            consulta = consulta.Where(item => item.Fecha >= desde);
        }

        if (hasta is not null)
        {
            consulta = consulta.Where(item => item.Fecha <= hasta);
        }

        var total = await consulta.CountAsync(cancellationToken);
        var filas = await consulta
            .OrderByDescending(item => item.Numero)
            .Skip((paginaNormal - 1) * tamanoNormal)
            .Take(tamanoNormal)
            .Select(item => new
            {
                item.Id,
                item.Numero,
                Proveedor = item.Proveedor.Nombre,
                Construccion = item.Construccion.Descripcion,
                item.Fecha,
                item.Estado,
                Total = item.Detalles.Sum(detalle => detalle.Subtotal),
                Pedido = item.Detalles.Sum(detalle => detalle.Cantidad),
                Conforme = item.Recepciones.SelectMany(recepcion => recepcion.Detalles).Sum(detalle => detalle.CantidadConforme)
            })
            .ToListAsync(cancellationToken);

        var items = filas.Select(item => new OrdenCompraResumenDto(
            item.Id,
            item.Numero,
            Texto(item.Numero),
            item.Proveedor,
            item.Construccion,
            item.Fecha,
            item.Estado.ToString(),
            verPrecios ? item.Total : null,
            item.Pedido <= 0 ? 0 : Math.Round(item.Conforme / item.Pedido * 100m, 1))).ToList();
        return ResultadoCompra<ConsultaOrdenesDto>.Ok(new ConsultaOrdenesDto(items, total, paginaNormal, tamanoNormal));
    }

    public async Task<ResultadoCompra<OrdenCompraDto>> ObtenerAsync(
        int id, int usuarioId, bool verPrecios, CancellationToken cancellationToken)
    {
        var orden = await CargarAsync(id, verPrecios, cancellationToken);
        if (orden is null)
        {
            return ResultadoCompra<OrdenCompraDto>.NoEncontrado("La orden de compra no está disponible.");
        }

        if (!await PuedeVerAsync(id, usuarioId, cancellationToken))
        {
            return ResultadoCompra<OrdenCompraDto>.Prohibido("No tiene acceso a esta obra.");
        }

        return ResultadoCompra<OrdenCompraDto>.Ok(orden);
    }

    public Task<ResultadoCompra<OrdenCompraDto>> CrearAsync(
        OrdenCompraSolicitud solicitud, int usuarioId, CancellationToken cancellationToken) =>
        GuardarAsync(null, solicitud, usuarioId, cancellationToken);

    public Task<ResultadoCompra<OrdenCompraDto>> ActualizarAsync(
        int id, OrdenCompraSolicitud solicitud, int usuarioId, CancellationToken cancellationToken) =>
        GuardarAsync(id, solicitud, usuarioId, cancellationToken);

    public async Task<ResultadoCompra<bool>> EliminarAsync(int id, CancellationToken cancellationToken)
    {
        var orden = await _context.OrdenesCompra.Include(item => item.Detalles)
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (orden is null)
        {
            return ResultadoCompra<bool>.NoEncontrado("La orden de compra no está disponible.");
        }

        if (orden.Estado != EstadoOrdenCompra.Borrador)
        {
            return ResultadoCompra<bool>.Invalido("Solo se puede eliminar una orden en borrador.");
        }

        _context.OrdenesCompra.Remove(orden);
        await _context.SaveChangesAsync(cancellationToken);
        return ResultadoCompra<bool>.Ok(true);
    }

    public async Task<ResultadoCompra<OrdenCompraDto>> EmitirAsync(int id, int usuarioId, CancellationToken cancellationToken)
    {
        var orden = await _context.OrdenesCompra.Include(item => item.Detalles).Include(item => item.Proveedor)
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (orden is null)
        {
            return ResultadoCompra<OrdenCompraDto>.NoEncontrado("La orden de compra no está disponible.");
        }

        if (orden.Estado != EstadoOrdenCompra.Borrador)
        {
            return ResultadoCompra<OrdenCompraDto>.Invalido("Solo se puede emitir una orden en borrador.");
        }

        if (orden.Detalles.Count == 0 || orden.Detalles.Any(detalle => detalle.Cantidad <= 0))
        {
            return ResultadoCompra<OrdenCompraDto>.Invalido("La orden debe tener cantidades mayores que cero.");
        }

        if (!orden.Proveedor.Activo)
        {
            return ResultadoCompra<OrdenCompraDto>.Invalido("El proveedor no está activo.");
        }

        var obras = orden.Detalles.Select(detalle => detalle.ConstruccionId).Distinct().ToList();
        var conPresupuesto = await _context.Presupuestos.AsNoTracking()
            .Where(presupuesto => presupuesto.ConstruccionId != null
                && obras.Contains(presupuesto.ConstruccionId.Value)
                && presupuesto.Estado == EstadoPresupuesto.Aprobado
                && !presupuesto.EsPlantilla)
            .Select(presupuesto => presupuesto.ConstruccionId!.Value)
            .ToListAsync(cancellationToken);
        var obrasConPresupuesto = conPresupuesto.ToHashSet();
        foreach (var detalle in orden.Detalles)
        {
            if (!obrasConPresupuesto.Contains(detalle.ConstruccionId) || detalle.PresupuestoItemId is > 0)
            {
                continue;
            }

            var prefijo = $"Línea {detalle.Descripcion}: ";
            if (!detalle.NoPresupuestado)
            {
                return ResultadoCompra<OrdenCompraDto>.Invalido(prefijo + CrearActaValidador.MensajeItemPresupuestoRequerido);
            }

            if ((detalle.MotivoNoPresupuestado ?? "").Trim().Length < 10)
            {
                return ResultadoCompra<OrdenCompraDto>.Invalido(prefijo + CrearActaValidador.MensajeMotivoNoPresupuestado);
            }
        }

        orden.Estado = EstadoOrdenCompra.Emitida;
        orden.EmitidaEn = DateTime.UtcNow;
        orden.EmitidaPorId = usuarioId;
        orden.ModificadaEn = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);
        return ResultadoCompra<OrdenCompraDto>.Ok((await CargarAsync(id, true, cancellationToken))!);
    }

    public async Task<ResultadoCompra<OrdenCompraDto>> AnularAsync(int id, string motivo, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(motivo))
        {
            return ResultadoCompra<OrdenCompraDto>.Invalido("Debe indicar el motivo de la anulación.");
        }

        var orden = await _context.OrdenesCompra.Include(item => item.Recepciones)
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (orden is null)
        {
            return ResultadoCompra<OrdenCompraDto>.NoEncontrado("La orden de compra no está disponible.");
        }

        if (orden.Recepciones.Count > 0)
        {
            return ResultadoCompra<OrdenCompraDto>.Invalido("No se puede anular una orden que ya tiene recepciones.");
        }

        orden.Estado = EstadoOrdenCompra.Anulada;
        orden.MotivoAnulacion = motivo.Trim();
        orden.ModificadaEn = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);
        return ResultadoCompra<OrdenCompraDto>.Ok((await CargarAsync(id, true, cancellationToken))!);
    }

    public async Task<ResultadoCompra<OrdenCompraDto>> CerrarAsync(int id, string motivo, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(motivo))
        {
            return ResultadoCompra<OrdenCompraDto>.Invalido("Debe indicar el motivo del cierre.");
        }

        var orden = await _context.OrdenesCompra.SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (orden is null)
        {
            return ResultadoCompra<OrdenCompraDto>.NoEncontrado("La orden de compra no está disponible.");
        }

        if (orden.Estado != EstadoOrdenCompra.RecibidaParcial)
        {
            return ResultadoCompra<OrdenCompraDto>.Invalido("Solo se cierra una orden recibida de forma parcial.");
        }

        orden.Estado = EstadoOrdenCompra.Cerrada;
        orden.Observacion = string.IsNullOrWhiteSpace(orden.Observacion)
            ? motivo.Trim()
            : $"{orden.Observacion} Cierre: {motivo.Trim()}";
        orden.ModificadaEn = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);
        return ResultadoCompra<OrdenCompraDto>.Ok((await CargarAsync(id, true, cancellationToken))!);
    }

    public async Task<ResultadoCompra<byte[]>> PdfAsync(int id, int usuarioId, bool verPrecios, CancellationToken cancellationToken)
    {
        if (!await PuedeVerAsync(id, usuarioId, cancellationToken))
        {
            return ResultadoCompra<byte[]>.Prohibido("No tiene acceso a esta obra.");
        }

        var orden = await CargarAsync(id, verPrecios, cancellationToken);
        return orden is null
            ? ResultadoCompra<byte[]>.NoEncontrado("La orden de compra no está disponible.")
            : ResultadoCompra<byte[]>.Ok(GenerarPdf(orden, verPrecios));
    }

    public async Task<ResultadoCompra<IReadOnlyList<SaldoLineaDto>>> SaldosAsync(int id, int usuarioId, CancellationToken cancellationToken)
    {
        if (!await _context.OrdenesCompra.AnyAsync(item => item.Id == id, cancellationToken))
        {
            return ResultadoCompra<IReadOnlyList<SaldoLineaDto>>.NoEncontrado("La orden de compra no está disponible.");
        }

        if (!await PuedeVerAsync(id, usuarioId, cancellationToken))
        {
            return ResultadoCompra<IReadOnlyList<SaldoLineaDto>>.Prohibido("No tiene acceso a esta obra.");
        }

        return ResultadoCompra<IReadOnlyList<SaldoLineaDto>>.Ok(await CalcularSaldosAsync(id, cancellationToken));
    }

    public static string Texto(int numero) => $"OC-{numero:000000}";

    private async Task<ResultadoCompra<OrdenCompraDto>> GuardarAsync(
        int? id, OrdenCompraSolicitud solicitud, int usuarioId, CancellationToken cancellationToken)
    {
        OrdenCompra orden;
        if (id is null)
        {
            orden = new OrdenCompra
            {
                Numero = await SiguienteNumeroAsync(cancellationToken),
                FechaRegistro = DateTime.UtcNow,
                UsuarioRegistroId = usuarioId,
                Estado = EstadoOrdenCompra.Borrador
            };
            _context.OrdenesCompra.Add(orden);
        }
        else
        {
            var existente = await _context.OrdenesCompra.Include(item => item.Detalles)
                .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
            if (existente is null)
            {
                return ResultadoCompra<OrdenCompraDto>.NoEncontrado("La orden de compra no está disponible.");
            }

            orden = existente;
            if (orden.Estado != EstadoOrdenCompra.Borrador)
            {
                return ResultadoCompra<OrdenCompraDto>.Invalido("Una orden emitida no se puede editar.");
            }

            if (ReglasPresupuesto.VersionDistinta(orden.RowVersion, solicitud.RowVersion))
            {
                return ResultadoCompra<OrdenCompraDto>.Conflicto("Otra persona modificó esta orden.");
            }
        }

        var proveedor = await _context.Proveedores.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == solicitud.ProveedorId, cancellationToken);
        if (proveedor is null)
        {
            return ResultadoCompra<OrdenCompraDto>.Invalido("Debe seleccionar el proveedor.");
        }

        var error = await ValidarLineasAsync(solicitud, cancellationToken);
        if (error is not null)
        {
            return ResultadoCompra<OrdenCompraDto>.Invalido(error);
        }

        orden.ProveedorId = solicitud.ProveedorId;
        orden.ConstruccionId = solicitud.ConstruccionId;
        orden.Fecha = solicitud.Fecha;
        orden.FechaEntrega = solicitud.FechaEntrega;
        orden.LugarEntrega = TextoLibre(solicitud.LugarEntrega);
        orden.Observacion = TextoLibre(solicitud.Observacion);
        orden.ModificadaEn = DateTime.UtcNow;
        if (id is not null)
        {
            _context.OrdenCompraDetalles.RemoveRange(orden.Detalles);
            orden.Detalles.Clear();
        }

        var listas = await _context.ProveedorMateriales.AsNoTracking()
            .Where(item => item.ProveedorId == solicitud.ProveedorId && item.Activo)
            .ToListAsync(cancellationToken);
        foreach (var linea in solicitud.Detalles)
        {
            var lista = listas.FirstOrDefault(item => item.InsumoId == linea.InsumoId);
            var precioLista = lista?.Precio;
            if (precioLista != linea.PrecioPactado && string.IsNullOrWhiteSpace(linea.MotivoPrecio))
            {
                return ResultadoCompra<OrdenCompraDto>.Invalido("Debe indicar el motivo cuando el precio pactado difiere de la lista.");
            }

            var insumo = await _context.Insumos.AsNoTracking().SingleAsync(item => item.Id == linea.InsumoId, cancellationToken);
            var tieneItem = linea.PresupuestoItemId is > 0;
            orden.Detalles.Add(new OrdenCompraDetalle
            {
                ConstruccionId = linea.ConstruccionId > 0 ? linea.ConstruccionId : solicitud.ConstruccionId,
                InsumoId = linea.InsumoId,
                Cantidad = decimal.Round(linea.Cantidad, 4),
                PrecioLista = precioLista,
                PrecioPactado = decimal.Round(linea.PrecioPactado, 2),
                MotivoPrecio = TextoLibre(linea.MotivoPrecio),
                PresupuestoItemId = tieneItem ? linea.PresupuestoItemId : null,
                NoPresupuestado = tieneItem ? false : linea.NoPresupuestado,
                MotivoNoPresupuestado = tieneItem ? null : TextoLibre(linea.MotivoNoPresupuestado),
                Descripcion = string.IsNullOrWhiteSpace(linea.Descripcion) ? insumo.Descripcion : linea.Descripcion.Trim(),
                Subtotal = decimal.Round(linea.Cantidad * linea.PrecioPactado, 2)
            });
        }

        await _context.SaveChangesAsync(cancellationToken);
        return ResultadoCompra<OrdenCompraDto>.Ok((await CargarAsync(orden.Id, true, cancellationToken))!);
    }

    private async Task<string?> ValidarLineasAsync(OrdenCompraSolicitud solicitud, CancellationToken cancellationToken)
    {
        if (solicitud.Fecha == default)
        {
            return "Debe indicar la fecha.";
        }

        if (!await _context.Construcciones.AnyAsync(item => item.Id == solicitud.ConstruccionId, cancellationToken))
        {
            return "Debe seleccionar la obra.";
        }

        foreach (var linea in solicitud.Detalles)
        {
            if (linea.Cantidad <= 0)
            {
                return "La cantidad debe ser mayor que cero.";
            }

            if (!await _context.Insumos.AnyAsync(item => item.Id == linea.InsumoId, cancellationToken))
            {
                return "Debe seleccionar el insumo.";
            }
        }

        return null;
    }

    private async Task<int> SiguienteNumeroAsync(CancellationToken cancellationToken)
    {
        if (_context.Database.IsSqlServer())
        {
            var conexion = _context.Database.GetDbConnection();
            if (conexion.State != ConnectionState.Open)
            {
                await conexion.OpenAsync(cancellationToken);
            }

            await using var comando = conexion.CreateCommand();
            comando.CommandText = "SELECT NEXT VALUE FOR dbo.OrdenCompraNumero";
            var valor = await comando.ExecuteScalarAsync(cancellationToken);
            return Convert.ToInt32(valor);
        }

        var maximo = await _context.OrdenesCompra.MaxAsync(item => (int?)item.Numero, cancellationToken) ?? 0;
        return maximo + 1;
    }

    private Task<bool> PuedeVerAsync(int id, int usuarioId, CancellationToken cancellationToken) =>
        ObrasPermitidas.PuedeVerOrdenAsync(_context, usuarioId, id, cancellationToken);

    private async Task<OrdenCompraDto?> CargarAsync(int id, bool verPrecios, CancellationToken cancellationToken)
    {
        var orden = await _context.OrdenesCompra.AsNoTracking()
            .Include(item => item.Proveedor)
            .Include(item => item.Construccion)
            .Include(item => item.Detalles).ThenInclude(detalle => detalle.Insumo)
            .Include(item => item.Detalles).ThenInclude(detalle => detalle.Construccion)
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (orden is null)
        {
            return null;
        }

        var insumoIds = orden.Detalles.Select(detalle => detalle.InsumoId).ToArray();
        var otros = await _context.ProveedorMateriales.AsNoTracking()
            .Where(item => insumoIds.Contains(item.InsumoId) && item.ProveedorId != orden.ProveedorId && item.Activo)
            .Select(item => new { item.InsumoId, item.Precio, Proveedor = item.Proveedor.Nombre })
            .ToListAsync(cancellationToken);
        var vigentes = await _context.ProveedorMateriales.AsNoTracking()
            .Where(item => item.ProveedorId == orden.ProveedorId && insumoIds.Contains(item.InsumoId))
            .ToDictionaryAsync(item => item.InsumoId, item => item.Precio, cancellationToken);
        var itemIds = orden.Detalles.Where(detalle => detalle.PresupuestoItemId != null).Select(detalle => detalle.PresupuestoItemId!.Value).ToArray();
        var presupuestos = await _context.Set<PresupuestoItem>().AsNoTracking()
            .Where(item => itemIds.Contains(item.Id))
            .ToDictionaryAsync(item => item.Id, item => item.Cantidad, cancellationToken);

        var lineas = orden.Detalles.Select(detalle =>
        {
            var otro = otros.Where(item => item.InsumoId == detalle.InsumoId).OrderBy(item => item.Precio).FirstOrDefault();
            vigentes.TryGetValue(detalle.InsumoId, out var vigente);
            decimal? saldo = detalle.PresupuestoItemId is int itemId && presupuestos.TryGetValue(itemId, out var cantidad)
                ? cantidad
                : null;
            return new LineaOrdenCompraDto(
                detalle.Id,
                detalle.ConstruccionId,
                detalle.Construccion.Descripcion,
                detalle.InsumoId,
                detalle.Insumo.Codigo,
                detalle.Insumo.Descripcion,
                detalle.Descripcion,
                detalle.Insumo.UnidadCompra,
                detalle.Cantidad,
                verPrecios ? detalle.PrecioLista : null,
                verPrecios ? detalle.PrecioPactado : null,
                verPrecios ? detalle.MotivoPrecio : null,
                verPrecios ? detalle.Subtotal : null,
                detalle.PresupuestoItemId,
                verPrecios ? otro?.Precio : null,
                verPrecios ? otro?.Proveedor : null,
                saldo,
                vigentes.ContainsKey(detalle.InsumoId) && detalle.PrecioLista != vigente,
                detalle.NoPresupuestado,
                detalle.MotivoNoPresupuestado);
        }).ToList();

        return new OrdenCompraDto(
            orden.Id,
            orden.Numero,
            Texto(orden.Numero),
            orden.ProveedorId,
            orden.Proveedor.Nombre,
            orden.ConstruccionId,
            orden.Construccion.Descripcion,
            orden.Fecha,
            orden.FechaEntrega,
            orden.LugarEntrega,
            orden.Observacion,
            orden.Estado.ToString(),
            verPrecios ? lineas.Sum(linea => linea.Subtotal ?? 0) : null,
            Convert.ToBase64String(orden.RowVersion ?? []),
            lineas);
    }

    private async Task<IReadOnlyList<SaldoLineaDto>> CalcularSaldosAsync(int id, CancellationToken cancellationToken)
    {
        var detalles = await _context.OrdenCompraDetalles.AsNoTracking().Where(item => item.OrdenCompraId == id).ToListAsync(cancellationToken);
        var recepcion = await _context.RecepcionDetalles.AsNoTracking()
            .Where(item => item.Recepcion.OrdenCompraId == id && item.OrdenCompraDetalleId != null)
            .GroupBy(item => item.OrdenCompraDetalleId!.Value)
            .Select(grupo => new
            {
                Id = grupo.Key,
                Conforme = grupo.Sum(item => item.CantidadConforme),
                Rechazado = grupo.Sum(item => item.CantidadRechazada)
            })
            .ToListAsync(cancellationToken);
        var facturado = await _context.FacturaDetalles.AsNoTracking()
            .Where(item => item.OrdenCompraDetalleId != null
                && item.OrdenCompraDetalle!.OrdenCompraId == id
                && item.Factura.Estado != EstadoConciliacionFactura.Rechazada)
            .GroupBy(item => item.OrdenCompraDetalleId!.Value)
            .Select(grupo => new { Id = grupo.Key, Cantidad = grupo.Sum(item => item.Cantidad) })
            .ToListAsync(cancellationToken);

        return detalles.Select(detalle =>
        {
            var rec = recepcion.FirstOrDefault(item => item.Id == detalle.Id);
            var fac = facturado.FirstOrDefault(item => item.Id == detalle.Id);
            var conforme = rec?.Conforme ?? 0;
            var rechazado = rec?.Rechazado ?? 0;
            var ya = fac?.Cantidad ?? 0;
            return new SaldoLineaDto(
                detalle.Id,
                detalle.InsumoId,
                detalle.Descripcion,
                detalle.Cantidad,
                conforme,
                rechazado,
                ya,
                detalle.Cantidad - conforme,
                Math.Max(0, conforme - ya));
        }).ToList();
    }

    private static byte[] GenerarPdf(OrdenCompraDto orden, bool verPrecios)
    {
        return Document.Create(documento =>
        {
            documento.Page(pagina =>
            {
                FormatoDocumentoObra.Preparar(pagina);
                FormatoDocumentoObra.Pie(pagina);
                pagina.Content().Column(columna =>
                {
                    FormatoDocumentoObra.MembreteYTitulo(columna, $"Orden de compra {orden.NumeroTexto}");
                    columna.Item().PaddingTop(8).Text($"Proveedor: {orden.Proveedor}");
                    columna.Item().Text($"Obra: {orden.Construccion}");
                    columna.Item().Text($"Fecha: {FormatoDocumentoObra.Fecha(orden.Fecha)}");
                    if (!string.IsNullOrWhiteSpace(orden.LugarEntrega))
                    {
                        columna.Item().Text($"Lugar de entrega: {orden.LugarEntrega}");
                    }

                    columna.Item().PaddingTop(8).Table(tabla =>
                    {
                        tabla.ColumnsDefinition(columnas =>
                        {
                            columnas.RelativeColumn(3);
                            if (!verPrecios)
                            {
                                columnas.RelativeColumn();
                            }

                            columnas.RelativeColumn();
                            if (verPrecios)
                            {
                                columnas.RelativeColumn();
                                columnas.RelativeColumn();
                            }
                        });
                        tabla.Header(encabezado =>
                        {
                            FormatoDocumentoObra.Encabezado(encabezado.Cell(), "Descripción");
                            if (!verPrecios)
                            {
                                FormatoDocumentoObra.Encabezado(encabezado.Cell(), "Unidad");
                            }

                            FormatoDocumentoObra.Encabezado(encabezado.Cell(), "Cantidad");
                            if (verPrecios)
                            {
                                FormatoDocumentoObra.Encabezado(encabezado.Cell(), "Precio");
                                FormatoDocumentoObra.Encabezado(encabezado.Cell(), "Subtotal");
                            }
                        });
                        foreach (var linea in orden.Detalles)
                        {
                            FormatoDocumentoObra.Celda(tabla.Cell()).Text(linea.Descripcion);
                            if (!verPrecios)
                            {
                                FormatoDocumentoObra.Celda(tabla.Cell()).Text(linea.Unidad);
                            }

                            FormatoDocumentoObra.Celda(tabla.Cell()).Text(FormatoDocumentoObra.Cantidad(linea.Cantidad));
                            if (verPrecios)
                            {
                                FormatoDocumentoObra.Celda(tabla.Cell()).Text(FormatoDocumentoObra.MonedaConCentavos(linea.PrecioPactado ?? 0));
                                FormatoDocumentoObra.Celda(tabla.Cell()).Text(FormatoDocumentoObra.Moneda(linea.Subtotal ?? 0));
                            }
                        }
                    });
                    if (verPrecios)
                    {
                        FormatoDocumentoObra.ValorTotal(columna, orden.Total ?? 0);
                    }
                });
            });
        }).GeneratePdf();
    }

    private static string? TextoLibre(string? valor)
    {
        var limpio = valor?.Trim();
        return string.IsNullOrEmpty(limpio) ? null : limpio;
    }
}
