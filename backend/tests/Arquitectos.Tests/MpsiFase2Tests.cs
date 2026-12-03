using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using Arquitectos.Application.Mpsi;
using Arquitectos.Application.Usuarios;
using Arquitectos.Domain.Mpsi;
using Arquitectos.Infrastructure.Mpsi;
using Arquitectos.Infrastructure.Persistence;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Arquitectos.Tests;

public class PrecioEsCoTests
{
    [Theory]
    [InlineData("1234567", 1234567)]
    [InlineData("1.234.567", 1234567)]
    [InlineData("$ 1.234.567", 1234567)]
    [InlineData("1.234.567,50", 1234567.50)]
    public void Los_formatos_es_co_se_leen_como_numero(string texto, decimal esperado)
    {
        var leido = PrecioEsCo.Leer(texto);
        Assert.Equal(ClasePrecio.Numero, leido.Clase);
        Assert.Equal(esperado, leido.Valor);
    }

    [Fact]
    public void La_celda_numerica_se_lee_como_numero()
    {
        var leido = PrecioEsCo.LeerNativo(1234567.5m);
        Assert.Equal(ClasePrecio.Numero, leido.Clase);
        Assert.Equal(1234567.5m, leido.Valor);
    }

    [Fact]
    public void Un_punto_con_tres_digitos_queda_pendiente_de_confirmacion()
    {
        var leido = PrecioEsCo.Leer("1.234");
        Assert.Equal(ClasePrecio.Ambiguo, leido.Clase);
        Assert.Equal(1234m, leido.Valor);
        Assert.Equal(PrecioEsCo.Ambiguo, leido.Aviso);
    }

    [Theory]
    [InlineData("-10")]
    [InlineData("abc")]
    [InlineData("")]
    public void Un_precio_negativo_o_no_numerico_es_invalido(string texto)
    {
        Assert.Equal(ClasePrecio.Invalido, PrecioEsCo.Leer(texto).Clase);
    }
}

public class EvaluadorFilasTests
{
    [Fact]
    public void Clasifica_vacia_invalida_duplicada_y_unidad_pendiente()
    {
        var unidades = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { ["kg"] = 6 };
        var filas = EvaluadorFilas.Evaluar(
        [
            new FilaEntrada(2, null, null, null, null, null, null, false, false),
            new FilaEntrada(3, "A", "Cemento", "kg", "-1", null, null, false, false),
            new FilaEntrada(4, "A", "Cemento", "kg", "10", null, null, false, false),
            new FilaEntrada(5, "A", "Cemento", "kg", "11", null, null, false, false),
            new FilaEntrada(6, "B", "Arena", "zzz", "0", null, null, false, false)
        ], unidades);

        Assert.Equal(ValidationStatus.Skipped, filas[0].Estado);
        Assert.Equal(ValidationStatus.Invalid, filas[1].Estado);
        Assert.Equal(ValidationStatus.Valid, filas[2].Estado);
        Assert.Equal(ValidationStatus.Duplicate, filas[3].Estado);
        Assert.Equal(UnitResolutionStatus.Pending, filas[4].UnidadEstado);
        Assert.Equal("PRECIO_CERO", filas[4].Mensaje);
    }
}

public class MaquinaJobTests
{
    [Fact]
    public void El_reclamo_de_sql_server_usa_el_update_atomico()
    {
        Assert.Contains("UPDLOCK", MaquinaJob.ReclamoSqlServer, StringComparison.Ordinal);
        Assert.Contains("READPAST", MaquinaJob.ReclamoSqlServer, StringComparison.Ordinal);
        Assert.Contains("ROWLOCK", MaquinaJob.ReclamoSqlServer, StringComparison.Ordinal);
    }

    [Fact]
    public void Un_fallo_de_infraestructura_vuelve_a_la_cola_y_el_de_datos_no()
    {
        var ahora = new DateTime(2026, 12, 3, 0, 0, 0, DateTimeKind.Utc);
        var reintento = new ProcessingJob { Status = JobStatus.Running, Attempts = 1, MaxAttempts = 3 };
        MaquinaJob.FalloInfraestructura(reintento, ahora, "deadlock");
        Assert.Equal(JobStatus.Queued, reintento.Status);
        Assert.Equal(ahora.AddSeconds(30), reintento.NextAttemptAt);

        var fatal = new ProcessingJob { Status = JobStatus.Running, Attempts = 1, MaxAttempts = 3 };
        MaquinaJob.FalloDatos(fatal, "validacion");
        Assert.Equal(JobStatus.FailedFatal, fatal.Status);

        var vencido = new ProcessingJob { Status = JobStatus.Running, Attempts = 3, MaxAttempts = 3, LeaseExpiresAt = ahora.AddMinutes(-1) };
        MaquinaJob.RecuperarLease(vencido, ahora);
        Assert.Equal(JobStatus.FailedFatal, vencido.Status);
    }
}

public class HuellasReferenciaTests
{
    [Fact]
    public void Cambiar_la_unidad_cambia_la_presentacion_y_no_la_aprobacion()
    {
        var antes = HuellasReferencia.Calcular("Cemento gris", null, "BULTO", false, 1);
        var despues = HuellasReferencia.Calcular("Cemento gris", null, "KG", false, 1);
        Assert.Equal(EfectoReimportacion.PresentacionCambiada, HuellasReferencia.Decidir(antes, despues));
    }

    [Fact]
    public void Cambiar_solo_el_texto_conserva_la_huella_de_aprobacion()
    {
        var antes = HuellasReferencia.Calcular("Cemento gris", 1, "KG", false, 1);
        var despues = HuellasReferencia.Calcular("Cemento gris UG", 1, "KG", false, 1);
        Assert.Equal(EfectoReimportacion.TextoCambiado, HuellasReferencia.Decidir(antes, despues));
        Assert.Equal(antes.ApprovalIdentityFingerprint, despues.ApprovalIdentityFingerprint);
    }

    [Fact]
    public void Cambiar_la_categoria_es_cambio_de_identidad()
    {
        var antes = HuellasReferencia.Calcular("Tubo", 5, "UND", false, 1);
        var despues = HuellasReferencia.Calcular("Tubo", 6, "UND", false, 1);
        Assert.Equal(EfectoReimportacion.IdentidadCambiada, HuellasReferencia.Decidir(antes, despues));
    }
}

public class ValidadorLibroMpsiTests
{
    [Fact]
    public void Rechaza_un_zip_con_dtd_ruta_anomala_o_compresion_excesiva()
    {
        Assert.Contains("definición", ValidadorLibroMpsi.Revisar("a.xlsx", Zip("xl/workbook.xml", "<!DOCTYPE foo [<!ENTITY x SYSTEM \"file:///c:/x\">]>")), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("ruta", ValidadorLibroMpsi.Revisar("a.xlsx", Zip("../secreto.xml", "<a/>")), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("compresión", ValidadorLibroMpsi.Revisar("a.xlsx", Comprimido()), StringComparison.OrdinalIgnoreCase);
    }

    private static MemoryStream Zip(string nombre, string xml)
    {
        var memoria = new MemoryStream();
        using (var zip = new ZipArchive(memoria, ZipArchiveMode.Create, leaveOpen: true))
        {
            var entrada = zip.CreateEntry(nombre);
            using var escritor = new StreamWriter(entrada.Open());
            escritor.Write(xml);
        }

        memoria.Position = 0;
        return memoria;
    }

    private static MemoryStream Comprimido()
    {
        var memoria = new MemoryStream();
        using (var zip = new ZipArchive(memoria, ZipArchiveMode.Create, leaveOpen: true))
        {
            var entrada = zip.CreateEntry("xl/a.xml", CompressionLevel.Optimal);
            using var escritor = entrada.Open();
            escritor.Write(new byte[] { 1, 2, 3 });
        }

        var bytes = memoria.ToArray();
        var tamano = BitConverter.GetBytes((uint)50_000);
        Buffer.BlockCopy(tamano, 0, bytes, 22, 4);
        var central = Buscar(bytes, [0x50, 0x4B, 0x01, 0x02]);
        Buffer.BlockCopy(tamano, 0, bytes, central + 24, 4);
        return new MemoryStream(bytes);
    }

    private static int Buscar(byte[] datos, byte[] marca)
    {
        for (var indice = 0; indice <= datos.Length - marca.Length; indice++)
        {
            var coincide = true;
            for (var byteIndice = 0; byteIndice < marca.Length; byteIndice++)
            {
                if (datos[indice + byteIndice] != marca[byteIndice])
                {
                    coincide = false;
                    break;
                }
            }

            if (coincide)
            {
                return indice;
            }
        }

        return -1;
    }
}

public class ImportacionMpsiServicioTests : IDisposable
{
    private readonly SqliteConnection _conexion = new("Data Source=:memory:");
    private readonly ArquitectosDbContext _contexto;
    private readonly ImportacionMpsiServicio _servicio;

    public ImportacionMpsiServicioTests()
    {
        _conexion.Open();
        _contexto = new ArquitectosDbContext(new DbContextOptionsBuilder<ArquitectosDbContext>().UseSqlite(_conexion).Options);
        _contexto.Database.EnsureCreated();
        _servicio = new ImportacionMpsiServicio(_contexto, new OpcionesMpsi
        {
            CarpetaImportaciones = Path.Combine(Path.GetTempPath(), "mpsi-pruebas", Guid.NewGuid().ToString("N"))
        });
    }

    [Fact]
    public async Task Reimportar_la_misma_referencia_no_duplica_el_producto_ni_el_precio_de_la_fila()
    {
        var primero = await Crear(Libro("A-1", "Cemento gris", "kg", 35000));
        Assert.Equal(EstadoMpsi.Ok, primero.Estado);
        await Procesar(primero.Valor!.Id);

        var repetido = await Crear(Libro("A-1", "Cemento gris", "kg", 36000, nota: "b"));
        await Procesar(repetido.Valor!.Id);

        Assert.Equal(1, await _contexto.Set<SupplierProduct>().CountAsync());
        Assert.Equal(2, await _contexto.Set<ProductPrice>().CountAsync());
        Assert.Equal(1, await _contexto.Set<SupplierProductHistory>().CountAsync());
    }

    [Fact]
    public async Task Cambiar_la_unidad_guarda_historial_y_conserva_un_solo_producto()
    {
        var primero = await Crear(Libro("A-1", "Cemento gris", "bulto", 35000));
        await Procesar(primero.Valor!.Id);
        var segundo = await Crear(Libro("A-1", "Cemento gris", "kg", 700, nota: "c"));
        await Procesar(segundo.Valor!.Id);

        Assert.Equal(1, await _contexto.Set<SupplierProduct>().CountAsync());
        Assert.Equal(2, await _contexto.Set<SupplierProductHistory>().CountAsync());
        var filas = await _servicio.FilasAsync(segundo.Valor.Id, null, 1, 50, CancellationToken.None);
        Assert.Contains("PRESENTATION_CHANGED", filas.Valor!.Items.Single(fila => fila.Codigo == "A-1").Mensaje);
    }

    [Fact]
    public async Task El_precio_ambiguo_no_crea_snapshot_hasta_confirmarlo()
    {
        var lote = await Crear(Libro("A-1", "Cemento gris", "kg", "1.234"));
        await Procesar(lote.Valor!.Id);
        Assert.Equal(0, await _contexto.Set<ProductPrice>().CountAsync());

        var fila = await _contexto.Set<ImportRow>().Include(item => item.Result).SingleAsync();
        Assert.Equal(ConfirmationStatus.Pending, fila.Result!.ConfirmationStatus);
        Assert.Equal(1234m, fila.Result.OriginalParsedPrice);

        var confirmado = await _servicio.ConfirmarPrecioAsync(
            lote.Valor.Id, fila.Id, new SolicitudConfirmacionPrecio("Confirm", null, "es miles"), 1, CancellationToken.None);
        Assert.Equal(EstadoMpsi.Ok, confirmado.Estado);
        Assert.Equal(1234m, fila.Result.OriginalParsedPrice);
        Assert.Equal(1, await _contexto.Set<ProductPrice>().CountAsync());
    }

    [Fact]
    public async Task Forzar_un_archivo_repetido_no_crea_precios()
    {
        var libro = Libro("A-1", "Cemento gris", "kg", 1000);
        var primero = await Crear(libro);
        await Procesar(primero.Valor!.Id);
        libro.Position = 0;
        var repetido = await _servicio.CrearAsync(Solicitud(true), libro, "precios.xlsx", 1, CancellationToken.None);
        Assert.Equal(ImportBatchStatus.Duplicate, repetido.Valor!.Estado);
        Assert.Equal(EstadoMpsi.Ok, (await _servicio.ProcesarAsync(repetido.Valor.Id, 1, CancellationToken.None)).Estado);
        Assert.Equal(0, await _contexto.Set<ProcessingJob>().CountAsync(job => job.TargetId == repetido.Valor.Id));
        Assert.Equal(1, await _contexto.Set<ProductPrice>().CountAsync());
    }

    [Fact]
    public async Task La_vista_ignora_la_hoja_oculta_y_sugiere_el_mapeo()
    {
        var libro = Libro("A-1", "Cemento gris", "kg", 1000, oculta: true);
        var vista = await _servicio.PrevisualizarAsync(libro, "precios.xlsx", CancellationToken.None);
        Assert.Single(vista.Valor!.Hojas);
        Assert.Equal("Precios", vista.Valor.Hojas[0].Nombre);
        Assert.Equal(1, vista.Valor.Hojas[0].MapeoSugerido["codigo"]);
        Assert.Equal(4, vista.Valor.Hojas[0].MapeoSugerido["precio"]);
    }

    [Fact]
    public async Task El_mismo_archivo_de_otro_proveedor_avisa_y_el_mismo_proveedor_sigue_en_conflicto()
    {
        var libro = Libro("A-1", "Cemento gris", "kg", 1000);
        var primero = await Crear(libro);
        libro.Position = 0;
        var otro = await _servicio.CrearAsync(Solicitud(false, 2), libro, "precios.xlsx", 1, CancellationToken.None);
        Assert.Equal(EstadoMpsi.Ok, otro.Estado);
        Assert.Equal("SAME_FILE_OTHER_SUPPLIER", otro.Valor!.Aviso);

        libro.Position = 0;
        var mismo = await _servicio.CrearAsync(Solicitud(false), libro, "precios.xlsx", 1, CancellationToken.None);
        Assert.Equal(EstadoMpsi.Conflicto, mismo.Estado);
        Assert.Contains(primero.Valor!.Id.ToString(), mismo.Mensaje, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Una_fila_que_no_requiere_confirmacion_no_se_corrige()
    {
        var lote = await Crear(Libro("A-1", "Cemento gris", "kg", 35000));
        await Procesar(lote.Valor!.Id);
        var fila = await _contexto.Set<ImportRow>().SingleAsync();
        var correccion = await _servicio.ConfirmarPrecioAsync(
            lote.Valor.Id, fila.Id, new SolicitudConfirmacionPrecio("Correct", 10, "no aplica"), 1, CancellationToken.None);
        Assert.Equal(EstadoMpsi.Conflicto, correccion.Estado);
        Assert.Equal(0, await _contexto.Set<ProductPrice>().CountAsync(precio => precio.RawUnitPrice == 10));
    }

    [Fact]
    public async Task Cambiar_la_identidad_audita_y_supersede_el_mapping_en_la_misma_operacion()
    {
        var lote = await Crear(Libro("A-1", "Cemento gris", "kg", 35000));
        await Procesar(lote.Valor!.Id);
        var producto = await _contexto.Set<SupplierProduct>().SingleAsync();
        producto.CategoryId = SemillaMpsi.CategoriaCemento;
        var catalogo = new Product
        {
            OfficialCode = "MAT-000099",
            Name = "Cemento gris",
            CategoryId = SemillaMpsi.CategoriaCemento,
            BaseUnitId = SemillaMpsi.UnidadKg,
            Status = ProductStatus.Active,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = 1
        };
        _contexto.Set<Product>().Add(catalogo);
        await _contexto.SaveChangesAsync();
        _contexto.Set<ProductMapping>().Add(new ProductMapping
        {
            SupplierProductId = producto.Id,
            ProductId = catalogo.Id,
            MappingStatus = MappingStatus.Approved,
            MappingType = MappingType.Exact,
            DecisionSource = DecisionSource.Human,
            ApprovedBy = 1,
            ApprovedAt = DateTime.UtcNow,
            CreatedAt = DateTime.UtcNow
        });
        await _contexto.SaveChangesAsync();

        var repetido = await Crear(Libro("A-1", "Cemento gris", "kg", 36000, nota: "identidad"));
        await Procesar(repetido.Valor!.Id);

        Assert.Equal(MappingStatus.Superseded, (await _contexto.Set<ProductMapping>().SingleAsync()).MappingStatus);
        var auditoria = await _contexto.Set<Arquitectos.Domain.Entidades.Auditoria>().SingleAsync();
        Assert.Contains("\"operacion\":\"CambioIdentidad\"", auditoria.CambiosJson, StringComparison.Ordinal);
        Assert.Contains("\"correlationId\":\"corr-import\"", auditoria.CambiosJson, StringComparison.Ordinal);
    }

    [Fact]
    public async Task El_reporte_antepone_apostrofe_y_totaliza_por_estado()
    {
        var lote = await Crear(Libro("A-1", "Cemento gris", "kg", 1000));
        var fila = await _contexto.Set<ImportRow>().SingleAsync(item => item.ImportBatchId == lote.Valor!.Id);
        fila.RawCode = "=1+1";
        await _contexto.SaveChangesAsync();
        var csv = (await _servicio.ReporteCsvAsync(lote.Valor!.Id, CancellationToken.None)).Valor!;
        Assert.Contains("estado,total", csv, StringComparison.Ordinal);
        Assert.Contains("Valid,1", csv, StringComparison.Ordinal);
        Assert.Contains("'=1+1", csv, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Las_listas_paginan()
    {
        await Crear(Libro("A-1", "Cemento gris", "kg", 1000, nota: "uno"));
        await Crear(Libro("A-2", "Cemento gris", "kg", 2000, nota: "dos"));
        var pagina = await _servicio.ListarAsync(1, 1, CancellationToken.None);
        Assert.Equal(2, pagina.Valor!.Total);
        Assert.Single(pagina.Valor.Items);

        var filas = await _servicio.FilasAsync(pagina.Valor.Items[0].Id, null, 1, 1, CancellationToken.None);
        Assert.Equal(1, filas.Valor!.Total);
        Assert.Single(filas.Valor.Items);
    }

    [Fact]
    public async Task Dos_procesos_simultaneos_dejan_un_solo_trabajo()
    {
        var lote = await Crear(Libro("A-1", "Cemento gris", "kg", 1000));
        var opciones = new DbContextOptionsBuilder<ArquitectosDbContext>().UseSqlite(_conexion).Options;
        await using var contexto2 = new ArquitectosDbContext(opciones);
        var servicio2 = new ImportacionMpsiServicio(contexto2, new OpcionesMpsi
        {
            CarpetaImportaciones = Path.Combine(Path.GetTempPath(), "mpsi-pruebas", Guid.NewGuid().ToString("N"))
        });
        var resultados = await Task.WhenAll(
            _servicio.ProcesarAsync(lote.Valor!.Id, 1, CancellationToken.None),
            servicio2.ProcesarAsync(lote.Valor.Id, 1, CancellationToken.None));
        Assert.All(resultados, resultado => Assert.Equal(EstadoMpsi.Ok, resultado.Estado));
        Assert.Equal(1, await _contexto.Set<ProcessingJob>().CountAsync(job => job.TargetId == lote.Valor.Id));
    }

    [Fact]
    public async Task Un_lote_que_supera_el_tiempo_queda_en_timeout()
    {
        var carpeta = Path.Combine(Path.GetTempPath(), "mpsi-pruebas", Guid.NewGuid().ToString("N"));
        var servicio = new ImportacionMpsiServicio(_contexto, new OpcionesMpsi { CarpetaImportaciones = carpeta, LoteMinutos = 0 });
        var lote = await servicio.CrearAsync(Solicitud(false), Libro("A-1", "Cemento gris", "kg", 1000), "precios.xlsx", 1, CancellationToken.None);
        await servicio.ProcesarAsync(lote.Valor!.Id, 1, CancellationToken.None);
        Assert.True(await servicio.EjecutarSiguienteAsync(CancellationToken.None));
        var guardado = await _contexto.Set<ImportBatch>().SingleAsync(item => item.Id == lote.Valor.Id);
        Assert.Equal(ImportBatchStatus.Failed, guardado.Status);
        Assert.Equal("TIMEOUT", guardado.ErrorSummary);
    }

    [Fact]
    public async Task La_lectura_sin_tiempo_responde_timeout()
    {
        var carpeta = Path.Combine(Path.GetTempPath(), "mpsi-pruebas", Guid.NewGuid().ToString("N"));
        var servicio = new ImportacionMpsiServicio(_contexto, new OpcionesMpsi { CarpetaImportaciones = carpeta, LecturaSegundos = 0 });
        var vista = await servicio.PrevisualizarAsync(Libro("A-1", "Cemento gris", "kg", 1000), "precios.xlsx", CancellationToken.None);
        Assert.Equal(EstadoMpsi.Validacion, vista.Estado);
        Assert.Equal("TIMEOUT", vista.Mensaje);
    }

    [Fact]
    public async Task Un_fallo_al_guardar_reencola_el_job_sin_esperar_el_lease()
    {
        await using var escenario = await EscenarioQueFalla.CrearAsync();
        escenario.Contexto.Reiniciar();
        escenario.Contexto.FallarEn = 1;

        Assert.True(await escenario.Servicio.EjecutarSiguienteAsync(CancellationToken.None));

        var job = await escenario.Contexto.Set<ProcessingJob>().SingleAsync();
        var lote = await escenario.Contexto.Set<ImportBatch>().SingleAsync();
        Assert.Equal(JobStatus.Queued, job.Status);
        Assert.Equal("DbUpdateException", job.LastError);
        Assert.NotNull(job.NextAttemptAt);
        Assert.True(job.NextAttemptAt <= DateTime.UtcNow.AddMinutes(2));
        Assert.Equal(ImportBatchStatus.Ready, lote.Status);
    }

    [Fact]
    public async Task Un_fallo_al_guardar_con_intentos_agotados_deja_el_lote_fallido()
    {
        await using var escenario = await EscenarioQueFalla.CrearAsync();
        var job = await escenario.Contexto.Set<ProcessingJob>().SingleAsync();
        job.Attempts = job.MaxAttempts - 1;
        await escenario.Contexto.SaveChangesAsync();
        escenario.Contexto.Reiniciar();
        escenario.Contexto.FallarEn = 1;

        Assert.True(await escenario.Servicio.EjecutarSiguienteAsync(CancellationToken.None));

        job = await escenario.Contexto.Set<ProcessingJob>().SingleAsync();
        var lote = await escenario.Contexto.Set<ImportBatch>().SingleAsync();
        Assert.Equal(JobStatus.FailedFatal, job.Status);
        Assert.Equal(ImportBatchStatus.Failed, lote.Status);
        Assert.Null(job.NextAttemptAt);
    }

    [Fact]
    public async Task El_proveedor_ocupado_no_consume_el_intento()
    {
        var primero = await Crear(Libro("A-1", "Cemento gris", "kg", 1000));
        var ocupado = await _contexto.Set<ImportBatch>().SingleAsync(item => item.Id == primero.Valor!.Id);
        ocupado.Status = ImportBatchStatus.Processing;
        await _contexto.SaveChangesAsync();

        var segundo = await Crear(Libro("A-2", "Cemento gris", "kg", 2000, nota: "ocupado"));
        Assert.Equal(EstadoMpsi.Ok, (await _servicio.ProcesarAsync(segundo.Valor!.Id, 1, CancellationToken.None)).Estado);
        Assert.True(await _servicio.EjecutarSiguienteAsync(CancellationToken.None));

        var job = await _contexto.Set<ProcessingJob>().SingleAsync(item => item.TargetId == segundo.Valor.Id);
        var lote = await _contexto.Set<ImportBatch>().SingleAsync(item => item.Id == segundo.Valor.Id);
        Assert.Equal(JobStatus.Queued, job.Status);
        Assert.Equal(0, job.Attempts);
        Assert.NotNull(job.NextAttemptAt);
        Assert.Equal(ImportBatchStatus.Ready, lote.Status);
    }

    [Fact]
    public async Task El_reintento_manual_solo_reencola_un_fallo_definitivo()
    {
        var lote = await Crear(Libro("A-1", "Cemento gris", "kg", 1000));
        await Procesar(lote.Valor!.Id);
        var job = await _contexto.Set<ProcessingJob>().SingleAsync();
        job.Status = JobStatus.FailedFatal;
        job.Attempts = 3;
        job.NextAttemptAt = DateTime.UtcNow;
        var importado = await _contexto.Set<ImportBatch>().SingleAsync();
        importado.Status = ImportBatchStatus.Failed;
        await _contexto.SaveChangesAsync();

        var reintento = await _servicio.ReintentarAsync(lote.Valor.Id, 7, CancellationToken.None);
        Assert.Equal(EstadoMpsi.Ok, reintento.Estado);
        Assert.Equal(ImportBatchStatus.Ready, reintento.Valor!.Estado);

        job = await _contexto.Set<ProcessingJob>().SingleAsync();
        Assert.Equal(JobStatus.Queued, job.Status);
        Assert.Equal(0, job.Attempts);
        Assert.Null(job.NextAttemptAt);
        var auditoria = await _contexto.Set<Arquitectos.Domain.Entidades.Auditoria>().SingleAsync(item => item.Entidad == "mpsi.ProcessingJob");
        Assert.Contains("\"operacion\":\"ReintentoManual\"", auditoria.CambiosJson, StringComparison.Ordinal);
        Assert.Contains("\"correlationId\":\"corr-import\"", auditoria.CambiosJson, StringComparison.Ordinal);
        Assert.Equal(7, auditoria.UsuarioId);

        var repetido = await _servicio.ReintentarAsync(lote.Valor.Id, 7, CancellationToken.None);
        Assert.Equal(EstadoMpsi.Conflicto, repetido.Estado);
    }

    private async Task Procesar(int id)
    {
        Assert.Equal(EstadoMpsi.Ok, (await _servicio.ProcesarAsync(id, 1, CancellationToken.None)).Estado);
        Assert.True(await _servicio.EjecutarSiguienteAsync(CancellationToken.None));
    }

    private async Task<ResultadoMpsi<LoteImportacionDto>> Crear(Stream libro) =>
        await _servicio.CrearAsync(Solicitud(false), libro, "precios.xlsx", 1, CancellationToken.None);

    private static SolicitudImportacion Solicitud(bool forzar, int proveedorId = 1) =>
        new(proveedorId, "Precios", 1, 1, 2, 3, 4, null, null, null, forzar, "corr-import");

    private static MemoryStream Libro(string codigo, string descripcion, string unidad, object precio, string? nota = null, bool oculta = false)
    {
        using var libro = new XLWorkbook();
        var hoja = libro.AddWorksheet("Precios");
        hoja.Cell(1, 1).Value = "Código";
        hoja.Cell(1, 2).Value = "Descripción";
        hoja.Cell(1, 3).Value = "Unidad";
        hoja.Cell(1, 4).Value = "Precio";
        hoja.Cell(2, 1).Value = codigo;
        hoja.Cell(2, 2).Value = descripcion;
        hoja.Cell(2, 3).Value = unidad;
        if (precio is decimal numero)
        {
            hoja.Cell(2, 4).Value = numero;
        }
        else
        {
            hoja.Cell(2, 4).Value = precio.ToString()!;
        }

        if (nota is not null)
        {
            hoja.Cell(2, 5).Value = nota;
        }

        if (oculta)
        {
            libro.AddWorksheet("GroundTruth").Visibility = XLWorksheetVisibility.Hidden;
        }

        var memoria = new MemoryStream();
        libro.SaveAs(memoria);
        memoria.Position = 0;
        return memoria;
    }

    public void Dispose()
    {
        _contexto.Dispose();
        _conexion.Dispose();
    }

    private sealed class EscenarioQueFalla : IAsyncDisposable
    {
        public ContextoFalloGuardado Contexto { get; }

        public ImportacionMpsiServicio Servicio { get; }

        private readonly SqliteConnection _conexion;

        private EscenarioQueFalla(SqliteConnection conexion, ContextoFalloGuardado contexto, ImportacionMpsiServicio servicio)
        {
            _conexion = conexion;
            Contexto = contexto;
            Servicio = servicio;
        }

        public static async Task<EscenarioQueFalla> CrearAsync()
        {
            var conexion = new SqliteConnection("Data Source=:memory:");
            await conexion.OpenAsync();
            var opciones = new DbContextOptionsBuilder<ArquitectosDbContext>().UseSqlite(conexion).Options;
            var contexto = new ContextoFalloGuardado(opciones);
            await contexto.Database.EnsureCreatedAsync();
            var servicio = new ImportacionMpsiServicio(contexto, new OpcionesMpsi
            {
                CarpetaImportaciones = Path.Combine(Path.GetTempPath(), "mpsi-pruebas", Guid.NewGuid().ToString("N"))
            });
            var lote = await servicio.CrearAsync(
                new SolicitudImportacion(1, "Precios", 1, 1, 2, 3, 4, null, null, null, false, "corr-fallo"),
                Libro("A-1", "Cemento gris", "kg", 1000),
                "precios.xlsx",
                1,
                CancellationToken.None);
            Assert.Equal(EstadoMpsi.Ok, lote.Estado);
            Assert.Equal(EstadoMpsi.Ok, (await servicio.ProcesarAsync(lote.Valor!.Id, 1, CancellationToken.None)).Estado);
            return new EscenarioQueFalla(conexion, contexto, servicio);
        }

        public async ValueTask DisposeAsync()
        {
            await Contexto.DisposeAsync();
            await _conexion.DisposeAsync();
        }
    }

    private sealed class ContextoFalloGuardado : ArquitectosDbContext
    {
        private int _numero;

        public int FallarEn { get; set; } = -1;

        public ContextoFalloGuardado(DbContextOptions<ArquitectosDbContext> opciones)
            : base(opciones)
        {
        }

        public void Reiniciar() => _numero = 0;

        public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            var numero = _numero++;
            if (numero == FallarEn)
            {
                throw new DbUpdateException("No se pudo guardar el lote.", new InvalidOperationException("simulado"));
            }

            return base.SaveChangesAsync(cancellationToken);
        }
    }
}

[Collection("AnfitrionApi")]
public sealed class MpsiImportacionApiTests : IAsyncLifetime
{
    private const string Clave = "LoteMpsi2026";

    private readonly SqliteConnection _conexion = new("Data Source=mpsi-import;Mode=Memory;Cache=Shared");
    private WebApplicationFactory<Program> _fabrica = null!;
    private HttpClient _cliente = null!;
    private string _acceso = "";

    public async Task InitializeAsync()
    {
        await _conexion.OpenAsync();
        Environment.SetEnvironmentVariable("Jwt__Key", new string('k', 40));
        _fabrica = AuthMovilTests.Fabrica(_conexion, limiteLogin: null);
        using var alcance = _fabrica.Services.CreateScope();
        var contexto = alcance.ServiceProvider.GetRequiredService<ArquitectosDbContext>();
        await contexto.Database.EnsureCreatedAsync();
        var obra = new Arquitectos.Domain.Entidades.Construccion { Descripcion = "Obra MPSI" };
        contexto.Set<Arquitectos.Domain.Entidades.Construccion>().Add(obra);
        await contexto.SaveChangesAsync();
        var usuarios = alcance.ServiceProvider.GetRequiredService<IUsuarioServicio>();
        var creado = await usuarios.CrearAsync(new CrearUsuarioSolicitud
        {
            Usuario = "mpsi-admin",
            Nombre = "Admin MPSI",
            Password = Clave,
            TipoUsuarioId = SemillaInicial.TipoAdministradorId
        }, CancellationToken.None);
        if (creado.Valor is null)
        {
            throw new InvalidOperationException(creado.Mensaje ?? creado.Estado.ToString());
        }
        Assert.NotNull((await usuarios.CrearAsync(new CrearUsuarioSolicitud
        {
            Usuario = "mpsi-almacen",
            Nombre = "Almacen MPSI",
            Password = Clave,
            TipoUsuarioId = SemillaInicial.TipoAlmacenistaId,
            ConstruccionIds = [obra.Id]
        }, CancellationToken.None)).Valor);
        _cliente = _fabrica.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        _acceso = await Entrar("mpsi-admin");
    }

    [Fact]
    public void El_trabajador_no_arranca_en_las_pruebas()
    {
        Assert.DoesNotContain(_fabrica.Services.GetServices<IHostedService>(), servicio => servicio is TrabajadorImportacionMpsi);
    }

    [Fact]
    public async Task El_almacenista_recibe_403_y_el_archivo_repetido_409()
    {
        var accesoAlmacen = await Entrar("mpsi-almacen");
        var libro = LibroApi().ToArray();
        var prohibido = await Enviar(libro, accesoAlmacen);
        Assert.Equal(HttpStatusCode.Forbidden, prohibido.StatusCode);

        var creado = await Enviar(libro, _acceso);
        Assert.Equal(HttpStatusCode.Created, creado.StatusCode);
        var repetido = await Enviar(libro, _acceso);
        Assert.Equal(HttpStatusCode.Conflict, repetido.StatusCode);
        Assert.Contains("lote", await repetido.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
    }

    private async Task<string> Entrar(string usuario)
    {
        var peticion = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
        {
            Content = JsonContent.Create(new { usuario, password = Clave })
        };
        peticion.Headers.TryAddWithoutValidation("X-Requested-With", "arquitectos");
        using var ingreso = await _cliente.SendAsync(peticion);
        Assert.Equal(HttpStatusCode.OK, ingreso.StatusCode);
        var encabezado = ingreso.Headers.GetValues("Set-Cookie").Single(valor => valor.StartsWith("arquitectos.acceso=", StringComparison.Ordinal));
        return encabezado.Split(';', 2)[0]["arquitectos.acceso=".Length..];
    }

    private async Task<HttpResponseMessage> Enviar(byte[] libro, string acceso)
    {
        using var contenido = new MultipartFormDataContent();
        contenido.Add(new ByteArrayContent(libro), "archivo", "precios.xlsx");
        contenido.Add(new StringContent("1"), "proveedorId");
        contenido.Add(new StringContent("Precios"), "hoja");
        contenido.Add(new StringContent("1"), "filaEncabezado");
        contenido.Add(new StringContent("1"), "columnaCodigo");
        contenido.Add(new StringContent("2"), "columnaDescripcion");
        contenido.Add(new StringContent("3"), "columnaUnidad");
        contenido.Add(new StringContent("4"), "columnaPrecio");
        contenido.Add(new StringContent("false"), "forzar");
        var peticion = new HttpRequestMessage(HttpMethod.Post, "/api/mpsi/imports") { Content = contenido };
        peticion.Headers.TryAddWithoutValidation("X-Requested-With", "arquitectos");
        peticion.Headers.TryAddWithoutValidation("Cookie", "arquitectos.acceso=" + acceso);
        return await _cliente.SendAsync(peticion);
    }

    private static MemoryStream LibroApi()
    {
        using var libro = new XLWorkbook();
        var hoja = libro.AddWorksheet("Precios");
        hoja.Cell(1, 1).Value = "Código";
        hoja.Cell(1, 2).Value = "Descripción";
        hoja.Cell(1, 3).Value = "Unidad";
        hoja.Cell(1, 4).Value = "Precio";
        hoja.Cell(2, 1).Value = "API-1";
        hoja.Cell(2, 2).Value = "Tornillo";
        hoja.Cell(2, 3).Value = "und";
        hoja.Cell(2, 4).Value = 100m;
        var memoria = new MemoryStream();
        libro.SaveAs(memoria);
        memoria.Position = 0;
        return memoria;
    }

    public Task DisposeAsync()
    {
        _cliente.Dispose();
        _fabrica.Dispose();
        _conexion.Dispose();
        return Task.CompletedTask;
    }
}
