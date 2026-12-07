using Arquitectos.Application.Dashboard;
using Arquitectos.Domain.Entidades;
using Arquitectos.Infrastructure.Dashboard;
using Arquitectos.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace Arquitectos.Tests;

public sealed class DashboardServicioTests : IDisposable
{
    private readonly SqliteConnection _conexion;
    private readonly ArquitectosDbContext _context;
    private readonly DashboardServicio _servicio;

    public DashboardServicioTests()
    {
        _conexion = new SqliteConnection("Data Source=:memory:");
        _conexion.Open();
        var opciones = new DbContextOptionsBuilder<ArquitectosDbContext>()
            .UseSqlite(_conexion)
            .Options;
        _context = new ArquitectosDbContext(opciones);
        _context.Database.EnsureCreated();
        _servicio = new DashboardServicio(
            _context,
            Options.Create(new OpcionesDashboard()),
            new MemoryCache(new MemoryCacheOptions { SizeLimit = 200 }));
    }

    [Fact]
    public async Task A1_A2_y_A6_siguen_usando_la_misma_referencia()
    {
        var catalogos = await SembrarAsync();
        var insumo = new Insumo { Descripcion = "Bloque", Tipo = TipoInsumo.Material };
        var proveedor = new Proveedor { Nombre = "Lista" };
        _context.AddRange(insumo, proveedor);
        await _context.SaveChangesAsync();
        _context.ProveedorMateriales.Add(new ProveedorMaterial { ProveedorId = proveedor.Id, InsumoId = insumo.Id, Precio = 50m });
        var presupuesto = new Presupuesto
        {
            ConstruccionId = catalogos.ConstruccionId,
            Nombre = "Base",
            Estado = EstadoPresupuesto.Aprobado,
            Fecha = new DateOnly(2026, 1, 1),
            Capitulos =
            [
                new PresupuestoCapitulo
                {
                    Numero = 1,
                    Nombre = "Uno",
                    Orden = 1,
                    Items =
                    [
                        new PresupuestoItem
                        {
                            Codigo = "01",
                            Descripcion = "Muro",
                            Unidad = "m2",
                            ConceptoId = catalogos.ConceptoId,
                            UnidadMedidaId = catalogos.UnidadId,
                            Cantidad = 10,
                            ValorMaterialUnitario = 100,
                            ValorManoObraUnitario = 0,
                            Orden = 1
                        }
                    ]
                }
            ]
        };
        _context.Presupuestos.Add(presupuesto);
        await _context.SaveChangesAsync();
        var itemId = presupuesto.Capitulos.Single().Items.Single().Id;
        await AgregarActaAsync(catalogos, new DateOnly(2025, 11, 1), new DateOnly(2025, 11, 10), 100m, 1, insumoId: insumo.Id);
        await AgregarActaAsync(catalogos, new DateOnly(2025, 12, 1), new DateOnly(2025, 12, 10), 100m, 1, insumoId: insumo.Id);
        await AgregarActaAsync(catalogos, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 10), 100m, 1, insumoId: insumo.Id);
        await AgregarActaAsync(catalogos, new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 20), 200m, 2, insumoId: insumo.Id, presupuestoItemId: itemId);

        var tablero = await _servicio.ObtenerAsync(FiltroMarzo(), CancellationToken.None);
        Assert.Contains(tablero.AlertasTop, alerta => alerta.Tipo == "A1");
        Assert.Contains(tablero.AlertasTop, alerta => alerta.Tipo == "A2");
        Assert.Contains(tablero.AlertasTop, alerta => alerta.Tipo == "A6");
    }

    [Fact]
    public async Task A1_IgnoraPendientesYRechazadas()
    {
        var catalogos = await SembrarAsync();
        await AgregarActaAsync(catalogos, new DateOnly(2025, 11, 1), new DateOnly(2025, 11, 10), 100m, 1);
        await AgregarActaAsync(catalogos, new DateOnly(2025, 12, 1), new DateOnly(2025, 12, 10), 100m, 1);
        await AgregarActaAsync(catalogos, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 10), 10m, 1, pendiente: true);
        await AgregarActaAsync(catalogos, new DateOnly(2026, 1, 11), new DateOnly(2026, 1, 20), 10m, 1, aprobado: false);
        await AgregarActaAsync(catalogos, new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 20), 200m, 1);

        var alertas = await _servicio.AlertasAsync(FiltroMarzo(), "A1", null, 1, CancellationToken.None);

        Assert.Equal(0, alertas.Total);
    }

    [Fact]
    public async Task El_periodo_anterior_tiene_la_misma_duracion_y_la_variacion_es_nula_si_no_hay_base()
    {
        var catalogos = await SembrarAsync();
        await AgregarActaAsync(catalogos, new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 20), 200m, 2);

        var tablero = await _servicio.ObtenerAsync(FiltroMarzo(), CancellationToken.None);
        var valor = tablero.Kpis.Single(kpi => kpi.Codigo == "K1");

        Assert.Equal(new DateOnly(2026, 1, 29), tablero.DesdeAnterior);
        Assert.Equal(new DateOnly(2026, 2, 28), tablero.HastaAnterior);
        Assert.Equal(400m, valor.Valor);
        Assert.Equal(0m, valor.ValorAnterior);
        Assert.Null(valor.VariacionPct);
    }

    [Fact]
    public async Task LineaPendiente_NoSumaEnCosto()
    {
        var catalogos = await SembrarAsync();
        await AgregarActaAsync(catalogos, new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 20), 200m, 2, aprobada: false);

        var tablero = await _servicio.ObtenerAsync(FiltroMarzo(), CancellationToken.None);

        Assert.Equal(0m, tablero.Kpis.Single(kpi => kpi.Codigo == "K1").Valor);
    }

    [Fact]
    public async Task LineaPendiente_SumaEnPorRevisar()
    {
        var catalogos = await SembrarAsync();
        await AgregarActaAsync(catalogos, new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 20), 200m, 2, aprobada: false);

        var tablero = await _servicio.ObtenerAsync(FiltroMarzo(), CancellationToken.None);
        var kpi = tablero.Kpis.Single(item => item.Codigo == "K11");

        Assert.Equal("Por revisar", kpi.Titulo);
        Assert.Equal(400m, kpi.Valor);
        Assert.Equal(1m, kpi.Complemento);
    }

    [Fact]
    public async Task ActasRevisadasSinCerrar_AparecenEnElTablero()
    {
        var catalogos = await SembrarAsync();
        await AgregarActaAsync(catalogos, new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 20), 100m, 1);
        var revisada = new Acta
        {
            FechaInicial = new DateOnly(2025, 1, 1),
            FechaFinal = new DateOnly(2025, 1, 10),
            Etapa = EtapaActa.Revisada,
            ArquitectoId = catalogos.ArquitectoId,
            RevisorId = catalogos.RevisorId,
            ContratistaId = catalogos.ContratistaId,
            FechaRegistro = new DateTime(2025, 1, 10, 15, 0, 0, DateTimeKind.Utc),
            UsuarioRegistroId = SemillaInicial.UsuarioAdminId
        };
        _context.Actas.Add(revisada);
        await _context.SaveChangesAsync();

        var tablero = await _servicio.ObtenerAsync(FiltroMarzo(), CancellationToken.None);
        var kpi = tablero.Kpis.Single(item => item.Codigo == "K12");

        Assert.Equal("Actas revisadas sin cerrar", kpi.Titulo);
        Assert.Equal(1m, kpi.Valor);
    }

    [Fact]
    public async Task Los_filtros_recorren_el_tablero_y_el_top_no_supera_el_valor_ejecutado()
    {
        var catalogos = await SembrarAsync();
        await AgregarActaAsync(catalogos, new DateOnly(2026, 5, 1), new DateOnly(2026, 5, 10), 100m, 1);
        await AgregarActaAsync(
            catalogos,
            new DateOnly(2026, 5, 1),
            new DateOnly(2026, 5, 12),
            400m,
            1,
            catalogos.OtraConstruccionId,
            catalogos.OtroContratistaId,
            catalogos.OtroArquitectoId,
            revisorId: catalogos.OtroRevisorId);

        var filtro = new FiltroDashboard
        {
            Desde = new DateOnly(2026, 5, 1),
            Hasta = new DateOnly(2026, 5, 31),
            ConstruccionId = catalogos.ConstruccionId,
            ContratistaId = catalogos.ContratistaId,
            ArquitectoId = catalogos.ArquitectoId,
            RevisorId = catalogos.RevisorId
        };
        var tablero = await _servicio.ObtenerAsync(filtro, CancellationToken.None);
        var valor = tablero.Kpis.Single(kpi => kpi.Codigo == "K1");

        Assert.Equal(100m, valor.Valor);
        Assert.Equal(1, tablero.Kpis.Single(kpi => kpi.Codigo == "K2").Valor);
        var top = Assert.Single(tablero.TopConstrucciones);
        Assert.Equal(catalogos.ConstruccionId, top.Id);
        Assert.Equal(catalogos.ContratistaId, Assert.Single(tablero.Contratistas).Id);
        Assert.Equal(catalogos.ArquitectoId, Assert.Single(tablero.Arquitectos).Id);
        Assert.Equal(catalogos.RevisorId, Assert.Single(tablero.Revisores).Id);
        Assert.True(tablero.TopConstrucciones.Sum(fila => fila.Valor) <= valor.Valor);
    }

    [Fact]
    public async Task El_filtro_de_estado_separa_actas_abiertas_y_cerradas()
    {
        var catalogos = await SembrarAsync();
        await AgregarActaAsync(catalogos, new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 10), 100m, 1);
        await AgregarActaAsync(catalogos, new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 12), 40m, 5, cerrada: true);

        var rango = new FiltroDashboard
        {
            Desde = new DateOnly(2026, 6, 1),
            Hasta = new DateOnly(2026, 6, 30)
        };
        var todas = await _servicio.ObtenerAsync(rango, CancellationToken.None);
        var abiertas = await _servicio.ObtenerAsync(rango with { Cerrada = false }, CancellationToken.None);
        var cerradas = await _servicio.ObtenerAsync(rango with { Cerrada = true }, CancellationToken.None);

        Assert.Equal(300m, todas.Kpis.Single(kpi => kpi.Codigo == "K1").Valor);
        Assert.Equal(2, todas.Kpis.Single(kpi => kpi.Codigo == "K2").Valor);
        Assert.Equal(100m, abiertas.Kpis.Single(kpi => kpi.Codigo == "K1").Valor);
        Assert.Equal(1, abiertas.Kpis.Single(kpi => kpi.Codigo == "K2").Valor);
        Assert.Equal(200m, cerradas.Kpis.Single(kpi => kpi.Codigo == "K1").Valor);
        Assert.Equal(1, cerradas.Kpis.Single(kpi => kpi.Codigo == "K2").Valor);
    }

    [Fact]
    public async Task A10_RespetaFiltroDeObraYFechas()
    {
        var catalogos = await SembrarAsync();
        var cemento = new Insumo { Descripcion = "Cemento", Tipo = TipoInsumo.Material, FechaPrecio = DateTime.UtcNow };
        var proveedor = new Proveedor { Nombre = "Ferretería" };
        var tipoId = await _context.Set<TipoUsuario>().Select(tipo => tipo.Id).FirstAsync();
        var usuario = new Usuario
        {
            NombreUsuario = "admin-tablero",
            Nombre = "Admin",
            PasswordHash = "x",
            TipoUsuarioId = tipoId
        };
        _context.AddRange(cemento, proveedor, usuario);
        await _context.SaveChangesAsync();
        await AgregarActaAsync(catalogos, new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 20), 100m, 2, insumoId: cemento.Id);
        await AgregarActaAsync(catalogos, new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 20), 50m, 1, catalogos.OtraConstruccionId, insumoId: cemento.Id);
        await AgregarActaAsync(catalogos, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 20), 500m, 1, insumoId: cemento.Id);
        await RecepcionAsync(catalogos.ConstruccionId, cemento.Id, proveedor.Id, usuario.Id, 4, 20, new DateOnly(2026, 3, 10));
        await RecepcionAsync(catalogos.OtraConstruccionId, cemento.Id, proveedor.Id, usuario.Id, 1, 30, new DateOnly(2026, 3, 10));
        await RecepcionAsync(catalogos.ConstruccionId, cemento.Id, proveedor.Id, usuario.Id, 9, 100, new DateOnly(2026, 1, 15));

        var marzoObra = await _servicio.AlertasAsync(FiltroMarzo() with { ConstruccionId = catalogos.ConstruccionId }, "A10", null, 1, CancellationToken.None);
        var marzoOtra = await _servicio.AlertasAsync(FiltroMarzo() with { ConstruccionId = catalogos.OtraConstruccionId }, "A10", null, 1, CancellationToken.None);
        var enero = await _servicio.AlertasAsync(new FiltroDashboard { Desde = new DateOnly(2026, 1, 1), Hasta = new DateOnly(2026, 1, 31) }, "A10", null, 1, CancellationToken.None);

        var deLaObra = Assert.Single(marzoObra.Alertas);
        Assert.Equal(80m, deLaObra.Impacto);
        Assert.Contains("Cemento", deLaObra.Detalle);
        Assert.Equal(30m, Assert.Single(marzoOtra.Alertas).Impacto);
        var deEnero = Assert.Single(enero.Alertas);
        Assert.Equal(catalogos.ConstruccionId, deEnero.ConstruccionId);
        Assert.Equal(500m, deEnero.Impacto);
    }

    private async Task RecepcionAsync(int obraId, int insumoId, int proveedorId, int usuarioId, decimal cantidad, decimal precio, DateOnly fecha)
    {
        _context.OrdenesCompra.Add(new OrdenCompra
        {
            Numero = await _context.OrdenesCompra.CountAsync() + 1,
            ProveedorId = proveedorId,
            ConstruccionId = obraId,
            Fecha = fecha,
            Estado = EstadoOrdenCompra.Recibida,
            FechaRegistro = DateTime.UtcNow,
            Detalles =
            [
                new OrdenCompraDetalle
                {
                    ConstruccionId = obraId,
                    InsumoId = insumoId,
                    Cantidad = 1,
                    PrecioPactado = precio,
                    Descripcion = "Cemento",
                    Subtotal = precio
                }
            ],
            Recepciones =
            [
                new Recepcion
                {
                    TipoSoporte = TipoSoporteRecepcion.Remision,
                    NumeroSoporte = "R-" + obraId + fecha.DayNumber,
                    FechaSoporte = fecha,
                    UsuarioId = usuarioId,
                    FechaRegistro = DateTime.UtcNow,
                    Detalles = [new RecepcionDetalle { InsumoId = insumoId, CantidadConforme = cantidad }]
                }
            ]
        });
        await _context.SaveChangesAsync();
        var detalle = await _context.Set<OrdenCompraDetalle>().OrderByDescending(fila => fila.Id).FirstAsync();
        var recepcion = await _context.Set<RecepcionDetalle>().OrderByDescending(fila => fila.Id).FirstAsync();
        recepcion.OrdenCompraDetalleId = detalle.Id;
        await _context.SaveChangesAsync();
    }

    [Fact]
    public async Task Compras_A11_respeta_filtro_de_obra_y_ObrasPermitidas()
    {
        var catalogos = await SembrarAsync();
        var proveedor = new Proveedor { Nombre = "Prov" };
        _context.Add(proveedor);
        await _context.SaveChangesAsync();
        var hoy = new DateOnly(2026, 6, 15);
        _servicio.InstanteUtc = DateTime.SpecifyKind(hoy.ToDateTime(new TimeOnly(12, 0)), DateTimeKind.Utc);
        await OrdenEmitidaAsync(catalogos.ConstruccionId, proveedor.Id, 1, hoy.AddDays(-20), subtotal: 100m);
        await OrdenEmitidaAsync(catalogos.OtraConstruccionId, proveedor.Id, 2, hoy.AddDays(-20), subtotal: 200m);

        var filtro = new FiltroDashboard { Desde = hoy.AddMonths(-1), Hasta = hoy, ConstruccionId = catalogos.ConstruccionId };
        var obra = await _servicio.AlertasAsync(filtro, "A11", null, 1, CancellationToken.None);
        var alerta = Assert.Single(obra.Alertas);
        Assert.Equal(100m, alerta.Impacto);
        Assert.Equal(1, alerta.OrdenCompraId);

        _servicio.ObrasPermitidasPrueba = [catalogos.ConstruccionId];
        var restringido = await _servicio.AlertasAsync(filtro with { ConstruccionId = null }, "A11", null, 1, CancellationToken.None);
        Assert.Single(restringido.Alertas);
        Assert.Equal(catalogos.ConstruccionId, restringido.Alertas[0].ConstruccionId);
    }

    [Fact]
    public async Task Compras_A12_agrupa_pendientes_por_oc()
    {
        var catalogos = await SembrarAsync();
        var proveedor = new Proveedor { Nombre = "Prov" };
        var cemento = new Insumo { Descripcion = "Cemento", Tipo = TipoInsumo.Material };
        var arena = new Insumo { Descripcion = "Arena", Tipo = TipoInsumo.Material };
        _context.AddRange(proveedor, cemento, arena);
        await _context.SaveChangesAsync();
        var hoy = new DateOnly(2026, 6, 15);
        _servicio.InstanteUtc = DateTime.SpecifyKind(hoy.ToDateTime(new TimeOnly(12, 0)), DateTimeKind.Utc);
        var recepcionAntigua = hoy.AddDays(-45);
        await OrdenConRecepcionesSinFacturarAsync(
            catalogos.ConstruccionId,
            proveedor.Id,
            SemillaInicial.UsuarioAdminId,
            recepcionAntigua,
            (cemento.Id, 2m, 100m),
            (arena.Id, 1m, 80m));

        var alertas = await _servicio.AlertasAsync(
            new FiltroDashboard { Desde = hoy.AddMonths(-3), Hasta = hoy },
            "A12",
            null,
            1,
            CancellationToken.None);

        var alerta = Assert.Single(alertas.Alertas);
        Assert.Equal("A12", alerta.Tipo);
        Assert.Contains("2 líneas pendientes", alerta.Detalle);
        Assert.Equal(280m, alerta.Impacto);
        Assert.NotNull(alerta.OrdenCompraId);
    }

    [Fact]
    public async Task Compras_A15_no_cierra_por_modificada_en_sin_recepcion_posterior()
    {
        var catalogos = await SembrarAsync();
        var proveedor = new Proveedor { Nombre = "Prov" };
        var insumo = new Insumo { Descripcion = "Varilla", Tipo = TipoInsumo.Material };
        _context.AddRange(proveedor, insumo);
        await _context.SaveChangesAsync();
        var hoy = new DateOnly(2026, 6, 15);
        _servicio.InstanteUtc = DateTime.SpecifyKind(hoy.ToDateTime(new TimeOnly(12, 0)), DateTimeKind.Utc);
        var rechazo = hoy.AddDays(-20);
        var orden = await OrdenConRechazoSinReposicionAsync(
            catalogos.ConstruccionId,
            proveedor.Id,
            SemillaInicial.UsuarioAdminId,
            insumo.Id,
            rechazo,
            cantidadRechazada: 3m,
            precio: 100m);
        orden.ModificadaEn = DateTime.UtcNow;
        await _context.SaveChangesAsync();

        var alertas = await _servicio.AlertasAsync(
            new FiltroDashboard { Desde = hoy.AddMonths(-2), Hasta = hoy },
            "A15",
            null,
            1,
            CancellationToken.None);

        var alerta = Assert.Single(alertas.Alertas);
        Assert.Equal(orden.Id, alerta.OrdenCompraId);
        Assert.Equal(300m, alerta.Impacto);
    }

    [Fact]
    public async Task Compras_A13_no_lista_rechazada_con_soporte_cerrado()
    {
        var catalogos = await SembrarAsync();
        var proveedor = new Proveedor { Nombre = "Prov" };
        var insumo = new Insumo { Descripcion = "Cemento", Tipo = TipoInsumo.Material };
        _context.AddRange(proveedor, insumo);
        await _context.SaveChangesAsync();
        var hoy = new DateOnly(2026, 6, 15);
        _servicio.InstanteUtc = DateTime.SpecifyKind(hoy.ToDateTime(new TimeOnly(12, 0)), DateTimeKind.Utc);
        var pendiente = FacturaAlerta(catalogos.ConstruccionId, insumo.Id, proveedor.Id, SoporteRechazo.Pendiente, hoy.AddDays(-10));
        var cerrada = FacturaAlerta(catalogos.ConstruccionId, insumo.Id, proveedor.Id, SoporteRechazo.NotaCreditoTotal, hoy.AddDays(-10));
        _context.AddRange(pendiente, cerrada);
        await _context.SaveChangesAsync();

        var alertas = await _servicio.AlertasAsync(
            new FiltroDashboard { Desde = hoy.AddMonths(-1), Hasta = hoy },
            "A13",
            null,
            1,
            CancellationToken.None);

        var alerta = Assert.Single(alertas.Alertas);
        Assert.Equal(pendiente.Id, alerta.FacturaId);
    }

    [Fact]
    public async Task MaxAlertas_incluye_compras_y_ordena_por_severidad()
    {
        var catalogos = await SembrarAsync();
        var proveedor = new Proveedor { Nombre = "Prov" };
        _context.Add(proveedor);
        await _context.SaveChangesAsync();
        var hoy = new DateOnly(2026, 6, 15);
        var servicio = new DashboardServicio(
            _context,
            Options.Create(new OpcionesDashboard { MaxAlertas = 2 }),
            new MemoryCache(new MemoryCacheOptions { SizeLimit = 200 }))
        {
            InstanteUtc = DateTime.SpecifyKind(hoy.ToDateTime(new TimeOnly(12, 0)), DateTimeKind.Utc)
        };
        var insumo = new Insumo { Descripcion = "Varilla", Tipo = TipoInsumo.Material };
        _context.Add(insumo);
        await _context.SaveChangesAsync();
        await OrdenEmitidaAsync(catalogos.ConstruccionId, proveedor.Id, 1, hoy.AddDays(-30), subtotal: 10m);
        var facturaAlta = FacturaAlerta(
            catalogos.ConstruccionId,
            insumo.Id,
            proveedor.Id,
            fechaRegistro: hoy.AddDays(-10),
            estado: EstadoConciliacionFactura.ConDiferencias);
        _context.Add(facturaAlta);
        await _context.SaveChangesAsync();

        var tablero = await servicio.ObtenerAsync(new FiltroDashboard { Desde = hoy.AddMonths(-1), Hasta = hoy }, CancellationToken.None);

        Assert.Equal(2, tablero.AlertasTop.Count);
        Assert.Equal("Alta", tablero.AlertasTop[0].Severidad);
    }

    [Fact]
    public void Rechaza_un_rango_invertido()
    {
        var validador = new FiltroDashboardValidador();
        var resultado = validador.Validate(new FiltroDashboard
        {
            Desde = new DateOnly(2026, 6, 10),
            Hasta = new DateOnly(2026, 6, 1)
        });

        Assert.False(resultado.IsValid);
        Assert.Contains(resultado.Errors, error => error.ErrorMessage == FiltroDashboardValidador.MensajeFechas);
    }

    public void Dispose()
    {
        _context.Dispose();
        _conexion.Dispose();
    }

    private async Task<CatalogosDashboard> SembrarAsync()
    {
        var arquitecto = new Arquitecto { Nombre = "Arq uno" };
        var otroArquitecto = new Arquitecto { Nombre = "Arq dos" };
        var revisor = new Revisor { Nombre = "Revisor uno" };
        var otroRevisor = new Revisor { Nombre = "Revisor dos" };
        var contratista = new Contratista { Nombre = "Contra uno" };
        var otroContratista = new Contratista { Nombre = "Contra dos" };
        var obra = new Construccion { Descripcion = "Obra uno", Propietario = "Dueño" };
        var otraObra = new Construccion { Descripcion = "Obra dos", Propietario = "Dueño" };
        var concepto = new Concepto { Descripcion = "Concepto uno", Unidad = "m2" };
        var unidad = new UnidadMedida { Nombre = "m2", Descripcion = "Metro" };
        _context.AddRange(arquitecto, otroArquitecto, revisor, otroRevisor, contratista, otroContratista, obra, otraObra, concepto, unidad);
        await _context.SaveChangesAsync();
        return new CatalogosDashboard(
            arquitecto.Id,
            otroArquitecto.Id,
            revisor.Id,
            otroRevisor.Id,
            contratista.Id,
            otroContratista.Id,
            obra.Id,
            otraObra.Id,
            concepto.Id,
            unidad.Id);
    }

    private async Task AgregarActaAsync(
        CatalogosDashboard catalogos,
        DateOnly inicio,
        DateOnly fin,
        decimal precio,
        decimal cantidad,
        int? construccionId = null,
        int? contratistaId = null,
        int? arquitectoId = null,
        int? revisorId = null,
        bool cerrada = false,
        bool aprobada = true,
        int? insumoId = null,
        int? presupuestoItemId = null,
        bool? aprobado = null,
        bool pendiente = false)
    {
        _context.Actas.Add(new Acta
        {
            FechaInicial = inicio,
            FechaFinal = fin,
            Etapa = cerrada ? EtapaActa.Cerrada : EtapaActa.Borrador,
            ArquitectoId = arquitectoId ?? catalogos.ArquitectoId,
            RevisorId = revisorId ?? catalogos.RevisorId,
            ContratistaId = contratistaId ?? catalogos.ContratistaId,
            Observacion = "Prueba",
            FechaRegistro = DateTime.SpecifyKind(fin.ToDateTime(new TimeOnly(15, 0)), DateTimeKind.Utc),
            UsuarioRegistroId = SemillaInicial.UsuarioAdminId,
            Detalles =
            [
                new ActaDetalle
                {
                    ConstruccionId = construccionId ?? catalogos.ConstruccionId,
                    ConceptoId = catalogos.ConceptoId,
                    UnidadMedidaId = catalogos.UnidadId,
                    Cantidad = cantidad,
                    Precio = precio,
                    InsumoId = insumoId,
                    PresupuestoItemId = presupuestoItemId,
                    Descripcion = "Línea",
                    Aprobado = pendiente ? null : aprobado ?? (aprobada ? true : null),
                    TipoUsuarioId = SemillaInicial.TipoArquitectoId
                }
            ]
        });
        await _context.SaveChangesAsync();
    }

    private async Task OrdenConRecepcionesSinFacturarAsync(
        int obraId,
        int proveedorId,
        int usuarioId,
        DateOnly fechaSoporte,
        params (int InsumoId, decimal Cantidad, decimal Precio)[] lineas)
    {
        var numero = await _context.OrdenesCompra.CountAsync() + 1;
        var orden = new OrdenCompra
        {
            Numero = numero,
            ProveedorId = proveedorId,
            ConstruccionId = obraId,
            Fecha = fechaSoporte,
            Estado = EstadoOrdenCompra.Recibida,
            FechaRegistro = DateTime.UtcNow,
            Detalles = lineas
                .Select((linea, indice) => new OrdenCompraDetalle
                {
                    ConstruccionId = obraId,
                    InsumoId = linea.InsumoId,
                    Cantidad = linea.Cantidad,
                    PrecioPactado = linea.Precio,
                    Descripcion = "Línea " + indice,
                    Subtotal = linea.Cantidad * linea.Precio
                })
                .ToList(),
            Recepciones =
            [
                new Recepcion
                {
                    TipoSoporte = TipoSoporteRecepcion.Remision,
                    NumeroSoporte = "R-A12-" + numero,
                    FechaSoporte = fechaSoporte,
                    UsuarioId = usuarioId,
                    FechaRegistro = DateTime.UtcNow,
                    Detalles = lineas
                        .Select(linea => new RecepcionDetalle
                        {
                            InsumoId = linea.InsumoId,
                            CantidadConforme = linea.Cantidad
                        })
                        .ToList()
                }
            ]
        };
        _context.OrdenesCompra.Add(orden);
        await _context.SaveChangesAsync();
        var detalles = orden.Detalles.ToList();
        var recepcionDetalles = orden.Recepciones.Single().Detalles.ToList();
        for (var indice = 0; indice < detalles.Count; indice++)
        {
            recepcionDetalles[indice].OrdenCompraDetalleId = detalles[indice].Id;
        }

        await _context.SaveChangesAsync();
    }

    private async Task<OrdenCompra> OrdenConRechazoSinReposicionAsync(
        int obraId,
        int proveedorId,
        int usuarioId,
        int insumoId,
        DateOnly fechaSoporte,
        decimal cantidadRechazada,
        decimal precio)
    {
        var numero = await _context.OrdenesCompra.CountAsync() + 1;
        var orden = new OrdenCompra
        {
            Numero = numero,
            ProveedorId = proveedorId,
            ConstruccionId = obraId,
            Fecha = fechaSoporte,
            Estado = EstadoOrdenCompra.Recibida,
            FechaRegistro = DateTime.UtcNow,
            Detalles =
            [
                new OrdenCompraDetalle
                {
                    ConstruccionId = obraId,
                    InsumoId = insumoId,
                    Cantidad = 10,
                    PrecioPactado = precio,
                    Descripcion = "Varilla",
                    Subtotal = 10 * precio
                }
            ],
            Recepciones =
            [
                new Recepcion
                {
                    TipoSoporte = TipoSoporteRecepcion.Remision,
                    NumeroSoporte = "R-A15-" + numero,
                    FechaSoporte = fechaSoporte,
                    UsuarioId = usuarioId,
                    FechaRegistro = DateTime.SpecifyKind(fechaSoporte.ToDateTime(new TimeOnly(10, 0)), DateTimeKind.Utc),
                    Detalles =
                    [
                        new RecepcionDetalle
                        {
                            InsumoId = insumoId,
                            CantidadConforme = 0,
                            CantidadRechazada = cantidadRechazada
                        }
                    ]
                }
            ]
        };
        _context.OrdenesCompra.Add(orden);
        await _context.SaveChangesAsync();
        var detalle = orden.Detalles.Single();
        orden.Recepciones.Single().Detalles.Single().OrdenCompraDetalleId = detalle.Id;
        await _context.SaveChangesAsync();
        return orden;
    }

    private async Task OrdenEmitidaAsync(int obraId, int proveedorId, int numero, DateOnly fechaEntrega, decimal subtotal)
    {
        _context.OrdenesCompra.Add(new OrdenCompra
        {
            Numero = numero,
            ProveedorId = proveedorId,
            ConstruccionId = obraId,
            Fecha = fechaEntrega,
            FechaEntrega = fechaEntrega,
            Estado = EstadoOrdenCompra.Emitida,
            EmitidaEn = DateTime.UtcNow,
            FechaRegistro = DateTime.UtcNow,
            Detalles =
            [
                new OrdenCompraDetalle
                {
                    ConstruccionId = obraId,
                    InsumoId = await InsumoIdAsync(),
                    Cantidad = 1,
                    PrecioPactado = subtotal,
                    Descripcion = "Material",
                    Subtotal = subtotal
                }
            ]
        });
        await _context.SaveChangesAsync();
    }

    private async Task<int> InsumoIdAsync()
    {
        var existente = await _context.Set<Insumo>().Select(item => item.Id).FirstOrDefaultAsync();
        if (existente != 0)
        {
            return existente;
        }

        var insumo = new Insumo { Descripcion = "Genérico", Tipo = TipoInsumo.Material };
        _context.Add(insumo);
        await _context.SaveChangesAsync();
        return insumo.Id;
    }

    private static Factura FacturaAlerta(
        int obraId,
        int insumoId,
        int proveedorId,
        SoporteRechazo? soporte = null,
        DateOnly? fechaRegistro = null,
        EstadoConciliacionFactura estado = EstadoConciliacionFactura.Rechazada)
    {
        var fecha = fechaRegistro ?? new DateOnly(2026, 6, 1);
        var registro = DateTime.SpecifyKind(fecha.ToDateTime(new TimeOnly(8, 0)), DateTimeKind.Utc);
        return new Factura
        {
            Numero = "F-" + Guid.NewGuid().ToString("N")[..6],
            Fecha = fecha,
            ProveedorId = proveedorId,
            Subtotal = 100m,
            Iva = 0,
            Total = 100m,
            Estado = estado,
            SoporteRechazo = soporte,
            FechaRegistro = registro,
            AprobadaEn = estado == EstadoConciliacionFactura.Rechazada ? registro.AddDays(1) : null,
            Detalles =
            [
                new FacturaDetalle
                {
                    ConstruccionId = obraId,
                    InsumoId = insumoId,
                    Cantidad = 1,
                    Precio = 100m,
                    Descripcion = "Línea",
                    Subtotal = 100m
                }
            ]
        };
    }

    private static FiltroDashboard FiltroMarzo() => new()
    {
        Desde = new DateOnly(2026, 3, 1),
        Hasta = new DateOnly(2026, 3, 31)
    };

    private sealed record CatalogosDashboard(
        int ArquitectoId,
        int OtroArquitectoId,
        int RevisorId,
        int OtroRevisorId,
        int ContratistaId,
        int OtroContratistaId,
        int ConstruccionId,
        int OtraConstruccionId,
        int ConceptoId,
        int UnidadId);
}
