using Arquitectos.Application.Dashboard;
using Arquitectos.Application.Presupuestos;
using Arquitectos.Domain.Entidades;
using Arquitectos.Infrastructure.Persistence;
using Arquitectos.Infrastructure.Presupuestos;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Arquitectos.Tests;

public class SeguimientoPresupuestoTests
{
    [Fact]
    public void La_proyeccion_ajusta_el_saldo_con_el_precio_de_las_actas()
    {
        var seguimiento = CalculadoraPresupuesto.Seguimiento(10, 100, 4, 480);

        Assert.Equal(0.4m, seguimiento.AvanceFisico);
        Assert.Equal(1000m, seguimiento.ValorPresupuestado);
        Assert.Equal(0.48m, seguimiento.AvanceFinanciero);
        Assert.Equal(520m, seguimiento.Saldo);
        Assert.Equal(120m, seguimiento.PrecioActas);
        Assert.Equal(480m + 6 * 120m, seguimiento.ProyeccionCierre);
    }

    [Fact]
    public void Sin_ejecucion_la_proyeccion_es_el_presupuesto()
    {
        var seguimiento = CalculadoraPresupuesto.Seguimiento(5, 20, 0, 0);

        Assert.Equal(100m, seguimiento.ProyeccionCierre);
        Assert.Equal(100m, seguimiento.Saldo);
    }

    [Fact]
    public void Los_indirectos_y_el_valor_por_metro_cuadrado_siguen_al_excel()
    {
        var sinAiu = CalculadoraPresupuesto.Resumir(1000, 700, 300, 0.05m, 0.07m, 0, 0, 0, 10);
        var conAiu = CalculadoraPresupuesto.Resumir(1000, 700, 300, 0.05m, 0.07m, 0.10m, 0.05m, 0.19m, 10);

        Assert.Equal(1120m, sinAiu.Total);
        Assert.Equal(112m, sinAiu.ValorPorM2);
        Assert.Equal(1120m + 100m + 50m + 9.5m, conAiu.Total);
    }

    [Fact]
    public void Las_mediciones_definen_la_cantidad()
    {
        var parcial = CalculadoraApu.ParcialMedicion(2, 3, null, 4);

        Assert.Equal(24m, parcial);
    }

    [Fact]
    public void Las_alertas_de_presupuesto_marcan_precio_cantidad_y_pagos_sueltos()
    {
        var sobrePrecio = ReglasAlertas.PrecioSobrePresupuesto(
            [new LineaContraPresupuesto(8, 1, "Obra", "1.01", 130, 100, 2, 10, 2)],
            0.10m);
        var dentro = ReglasAlertas.PrecioSobrePresupuesto(
            [new LineaContraPresupuesto(8, 1, "Obra", "1.01", 105, 100, 2, 10, 2)],
            0.10m);
        var alta = ReglasAlertas.SobreEjecucion(
            [new LineaContraPresupuesto(null, 1, "Obra", "1.02", 0, 50, 13, 10, 13)]);
        var suelto = ReglasAlertas.EjecutadoNoPresupuestado(
            [new LineaContraPresupuesto(9, 1, "Obra", "Gas", 1000, 0, 1, 0, 1)]);

        Assert.Equal(60m, Assert.Single(sobrePrecio).Impacto);
        Assert.Empty(dentro);
        Assert.Equal("Alta", Assert.Single(alta).Severidad);
        Assert.Equal("A8", Assert.Single(suelto).Tipo);
    }

    [Fact]
    public async Task LineaPendiente_NoCuentaComoEjecutado()
    {
        await using var conexion = new SqliteConnection("Data Source=:memory:");
        await conexion.OpenAsync();
        var opciones = new DbContextOptionsBuilder<ArquitectosDbContext>().UseSqlite(conexion).Options;
        await using var contexto = new ArquitectosDbContext(opciones);
        contexto.Database.EnsureCreated();
        var obra = new Construccion { Descripcion = "Obra", Propietario = "Dueño" };
        var concepto = new Concepto { Descripcion = "Muro", Unidad = "m2" };
        var unidad = new UnidadMedida { Nombre = "m2", Descripcion = "Metro" };
        contexto.AddRange(obra, concepto, unidad);
        await contexto.SaveChangesAsync();
        var presupuesto = new Presupuesto
        {
            ConstruccionId = obra.Id,
            Nombre = "Obra",
            Estado = EstadoPresupuesto.Aprobado,
            Fecha = new DateOnly(2026, 3, 1),
            Capitulos =
            [
                new PresupuestoCapitulo
                {
                    Numero = 1,
                    Nombre = "Preliminares",
                    Orden = 1,
                    Items =
                    [
                        new PresupuestoItem
                        {
                            Codigo = "01",
                            Descripcion = "Muro",
                            Unidad = "m2",
                            ConceptoId = concepto.Id,
                            UnidadMedidaId = unidad.Id,
                            Cantidad = 10,
                            Orden = 1,
                            ValorMaterialUnitario = 100,
                            ValorManoObraUnitario = 0
                        }
                    ]
                }
            ]
        };
        contexto.Presupuestos.Add(presupuesto);
        await contexto.SaveChangesAsync();
        var itemId = presupuesto.Capitulos.Single().Items.Single().Id;
        var arquitecto = new Arquitecto { Nombre = "Arq" };
        var revisor = new Revisor { Nombre = "Rev" };
        var contratista = new Contratista { Nombre = "Con" };
        contexto.AddRange(arquitecto, revisor, contratista);
        await contexto.SaveChangesAsync();
        contexto.Actas.Add(new Acta
        {
            FechaInicial = new DateOnly(2026, 3, 1),
            FechaFinal = new DateOnly(2026, 3, 10),
            ArquitectoId = arquitecto.Id,
            RevisorId = revisor.Id,
            ContratistaId = contratista.Id,
            FechaRegistro = DateTime.UtcNow,
            Detalles =
            [
                new ActaDetalle
                {
                    ConstruccionId = obra.Id,
                    ConceptoId = concepto.Id,
                    UnidadMedidaId = unidad.Id,
                    PresupuestoItemId = itemId,
                    Cantidad = 2,
                    Precio = 100,
                    Descripcion = "Pendiente",
                    TipoUsuarioId = SemillaInicial.TipoAdministradorId,
                    Aprobado = null
                },
                new ActaDetalle
                {
                    ConstruccionId = obra.Id,
                    ConceptoId = concepto.Id,
                    UnidadMedidaId = unidad.Id,
                    PresupuestoItemId = itemId,
                    Cantidad = 1,
                    Precio = 50,
                    Descripcion = "Aprobada",
                    TipoUsuarioId = SemillaInicial.TipoAdministradorId,
                    Aprobado = true
                }
            ]
        });
        await contexto.SaveChangesAsync();

        var servicio = new PresupuestoServicio(contexto, new MotorCostos(contexto));
        var seguimiento = await servicio.SeguimientoAsync(presupuesto.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);

        Assert.Equal(EstadoOperacion.Ok, seguimiento.Estado);
        Assert.Equal(50m, seguimiento.Valor!.Ejecutado);
    }

    [Fact]
    public async Task Seguimiento_TotalEjecutado_NoBajaAlAprobarVersion()
    {
        await using var conexion = new SqliteConnection("Data Source=:memory:");
        await conexion.OpenAsync();
        var opciones = new DbContextOptionsBuilder<ArquitectosDbContext>().UseSqlite(conexion).Options;
        await using var contexto = new ArquitectosDbContext(opciones);
        contexto.Database.EnsureCreated();
        var unidad = new UnidadMedida { Nombre = "m2", Descripcion = "Metro" };
        var obra = new Construccion { Descripcion = "Obra seguimiento" };
        contexto.AddRange(unidad, obra);
        await contexto.SaveChangesAsync();
        var servicio = new PresupuestoServicio(contexto, new MotorCostos(contexto));
        var creado = await servicio.CrearAsync(new PresupuestoSolicitud
        {
            ConstruccionId = obra.Id,
            Nombre = "V1",
            AreaConstruidaM2 = 10,
            Capitulos =
            [
                new CapituloPresupuestoSolicitud
                {
                    Numero = 1,
                    Nombre = "Capítulo",
                    Items =
                    [
                        new ItemPresupuestoSolicitud
                        {
                            Codigo = "1.01",
                            Descripcion = "Muro",
                            Unidad = "m2",
                            UnidadMedidaId = unidad.Id,
                            Cantidad = 4,
                            ValorMaterialUnitario = 10
                        }
                    ]
                }
            ]
        }, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        await servicio.AprobarAsync(creado.Valor!.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var item = await contexto.Set<PresupuestoItem>().SingleAsync(fila => fila.Capitulo.PresupuestoId == creado.Valor.Id);
        contexto.AddRange(new Arquitecto { Nombre = "Arq" }, new Revisor { Nombre = "Rev" }, new Contratista { Nombre = "Con" });
        await contexto.SaveChangesAsync();
        contexto.Actas.Add(new Acta
        {
            FechaInicial = new DateOnly(2026, 4, 1),
            FechaFinal = new DateOnly(2026, 4, 8),
            ArquitectoId = contexto.Arquitectos.Select(fila => fila.Id).First(),
            RevisorId = contexto.Revisores.Select(fila => fila.Id).First(),
            ContratistaId = contexto.Contratistas.Select(fila => fila.Id).First(),
            FechaRegistro = DateTime.UtcNow,
            Detalles =
            [
                new ActaDetalle
                {
                    ConstruccionId = obra.Id,
                    ConceptoId = item.ConceptoId!.Value,
                    PresupuestoItemId = item.Id,
                    Cantidad = 1,
                    Precio = 80,
                    Descripcion = "Muro",
                    TipoUsuarioId = SemillaInicial.TipoAdministradorId,
                    Aprobado = true
                }
            ]
        });
        await contexto.SaveChangesAsync();
        var antes = await servicio.SeguimientoAsync(creado.Valor.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var copia = await servicio.NuevaVersionAsync(creado.Valor.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        await servicio.AprobarAsync(copia.Valor!.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var despues = await servicio.SeguimientoAsync(copia.Valor.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);

        Assert.Equal(80m, antes.Valor!.Ejecutado);
        Assert.Equal(80m, despues.Valor!.Ejecutado);
        Assert.Empty(despues.Valor.Retirados);
        Assert.Empty(despues.Valor.NoPresupuestados);
    }

    [Fact]
    public async Task DatosPrevios_LineaEnV1ConV2Aprobada_SeReasignaYSuma()
    {
        await using var conexion = new SqliteConnection("Data Source=:memory:");
        await conexion.OpenAsync();
        var opciones = new DbContextOptionsBuilder<ArquitectosDbContext>().UseSqlite(conexion).Options;
        await using var contexto = new ArquitectosDbContext(opciones);
        contexto.Database.EnsureCreated();
        var unidad = new UnidadMedida { Nombre = "m2", Descripcion = "Metro" };
        var obra = new Construccion { Descripcion = "Obra previa" };
        contexto.AddRange(unidad, obra);
        await contexto.SaveChangesAsync();
        var servicio = new PresupuestoServicio(contexto, new MotorCostos(contexto));
        var creado = await servicio.CrearAsync(Presupuesto(obra.Id, unidad.Id, "V1"), SemillaInicial.UsuarioAdminId, CancellationToken.None);
        await servicio.AprobarAsync(creado.Valor!.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var itemV1 = await contexto.Set<PresupuestoItem>().SingleAsync(item => item.Capitulo.PresupuestoId == creado.Valor.Id);
        contexto.AddRange(new Arquitecto { Nombre = "Arq" }, new Revisor { Nombre = "Rev" }, new Contratista { Nombre = "Con" });
        await contexto.SaveChangesAsync();
        var revisada = DateTime.UtcNow;
        contexto.Actas.Add(new Acta
        {
            FechaInicial = new DateOnly(2026, 4, 1),
            FechaFinal = new DateOnly(2026, 4, 8),
            ArquitectoId = contexto.Arquitectos.Select(fila => fila.Id).First(),
            RevisorId = contexto.Revisores.Select(fila => fila.Id).First(),
            ContratistaId = contexto.Contratistas.Select(fila => fila.Id).First(),
            FechaRegistro = DateTime.UtcNow,
            Detalles =
            [
                new ActaDetalle
                {
                    ConstruccionId = obra.Id,
                    ConceptoId = itemV1.ConceptoId!.Value,
                    PresupuestoItemId = itemV1.Id,
                    Cantidad = 1,
                    Precio = 80,
                    Descripcion = "Muro",
                    TipoUsuarioId = SemillaInicial.TipoAdministradorId,
                    Aprobado = true,
                    RevisadaPorId = SemillaInicial.UsuarioAdminId,
                    RevisadaEn = revisada
                }
            ]
        });
        await contexto.SaveChangesAsync();
        var copia = await servicio.NuevaVersionAsync(creado.Valor.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        await servicio.AprobarAsync(copia.Valor!.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        contexto.ChangeTracker.Clear();
        var linea = await contexto.ActaDetalles.SingleAsync();
        linea.PresupuestoItemId = itemV1.Id;
        await contexto.SaveChangesAsync();

        await ReasignacionLineasPresupuesto.ReasignarVersionesCerradasAsync(contexto, CancellationToken.None);
        var itemV2 = await contexto.Set<PresupuestoItem>().SingleAsync(item => item.Capitulo.PresupuestoId == copia.Valor.Id);
        var seguimiento = await servicio.SeguimientoAsync(copia.Valor.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var guardada = await contexto.ActaDetalles.AsNoTracking().SingleAsync();
        await ReasignacionLineasPresupuesto.ReasignarVersionesCerradasAsync(contexto, CancellationToken.None);
        var otraVez = await contexto.ActaDetalles.AsNoTracking().SingleAsync();

        Assert.Equal(80m, seguimiento.Valor!.Ejecutado);
        Assert.Equal(itemV2.Id, guardada.PresupuestoItemId);
        Assert.True(guardada.Aprobado);
        Assert.Equal(SemillaInicial.UsuarioAdminId, guardada.RevisadaPorId);
        Assert.Equal(revisada, guardada.RevisadaEn);
        Assert.Equal(itemV2.Id, otraVez.PresupuestoItemId);
        Assert.True(otraVez.Aprobado);
    }

    [Fact]
    public async Task LineaNoReasignada_EnItemOrigen_SumaEnItemVigente()
    {
        await using var conexion = new SqliteConnection("Data Source=:memory:");
        await conexion.OpenAsync();
        var opciones = new DbContextOptionsBuilder<ArquitectosDbContext>().UseSqlite(conexion).Options;
        await using var contexto = new ArquitectosDbContext(opciones);
        contexto.Database.EnsureCreated();
        var unidad = new UnidadMedida { Nombre = "m2", Descripcion = "Metro" };
        var obra = new Construccion { Descripcion = "Obra origen" };
        contexto.AddRange(unidad, obra);
        await contexto.SaveChangesAsync();
        var servicio = new PresupuestoServicio(contexto, new MotorCostos(contexto));
        var creado = await servicio.CrearAsync(Presupuesto(obra.Id, unidad.Id, "V1"), SemillaInicial.UsuarioAdminId, CancellationToken.None);
        await servicio.AprobarAsync(creado.Valor!.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var itemV1 = await contexto.Set<PresupuestoItem>().SingleAsync(item => item.Capitulo.PresupuestoId == creado.Valor.Id);
        await LineaAprobadaAsync(contexto, obra.Id, itemV1.ConceptoId!.Value, itemV1.Id, 80);
        var copia = await servicio.NuevaVersionAsync(creado.Valor.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        await servicio.AprobarAsync(copia.Valor!.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        contexto.ChangeTracker.Clear();
        var linea = await contexto.ActaDetalles.SingleAsync();
        linea.PresupuestoItemId = itemV1.Id;
        await contexto.SaveChangesAsync();

        var seguimiento = await servicio.SeguimientoAsync(copia.Valor.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);

        Assert.Equal(80m, seguimiento.Valor!.Ejecutado);
        Assert.Equal(80m, seguimiento.Valor.Items.Single(item => item.Codigo == "1.01").ValorEjecutado);
        Assert.Empty(seguimiento.Valor.Retirados);
    }

    [Fact]
    public async Task LineaNoReasignada_SinDestino_SumaEnRetirados()
    {
        await using var conexion = new SqliteConnection("Data Source=:memory:");
        await conexion.OpenAsync();
        var opciones = new DbContextOptionsBuilder<ArquitectosDbContext>().UseSqlite(conexion).Options;
        await using var contexto = new ArquitectosDbContext(opciones);
        contexto.Database.EnsureCreated();
        var unidad = new UnidadMedida { Nombre = "m2", Descripcion = "Metro" };
        var obra = new Construccion { Descripcion = "Obra retirada" };
        contexto.AddRange(unidad, obra);
        await contexto.SaveChangesAsync();
        var servicio = new PresupuestoServicio(contexto, new MotorCostos(contexto));
        var solicitud = Presupuesto(obra.Id, unidad.Id, "V1");
        solicitud.Capitulos[0].Items.Add(new ItemPresupuestoSolicitud
        {
            Codigo = "1.02",
            Descripcion = "Retirado",
            Unidad = "m2",
            UnidadMedidaId = unidad.Id,
            Cantidad = 2,
            ValorMaterialUnitario = 10
        });
        var creado = await servicio.CrearAsync(solicitud, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        await servicio.AprobarAsync(creado.Valor!.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var retirado = await contexto.Set<PresupuestoItem>().SingleAsync(item => item.Capitulo.PresupuestoId == creado.Valor.Id && item.Codigo == "1.02");
        var copia = await servicio.NuevaVersionAsync(creado.Valor.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var quitar = await contexto.Set<PresupuestoItem>().SingleAsync(item => item.Capitulo.PresupuestoId == copia.Valor!.Id && item.Codigo == "1.02");
        contexto.Remove(quitar);
        await contexto.SaveChangesAsync();
        await servicio.AprobarAsync(copia.Valor!.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        await LineaAprobadaAsync(contexto, obra.Id, retirado.ConceptoId!.Value, retirado.Id, 40);

        var seguimiento = await servicio.SeguimientoAsync(copia.Valor.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);

        Assert.Equal(40m, seguimiento.Valor!.Ejecutado);
        Assert.Equal(40m, Assert.Single(seguimiento.Valor.Retirados).ValorEjecutado);
        Assert.Equal(0m, seguimiento.Valor.Items.Single(item => item.Codigo == "1.01").ValorEjecutado);
    }

    [Fact]
    public async Task MaterialRecibido_NoSumaAlEjecutado()
    {
        await using var contexto = await ContextoAsync();
        var (servicio, obraId, unidadId) = await PresupuestoAprobadoAsync(contexto);
        var item = await contexto.Set<PresupuestoItem>().Include(fila => fila.Capitulo).SingleAsync();
        await LineaAprobadaAsync(contexto, obraId, item.ConceptoId!.Value, item.Id, 80);
        var antes = (await servicio.SeguimientoAsync(item.Capitulo.PresupuestoId, SemillaInicial.UsuarioAdminId, CancellationToken.None)).Valor!;
        await RecepcionAsync(contexto, obraId, item.Id, 5, 10, EstadoOrdenCompra.Emitida);

        var despues = (await servicio.SeguimientoAsync(item.Capitulo.PresupuestoId, SemillaInicial.UsuarioAdminId, CancellationToken.None)).Valor!;

        Assert.Equal(antes.Ejecutado, despues.Ejecutado);
        Assert.Equal(antes.Proyeccion, despues.Proyeccion);
        Assert.Equal(antes.Items.Single().AvanceFinanciero, despues.Items.Single().AvanceFinanciero);
        Assert.Equal(antes.Items.Single().Saldo, despues.Items.Single().Saldo);
        Assert.Equal(80m, despues.Ejecutado);
        Assert.Equal(50m, despues.MaterialRecibido);
        Assert.Equal(50m, despues.Items.Single().MaterialRecibido);
        Assert.Equal(50m, despues.Capitulos.Single().MaterialRecibido);
    }

    [Fact]
    public async Task MaterialRecibido_PorItem_SigueLaCadenaDeVersiones()
    {
        await using var contexto = await ContextoAsync();
        var unidad = new UnidadMedida { Nombre = "m2", Descripcion = "Metro" };
        var obra = new Construccion { Descripcion = "Obra cadena" };
        contexto.AddRange(unidad, obra);
        await contexto.SaveChangesAsync();
        var servicio = new PresupuestoServicio(contexto, new MotorCostos(contexto));
        var creado = await servicio.CrearAsync(Presupuesto(obra.Id, unidad.Id, "V1"), SemillaInicial.UsuarioAdminId, CancellationToken.None);
        await servicio.AprobarAsync(creado.Valor!.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var itemV1 = await contexto.Set<PresupuestoItem>().SingleAsync(item => item.Capitulo.PresupuestoId == creado.Valor.Id);
        var copia = await servicio.NuevaVersionAsync(creado.Valor.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        await servicio.AprobarAsync(copia.Valor!.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        await RecepcionAsync(contexto, obra.Id, itemV1.Id, 3, 10, EstadoOrdenCompra.Recibida);

        var seguimiento = (await servicio.SeguimientoAsync(copia.Valor!.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None)).Valor!;

        Assert.Equal(30m, seguimiento.Items.Single(item => item.Codigo == "1.01").MaterialRecibido);
        Assert.Equal(0m, seguimiento.Ejecutado);
        Assert.Empty(seguimiento.RecibidoSinItem);
    }

    [Fact]
    public async Task RecepcionDeAjusteNegativa_Resta()
    {
        await using var contexto = await ContextoAsync();
        var (servicio, obraId, _) = await PresupuestoAprobadoAsync(contexto);
        var item = await contexto.Set<PresupuestoItem>().Include(fila => fila.Capitulo).SingleAsync();
        await RecepcionAsync(contexto, obraId, item.Id, 10, 100, EstadoOrdenCompra.Recibida);
        await RecepcionAsync(contexto, obraId, item.Id, -2, 100, EstadoOrdenCompra.Recibida);

        var seguimiento = (await servicio.SeguimientoAsync(item.Capitulo.PresupuestoId, SemillaInicial.UsuarioAdminId, CancellationToken.None)).Valor!;

        Assert.Equal(800m, seguimiento.Items.Single().MaterialRecibido);
        Assert.Equal(0m, seguimiento.Ejecutado);
        Assert.Equal(0m, seguimiento.Items.Single().ValorEjecutado);
    }

    [Fact]
    public async Task RecepcionDeAjusteNegativa_OcAnulada_NoCuenta()
    {
        await using var contexto = await ContextoAsync();
        var (servicio, obraId, _) = await PresupuestoAprobadoAsync(contexto);
        var item = await contexto.Set<PresupuestoItem>().Include(fila => fila.Capitulo).SingleAsync();
        await RecepcionAsync(contexto, obraId, item.Id, 4, 25, EstadoOrdenCompra.Anulada);
        await RecepcionAsync(contexto, obraId, item.Id, 1, 10, EstadoOrdenCompra.Emitida);

        var seguimiento = (await servicio.SeguimientoAsync(item.Capitulo.PresupuestoId, SemillaInicial.UsuarioAdminId, CancellationToken.None)).Valor!;

        Assert.Equal(10m, seguimiento.MaterialRecibido);
    }

    [Fact]
    public async Task RecibidoSinItem_SeListaAparte()
    {
        await using var contexto = await ContextoAsync();
        var unidad = new UnidadMedida { Nombre = "m2", Descripcion = "Metro" };
        var obra = new Construccion { Descripcion = "Obra suelta" };
        contexto.AddRange(unidad, obra);
        await contexto.SaveChangesAsync();
        var servicio = new PresupuestoServicio(contexto, new MotorCostos(contexto));
        var solicitud = Presupuesto(obra.Id, unidad.Id, "V1");
        solicitud.Capitulos[0].Items.Add(new ItemPresupuestoSolicitud
        {
            Codigo = "1.02",
            Descripcion = "Retirado",
            Unidad = "m2",
            UnidadMedidaId = unidad.Id,
            Cantidad = 2,
            ValorMaterialUnitario = 10
        });
        var creado = await servicio.CrearAsync(solicitud, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        await servicio.AprobarAsync(creado.Valor!.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var retirado = await contexto.Set<PresupuestoItem>().SingleAsync(item => item.Capitulo.PresupuestoId == creado.Valor.Id && item.Codigo == "1.02");
        var copia = await servicio.NuevaVersionAsync(creado.Valor.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var quitar = await contexto.Set<PresupuestoItem>().SingleAsync(item => item.Capitulo.PresupuestoId == copia.Valor!.Id && item.Codigo == "1.02");
        contexto.Remove(quitar);
        await contexto.SaveChangesAsync();
        await servicio.AprobarAsync(copia.Valor!.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        await RecepcionAsync(contexto, obra.Id, null, 2, 15, EstadoOrdenCompra.Emitida, "Suelto");
        await RecepcionAsync(contexto, obra.Id, retirado.Id, 1, 40, EstadoOrdenCompra.Emitida, "Sin destino");

        var seguimiento = (await servicio.SeguimientoAsync(copia.Valor.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None)).Valor!;

        Assert.Equal(0m, seguimiento.Items.Single(fila => fila.Codigo == "1.01").MaterialRecibido);
        Assert.Equal(70m, seguimiento.MaterialRecibido);
        Assert.Equal(2, seguimiento.RecibidoSinItem.Count);
        Assert.Contains(seguimiento.RecibidoSinItem, fila => fila.Descripcion == "Suelto" && fila.MaterialRecibido == 30m && fila.ValorEjecutado == 0);
        Assert.Contains(seguimiento.RecibidoSinItem, fila => fila.ItemId == retirado.Id && fila.MaterialRecibido == 40m);
    }

    private static async Task<ArquitectosDbContext> ContextoAsync()
    {
        var conexion = new SqliteConnection("Data Source=:memory:");
        await conexion.OpenAsync();
        var opciones = new DbContextOptionsBuilder<ArquitectosDbContext>().UseSqlite(conexion).Options;
        var contexto = new ArquitectosDbContext(opciones);
        contexto.Database.EnsureCreated();
        return contexto;
    }

    private static async Task<(PresupuestoServicio Servicio, int ObraId, int UnidadId)> PresupuestoAprobadoAsync(ArquitectosDbContext contexto)
    {
        var unidad = new UnidadMedida { Nombre = "m2", Descripcion = "Metro" };
        var obra = new Construccion { Descripcion = "Obra materiales" };
        contexto.AddRange(unidad, obra);
        await contexto.SaveChangesAsync();
        var servicio = new PresupuestoServicio(contexto, new MotorCostos(contexto));
        var creado = await servicio.CrearAsync(Presupuesto(obra.Id, unidad.Id, "Base"), SemillaInicial.UsuarioAdminId, CancellationToken.None);
        await servicio.AprobarAsync(creado.Valor!.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        return (servicio, obra.Id, unidad.Id);
    }

    private static async Task RecepcionAsync(
        ArquitectosDbContext contexto,
        int obraId,
        int? itemId,
        decimal cantidadConforme,
        decimal precio,
        EstadoOrdenCompra estado,
        string descripcion = "Cemento")
    {
        if (!await contexto.Usuarios.AnyAsync())
        {
            var tipoId = await contexto.Set<TipoUsuario>().Select(tipo => (int?)tipo.Id).FirstOrDefaultAsync()
                ?? SemillaInicial.TipoAdministradorId;
            if (!await contexto.Set<TipoUsuario>().AnyAsync())
            {
                contexto.Add(new TipoUsuario { Id = tipoId, Nombre = "Administrador" });
            }

            contexto.Add(new Usuario
            {
                NombreUsuario = "admin-recepcion",
                Nombre = "Admin",
                PasswordHash = "x",
                TipoUsuarioId = tipoId
            });
            await contexto.SaveChangesAsync();
        }

        var proveedor = new Proveedor { Nombre = "Proveedor " + descripcion + cantidadConforme };
        var insumo = new Insumo { Descripcion = descripcion, Tipo = TipoInsumo.Material, FechaPrecio = DateTime.UtcNow };
        contexto.AddRange(proveedor, insumo);
        await contexto.SaveChangesAsync();
        var usuarioId = await contexto.Usuarios.Select(usuario => usuario.Id).FirstAsync();
        contexto.OrdenesCompra.Add(new OrdenCompra
        {
            Numero = await contexto.OrdenesCompra.CountAsync() + 1,
            ProveedorId = proveedor.Id,
            ConstruccionId = obraId,
            Fecha = new DateOnly(2026, 5, 2),
            Estado = estado,
            FechaRegistro = DateTime.UtcNow,
            Detalles =
            [
                new OrdenCompraDetalle
                {
                    ConstruccionId = obraId,
                    InsumoId = insumo.Id,
                    Cantidad = 1,
                    PrecioPactado = precio,
                    Descripcion = descripcion,
                    Subtotal = precio,
                    PresupuestoItemId = itemId
                }
            ],
            Recepciones =
            [
                new Recepcion
                {
                    TipoSoporte = TipoSoporteRecepcion.Remision,
                    NumeroSoporte = "R-" + descripcion + cantidadConforme,
                    FechaSoporte = new DateOnly(2026, 5, 3),
                    UsuarioId = usuarioId,
                    FechaRegistro = DateTime.UtcNow,
                    Detalles =
                    [
                        new RecepcionDetalle
                        {
                            InsumoId = insumo.Id,
                            CantidadConforme = cantidadConforme
                        }
                    ]
                }
            ]
        });
        await contexto.SaveChangesAsync();
        var detalle = await contexto.Set<OrdenCompraDetalle>().OrderByDescending(fila => fila.Id).FirstAsync();
        var recepcion = await contexto.Set<RecepcionDetalle>().OrderByDescending(fila => fila.Id).FirstAsync();
        recepcion.OrdenCompraDetalleId = detalle.Id;
        await contexto.SaveChangesAsync();
    }

    private static async Task LineaAprobadaAsync(ArquitectosDbContext contexto, int obraId, int conceptoId, int itemId, decimal precio)
    {
        if (!await contexto.Arquitectos.AnyAsync())
        {
            contexto.AddRange(new Arquitecto { Nombre = "Arq" }, new Revisor { Nombre = "Rev" }, new Contratista { Nombre = "Con" });
            await contexto.SaveChangesAsync();
        }

        contexto.Actas.Add(new Acta
        {
            FechaInicial = new DateOnly(2026, 5, 1),
            FechaFinal = new DateOnly(2026, 5, 8),
            ArquitectoId = contexto.Arquitectos.Select(fila => fila.Id).First(),
            RevisorId = contexto.Revisores.Select(fila => fila.Id).First(),
            ContratistaId = contexto.Contratistas.Select(fila => fila.Id).First(),
            FechaRegistro = DateTime.UtcNow,
            Detalles =
            [
                new ActaDetalle
                {
                    ConstruccionId = obraId,
                    ConceptoId = conceptoId,
                    PresupuestoItemId = itemId,
                    Cantidad = 1,
                    Precio = precio,
                    Descripcion = "Ejecutado",
                    TipoUsuarioId = SemillaInicial.TipoAdministradorId,
                    Aprobado = true
                }
            ]
        });
        await contexto.SaveChangesAsync();
    }

    private static PresupuestoSolicitud Presupuesto(int obraId, int unidadId, string nombre) => new()
    {
        ConstruccionId = obraId,
        Nombre = nombre,
        AreaConstruidaM2 = 10,
        Capitulos =
        [
            new CapituloPresupuestoSolicitud
            {
                Numero = 1,
                Nombre = "Capítulo",
                Items =
                [
                    new ItemPresupuestoSolicitud
                    {
                        Codigo = "1.01",
                        Descripcion = "Muro",
                        Unidad = "m2",
                        UnidadMedidaId = unidadId,
                        Cantidad = 4,
                        ValorMaterialUnitario = 10
                    }
                ]
            }
        ]
    };
}
