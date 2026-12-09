using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Arquitectos.Application;
using Arquitectos.Application.Almacenamiento;
using Arquitectos.Application.Mpsi;
using RegistroAuditoria = Arquitectos.Domain.Entidades.Auditoria;
using Arquitectos.Domain.Mpsi;
using Arquitectos.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Arquitectos.Infrastructure.Mpsi;

public interface IImportacionMpsi
{
    Task<ResultadoMpsi<VistaImportacionDto>> PrevisualizarAsync(Stream archivo, string nombre, CancellationToken cancellationToken);

    Task<ResultadoMpsi<LoteImportacionDto>> CrearAsync(
        SolicitudImportacion solicitud, Stream archivo, string nombre, int usuarioId, CancellationToken cancellationToken);

    Task<ResultadoMpsi<PaginaDto<LoteImportacionDto>>> ListarAsync(int pagina, int tamano, CancellationToken cancellationToken);

    Task<ResultadoMpsi<LoteImportacionDto>> ObtenerAsync(int id, CancellationToken cancellationToken);

    Task<ResultadoMpsi<PaginaDto<FilaImportacionDto>>> FilasAsync(int id, ValidationStatus? estado, int pagina, int tamano, CancellationToken cancellationToken);

    Task<ResultadoMpsi<IReadOnlyList<ProveedorMpsiDto>>> ProveedoresAsync(CancellationToken cancellationToken);

    Task<ResultadoMpsi<LoteImportacionDto>> ProcesarAsync(int id, int usuarioId, CancellationToken cancellationToken);

    Task<ResultadoMpsi<string>> ReporteCsvAsync(int id, CancellationToken cancellationToken);

    Task<ResultadoMpsi<PrecioConfirmadoDto>> ConfirmarPrecioAsync(
        int loteId, int filaId, SolicitudConfirmacionPrecio solicitud, int usuarioId, CancellationToken cancellationToken);

    Task<ResultadoMpsi<LoteImportacionDto>> ReintentarAsync(int id, int usuarioId, CancellationToken cancellationToken);
}

public sealed partial class ImportacionMpsiServicio : IImportacionMpsi
{
    private readonly ArquitectosDbContext _contexto;
    private readonly OpcionesMpsi _opciones;
    private readonly IRutasAlmacenamiento _rutas;

    public ImportacionMpsiServicio(ArquitectosDbContext contexto, IOptions<OpcionesMpsi> opciones, IRutasAlmacenamiento rutas)
    {
        _contexto = contexto;
        _opciones = opciones.Value;
        _rutas = rutas;
    }

    public ImportacionMpsiServicio(ArquitectosDbContext contexto, OpcionesMpsi opciones, IRutasAlmacenamiento rutas)
        : this(contexto, Microsoft.Extensions.Options.Options.Create(opciones), rutas)
    {
    }

    public Task<ResultadoMpsi<VistaImportacionDto>> PrevisualizarAsync(Stream archivo, string nombre, CancellationToken cancellationToken)
    {
        var error = ValidadorLibroMpsi.Revisar(nombre, archivo);
        if (error is not null)
        {
            return Task.FromResult(ResultadoMpsi<VistaImportacionDto>.Validacion(error));
        }

        using var limite = LimiteLectura(cancellationToken);
        if (limite.IsCancellationRequested)
        {
            return Task.FromResult(ResultadoMpsi<VistaImportacionDto>.Validacion("TIMEOUT"));
        }

        IReadOnlyList<HojaImportada> hojas;
        try
        {
            error = LectorImportacionMpsi.Leer(archivo, out hojas, limite.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Task.FromResult(ResultadoMpsi<VistaImportacionDto>.Validacion("TIMEOUT"));
        }
        if (error is not null)
        {
            return Task.FromResult(ResultadoMpsi<VistaImportacionDto>.Validacion(error));
        }

        var vistas = hojas.Where(hoja => hoja.Visible).Select(hoja => new HojaVistaDto(
            hoja.Nombre,
            hoja.EncabezadoSugerido,
            hoja.Encabezados,
            hoja.MapeoSugerido,
            hoja.Filas.Take(20).Select(fila => (IReadOnlyList<string?>)fila.Textos.ToList()).ToList())).ToList();
        return Task.FromResult(ResultadoMpsi<VistaImportacionDto>.Ok(new VistaImportacionDto(vistas)));
    }

    public async Task<ResultadoMpsi<LoteImportacionDto>> CrearAsync(
        SolicitudImportacion solicitud, Stream archivo, string nombre, int usuarioId, CancellationToken cancellationToken)
    {
        if (solicitud.ColumnaCodigo < 1 || solicitud.ColumnaDescripcion < 1 || solicitud.ColumnaUnidad < 1 || solicitud.ColumnaPrecio < 1)
        {
            return ResultadoMpsi<LoteImportacionDto>.Validacion("Faltan las columnas de código, descripción, unidad o precio.");
        }

        var proveedor = await _contexto.Set<Supplier>().FirstOrDefaultAsync(item => item.Id == solicitud.ProveedorId && item.IsActive, cancellationToken);
        if (proveedor is null)
        {
            return ResultadoMpsi<LoteImportacionDto>.NoEncontrado("El proveedor no existe.");
        }

        var error = ValidadorLibroMpsi.Revisar(nombre, archivo);
        if (error is not null)
        {
            return ResultadoMpsi<LoteImportacionDto>.Validacion(error);
        }

        var hash = await HashAsync(archivo, cancellationToken);
        var previos = await _contexto.Set<ImportBatch>()
            .Where(lote => lote.FileHash == hash && lote.Status != ImportBatchStatus.Duplicate && lote.Status != ImportBatchStatus.Cancelled)
            .Select(lote => new { lote.Id, lote.SupplierId })
            .ToListAsync(cancellationToken);
        var mismo = previos.FirstOrDefault(lote => lote.SupplierId == solicitud.ProveedorId);
        if (mismo is not null && !solicitud.Forzar)
        {
            return ResultadoMpsi<LoteImportacionDto>.Conflicto($"El archivo ya fue importado en el lote {mismo.Id}.");
        }

        var otro = previos.FirstOrDefault(lote => lote.SupplierId != solicitud.ProveedorId);
        using var limite = LimiteLectura(cancellationToken);
        if (limite.IsCancellationRequested)
        {
            return ResultadoMpsi<LoteImportacionDto>.Validacion("TIMEOUT");
        }

        IReadOnlyList<HojaImportada> hojas;
        try
        {
            error = LectorImportacionMpsi.Leer(archivo, out hojas, limite.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return ResultadoMpsi<LoteImportacionDto>.Validacion("TIMEOUT");
        }
        if (error is not null)
        {
            return ResultadoMpsi<LoteImportacionDto>.Validacion(error);
        }

        var hoja = hojas.FirstOrDefault(item => item.Visible && string.Equals(item.Nombre, solicitud.Hoja, StringComparison.OrdinalIgnoreCase));
        if (hoja is null)
        {
            return ResultadoMpsi<LoteImportacionDto>.Validacion("La hoja no está entre las hojas visibles.");
        }

        var forzado = mismo is not null && solicitud.Forzar;
        var unidades = await UnidadesAsync(cancellationToken);
        var mapeo = new MapeoColumnas(
            solicitud.ColumnaCodigo, solicitud.ColumnaDescripcion, solicitud.ColumnaUnidad, solicitud.ColumnaPrecio,
            solicitud.ColumnaGtin, solicitud.ColumnaMarca, solicitud.ColumnaReferenciaFabricante);
        var evaluadas = EvaluadorFilas.Evaluar(hoja.Filas.Select(fila => LectorImportacionMpsi.ConMapeo(fila, mapeo)).ToList(), unidades);
        var ahora = DateTime.UtcNow;
        var lote = new ImportBatch
        {
            SupplierId = proveedor.Id,
            OriginalFileName = Path.GetFileName(nombre),
            FileHash = hash,
            SheetName = hoja.Nombre,
            HeaderRowNumber = solicitud.FilaEncabezado > 0 ? solicitud.FilaEncabezado : hoja.EncabezadoSugerido,
            ColumnMappingJson = JsonSerializer.Serialize(mapeo),
            ImportedAt = ahora,
            ImportedBy = usuarioId,
            Status = forzado ? ImportBatchStatus.Duplicate : ImportBatchStatus.Ready,
            TotalRows = evaluadas.Count,
            ValidRows = evaluadas.Count(fila => fila.Estado == ValidationStatus.Valid),
            ErrorRows = evaluadas.Count(fila => fila.Estado == ValidationStatus.Invalid),
            DuplicateRows = evaluadas.Count(fila => fila.Estado == ValidationStatus.Duplicate),
            SkippedRows = evaluadas.Count(fila => fila.Estado == ValidationStatus.Skipped),
            ErrorSummary = otro is not null ? "SAME_FILE_OTHER_SUPPLIER" : null,
            CorrelationId = solicitud.CorrelationId
        };
        _contexto.Set<ImportBatch>().Add(lote);
        await _contexto.SaveChangesAsync(cancellationToken);
        foreach (var fila in evaluadas)
        {
            var cruda = new ImportRow
            {
                ImportBatchId = lote.Id,
                RowNumber = fila.Numero,
                RawCode = fila.Codigo,
                RawDescription = fila.Descripcion,
                RawUnit = fila.Unidad,
                RawPrice = fila.PrecioTexto,
                RawPayloadJson = fila.PayloadJson
            };
            cruda.Result = new ImportRowResult
            {
                ValidationStatus = fila.Estado,
                ValidationMessage = fila.Mensaje,
                OriginalParsedPrice = fila.PrecioOriginal,
                ParsedPrice = fila.PrecioVigente,
                RequiredConfirmation = fila.RequiereConfirmacion,
                ConfirmationStatus = fila.Confirmacion,
                UnitResolutionStatus = fila.UnidadEstado,
                ResolvedUnitId = fila.UnidadId
            };
            _contexto.Set<ImportRow>().Add(cruda);
        }

        if (forzado)
        {
            _contexto.Set<RegistroAuditoria>().Add(new RegistroAuditoria
            {
                Fecha = ahora,
                UsuarioId = usuarioId,
                Entidad = "mpsi.ImportBatch",
                EntidadId = lote.Id.ToString(),
                Accion = AuditoriaMpsi.Accion(OperacionMpsi.ImportacionForzada),
                CambiosJson = AuditoriaMpsi.Cambios(OperacionMpsi.ImportacionForzada, solicitud.CorrelationId ?? lote.Id.ToString()),
                Origen = "web"
            });
        }

        await _contexto.SaveChangesAsync(cancellationToken);
        await GuardarArchivoAsync(archivo, proveedor.Id, hash, cancellationToken);
        return ResultadoMpsi<LoteImportacionDto>.Ok(Dto(lote));
    }

    public async Task<ResultadoMpsi<PaginaDto<LoteImportacionDto>>> ListarAsync(int pagina, int tamano, CancellationToken cancellationToken)
    {
        (pagina, tamano) = Paginacion.Normalizar(pagina, tamano);
        var consulta = _contexto.Set<ImportBatch>().OrderByDescending(lote => lote.Id);
        var total = await consulta.CountAsync(cancellationToken);
        var lotes = await consulta.Skip((pagina - 1) * tamano).Take(tamano).ToListAsync(cancellationToken);
        return ResultadoMpsi<PaginaDto<LoteImportacionDto>>.Ok(new PaginaDto<LoteImportacionDto>(lotes.Select(Dto).ToList(), total, pagina, tamano));
    }

    public async Task<ResultadoMpsi<IReadOnlyList<ProveedorMpsiDto>>> ProveedoresAsync(CancellationToken cancellationToken)
    {
        var proveedores = await _contexto.Set<Supplier>()
            .Where(item => item.IsActive)
            .OrderBy(item => item.Code)
            .Select(item => new ProveedorMpsiDto(item.Id, item.Code, item.Name))
            .ToListAsync(cancellationToken);
        return ResultadoMpsi<IReadOnlyList<ProveedorMpsiDto>>.Ok(proveedores);
    }

    public async Task<ResultadoMpsi<LoteImportacionDto>> ObtenerAsync(int id, CancellationToken cancellationToken)
    {
        var lote = await _contexto.Set<ImportBatch>().FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
        return lote is null
            ? ResultadoMpsi<LoteImportacionDto>.NoEncontrado("El lote no existe.")
            : ResultadoMpsi<LoteImportacionDto>.Ok(Dto(lote));
    }

    public async Task<ResultadoMpsi<PaginaDto<FilaImportacionDto>>> FilasAsync(int id, ValidationStatus? estado, int pagina, int tamano, CancellationToken cancellationToken)
    {
        var existe = await _contexto.Set<ImportBatch>().AnyAsync(lote => lote.Id == id, cancellationToken);
        if (!existe)
        {
            return ResultadoMpsi<PaginaDto<FilaImportacionDto>>.NoEncontrado("El lote no existe.");
        }

        (pagina, tamano) = Paginacion.Normalizar(pagina, tamano);
        var consulta = _contexto.Set<ImportRow>().Include(fila => fila.Result).Where(fila => fila.ImportBatchId == id);
        if (estado is ValidationStatus filtro)
        {
            consulta = consulta.Where(fila => fila.Result!.ValidationStatus == filtro);
        }

        var ordenada = consulta.OrderBy(fila => fila.RowNumber);
        var total = await ordenada.CountAsync(cancellationToken);
        var filas = await ordenada.Skip((pagina - 1) * tamano).Take(tamano).ToListAsync(cancellationToken);
        return ResultadoMpsi<PaginaDto<FilaImportacionDto>>.Ok(new PaginaDto<FilaImportacionDto>(filas.Select(DtoFila).ToList(), total, pagina, tamano));
    }

    public async Task<ResultadoMpsi<LoteImportacionDto>> ProcesarAsync(int id, int usuarioId, CancellationToken cancellationToken)
    {
        var lote = await _contexto.Set<ImportBatch>().FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (lote is null)
        {
            return ResultadoMpsi<LoteImportacionDto>.NoEncontrado("El lote no existe.");
        }

        if (lote.Status is ImportBatchStatus.Completed or ImportBatchStatus.Duplicate or ImportBatchStatus.Failed)
        {
            return ResultadoMpsi<LoteImportacionDto>.Ok(Dto(lote));
        }

        if (lote.Status != ImportBatchStatus.Ready && lote.Status != ImportBatchStatus.Processing)
        {
            return ResultadoMpsi<LoteImportacionDto>.Conflicto("El lote no está listo para procesarse.");
        }

        var activo = await _contexto.Set<ProcessingJob>().AnyAsync(
            job => job.JobType == JobType.ImportBatch
                && job.TargetId == lote.Id
                && (job.Status == JobStatus.Queued || job.Status == JobStatus.Running),
            cancellationToken);
        if (activo)
        {
            return ResultadoMpsi<LoteImportacionDto>.Ok(Dto(lote));
        }

        _contexto.Set<ProcessingJob>().Add(new ProcessingJob
        {
            JobType = JobType.ImportBatch,
            TargetId = lote.Id,
            Status = JobStatus.Queued,
            MaxAttempts = 3,
            CreatedAt = DateTime.UtcNow
        });
        try
        {
            await _contexto.SaveChangesAsync(cancellationToken);
        }
        catch (Exception)
        {
            foreach (var entrada in _contexto.ChangeTracker.Entries<ProcessingJob>().Where(item => item.State == EntityState.Added).ToList())
            {
                entrada.State = EntityState.Detached;
            }

            var quedo = await _contexto.Set<ProcessingJob>().AnyAsync(
                job => job.JobType == JobType.ImportBatch
                    && job.TargetId == lote.Id
                    && (job.Status == JobStatus.Queued || job.Status == JobStatus.Running),
                cancellationToken);
            if (!quedo)
            {
                throw;
            }
        }

        return ResultadoMpsi<LoteImportacionDto>.Ok(Dto(lote));
    }

    public async Task<ResultadoMpsi<string>> ReporteCsvAsync(int id, CancellationToken cancellationToken)
    {
        var existe = await _contexto.Set<ImportBatch>().AnyAsync(lote => lote.Id == id, cancellationToken);
        if (!existe)
        {
            return ResultadoMpsi<string>.NoEncontrado("El lote no existe.");
        }

        var filas = await _contexto.Set<ImportRow>().Include(fila => fila.Result)
            .Where(fila => fila.ImportBatchId == id)
            .OrderBy(fila => fila.RowNumber)
            .ToListAsync(cancellationToken);
        var detalle = filas.Select(DtoFila).ToList();
        var csv = new StringBuilder();
        csv.AppendLine("estado,total");
        foreach (var estado in new[] { ValidationStatus.Valid, ValidationStatus.Invalid, ValidationStatus.Duplicate, ValidationStatus.Skipped })
        {
            csv.Append(estado).Append(',').AppendLine(detalle.Count(fila => fila.Estado == estado).ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        csv.AppendLine();
        csv.AppendLine("fila,codigo,estado,mensaje,precio");
        foreach (var fila in detalle)
        {
            csv.Append(fila.Numero).Append(',')
                .Append(Csv(fila.Codigo)).Append(',')
                .Append(fila.Estado).Append(',')
                .Append(Csv(fila.Mensaje)).Append(',')
                .AppendLine(Csv(fila.PrecioVigente?.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        }

        return ResultadoMpsi<string>.Ok(csv.ToString());
    }

    public async Task<ResultadoMpsi<PrecioConfirmadoDto>> ConfirmarPrecioAsync(
        int loteId, int filaId, SolicitudConfirmacionPrecio solicitud, int usuarioId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(solicitud.Razon))
        {
            return ResultadoMpsi<PrecioConfirmadoDto>.Validacion("La razón es obligatoria.");
        }

        var fila = await _contexto.Set<ImportRow>().Include(item => item.Result).Include(item => item.ImportBatch)
            .FirstOrDefaultAsync(item => item.Id == filaId && item.ImportBatchId == loteId, cancellationToken);
        if (fila?.Result is null || fila.ImportBatch is null)
        {
            return ResultadoMpsi<PrecioConfirmadoDto>.NoEncontrado("La fila no existe en el lote.");
        }

        var confirmar = string.Equals(solicitud.Accion, "Confirm", StringComparison.OrdinalIgnoreCase);
        var corregir = string.Equals(solicitud.Accion, "Correct", StringComparison.OrdinalIgnoreCase);
        if (!confirmar && !corregir)
        {
            return ResultadoMpsi<PrecioConfirmadoDto>.Validacion("La acción debe ser Confirm o Correct.");
        }

        var vigente = confirmar ? fila.Result.ParsedPrice : solicitud.Precio;
        if (vigente is null || vigente < 0)
        {
            return ResultadoMpsi<PrecioConfirmadoDto>.Validacion("El precio corregido no es válido.");
        }

        if (fila.Result.ConfirmationStatus is not (ConfirmationStatus.Pending or ConfirmationStatus.Confirmed or ConfirmationStatus.Corrected))
        {
            return ResultadoMpsi<PrecioConfirmadoDto>.Conflicto("La fila no está pendiente de confirmación.");
        }

        if (fila.Result.ConfirmationStatus is ConfirmationStatus.Confirmed or ConfirmationStatus.Corrected)
        {
            if (fila.Result.ParsedPrice == vigente)
            {
                var existente = await _contexto.Set<ProductPrice>().Where(precio => precio.ImportRowId == fila.Id).Select(precio => (int?)precio.Id).FirstOrDefaultAsync(cancellationToken);
                return ResultadoMpsi<PrecioConfirmadoDto>.Ok(new PrecioConfirmadoDto(fila.Id, vigente.Value, existente));
            }

            return ResultadoMpsi<PrecioConfirmadoDto>.Conflicto("El precio ya fue confirmado con otro valor.");
        }

        fila.Result.ParsedPrice = vigente;
        fila.Result.ConfirmationStatus = corregir ? ConfirmationStatus.Corrected : ConfirmationStatus.Confirmed;
        fila.Result.RequiredConfirmation = true;
        fila.Result.ConfirmedBy = usuarioId;
        fila.Result.ConfirmedAt = DateTime.UtcNow;
        fila.Result.ConfirmationReason = solicitud.Razon.Trim();
        if (fila.Result.ValidationStatus == ValidationStatus.Valid && fila.ImportBatch.Status != ImportBatchStatus.Duplicate)
        {
            var version = await _contexto.Set<CatalogState>().Select(estado => estado.NormalizationVersion).FirstAsync(cancellationToken);
            await AplicarFilaAsync(fila.ImportBatch, fila, version, cancellationToken);
        }

        await _contexto.SaveChangesAsync(cancellationToken);
        var precioId = await _contexto.Set<ProductPrice>().Where(precio => precio.ImportRowId == fila.Id).Select(precio => (int?)precio.Id).FirstOrDefaultAsync(cancellationToken);
        return ResultadoMpsi<PrecioConfirmadoDto>.Ok(new PrecioConfirmadoDto(fila.Id, vigente.Value, precioId));
    }

    private async Task AplicarFilaAsync(ImportBatch lote, ImportRow fila, int version, CancellationToken cancellationToken)
    {
        var resultado = fila.Result!;
        var codigo = fila.RawCode ?? "";
        var descripcion = fila.RawDescription ?? "";
        var producto = await _contexto.Set<SupplierProduct>()
            .FirstOrDefaultAsync(item => item.SupplierId == lote.SupplierId && item.SupplierCode == codigo, cancellationToken);
        var unidadEsIdentidad = false;
        if (producto?.CategoryId is int categoriaId)
        {
            unidadEsIdentidad = await _contexto.Set<ProductCategory>()
                .Where(categoria => categoria.Id == categoriaId)
                .Select(categoria => categoria.UnitIsIdentity)
                .FirstAsync(cancellationToken);
        }

        var huella = HuellasReferencia.Calcular(descripcion, producto?.CategoryId, fila.RawUnit, unidadEsIdentidad, version);
        var ahora = lote.ImportedAt;
        if (producto is null)
        {
            producto = new SupplierProduct
            {
                SupplierId = lote.SupplierId,
                SupplierCode = codigo,
                CreatedAt = ahora,
                CategorySource = CategorySource.None,
                IsActive = true
            };
            Copiar(producto, descripcion, resultado.ResolvedUnitId, huella, version, ahora);
            _contexto.Set<SupplierProduct>().Add(producto);
            await _contexto.SaveChangesAsync(cancellationToken);
            _contexto.Set<SupplierProductHistory>().Add(Historial(producto, lote.Id, ahora, null));
        }
        else
        {
            var anterior = new HuellaReferencia(
                producto.DescriptionHash,
                producto.IdentityFingerprint ?? "",
                producto.ApprovalIdentityFingerprint ?? "",
                producto.VariantFingerprint ?? "",
                producto.PresentationFingerprint ?? "");
            var efecto = HuellasReferencia.Decidir(anterior, huella);
            if (efecto != EfectoReimportacion.SoloPrecio)
            {
                var abierto = await _contexto.Set<SupplierProductHistory>()
                    .Where(item => item.SupplierProductId == producto.Id && item.ValidTo == null)
                    .ToListAsync(cancellationToken);
                foreach (var item in abierto)
                {
                    item.ValidTo = ahora;
                }

                Copiar(producto, descripcion, resultado.ResolvedUnitId, huella, version, ahora);
                _contexto.Set<SupplierProductHistory>().Add(Historial(producto, lote.Id, ahora, null));
            }

            if (efecto == EfectoReimportacion.IdentidadCambiada)
            {
                producto.IdentityStatus = IdentityStatus.IdentityChanged;
                var mappings = await _contexto.Set<ProductMapping>()
                    .Where(item => item.SupplierProductId == producto.Id && item.MappingStatus == MappingStatus.Approved)
                    .ToListAsync(cancellationToken);
                foreach (var mapping in mappings)
                {
                    mapping.MappingStatus = MappingStatus.Superseded;
                }

                _contexto.Set<RegistroAuditoria>().Add(new RegistroAuditoria
                {
                    Fecha = DateTime.UtcNow,
                    UsuarioId = lote.ImportedBy,
                    Entidad = "mpsi.SupplierProduct",
                    EntidadId = producto.Id.ToString(),
                    Accion = AuditoriaMpsi.Accion(OperacionMpsi.CambioIdentidad),
                    CambiosJson = AuditoriaMpsi.Cambios(OperacionMpsi.CambioIdentidad, lote.CorrelationId ?? lote.Id.ToString()),
                    Origen = "web"
                });
            }
            else if (efecto == EfectoReimportacion.PresentacionCambiada)
            {
                resultado.ValidationMessage = Unir(resultado.ValidationMessage, "PRESENTATION_CHANGED");
            }
            else if (efecto == EfectoReimportacion.VarianteCambiada)
            {
                resultado.ValidationMessage = Unir(resultado.ValidationMessage, "MAPPING_UNDER_REVIEW");
            }

            if (efecto == EfectoReimportacion.SoloPrecio)
            {
                producto.UpdatedAt = ahora;
            }
        }

        resultado.SupplierProductId = producto.Id;
        resultado.ProcessedAt = DateTime.UtcNow;
        var ya = await _contexto.Set<ProductPrice>().AnyAsync(precio => precio.ImportRowId == fila.Id, cancellationToken);
        if (!ya && resultado.ParsedPrice is decimal precioFila)
        {
            _contexto.Set<ProductPrice>().Add(new ProductPrice
            {
                SupplierProductId = producto.Id,
                ImportBatchId = lote.Id,
                ImportRowId = fila.Id,
                RawUnitPrice = precioFila,
                CurrencyCode = "COP",
                RawUnitText = fila.RawUnit ?? "",
                SupplierUnitId = resultado.ResolvedUnitId,
                PriceConfirmationStatus = resultado.ConfirmationStatus switch
                {
                    ConfirmationStatus.Confirmed => PriceConfirmationStatus.Confirmed,
                    ConfirmationStatus.Corrected => PriceConfirmationStatus.Corrected,
                    _ => PriceConfirmationStatus.NotRequired
                },
                CapturedAt = lote.ImportedAt,
                PresentationFingerprint = producto.PresentationFingerprint,
                NormalizationStatus = resultado.ResolvedUnitId is null ? NormalizationStatus.PendingUnit : NormalizationStatus.NotMapped,
                NormalizationVersion = version
            });
        }
    }

    private static void Copiar(SupplierProduct producto, string descripcion, int? unidadId, HuellaReferencia huella, int version, DateTime ahora)
    {
        producto.OriginalDescription = descripcion;
        producto.DescriptionHash = huella.DescriptionHash;
        producto.IdentityFingerprint = huella.IdentityFingerprint;
        producto.ApprovalIdentityFingerprint = huella.ApprovalIdentityFingerprint;
        producto.VariantFingerprint = huella.VariantFingerprint;
        producto.PresentationFingerprint = huella.PresentationFingerprint;
        producto.SupplierUnitId = unidadId;
        producto.NormalizationVersion = version;
        producto.UpdatedAt = ahora;
    }

    private static SupplierProductHistory Historial(SupplierProduct producto, int loteId, DateTime desde, DateTime? hasta) => new()
    {
        SupplierProductId = producto.Id,
        OriginalDescription = producto.OriginalDescription,
        DescriptionHash = producto.DescriptionHash,
        IdentityFingerprint = producto.IdentityFingerprint,
        PresentationFingerprint = producto.PresentationFingerprint,
        SupplierUnitId = producto.SupplierUnitId,
        NormalizationVersion = producto.NormalizationVersion,
        ImportBatchId = loteId,
        ValidFrom = desde,
        ValidTo = hasta
    };

    private async Task<Dictionary<string, int>> UnidadesAsync(CancellationToken cancellationToken)
    {
        var alias = await _contexto.Set<UnitAlias>().Select(item => new { item.Alias, item.UnitId }).ToListAsync(cancellationToken);
        var codigos = await _contexto.Set<UnitOfMeasure>().Select(item => new { item.Code, item.Id }).ToListAsync(cancellationToken);
        var mapa = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in codigos)
        {
            mapa[item.Code.ToLowerInvariant()] = item.Id;
        }

        foreach (var item in alias)
        {
            mapa[item.Alias] = item.UnitId;
        }

        return mapa;
    }

    private async Task GuardarArchivoAsync(Stream archivo, int proveedorId, string hash, CancellationToken cancellationToken)
    {
        var carpeta = _rutas.MpsiImportacionProveedor(proveedorId);
        var destino = Path.Combine(carpeta, hash + ".xlsx");
        _rutas.VerificarDentroDeBase(destino);
        archivo.Position = 0;
        await using var salida = new FileStream(destino, FileMode.Create, FileAccess.Write, FileShare.None);
        await archivo.CopyToAsync(salida, cancellationToken);
    }

    private static async Task<string> HashAsync(Stream archivo, CancellationToken cancellationToken)
    {
        archivo.Position = 0;
        var hash = await SHA256.HashDataAsync(archivo, cancellationToken);
        archivo.Position = 0;
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static LoteImportacionDto Dto(ImportBatch lote) => new(
        lote.Id, lote.SupplierId, lote.OriginalFileName, lote.FileHash, lote.SheetName, lote.Status,
        lote.TotalRows, lote.ValidRows, lote.ErrorRows, lote.DuplicateRows, lote.SkippedRows, lote.ErrorSummary);

    private static FilaImportacionDto DtoFila(ImportRow fila) => new(
        fila.Id, fila.RowNumber, fila.RawCode, fila.RawDescription, fila.RawUnit, fila.RawPrice,
        fila.Result?.ValidationStatus ?? ValidationStatus.Invalid,
        fila.Result?.ValidationMessage,
        fila.Result?.OriginalParsedPrice,
        fila.Result?.ParsedPrice,
        fila.Result?.ConfirmationStatus ?? ConfirmationStatus.NotRequired,
        fila.Result?.SupplierProductId);

    private static string Csv(string? texto)
    {
        if (string.IsNullOrEmpty(texto))
        {
            return "";
        }

        if (texto[0] is '=' or '+' or '-' or '@')
        {
            texto = "'" + texto;
        }

        return "\"" + texto.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
    }

    private CancellationTokenSource LimiteLectura(CancellationToken cancellationToken)
    {
        var limite = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        if (_opciones.LecturaSegundos <= 0)
        {
            limite.Cancel();
        }
        else
        {
            limite.CancelAfter(TimeSpan.FromSeconds(_opciones.LecturaSegundos));
        }

        return limite;
    }

    private static string Unir(string? actual, string aviso) =>
        string.IsNullOrEmpty(actual) ? aviso : actual + ";" + aviso;
}
