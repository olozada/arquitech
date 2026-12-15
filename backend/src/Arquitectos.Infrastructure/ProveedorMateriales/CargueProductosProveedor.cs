using System.Globalization;
using System.Text;
using System.Text.Json;
using Arquitectos.Application.Presupuestos;
using Arquitectos.Application.ProveedorMateriales;
using Arquitectos.Domain.Entidades;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Arquitectos.Infrastructure.ProveedorMateriales;

public sealed partial class ProveedorMaterialServicio
{
    private const int MaximoFilasCargue = 5000;

    public const string MensajeCargueEnCurso = "Hay otro cargue de este proveedor en curso; intente de nuevo en unos segundos.";

    public const string MensajeCargueCambio = "Otro cargue cambió los productos de este proveedor; vuelva a cargar el archivo.";

    private static readonly JsonSerializerOptions JsonMapeo = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public async Task<ResultadoProveedorMaterial<MapeoProductosDto>> ObtenerMapeoAsync(
        int proveedorId,
        CancellationToken cancellationToken)
    {
        var proveedor = await _context.Proveedores.AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == proveedorId, cancellationToken);
        if (proveedor is null)
        {
            return ResultadoProveedorMaterial<MapeoProductosDto>.NoEncontrado(MensajeProveedor);
        }

        return ResultadoProveedorMaterial<MapeoProductosDto>.Ok(LeerMapeo(proveedor.MapeoProductos));
    }

    public async Task<ResultadoProveedorMaterial<VistaCargueDto>> PrevisualizarCargueAsync(
        int proveedorId,
        Stream archivo,
        string nombreArchivo,
        string? hoja,
        CancellationToken cancellationToken)
    {
        var proveedor = await _context.Proveedores.AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == proveedorId, cancellationToken);
        if (proveedor is null)
        {
            return ResultadoProveedorMaterial<VistaCargueDto>.NoEncontrado(MensajeProveedor);
        }

        var guardado = LeerMapeo(proveedor.MapeoProductos);
        if (!TryLeerTabla(archivo, nombreArchivo, hoja, guardado.Hoja, out var tabla, out var error))
        {
            return ResultadoProveedorMaterial<VistaCargueDto>.Invalido(error);
        }

        var sugerido = CompletarMapeo(guardado, tabla.Columnas);
        sugerido.Hoja = tabla.Hoja;
        var muestra = tabla.Filas.Take(5).Select(fila => (IReadOnlyList<string>)fila).ToList();
        var plan = await PlanificarAsync(proveedorId, tabla, sugerido, cancellationToken);
        return ResultadoProveedorMaterial<VistaCargueDto>.Ok(
            new VistaCargueDto(
                tabla.Hojas,
                tabla.Hoja,
                tabla.Columnas,
                muestra,
                sugerido,
                plan.Filas,
                [],
                plan.TotalResultante,
                plan.Avisos));
    }

    public async Task<ResultadoProveedorMaterial<IReadOnlyList<ListaPrecioDto>>> ListarListasAsync(
        int proveedorId,
        CancellationToken cancellationToken)
    {
        if (!await _context.Proveedores.AsNoTracking().AnyAsync(item => item.Id == proveedorId, cancellationToken))
        {
            return ResultadoProveedorMaterial<IReadOnlyList<ListaPrecioDto>>.NoEncontrado(MensajeProveedor);
        }

        var listas = await _context.ListasPrecioProveedor.AsNoTracking()
            .Where(item => item.ProveedorId == proveedorId)
            .OrderByDescending(item => item.FechaRegistro)
            .Select(item => new ListaPrecioDto(item.Id, item.VigenteDesde, item.Archivo, item.FechaRegistro, item.ProductosNuevos, item.PreciosCambiados, item.Unificados))
            .ToListAsync(cancellationToken);
        return ResultadoProveedorMaterial<IReadOnlyList<ListaPrecioDto>>.Ok(listas);
    }

    public async Task<ResultadoProveedorMaterial<IReadOnlyList<HistorialPrecioProveedorDto>>> HistorialPrecioAsync(
        int proveedorId,
        int insumoId,
        CancellationToken cancellationToken)
    {
        var historial = await _context.ProveedorMaterialHistorial.AsNoTracking()
            .Where(item => item.ProveedorId == proveedorId && item.InsumoId == insumoId)
            .OrderByDescending(item => item.Fecha)
            .Select(item => new HistorialPrecioProveedorDto(item.Fecha, item.PrecioAnterior, item.PrecioNuevo, item.Lista.Archivo))
            .ToListAsync(cancellationToken);
        return ResultadoProveedorMaterial<IReadOnlyList<HistorialPrecioProveedorDto>>.Ok(historial);
    }

    public async Task<ResultadoProveedorMaterial<ResultadoCargueDto>> CargarProductosAsync(
        int proveedorId,
        Stream archivo,
        string nombreArchivo,
        MapeoProductosDto mapeo,
        DateOnly vigenteDesde,
        int usuarioId,
        CancellationToken cancellationToken)
    {
        var proveedor = await _context.Proveedores.FirstOrDefaultAsync(item => item.Id == proveedorId, cancellationToken);
        if (proveedor is null)
        {
            return ResultadoProveedorMaterial<ResultadoCargueDto>.NoEncontrado(MensajeProveedor);
        }

        if (!TryLeerTabla(archivo, nombreArchivo, mapeo.Hoja, null, out var tabla, out var error))
        {
            return ResultadoProveedorMaterial<ResultadoCargueDto>.Invalido(error);
        }

        var columnas = Indices(tabla.Columnas, mapeo, out var mensaje);
        if (columnas is null)
        {
            return ResultadoProveedorMaterial<ResultadoCargueDto>.Invalido(mensaje);
        }

        var ofertas = await _context.ProveedorMateriales
            .Include(item => item.Insumo)
            .Where(item => item.ProveedorId == proveedorId)
            .ToListAsync(cancellationToken);
        var plan = Planificar(tabla.Filas, columnas, ofertas.Select(VistaDe).ToList(), await UnidadesConocidasAsync(cancellationToken));
        var prefijo = await PrefijoProveedorAsync(proveedor, cancellationToken);
        var codigosUsados = await _context.Insumos.AsNoTracking()
            .Where(insumo => insumo.Codigo != null && insumo.Codigo != "")
            .Select(insumo => insumo.Codigo!)
            .ToListAsync(cancellationToken);
        var usados = new HashSet<string>(StringComparer.Ordinal);
        foreach (var codigo in codigosUsados)
        {
            usados.Add(Clave(codigo));
        }
        foreach (var oferta in ofertas)
        {
            if (!string.IsNullOrWhiteSpace(oferta.CodigoProveedor))
            {
                usados.Add(Clave(oferta.CodigoProveedor));
            }
        }

        var insumosDeOtros = (await _context.ProveedorMateriales.AsNoTracking()
            .Where(item => item.ProveedorId != proveedorId)
            .Select(item => item.InsumoId)
            .Distinct()
            .ToListAsync(cancellationToken)).ToHashSet();
        var siguiente = SiguienteNumero(usados, prefijo);
        var existentes = ofertas.Count;
        var estados = ofertas.Select(oferta => new EstadoCarga(oferta.Insumo, oferta, oferta.CodigoProveedor ?? "")).ToList();
        var asignados = 0;
        var avisos = plan.Avisos.ToList();

        await using var transaccion = await _context.Database.BeginTransactionAsync(cancellationToken);
        if (!await AdquirirBloqueoCargueAsync(proveedorId, cancellationToken))
        {
            return ResultadoProveedorMaterial<ResultadoCargueDto>.Duplicado(MensajeCargueEnCurso);
        }

        try
        {
            foreach (var fila in plan.Aplicar)
            {
                if (fila.Accion == "Nuevo")
                {
                    string codigoProveedor;
                    string codigoInsumo;
                    if (fila.Codigo.Length == 0)
                    {
                        codigoProveedor = NuevoCodigo(prefijo, ref siguiente, usados);
                        codigoInsumo = codigoProveedor;
                        asignados++;
                    }
                    else
                    {
                        codigoProveedor = fila.Codigo;
                        codigoInsumo = CodigoInsumoLibre(codigoProveedor, usados, prefijo, ref siguiente);
                    }

                    var unidadUso = fila.Unidad.Length == 0 ? "UND" : fila.Unidad;
                    var insumo = new Insumo
                    {
                        Codigo = codigoInsumo,
                        Descripcion = fila.Descripcion,
                        Tipo = TipoInsumo.Material,
                        UnidadCompra = unidadUso,
                        UnidadUso = unidadUso,
                        PrecioBase = fila.Precio,
                        CantidadPorUnidad = 1,
                        PrecioUnitario = CalculadoraApu.PrecioUnitarioInsumo(fila.Precio, 0, 1),
                        FechaPrecio = DateTime.UtcNow,
                        Activo = true
                    };
                    _context.Insumos.Add(insumo);
                    estados.Add(new EstadoCarga(insumo, null, codigoProveedor) { Precio = fila.Precio, Nuevo = true, Descripcion = fila.Descripcion, Unidad = unidadUso });
                    continue;
                }

                var estado = estados[fila.Destino];
                estado.Precio = fila.Precio;
                estado.Tocado = true;
                if (fila.Descripcion.Length > 0)
                {
                    estado.Descripcion = fila.Descripcion;
                }

                if (fila.Unidad.Length > 0)
                {
                    estado.Unidad = fila.Unidad;
                }

                if (fila.Codigo.Length > 0 && string.IsNullOrWhiteSpace(estado.CodigoProveedor))
                {
                    estado.CodigoProveedor = fila.Codigo;
                }

                if (estado.Oferta is null)
                {
                    estado.Insumo.Descripcion = estado.Descripcion.Length > 0 ? estado.Descripcion : estado.Insumo.Descripcion;
                    if (estado.Unidad.Length > 0)
                    {
                        estado.Insumo.UnidadCompra = estado.Unidad;
                        estado.Insumo.UnidadUso = estado.Unidad;
                    }

                    estado.Insumo.PrecioBase = fila.Precio;
                    estado.Insumo.PrecioUnitario = CalculadoraApu.PrecioUnitarioInsumo(fila.Precio, estado.Insumo.PorcentajeIva, estado.Insumo.CantidadPorUnidad);
                    continue;
                }

                if (PuedeEditarInsumo(estado.Insumo, insumosDeOtros))
                {
                    if (fila.Descripcion.Length > 0)
                    {
                        estado.Insumo.Descripcion = fila.Descripcion;
                    }

                    if (fila.Unidad.Length > 0)
                    {
                        estado.Insumo.UnidadCompra = fila.Unidad;
                        estado.Insumo.UnidadUso = fila.Unidad;
                    }
                }
            }

            if (asignados > 0)
            {
                avisos.Insert(0, $"Se asignaron {asignados} códigos con el prefijo {prefijo}.");
            }

            var nuevos = estados.Count(estado => estado.Nuevo);
            var unificados = estados.Count(estado => estado.Tocado && estado.Oferta is not null);
            var preciosActualizados = 0;
            _context.OmitirAuditoriaDetallada = true;
            try
            {
                await _context.SaveChangesAsync(cancellationToken);
            }
            finally
            {
                _context.OmitirAuditoriaDetallada = false;
            }

            var lista = new ListaPrecioProveedor
            {
                ProveedorId = proveedorId,
                VigenteDesde = vigenteDesde,
                Archivo = Path.GetFileName(nombreArchivo),
                UsuarioId = usuarioId,
                FechaRegistro = DateTime.UtcNow,
                ProductosNuevos = nuevos,
                Unificados = unificados
            };
            foreach (var estado in estados.Where(item => item.Nuevo || item.Tocado))
            {
                if (estado.Oferta is null)
                {
                    var creada = new ProveedorMaterial
                    {
                        ProveedorId = proveedorId,
                        InsumoId = estado.Insumo.Id,
                        Precio = estado.Precio,
                        CodigoProveedor = estado.CodigoProveedor,
                        Activo = true,
                        FechaPrecio = lista.FechaRegistro
                    };
                    _context.ProveedorMateriales.Add(creada);
                    _context.ProveedorMaterialHistorial.Add(new ProveedorMaterialHistorial
                    {
                        ProveedorId = proveedorId,
                        InsumoId = estado.Insumo.Id,
                        PrecioAnterior = null,
                        PrecioNuevo = estado.Precio,
                        Lista = lista,
                        Fecha = lista.FechaRegistro
                    });
                    continue;
                }

                if (estado.Oferta.Precio != estado.Precio)
                {
                    _context.ProveedorMaterialHistorial.Add(new ProveedorMaterialHistorial
                    {
                        ProveedorId = proveedorId,
                        InsumoId = estado.Insumo.Id,
                        PrecioAnterior = estado.Oferta.Precio,
                        PrecioNuevo = estado.Precio,
                        Lista = lista,
                        Fecha = lista.FechaRegistro
                    });
                    estado.Oferta.Precio = estado.Precio;
                    preciosActualizados++;
                    lista.PreciosCambiados++;
                }

                estado.Oferta.Activo = true;
                estado.Oferta.FechaPrecio = lista.FechaRegistro;
                if (estado.CodigoProveedor.Length > 0)
                {
                    estado.Oferta.CodigoProveedor = estado.CodigoProveedor;
                }
            }

            var omitidos = plan.Filas.Count(fila => fila.Accion == "Omitido");
            if (lista.ProductosNuevos > 0 || lista.PreciosCambiados > 0 || lista.Unificados > 0)
            {
                _context.ListasPrecioProveedor.Add(lista);
            }

            _context.Auditorias.Add(new Domain.Entidades.Auditoria
            {
                Fecha = DateTime.UtcNow,
                Entidad = nameof(Proveedor),
                EntidadId = proveedorId.ToString(CultureInfo.InvariantCulture),
                Accion = AccionAuditoria.Importar,
                CambiosJson = JsonSerializer.Serialize(new
                {
                    productosNuevos = nuevos,
                    preciosNuevos = nuevos,
                    preciosActualizados,
                    unificados,
                    omitidos,
                    codigosAsignados = asignados
                }),
                Origen = "web"
            });

            proveedor.MapeoProductos = JsonSerializer.Serialize(new MapeoProductosDto
            {
                Hoja = tabla.Hoja.Trim(),
                Codigo = mapeo.Codigo.Trim(),
                Descripcion = mapeo.Descripcion.Trim(),
                Unidad = mapeo.Unidad.Trim(),
                Precio = mapeo.Precio.Trim(),
                CodigoProveedor = mapeo.CodigoProveedor.Trim()
            }, JsonMapeo);
            _context.OmitirAuditoriaDetallada = true;
            try
            {
                await _context.SaveChangesAsync(cancellationToken);
                await transaccion.CommitAsync(cancellationToken);
            }
            finally
            {
                _context.OmitirAuditoriaDetallada = false;
            }

            return ResultadoProveedorMaterial<ResultadoCargueDto>.Ok(
                new ResultadoCargueDto(nuevos, nuevos, preciosActualizados, omitidos, avisos, unificados));
        }
        catch (DbUpdateException excepcion) when (EsIndiceCodigoProveedor(excepcion))
        {
            return ResultadoProveedorMaterial<ResultadoCargueDto>.Duplicado(MensajeCargueCambio);
        }
    }

    private async Task<bool> AdquirirBloqueoCargueAsync(int proveedorId, CancellationToken cancellationToken)
    {
        if (!_context.Database.IsSqlServer())
        {
            return true;
        }

        var conexion = _context.Database.GetDbConnection();
        await using var comando = conexion.CreateCommand();
        comando.Transaction = _context.Database.CurrentTransaction!.GetDbTransaction();
        comando.CommandText = """
            DECLARE @resultado int;
            EXEC @resultado = sp_getapplock
                @Resource = @recurso,
                @LockMode = 'Exclusive',
                @LockOwner = 'Transaction',
                @LockTimeout = 30000;
            SELECT @resultado;
            """;
        var parametro = comando.CreateParameter();
        parametro.ParameterName = "@recurso";
        parametro.Value = "CargueProductos:" + proveedorId.ToString(CultureInfo.InvariantCulture);
        comando.Parameters.Add(parametro);
        var valor = await comando.ExecuteScalarAsync(cancellationToken);
        return Convert.ToInt32(valor, CultureInfo.InvariantCulture) >= 0;
    }

    private static bool EsIndiceCodigoProveedor(DbUpdateException excepcion)
    {
        for (Exception? actual = excepcion; actual is not null; actual = actual.InnerException)
        {
            if (actual.Message.Contains("UX_ProveedorMateriales_Proveedor_CodigoProveedor", StringComparison.Ordinal))
            {
                return true;
            }

            if (actual.Message.Contains("ProveedorMateriales.ProveedorId", StringComparison.Ordinal)
                && actual.Message.Contains("ProveedorMateriales.CodigoProveedor", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private async Task<PlanCargue> PlanificarAsync(
        int proveedorId,
        TablaCargue tabla,
        MapeoProductosDto mapeo,
        CancellationToken cancellationToken)
    {
        var columnas = Indices(tabla.Columnas, mapeo, out _);
        var ofertas = columnas is null
            ? []
            : await _context.ProveedorMateriales.AsNoTracking()
                .Where(item => item.ProveedorId == proveedorId)
                .Select(item => new OfertaVista(item.CodigoProveedor, item.Insumo.Descripcion, item.Precio))
                .ToListAsync(cancellationToken);
        if (columnas is null)
        {
            return new PlanCargue { TotalResultante = ofertas.Count };
        }

        return Planificar(tabla.Filas, columnas, ofertas, await UnidadesConocidasAsync(cancellationToken));
    }

    private async Task<HashSet<string>> UnidadesConocidasAsync(CancellationToken cancellationToken)
    {
        var nombres = await _context.UnidadesMedida.AsNoTracking()
            .Where(unidad => unidad.Activo)
            .Select(unidad => unidad.Nombre)
            .ToListAsync(cancellationToken);
        return nombres.Select(Normalizar).ToHashSet(StringComparer.Ordinal);
    }

    private static PlanCargue Planificar(
        IReadOnlyList<IReadOnlyList<string>> filas,
        ColumnasCargue columnas,
        IReadOnlyList<OfertaVista> ofertas,
        IReadOnlySet<string> unidades)
    {
        var leidas = new List<FilaLeida>();
        for (var indice = 0; indice < filas.Count; indice++)
        {
            var fila = filas[indice];
            var codigoColumna = Texto(fila, columnas.Codigo, 60);
            var codigoProveedor = Texto(fila, columnas.CodigoProveedor, 60);
            var codigo = codigoProveedor.Length > 0 ? codigoProveedor : codigoColumna;
            var descripcion = Texto(fila, columnas.Descripcion, 500);
            var unidad = Texto(fila, columnas.Unidad, 30);
            var precioTexto = Texto(fila, columnas.Precio, 40);
            if (codigo.Length == 0 && descripcion.Length == 0 && precioTexto.Length == 0)
            {
                continue;
            }

            decimal? precio = null;
            var precioInvalido = false;
            if (precioTexto.Length == 0 || !TryPrecio(precioTexto, out var valor))
            {
                precioInvalido = precioTexto.Length > 0;
            }
            else
            {
                precio = decimal.Round(valor, 2, MidpointRounding.AwayFromZero);
            }

            leidas.Add(new FilaLeida(indice + 2, codigo, descripcion, unidad, precio, precioInvalido, precioTexto));
        }

        var plan = new PlanCargue { TotalResultante = ofertas.Count };
        foreach (var grupo in leidas.Where(fila => fila.Codigo.Length > 0).GroupBy(fila => Clave(fila.Codigo)))
        {
            var numeros = grupo.Select(fila => fila.Numero).ToList();
            if (numeros.Count < 2)
            {
                continue;
            }

            Aviso(plan.Avisos, $"Código {grupo.Last().Codigo} repetido en las filas {FormatoFilas(numeros)}; se tomó la fila {numeros[^1]}.");
        }

        var ultimaPorCodigo = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var indice = 0; indice < leidas.Count; indice++)
        {
            if (leidas[indice].Codigo.Length > 0)
            {
                ultimaPorCodigo[Clave(leidas[indice].Codigo)] = indice;
            }
        }

        var catalogo = ofertas.Select(oferta => new Simulada(oferta.CodigoProveedor, Normalizar(oferta.Descripcion), oferta.Precio)).ToList();
        var porCodigo = new Dictionary<string, int>(StringComparer.Ordinal);
        var porDescripcion = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var indice = 0; indice < catalogo.Count; indice++)
        {
            if (!string.IsNullOrWhiteSpace(catalogo[indice].Codigo))
            {
                porCodigo.TryAdd(Clave(catalogo[indice].Codigo!), indice);
            }

            if (catalogo[indice].Descripcion.Length > 0)
            {
                porDescripcion.TryAdd(catalogo[indice].Descripcion, indice);
            }
        }

        var unidadesAvisadas = new HashSet<string>(StringComparer.Ordinal);
        for (var indice = 0; indice < leidas.Count; indice++)
        {
            var fila = leidas[indice];
            var repetida = fila.Codigo.Length > 0 && ultimaPorCodigo[Clave(fila.Codigo)] != indice;
            if (repetida || fila.Precio is null)
            {
                if (!repetida && fila.PrecioInvalido)
                {
                    Aviso(plan.Avisos, $"El precio \"{fila.PrecioTexto}\" no es válido.");
                }
                else if (!repetida)
                {
                    Aviso(plan.Avisos, $"La fila {fila.Numero} no tiene precio.");
                }

                plan.Filas.Add(new FilaComparacionCargue(fila.Codigo, fila.Descripcion, fila.Precio, null, "Omitido", null));
                continue;
            }

            int? destino = null;
            if (fila.Codigo.Length > 0 && porCodigo.TryGetValue(Clave(fila.Codigo), out var porCod))
            {
                destino = porCod;
            }
            else if (fila.Codigo.Length == 0 && fila.Descripcion.Length > 0 && porDescripcion.TryGetValue(Normalizar(fila.Descripcion), out var porDesc))
            {
                destino = porDesc;
            }

            if (destino is null && fila.Descripcion.Length == 0)
            {
                Aviso(plan.Avisos, $"El código {fila.Codigo} no existe y el archivo no trae descripción.");
                plan.Filas.Add(new FilaComparacionCargue(fila.Codigo, fila.Descripcion, fila.Precio, null, "Omitido", null));
                continue;
            }

            if (fila.Unidad.Length > 0 && !unidades.Contains(Normalizar(fila.Unidad)) && unidadesAvisadas.Add(Normalizar(fila.Unidad)))
            {
                Aviso(plan.Avisos, $"La unidad \"{fila.Unidad}\" no está en Unidades de medida. El producto se cargó igual.");
            }

            if (destino is null)
            {
                destino = catalogo.Count;
                catalogo.Add(new Simulada(fila.Codigo.Length > 0 ? fila.Codigo : null, Normalizar(fila.Descripcion), fila.Precio.Value));
                if (fila.Codigo.Length > 0)
                {
                    porCodigo[Clave(fila.Codigo)] = destino.Value;
                }

                if (fila.Descripcion.Length > 0)
                {
                    porDescripcion.TryAdd(Normalizar(fila.Descripcion), destino.Value);
                }

                plan.TotalResultante++;
                plan.Filas.Add(new FilaComparacionCargue(fila.Codigo, fila.Descripcion, fila.Precio, null, "Nuevo", null));
            }
            else
            {
                var anterior = catalogo[destino.Value].Precio;
                var accion = anterior == fila.Precio ? "SinCambio" : "ActualizaPrecio";
                decimal? variacion = accion == "ActualizaPrecio" && anterior != 0
                    ? decimal.Round((fila.Precio.Value - anterior) / anterior * 100m, 2, MidpointRounding.AwayFromZero)
                    : null;
                if (fila.Descripcion.Length > 0)
                {
                    var nueva = Normalizar(fila.Descripcion);
                    catalogo[destino.Value] = catalogo[destino.Value] with { Descripcion = nueva, Precio = fila.Precio.Value };
                    porDescripcion[nueva] = destino.Value;
                }
                else
                {
                    catalogo[destino.Value] = catalogo[destino.Value] with { Precio = fila.Precio.Value };
                }

                plan.Filas.Add(new FilaComparacionCargue(fila.Codigo, fila.Descripcion, fila.Precio, anterior, accion, variacion));
            }

            plan.Aplicar.Add(new FilaAplicar(destino.Value, fila.Codigo, fila.Descripcion, fila.Unidad, fila.Precio.Value, plan.Filas[^1].Accion));
        }

        return plan;
    }

    private static MapeoProductosDto LeerMapeo(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new MapeoProductosDto();
        }

        try
        {
            return JsonSerializer.Deserialize<MapeoProductosDto>(json, JsonMapeo) ?? new MapeoProductosDto();
        }
        catch (JsonException)
        {
            return new MapeoProductosDto();
        }
    }

    private static MapeoProductosDto CompletarMapeo(MapeoProductosDto guardado, IReadOnlyList<string> columnas)
    {
        bool Existe(string nombre) => columnas.Any(columna => string.Equals(columna, nombre, StringComparison.OrdinalIgnoreCase));
        string Elegir(string guardada, params string[] sinonimos)
        {
            if (guardada.Length > 0 && Existe(guardada))
            {
                return columnas.First(columna => string.Equals(columna, guardada, StringComparison.OrdinalIgnoreCase));
            }

            return columnas.FirstOrDefault(columna => sinonimos.Any(sinonimo => Clave(columna).Contains(Clave(sinonimo)))) ?? "";
        }

        return new MapeoProductosDto
        {
            Hoja = guardado.Hoja,
            Codigo = Elegir(guardado.Codigo, "codigo", "código", "cod", "sku", "referencia", "ref"),
            Descripcion = Elegir(guardado.Descripcion, "descripcion", "descripción", "producto", "nombre", "material", "item", "ítem"),
            Unidad = Elegir(guardado.Unidad, "unidad", "um", "und", "medida"),
            Precio = Elegir(guardado.Precio, "precio unitario", "precio", "valor", "lista", "pvp", "costo"),
            CodigoProveedor = Elegir(guardado.CodigoProveedor, "código proveedor", "codigo proveedor", "cod proveedor", "referencia proveedor", "sku")
        };
    }

    private static ColumnasCargue? Indices(IReadOnlyList<string> columnas, MapeoProductosDto mapeo, out string mensaje)
    {
        int Indice(string nombre)
        {
            if (string.IsNullOrWhiteSpace(nombre))
            {
                return -1;
            }

            return columnas.ToList().FindIndex(columna => string.Equals(columna, nombre.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        var codigo = Indice(mapeo.Codigo);
        var descripcion = Indice(mapeo.Descripcion);
        var unidad = Indice(mapeo.Unidad);
        var precio = Indice(mapeo.Precio);
        var codigoProveedor = Indice(mapeo.CodigoProveedor);
        if ((mapeo.Codigo.Trim().Length > 0 && codigo < 0) ||
            (mapeo.Descripcion.Trim().Length > 0 && descripcion < 0) ||
            (mapeo.Unidad.Trim().Length > 0 && unidad < 0) ||
            (mapeo.Precio.Trim().Length > 0 && precio < 0) ||
            (mapeo.CodigoProveedor.Trim().Length > 0 && codigoProveedor < 0))
        {
            mensaje = "El archivo no tiene alguna de las columnas del mapeo guardado.";
            return null;
        }

        if (descripcion < 0 && codigo < 0)
        {
            mensaje = "Mapee la descripción o el código del producto.";
            return null;
        }

        mensaje = "";
        return new ColumnasCargue(codigo, descripcion, unidad, precio, codigoProveedor);
    }

    private static bool TryLeerTabla(Stream archivo, string nombreArchivo, string? hojaPedida, string? hojaGuardada, out TablaCargue tabla, out string error)
    {
        tabla = new TablaCargue([], "", [], []);
        error = "";
        var extension = Path.GetExtension(nombreArchivo).ToLowerInvariant();
        try
        {
            tabla = extension is ".csv" or ".txt" ? LeerTexto(archivo) : LeerExcel(archivo, hojaPedida, hojaGuardada);
        }
        catch (Exception)
        {
            error = "No se pudo leer el archivo. Use Excel, CSV o TXT.";
            return false;
        }

        if (tabla.Columnas.Count == 0)
        {
            error = "El archivo no tiene columnas.";
            return false;
        }

        if (tabla.Filas.Count > MaximoFilasCargue)
        {
            error = $"El archivo supera {MaximoFilasCargue} filas.";
            return false;
        }

        return true;
    }

    private static TablaCargue LeerExcel(Stream archivo, string? hojaPedida, string? hojaGuardada)
    {
        using var libro = new XLWorkbook(archivo);
        var nombres = libro.Worksheets.Select(item => item.Name).ToList();
        var hoja = ElegirHoja(libro, hojaPedida, hojaGuardada);
        var usada = hoja.RangeUsed();
        if (usada is null)
        {
            return new TablaCargue(nombres, hoja.Name, [], []);
        }

        var encabezado = FilaEncabezado(hoja, usada);
        var titulos = new List<string>();
        var vistos = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var columna = 1; columna <= usada.ColumnCount(); columna++)
        {
            var titulo = hoja.Cell(encabezado, usada.FirstColumn().ColumnNumber() + columna - 1).GetString().Trim();
            if (titulo.Length == 0)
            {
                titulo = $"Columna {columna}";
            }

            vistos.TryGetValue(titulo, out var repetida);
            vistos[titulo] = repetida + 1;
            titulos.Add(repetida == 0 ? titulo : $"{titulo} ({repetida + 1})");
        }

        var filas = new List<IReadOnlyList<string>>();
        for (var fila = encabezado + 1; fila <= usada.LastRow().RowNumber(); fila++)
        {
            var celdas = new List<string>();
            for (var columna = 0; columna < titulos.Count; columna++)
            {
                var celda = hoja.Cell(fila, usada.FirstColumn().ColumnNumber() + columna);
                celdas.Add(TextoCelda(celda));
            }

            if (celdas.Any(texto => texto.Length > 0))
            {
                filas.Add(celdas);
            }
        }

        return new TablaCargue(nombres, hoja.Name, titulos, filas);
    }

    private static IXLWorksheet ElegirHoja(XLWorkbook libro, string? hojaPedida, string? hojaGuardada)
    {
        IXLWorksheet? PorNombre(string? nombre) =>
            string.IsNullOrWhiteSpace(nombre)
                ? null
                : libro.Worksheets.FirstOrDefault(item =>
                    string.Equals(item.Name.Trim(), nombre.Trim(), StringComparison.OrdinalIgnoreCase));

        if (PorNombre(hojaPedida) is { } pedida)
        {
            return pedida;
        }

        if (PorNombre(hojaGuardada) is { } guardada)
        {
            return guardada;
        }

        var porNombre = libro.Worksheets.FirstOrDefault(item =>
        {
            var nombre = Clave(item.Name);
            return nombre.Contains("material") || nombre.Contains("producto");
        });
        if (porNombre is not null)
        {
            return porNombre;
        }

        var mejor = libro.Worksheets.First();
        var puntajeMejor = -1;
        foreach (var candidata in libro.Worksheets)
        {
            var usada = candidata.RangeUsed();
            var puntaje = usada is null ? 0 : PuntajeEncabezado(candidata, usada);
            if (puntaje > puntajeMejor)
            {
                puntajeMejor = puntaje;
                mejor = candidata;
            }
        }

        return mejor;
    }

    private static int PuntajeEncabezado(IXLWorksheet hoja, IXLRange usada)
    {
        var inicio = usada.FirstRow().RowNumber();
        var fin = Math.Min(usada.LastRow().RowNumber(), inicio + 20);
        var mejor = 0;
        for (var fila = inicio; fila <= fin; fila++)
        {
            var puntaje = 0;
            for (var columna = usada.FirstColumn().ColumnNumber(); columna <= usada.LastColumn().ColumnNumber(); columna++)
            {
                if (EsTitulo(Clave(hoja.Cell(fila, columna).GetString())))
                {
                    puntaje++;
                }
            }

            if (puntaje > mejor)
            {
                mejor = puntaje;
            }
        }

        return mejor;
    }

    private static bool EsTitulo(string texto) =>
        texto.Contains("descripcion") || texto.Contains("descripción") || texto.Contains("unidad") ||
        texto.Contains("precio") || texto.Contains("codigo") || texto.Contains("código") || texto == "tipo";

    private static int FilaEncabezado(IXLWorksheet hoja, IXLRange usada)
    {
        var inicio = usada.FirstRow().RowNumber();
        var fin = Math.Min(usada.LastRow().RowNumber(), inicio + 20);
        var mejor = inicio;
        var puntajeMejor = 0;
        for (var fila = inicio; fila <= fin; fila++)
        {
            var puntaje = 0;
            for (var columna = usada.FirstColumn().ColumnNumber(); columna <= usada.LastColumn().ColumnNumber(); columna++)
            {
                if (EsTitulo(Clave(hoja.Cell(fila, columna).GetString())))
                {
                    puntaje++;
                }
            }

            if (puntaje > puntajeMejor)
            {
                puntajeMejor = puntaje;
                mejor = fila;
            }
        }

        return puntajeMejor >= 2 ? mejor : inicio;
    }

    private static string TextoCelda(IXLCell celda)
    {
        if (celda.IsEmpty())
        {
            return "";
        }

        if (celda.DataType == XLDataType.Number)
        {
            return celda.GetDouble().ToString(CultureInfo.InvariantCulture);
        }

        return celda.GetString().Trim();
    }

    private static TablaCargue LeerTexto(Stream archivo)
    {
        using var lector = new StreamReader(archivo, detectEncodingFromByteOrderMarks: true);
        var contenido = lector.ReadToEnd();
        var lineas = contenido.Split(["\r\n", "\n"], StringSplitOptions.None)
            .Where(linea => linea.Trim().Length > 0)
            .ToList();
        if (lineas.Count == 0)
        {
            return new TablaCargue([], "", [], []);
        }

        var separador = lineas[0].Count(caracter => caracter == ';') >= lineas[0].Count(caracter => caracter == ',')
            && lineas[0].Contains(';')
            ? ';'
            : lineas[0].Contains('\t') ? '\t' : ',';
        var titulos = Partir(lineas[0], separador);
        var filas = lineas.Skip(1).Select(linea => (IReadOnlyList<string>)Partir(linea, separador)).ToList();
        return new TablaCargue([], "", titulos, filas);
    }

    private static List<string> Partir(string linea, char separador) =>
        linea.Split(separador).Select(parte => parte.Trim().Trim('"')).ToList();

    private static string Texto(IReadOnlyList<string> fila, int indice, int maximo)
    {
        if (indice < 0 || indice >= fila.Count)
        {
            return "";
        }

        var texto = fila[indice].Trim();
        return texto.Length <= maximo ? texto : texto[..maximo];
    }

    private async Task<string> PrefijoProveedorAsync(Proveedor proveedor, CancellationToken cancellationToken)
    {
        var propio = Letras(proveedor.Nombre);
        if (propio.Length == 0)
        {
            return "P" + proveedor.Id.ToString(CultureInfo.InvariantCulture);
        }

        var nombres = await _context.Proveedores.AsNoTracking()
            .Where(item => item.Id != proveedor.Id)
            .Select(item => item.Nombre)
            .ToListAsync(cancellationToken);
        var prefijo = nombres.Any(nombre => Letras(nombre) == propio)
            ? propio + proveedor.Id.ToString(CultureInfo.InvariantCulture)
            : propio;
        return prefijo.Length <= 20 ? prefijo : prefijo[..20];
    }

    private static string Letras(string nombre)
    {
        var limpio = new string(nombre.Normalize(NormalizationForm.FormD)
            .Where(caracter => CharUnicodeInfo.GetUnicodeCategory(caracter) != UnicodeCategory.NonSpacingMark && char.IsLetterOrDigit(caracter))
            .ToArray())
            .ToUpperInvariant();
        if (limpio.Length == 0)
        {
            return "";
        }

        return limpio.Length <= 6 ? limpio : limpio[..6];
    }

    private static int SiguienteNumero(IEnumerable<string> claves, string prefijo)
    {
        var marca = Clave(prefijo) + "-";
        var maximo = 0;
        foreach (var clave in claves)
        {
            if (!clave.StartsWith(marca, StringComparison.Ordinal))
            {
                continue;
            }

            var resto = clave[marca.Length..];
            if (resto.Length > 0 && resto.All(char.IsDigit) && int.TryParse(resto, NumberStyles.None, CultureInfo.InvariantCulture, out var numero) && numero > maximo)
            {
                maximo = numero;
            }
        }

        return maximo + 1;
    }

    private static string NuevoCodigo(string prefijo, ref int siguiente, HashSet<string> usados)
    {
        string codigo;
        do
        {
            codigo = prefijo + "-" + siguiente.ToString("D4", CultureInfo.InvariantCulture);
            siguiente++;
        }
        while (!usados.Add(Clave(codigo)));

        return codigo;
    }

    private static string CodigoInsumoLibre(string preferido, HashSet<string> usados, string prefijo, ref int siguiente)
    {
        if (preferido.Length is > 0 and <= 30 && usados.Add(Clave(preferido)))
        {
            return preferido;
        }

        return NuevoCodigo(prefijo, ref siguiente, usados);
    }

    private static OfertaVista VistaDe(ProveedorMaterial oferta) =>
        new(oferta.CodigoProveedor, oferta.Insumo.Descripcion, oferta.Precio);

    private static bool PuedeEditarInsumo(Insumo insumo, IReadOnlySet<int> insumosDeOtros) =>
        insumo.Id == 0 || !insumosDeOtros.Contains(insumo.Id);

    private static string Normalizar(string texto)
    {
        var sinMarcas = texto.Normalize(NormalizationForm.FormD);
        var limpio = new string(sinMarcas
            .Where(caracter => CharUnicodeInfo.GetUnicodeCategory(caracter) != UnicodeCategory.NonSpacingMark)
            .ToArray())
            .ToLowerInvariant()
            .Trim();
        return string.Join(' ', limpio.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    private static string FormatoFilas(IReadOnlyList<int> numeros)
    {
        if (numeros.Count == 2)
        {
            return $"{numeros[0]} y {numeros[1]}";
        }

        return string.Join(", ", numeros.Take(numeros.Count - 1)) + " y " + numeros[^1];
    }

    private static string Clave(string texto) => texto.Trim().ToLowerInvariant();

    private static void Aviso(List<string> avisos, string texto)
    {
        if (avisos.Count < 20)
        {
            avisos.Add(texto);
        }
    }

    internal static bool TryPrecio(string texto, out decimal precio)
    {
        precio = 0;
        texto = texto.Trim().Replace("$", "", StringComparison.Ordinal).Replace(" ", "", StringComparison.Ordinal).Replace("\u00a0", "", StringComparison.Ordinal);
        if (texto.Length == 0)
        {
            return false;
        }

        if (texto.Count(caracter => caracter == '.') > 1 && !texto.Contains(','))
        {
            texto = texto.Replace(".", "", StringComparison.Ordinal);
        }

        if (texto.Count(caracter => caracter == ',') > 1 && !texto.Contains('.'))
        {
            texto = texto.Replace(",", "", StringComparison.Ordinal);
        }

        var coma = texto.LastIndexOf(',');
        var punto = texto.LastIndexOf('.');
        if (coma >= 0 && punto >= 0)
        {
            texto = coma > punto
                ? texto.Replace(".", "", StringComparison.Ordinal).Replace(',', '.')
                : texto.Replace(",", "", StringComparison.Ordinal);
        }
        else if (coma >= 0)
        {
            var decimales = texto.Length - coma - 1;
            texto = decimales == 3 ? texto.Replace(",", "", StringComparison.Ordinal) : texto.Replace(',', '.');
        }
        else if (punto >= 0 && texto.Length - punto - 1 == 3 && texto.Count(caracter => caracter == '.') == 1)
        {
            texto = texto.Replace(".", "", StringComparison.Ordinal);
        }

        return decimal.TryParse(texto, NumberStyles.Number, CultureInfo.InvariantCulture, out precio) && precio > 0;
    }

    private sealed record ColumnasCargue(int Codigo, int Descripcion, int Unidad, int Precio, int CodigoProveedor);

    private sealed record OfertaVista(string? CodigoProveedor, string Descripcion, decimal Precio);

    private sealed record FilaLeida(int Numero, string Codigo, string Descripcion, string Unidad, decimal? Precio, bool PrecioInvalido, string PrecioTexto);

    private sealed record FilaAplicar(int Destino, string Codigo, string Descripcion, string Unidad, decimal Precio, string Accion);

    private sealed record Simulada(string? Codigo, string Descripcion, decimal Precio);

    private sealed class PlanCargue
    {
        public List<FilaComparacionCargue> Filas { get; } = [];

        public List<string> Avisos { get; } = [];

        public List<FilaAplicar> Aplicar { get; } = [];

        public int TotalResultante { get; set; }
    }

    private sealed class EstadoCarga(Insumo insumo, ProveedorMaterial? oferta, string codigoProveedor)
    {
        public Insumo Insumo { get; } = insumo;

        public ProveedorMaterial? Oferta { get; } = oferta;

        public string CodigoProveedor { get; set; } = codigoProveedor;

        public decimal Precio { get; set; } = oferta?.Precio ?? 0;

        public string Descripcion { get; set; } = insumo.Descripcion;

        public string Unidad { get; set; } = insumo.UnidadCompra;

        public bool Nuevo { get; init; }

        public bool Tocado { get; set; }
    }

    private sealed record TablaCargue(
        IReadOnlyList<string> Hojas,
        string Hoja,
        IReadOnlyList<string> Columnas,
        IReadOnlyList<IReadOnlyList<string>> Filas);
}
