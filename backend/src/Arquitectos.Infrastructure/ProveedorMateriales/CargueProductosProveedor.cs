using System.Globalization;
using System.Text;
using System.Text.Json;
using Arquitectos.Application.Presupuestos;
using Arquitectos.Application.ProveedorMateriales;
using Arquitectos.Domain.Entidades;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;

namespace Arquitectos.Infrastructure.ProveedorMateriales;

public sealed partial class ProveedorMaterialServicio
{
    private const int MaximoFilasCargue = 5000;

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
        var comparacion = await CompararAsync(proveedorId, tabla, sugerido, cancellationToken);
        return ResultadoProveedorMaterial<VistaCargueDto>.Ok(
            new VistaCargueDto(tabla.Hojas, tabla.Hoja, tabla.Columnas, muestra, sugerido, comparacion.Filas, comparacion.Ausentes));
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
            .Select(item => new ListaPrecioDto(item.Id, item.VigenteDesde, item.Archivo, item.FechaRegistro, item.ProductosNuevos, item.PreciosCambiados))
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

        var prefijo = await PrefijoProveedorAsync(proveedor, cancellationToken);
        var insumos = await _context.Insumos.ToListAsync(cancellationToken);
        var porCodigo = insumos
            .Where(insumo => !string.IsNullOrWhiteSpace(insumo.Codigo))
            .GroupBy(insumo => Clave(insumo.Codigo!))
            .ToDictionary(grupo => grupo.Key, grupo => grupo.First());
        var porDescripcion = insumos
            .GroupBy(insumo => Clave(insumo.Descripcion))
            .ToDictionary(grupo => grupo.Key, grupo => grupo.First());
        var ofertas = await _context.ProveedorMateriales
            .Where(item => item.ProveedorId == proveedorId)
            .ToDictionaryAsync(item => item.InsumoId, cancellationToken);

        var nuevos = 0;
        var preciosNuevos = 0;
        var preciosActualizados = 0;
        var omitidos = 0;
        var avisos = new List<string>();
        var vistos = new HashSet<string>();
        var pendientes = new List<(Insumo Insumo, decimal? Precio, string CodigoProveedor)>();
        var siguiente = SiguienteNumero(porCodigo.Keys, prefijo);
        var asignados = 0;

        foreach (var fila in tabla.Filas)
        {
            var codigo = Texto(fila, columnas.Codigo, 30);
            var codigoProveedor = Texto(fila, columnas.CodigoProveedor, 60);
            var descripcion = Texto(fila, columnas.Descripcion, 500);
            var unidad = Texto(fila, columnas.Unidad, 30);
            var precioTexto = Texto(fila, columnas.Precio, 40);
            if (codigo.Length == 0 && descripcion.Length == 0 && precioTexto.Length == 0)
            {
                continue;
            }

            var claveFila = codigo.Length > 0 ? "c:" + Clave(codigo) : "d:" + Clave(descripcion);
            if (!vistos.Add(claveFila))
            {
                omitidos++;
                continue;
            }

            decimal? precio = null;
            if (precioTexto.Length > 0)
            {
                if (!TryPrecio(precioTexto, out var valor))
                {
                    omitidos++;
                    Aviso(avisos, $"El precio \"{precioTexto}\" no es válido.");
                    continue;
                }

                precio = decimal.Round(valor, 2, MidpointRounding.AwayFromZero);
            }

            Insumo? insumo = null;
            if (codigo.Length > 0)
            {
                porCodigo.TryGetValue(Clave(codigo), out insumo);
            }
            else if (descripcion.Length > 0)
            {
                porDescripcion.TryGetValue(Clave(descripcion), out insumo);
            }

            if (insumo is null)
            {
                if (descripcion.Length == 0)
                {
                    omitidos++;
                    Aviso(avisos, $"El código {codigo} no existe y el archivo no trae descripción.");
                    continue;
                }

                var asignado = codigo.Length > 0 ? codigo : NuevoCodigo(prefijo, ref siguiente, porCodigo);
                if (codigo.Length == 0)
                {
                    asignados++;
                }

                var unidadUso = unidad.Length == 0 ? "UND" : unidad;
                insumo = new Insumo
                {
                    Codigo = asignado,
                    Descripcion = descripcion,
                    Tipo = TipoInsumo.Material,
                    UnidadCompra = unidadUso,
                    UnidadUso = unidadUso,
                    PrecioBase = precio ?? 0,
                    CantidadPorUnidad = 1,
                    PrecioUnitario = CalculadoraApu.PrecioUnitarioInsumo(precio ?? 0, 0, 1),
                    FechaPrecio = DateTime.UtcNow,
                    Activo = true
                };
                _context.Insumos.Add(insumo);
                porCodigo[Clave(asignado)] = insumo;
                porDescripcion[Clave(descripcion)] = insumo;
                nuevos++;
            }
            else
            {
                if (!insumo.Activo)
                {
                    insumo.Activo = true;
                }

                if (string.IsNullOrWhiteSpace(insumo.Codigo))
                {
                    var asignado = codigo.Length > 0 ? codigo : NuevoCodigo(prefijo, ref siguiente, porCodigo);
                    if (codigo.Length == 0)
                    {
                        asignados++;
                    }

                    insumo.Codigo = asignado;
                    porCodigo[Clave(asignado)] = insumo;
                }
            }

            pendientes.Add((insumo, precio, codigoProveedor));
        }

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
            FechaRegistro = DateTime.UtcNow
        };
        var vistosInsumo = new HashSet<int>();
        foreach (var (insumo, precio, codigoProveedor) in pendientes)
        {
            vistosInsumo.Add(insumo.Id);
            if (precio is not decimal precioOferta)
            {
                continue;
            }

            if (ofertas.TryGetValue(insumo.Id, out var oferta))
            {
                if (oferta.Precio != precioOferta)
                {
                    _context.ProveedorMaterialHistorial.Add(new ProveedorMaterialHistorial
                    {
                        ProveedorId = proveedorId,
                        InsumoId = insumo.Id,
                        PrecioAnterior = oferta.Precio,
                        PrecioNuevo = precioOferta,
                        Lista = lista,
                        Fecha = lista.FechaRegistro
                    });
                    oferta.Precio = precioOferta;
                    preciosActualizados++;
                    lista.PreciosCambiados++;
                }

                oferta.Activo = true;
                oferta.FechaPrecio = lista.FechaRegistro;
                if (codigoProveedor.Length > 0)
                {
                    oferta.CodigoProveedor = codigoProveedor;
                }
            }
            else
            {
                var creada = new ProveedorMaterial
                {
                    ProveedorId = proveedorId,
                    InsumoId = insumo.Id,
                    Precio = precioOferta,
                    CodigoProveedor = codigoProveedor.Length == 0 ? null : codigoProveedor,
                    Activo = true,
                    FechaPrecio = lista.FechaRegistro
                };
                _context.ProveedorMateriales.Add(creada);
                _context.ProveedorMaterialHistorial.Add(new ProveedorMaterialHistorial
                {
                    ProveedorId = proveedorId,
                    InsumoId = insumo.Id,
                    PrecioAnterior = null,
                    PrecioNuevo = precioOferta,
                    Lista = lista,
                    Fecha = lista.FechaRegistro
                });
                ofertas[insumo.Id] = creada;
                preciosNuevos++;
                lista.ProductosNuevos++;
            }
        }

        foreach (var oferta in ofertas.Values.Where(item => item.Activo && !vistosInsumo.Contains(item.InsumoId)))
        {
            oferta.Activo = false;
        }

        if (lista.ProductosNuevos > 0 || lista.PreciosCambiados > 0 || vistosInsumo.Count > 0)
        {
            _context.ListasPrecioProveedor.Add(lista);
        }

        if (asignados > 0)
        {
            avisos.Insert(0, $"Se asignaron {asignados} códigos con el prefijo {prefijo}.");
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
                preciosNuevos,
                preciosActualizados,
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
        }
        finally
        {
            _context.OmitirAuditoriaDetallada = false;
        }

        return ResultadoProveedorMaterial<ResultadoCargueDto>.Ok(
            new ResultadoCargueDto(nuevos, preciosNuevos, preciosActualizados, omitidos, avisos));
    }

    private async Task<(IReadOnlyList<FilaComparacionCargue> Filas, IReadOnlyList<ProductoAusenteCargue> Ausentes)> CompararAsync(
        int proveedorId,
        TablaCargue tabla,
        MapeoProductosDto mapeo,
        CancellationToken cancellationToken)
    {
        var columnas = Indices(tabla.Columnas, mapeo, out _);
        if (columnas is null)
        {
            return ([], []);
        }

        var ofertas = await _context.ProveedorMateriales.AsNoTracking()
            .Where(item => item.ProveedorId == proveedorId)
            .Select(item => new { item.InsumoId, item.Insumo.Codigo, item.Insumo.Descripcion, item.Precio, item.Activo })
            .ToListAsync(cancellationToken);
        var porCodigo = ofertas
            .Where(item => !string.IsNullOrWhiteSpace(item.Codigo))
            .GroupBy(item => Clave(item.Codigo!))
            .ToDictionary(grupo => grupo.Key, grupo => grupo.First());
        var porDescripcion = ofertas
            .GroupBy(item => Clave(item.Descripcion))
            .ToDictionary(grupo => grupo.Key, grupo => grupo.First());
        var vistos = new HashSet<int>();
        var filas = new List<FilaComparacionCargue>();
        foreach (var fila in tabla.Filas.Take(200))
        {
            var codigo = Texto(fila, columnas.Codigo, 30);
            var descripcion = Texto(fila, columnas.Descripcion, 500);
            var precioTexto = Texto(fila, columnas.Precio, 40);
            decimal? precio = TryPrecio(precioTexto, out var valor) ? valor : null;
            var anterior = codigo.Length > 0 && porCodigo.TryGetValue(Clave(codigo), out var porCod)
                ? porCod
                : descripcion.Length > 0 && porDescripcion.TryGetValue(Clave(descripcion), out var porDesc)
                    ? porDesc
                    : null;
            if (anterior is not null)
            {
                vistos.Add(anterior.InsumoId);
            }

            string accion;
            decimal? variacion = null;
            if (anterior is null)
            {
                accion = "Nuevo";
            }
            else if (precio is null || precio == anterior.Precio)
            {
                accion = "SinCambio";
            }
            else
            {
                accion = precio > anterior.Precio ? "SubePrecio" : "BajaPrecio";
                variacion = anterior.Precio == 0 ? null : decimal.Round((precio.Value - anterior.Precio) / anterior.Precio * 100m, 2);
            }

            if (codigo.Length == 0 && descripcion.Length == 0)
            {
                continue;
            }

            filas.Add(new FilaComparacionCargue(codigo, descripcion, precio, anterior?.Precio, accion, variacion));
        }

        var ausentes = ofertas
            .Where(item => item.Activo && !vistos.Contains(item.InsumoId))
            .Select(item => new ProductoAusenteCargue(item.InsumoId, item.Codigo ?? "", item.Descripcion, item.Precio))
            .ToList();
        return (filas, ausentes);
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

    private static string NuevoCodigo(string prefijo, ref int siguiente, Dictionary<string, Insumo> porCodigo)
    {
        string codigo;
        do
        {
            codigo = prefijo + "-" + siguiente.ToString("D4", CultureInfo.InvariantCulture);
            siguiente++;
        }
        while (porCodigo.ContainsKey(Clave(codigo)));

        return codigo;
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

    private sealed record TablaCargue(
        IReadOnlyList<string> Hojas,
        string Hoja,
        IReadOnlyList<string> Columnas,
        IReadOnlyList<IReadOnlyList<string>> Filas);
}
