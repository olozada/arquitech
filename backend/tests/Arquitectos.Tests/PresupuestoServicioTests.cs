using System.Text.Json;
using Arquitectos.Application.Actas;
using Arquitectos.Application.Dashboard;
using Arquitectos.Application.Presupuestos;
using Arquitectos.Application.Usuarios;
using Arquitectos.Domain.Entidades;
using Arquitectos.Infrastructure.Actas;
using Arquitectos.Infrastructure.Auditoria;
using Arquitectos.Infrastructure.Dashboard;
using Arquitectos.Infrastructure.Persistence;
using Arquitectos.Infrastructure.Presupuestos;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Arquitectos.Tests;

public sealed class PresupuestoServicioTests : IDisposable
{
    private readonly SqliteConnection _conexion;
    private readonly ArquitectosDbContext _context;
    private readonly PresupuestoServicio _servicio;
    private readonly int _unidadM2;
    private readonly int _unidadMl;

    public PresupuestoServicioTests()
    {
        _conexion = new SqliteConnection("Data Source=:memory:");
        _conexion.Open();
        var opciones = new DbContextOptionsBuilder<ArquitectosDbContext>()
            .UseSqlite(_conexion)
            .Options;
        _context = new ArquitectosDbContext(opciones);
        _context.Database.EnsureCreated();
        _context.UnidadesMedida.AddRange(
            new UnidadMedida { Nombre = "m2", Descripcion = "Metro cuadrado" },
            new UnidadMedida { Nombre = "ml", Descripcion = "Metro lineal" });
        _context.SaveChanges();
        _unidadM2 = _context.UnidadesMedida.Single(unidad => unidad.Nombre == "m2").Id;
        _unidadMl = _context.UnidadesMedida.Single(unidad => unidad.Nombre == "ml").Id;
        _servicio = new PresupuestoServicio(_context, new MotorCostos(_context));
    }

    [Fact]
    public async Task Las_mediciones_la_cantidad_referenciada_y_el_aiu_cuadran()
    {
        var obra = new Construccion { Descripcion = "Obra presupuesto" };
        _context.Construcciones.Add(obra);
        await _context.SaveChangesAsync();

        var creado = await _servicio.CrearAsync(Solicitud(obra.Id, 0.10m, 0.05m, 0.19m, Medicion()), SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var detalle = creado.Valor!;
        var item = detalle.Capitulos[0].Items[0];
        Assert.Equal(24m, item.Cantidad);

        var actualizado = await _servicio.ActualizarAsync(detalle.Id, Solicitud(
            obra.Id,
            0.10m,
            0.05m,
            0.19m,
            Medicion(),
            new ItemPresupuestoSolicitud
            {
                Codigo = "1.02",
                Descripcion = "Igual al anterior",
                Unidad = "m2",
                UnidadMedidaId = _unidadM2,
                CantidadOrigenItemId = item.Id,
                CantidadOrigenFactor = 2,
                ValorMaterialUnitario = 10
            },
            item.Id), SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var conReferencia = actualizado.Valor!;
        Assert.Equal(48m, conReferencia.Capitulos[0].Items.Single(fila => fila.Codigo == "1.02").Cantidad);
        Assert.Equal(720m, conReferencia.Resumen.Subtotal);
        Assert.Equal(921.24m, conReferencia.Resumen.Total);
        Assert.Equal(92.124m, conReferencia.Resumen.ValorPorM2);

        var sinAiu = await _servicio.ActualizarAsync(detalle.Id, Solicitud(
            obra.Id,
            0,
            0,
            0,
            Medicion(),
            new ItemPresupuestoSolicitud
            {
                Codigo = "1.02",
                Descripcion = "Igual al anterior",
                Unidad = "m2",
                UnidadMedidaId = _unidadM2,
                CantidadOrigenItemId = item.Id,
                CantidadOrigenFactor = 2,
                ValorMaterialUnitario = 10
            },
            item.Id), SemillaInicial.UsuarioAdminId, CancellationToken.None);
        Assert.Equal(806.4m, sinAiu.Valor!.Resumen.Total);
    }

    [Fact]
    public async Task Aprobar_congela_los_precios_y_la_nueva_version_cierra_la_anterior()
    {
        var obra = new Construccion { Descripcion = "Obra congelada" };
        var insumo = new Insumo
        {
            Descripcion = "Cemento",
            Tipo = TipoInsumo.Material,
            PrecioBase = 100,
            CantidadPorUnidad = 1,
            PrecioUnitario = 100,
            FechaPrecio = DateTime.UtcNow
        };
        _context.AddRange(obra, insumo);
        await _context.SaveChangesAsync();
        var apu = new Apu
        {
            Descripcion = "Muro",
            Unidad = "m2",
            UnidadMedidaId = _unidadM2,
            Grupos =
            [
                new ApuGrupo
                {
                    Grupo = GrupoApu.Material,
                    Divisor = 1,
                    Lineas = [new ApuLinea { Descripcion = "Cemento", Cantidad = 1, InsumoId = insumo.Id, Modo = ModoLineaApu.Desperdicio }]
                }
            ]
        };
        _context.Apus.Add(apu);
        await _context.SaveChangesAsync();

        var creado = await _servicio.CrearAsync(new PresupuestoSolicitud
        {
            ConstruccionId = obra.Id,
            Nombre = "Base",
            AreaConstruidaM2 = 10,
            PctImprevistos = 0.05m,
            PctIncremento = 0.07m,
            Capitulos =
            [
                new CapituloPresupuestoSolicitud
                {
                    Numero = 1,
                    Nombre = "Obra",
                    Items = [new ItemPresupuestoSolicitud { Codigo = "1.01", Descripcion = "Muro", Unidad = "m2", UnidadMedidaId = _unidadM2, ApuId = apu.Id, Cantidad = 2 }]
                }
            ]
        }, SemillaInicial.UsuarioAdminId, CancellationToken.None);

        Assert.Equal(100m, creado.Valor!.Capitulos[0].Items[0].ValorMaterialUnitario);
        Assert.Equal(224m, creado.Valor.Resumen.Total);

        var aprobado = await _servicio.AprobarAsync(creado.Valor.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        insumo.PrecioUnitario = 500;
        insumo.PrecioBase = 500;
        await _context.SaveChangesAsync();
        var congelado = await _servicio.ObtenerAsync(creado.Valor.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        Assert.Equal(100m, congelado.Valor!.Capitulos[0].Items[0].ValorMaterialUnitario);
        Assert.Contains("Total", congelado.Valor.Capitulos[0].Items[0].Apu is not null ? (await _context.Set<PresupuestoItem>().Where(item => item.Id == congelado.Valor.Capitulos[0].Items[0].Id).Select(item => item.DesgloseApuJson).SingleAsync())! : "");

        var vista = await _servicio.RecalcularAsync(creado.Valor.Id, false, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        Assert.NotEmpty(vista.Valor!.Diferencias);
        var rechazado = await _servicio.RecalcularAsync(creado.Valor.Id, true, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        Assert.Equal(EstadoOperacion.Validacion, rechazado.Estado);

        var copia = await _servicio.NuevaVersionAsync(creado.Valor.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        Assert.Equal(EstadoPresupuesto.Borrador.ToString(), copia.Valor!.Estado);
        Assert.Equal(aprobado.Valor!.Version + 1, copia.Valor.Version);
        Assert.Equal(100m, copia.Valor.Capitulos[0].Items[0].ValorMaterialUnitario);

        var segunda = await _servicio.AprobarAsync(copia.Valor.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        Assert.Equal(500m, segunda.Valor!.Capitulos[0].Items[0].ValorMaterialUnitario);
        var primera = await _servicio.ObtenerAsync(creado.Valor.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        Assert.Equal(EstadoPresupuesto.Aprobado.ToString(), segunda.Valor!.Estado);
        Assert.Equal(EstadoPresupuesto.Cerrado.ToString(), primera.Valor!.Estado);
        Assert.Equal(1, await _context.Presupuestos.CountAsync(item => item.ConstruccionId == obra.Id && item.Estado == EstadoPresupuesto.Aprobado));
        var sinCambios = await _servicio.ObtenerAsync(creado.Valor.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        Assert.Equal(100m, sinCambios.Valor!.Capitulos[0].Items[0].ValorMaterialUnitario);
    }

    [Fact]
    public async Task El_area_cero_no_calcula_valor_por_metro_y_el_factor_de_conversion_quita_el_aviso()
    {
        var obra = new Construccion { Descripcion = "Obra area" };
        _context.Construcciones.Add(obra);
        await _context.SaveChangesAsync();
        var creado = await _servicio.CrearAsync(new PresupuestoSolicitud
        {
            ConstruccionId = obra.Id,
            Nombre = "Sin área",
            AreaConstruidaM2 = 0,
            Capitulos =
            [
                new CapituloPresupuestoSolicitud
                {
                    Numero = 1,
                    Nombre = "Capítulo",
                    Items = [new ItemPresupuestoSolicitud { Codigo = "1.01", Descripcion = "Muro de prueba", Unidad = "ml", UnidadMedidaId = _unidadMl, Cantidad = 2, ValorMaterialUnitario = 10 }]
                }
            ]
        }, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        Assert.Null(creado.Valor!.Resumen.ValorPorM2);
        Assert.NotNull(creado.Valor.Capitulos[0].Items[0].ConceptoId);

        var apu = new Apu { Descripcion = "Análisis", Unidad = "m2", UnidadMedidaId = _unidadM2, Grupos = [new ApuGrupo { Grupo = GrupoApu.Material, Divisor = 1 }] };
        _context.Apus.Add(apu);
        await _context.SaveChangesAsync();
        var conFactor = await _servicio.ActualizarAsync(creado.Valor.Id, new PresupuestoSolicitud
        {
            ConstruccionId = obra.Id,
            Nombre = "Sin área",
            AreaConstruidaM2 = 0,
            RowVersion = creado.Valor.RowVersion,
            Capitulos =
            [
                new CapituloPresupuestoSolicitud
                {
                    Id = creado.Valor.Capitulos[0].Id,
                    Numero = 1,
                    Nombre = "Capítulo",
                    Items =
                    [
                        new ItemPresupuestoSolicitud
                        {
                            Id = creado.Valor.Capitulos[0].Items[0].Id,
                            Codigo = "1.01",
                            Descripcion = "Muro de prueba",
                            Unidad = "ml",
                            UnidadMedidaId = _unidadMl,
                            ApuId = apu.Id,
                            FactorConversionApu = 2,
                            Cantidad = 2,
                            ConceptoId = creado.Valor.Capitulos[0].Items[0].ConceptoId
                        }
                    ]
                }
            ]
        }, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var avisos = await _servicio.ValidarAsync(creado.Valor.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        Assert.DoesNotContain(avisos.Valor!, aviso => aviso.Tipo == "UnidadDistintaApu");
        Assert.Equal(EstadoOperacion.Ok, conFactor.Estado);
    }

    [Fact]
    public async Task Borrar_una_medicion_actualiza_la_cantidad_y_un_ciclo_se_rechaza()
    {
        var obra = new Construccion { Descripcion = "Obra mediciones" };
        _context.Construcciones.Add(obra);
        await _context.SaveChangesAsync();
        var creado = await _servicio.CrearAsync(Solicitud(obra.Id, 0, 0, 0, Medicion()), SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var item = creado.Valor!.Capitulos[0].Items[0];
        Assert.Equal(24m, item.Cantidad);
        var sinMedicion = await _servicio.ActualizarAsync(creado.Valor.Id, new PresupuestoSolicitud
        {
            ConstruccionId = obra.Id,
            Nombre = "Prueba",
            AreaConstruidaM2 = 10,
            PctImprevistos = 0.05m,
            PctIncremento = 0.07m,
            RowVersion = creado.Valor.RowVersion,
            Capitulos =
            [
                new CapituloPresupuestoSolicitud
                {
                    Id = creado.Valor.Capitulos[0].Id,
                    Numero = 1,
                    Nombre = "Capítulo",
                    Items = [new ItemPresupuestoSolicitud { Id = item.Id, Codigo = "1.01", Descripcion = "Muro", Unidad = "m2", UnidadMedidaId = _unidadM2, Cantidad = 3, ValorMaterialUnitario = 10 }]
                }
            ]
        }, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        Assert.Equal(3m, sinMedicion.Valor!.Capitulos[0].Items[0].Cantidad);

        var segundo = await _servicio.ActualizarAsync(creado.Valor.Id, new PresupuestoSolicitud
        {
            ConstruccionId = obra.Id,
            Nombre = "Prueba",
            AreaConstruidaM2 = 10,
            RowVersion = sinMedicion.Valor.RowVersion,
            Capitulos =
            [
                new CapituloPresupuestoSolicitud
                {
                    Id = creado.Valor.Capitulos[0].Id,
                    Numero = 1,
                    Nombre = "Capítulo",
                    Items =
                    [
                        new ItemPresupuestoSolicitud { Id = item.Id, Codigo = "1.01", Descripcion = "Muro", Unidad = "m2", UnidadMedidaId = _unidadM2, CantidadOrigenItemId = item.Id + 1, CantidadOrigenFactor = 2 },
                        new ItemPresupuestoSolicitud { Codigo = "1.02", Descripcion = "Destino", Unidad = "m2", UnidadMedidaId = _unidadM2, CantidadOrigenItemId = item.Id, CantidadOrigenFactor = 2 }
                    ]
                }
            ]
        }, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        Assert.Equal(EstadoOperacion.Ok, segundo.Estado);
        var destino = segundo.Valor!.Capitulos[0].Items.Single(fila => fila.Codigo == "1.02");
        var ciclo = await _servicio.ActualizarAsync(creado.Valor.Id, new PresupuestoSolicitud
        {
            ConstruccionId = obra.Id,
            Nombre = "Prueba",
            AreaConstruidaM2 = 10,
            RowVersion = segundo.Valor.RowVersion,
            Capitulos =
            [
                new CapituloPresupuestoSolicitud
                {
                    Id = creado.Valor.Capitulos[0].Id,
                    Numero = 1,
                    Nombre = "Capítulo",
                    Items =
                    [
                        new ItemPresupuestoSolicitud { Id = item.Id, Codigo = "1.01", Descripcion = "Muro", Unidad = "m2", UnidadMedidaId = _unidadM2, CantidadOrigenItemId = destino.Id, CantidadOrigenFactor = 2 },
                        new ItemPresupuestoSolicitud { Id = destino.Id, Codigo = "1.02", Descripcion = "Destino", Unidad = "m2", UnidadMedidaId = _unidadM2, CantidadOrigenItemId = item.Id, CantidadOrigenFactor = 2 }
                    ]
                }
            ]
        }, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        Assert.Equal(EstadoOperacion.Validacion, ciclo.Estado);
    }

    [Fact]
    public async Task Aprobar_un_item_sin_concepto_se_rechaza()
    {
        var obra = new Construccion { Descripcion = "Obra concepto" };
        _context.Construcciones.Add(obra);
        await _context.SaveChangesAsync();
        var creado = await _servicio.CrearAsync(new PresupuestoSolicitud
        {
            ConstruccionId = obra.Id,
            Nombre = "Concepto",
            AreaConstruidaM2 = 1,
            Capitulos =
            [
                new CapituloPresupuestoSolicitud
                {
                    Numero = 1,
                    Nombre = "Capítulo",
                    Items = [new ItemPresupuestoSolicitud { Codigo = "1.01", Descripcion = "", Unidad = "m2", UnidadMedidaId = _unidadM2, Cantidad = 1, ValorMaterialUnitario = 5 }]
                }
            ]
        }, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var item = await _context.Set<PresupuestoItem>().SingleAsync();
        item.ConceptoId = null;
        await _context.SaveChangesAsync();
        var avisos = await _servicio.ValidarAsync(creado.Valor!.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        Assert.Contains(avisos.Valor!, aviso => aviso.Tipo == "SinConcepto");
        var aprobado = await _servicio.AprobarAsync(creado.Valor.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        Assert.Equal(EstadoOperacion.Validacion, aprobado.Estado);
    }

    [Fact]
    public async Task NuevaVersion_GuardaItemOrigen()
    {
        var creado = await PresupuestoDeObraAsync("Obra origen", "1.01", "1.02");
        var aprobado = await _servicio.AprobarAsync(creado.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var copia = await _servicio.NuevaVersionAsync(creado.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var viejos = await ItemsDeAsync(creado.Id);
        var nuevos = await ItemsDeAsync(copia.Valor!.Id);

        Assert.Equal(EstadoOperacion.Ok, aprobado.Estado);
        Assert.Equal(viejos["1.01"].Id, nuevos["1.01"].Origen);
        Assert.Equal(viejos["1.02"].Id, nuevos["1.02"].Origen);
    }

    [Fact]
    public async Task AprobarV2_ReasignaLineasDeActaYOC()
    {
        var auditoria = new AuditoriaServicio(_context, new HttpContextAccessor());
        var servicio = new PresupuestoServicio(_context, new MotorCostos(_context), auditoria: auditoria);
        var creado = await PresupuestoDeObraAsync("Obra reasigna", "1.01");
        await servicio.AprobarAsync(creado.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var viejoId = (await ItemsDeAsync(creado.Id))["1.01"].Id;
        var conceptoId = await _context.Set<PresupuestoItem>().Where(item => item.Id == viejoId).Select(item => item.ConceptoId!.Value).SingleAsync();
        var copia = await servicio.NuevaVersionAsync(creado.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var acta = await ActaConLineaAsync(creado.ObraId, conceptoId, viejoId, true, SemillaInicial.UsuarioAdminId);
        var ordenDetalleId = await OrdenConLineaAsync(creado.ObraId, viejoId);
        var cabeceraAntes = (await _context.Actas.AsNoTracking().SingleAsync(item => item.NumeroActa == acta.Numero)).RowVersion.ToArray();

        var segunda = await servicio.AprobarAsync(copia.Valor!.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var nuevoId = (await ItemsDeAsync(copia.Valor.Id))["1.01"].Id;
        var linea = await _context.ActaDetalles.AsNoTracking().SingleAsync();
        var orden = await _context.OrdenCompraDetalles.AsNoTracking().SingleAsync();
        var cabecera = await _context.Actas.AsNoTracking().SingleAsync(item => item.NumeroActa == acta.Numero);
        var registro = await _context.Auditorias.SingleAsync(item =>
            item.Entidad == "Presupuesto" && item.EntidadId == copia.Valor.Id.ToString() && item.Accion == AccionAuditoria.Aprobar);

        Assert.Equal(EstadoOperacion.Ok, segunda.Estado);
        Assert.Equal(nuevoId, linea.PresupuestoItemId);
        Assert.Equal(nuevoId, orden.PresupuestoItemId);
        Assert.True(linea.Aprobado);
        Assert.Equal(SemillaInicial.UsuarioAdminId, linea.RevisadaPorId);
        Assert.NotNull(linea.RevisadaEn);
        Assert.Equal(cabeceraAntes, cabecera.RowVersion);
        Assert.Equal(ordenDetalleId, orden.Id);
        var reasignacion = JsonSerializer.Deserialize<Dictionary<string, string?[]>>(registro.CambiosJson!)!["Reasignacion"]![1];
        Assert.Equal("Reasignadas 1 líneas de acta y 1 de OC de la v1 a la v2", reasignacion);
        Assert.Equal(1, await _context.Auditorias.CountAsync(item => item.Entidad == "Presupuesto" && item.EntidadId == copia.Valor.Id.ToString()));
        Assert.Equal(0, await _context.Auditorias.CountAsync(item => item.Entidad == "ActaDetalle" || item.Entidad == "OrdenCompraDetalle"));
    }

    [Fact]
    public async Task AprobarV2_ItemRetirado_SeMuestraAparte()
    {
        var creado = await PresupuestoDeObraAsync("Obra retirada", "1.01", "1.02");
        await _servicio.AprobarAsync(creado.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var viejos = await ItemsDeAsync(creado.Id);
        var conceptoId = await _context.Set<PresupuestoItem>().Where(item => item.Id == viejos["1.02"].Id).Select(item => item.ConceptoId!.Value).SingleAsync();
        var copia = await _servicio.NuevaVersionAsync(creado.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var retirado = await _context.Set<PresupuestoItem>().SingleAsync(item => item.Capitulo.PresupuestoId == copia.Valor!.Id && item.Codigo == "1.02");
        _context.Remove(retirado);
        await _context.SaveChangesAsync();
        await ActaConLineaAsync(creado.ObraId, conceptoId, viejos["1.02"].Id, true, null, 2, 20);
        await ActaConLineaAsync(creado.ObraId, (await _context.Set<PresupuestoItem>().Where(item => item.Id == viejos["1.01"].Id).Select(item => item.ConceptoId!.Value).SingleAsync()), viejos["1.01"].Id, true, null, 1, 100);

        await _servicio.AprobarAsync(copia.Valor!.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var seguimiento = await _servicio.SeguimientoAsync(copia.Valor.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);

        Assert.Equal(140m, seguimiento.Valor!.Ejecutado);
        Assert.Equal(40m, Assert.Single(seguimiento.Valor.Retirados).ValorEjecutado);
        Assert.Equal("1.02", seguimiento.Valor.Retirados[0].Codigo);
        Assert.Empty(seguimiento.Valor.NoPresupuestados);
        Assert.Equal(100m, seguimiento.Valor.Items.Single(item => item.Codigo == "1.01").ValorEjecutado);
    }

    [Fact]
    public async Task LineasSinReasignar_ListaSoloVersionesCerradas()
    {
        var creado = await PresupuestoDeObraAsync("Obra diagnóstico", "1.01");
        await _servicio.AprobarAsync(creado.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var v1 = (await ItemsDeAsync(creado.Id))["1.01"].Id;
        var copia = await _servicio.NuevaVersionAsync(creado.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        await _servicio.AprobarAsync(copia.Valor!.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var v2 = (await ItemsDeAsync(copia.Valor.Id))["1.01"].Id;
        var conceptoId = await _context.Set<PresupuestoItem>().Where(item => item.Id == v1).Select(item => item.ConceptoId!.Value).SingleAsync();
        await ActaConLineaAsync(creado.ObraId, conceptoId, v1, true, null);
        await ActaConLineaAsync(creado.ObraId, conceptoId, v2, true, null);

        var lista = await _servicio.LineasSinReasignarAsync(copia.Valor.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var ajena = await _servicio.LineasSinReasignarAsync(copia.Valor.Id, 0, CancellationToken.None);
        var inexistente = await _servicio.LineasSinReasignarAsync(0, SemillaInicial.UsuarioAdminId, CancellationToken.None);

        var linea = Assert.Single(lista.Valor!);
        Assert.Equal("Acta", linea.Tipo);
        Assert.Equal(v1, linea.PresupuestoItemId);
        Assert.Equal(1, linea.Version);
        Assert.Equal(EstadoOperacion.Prohibido, ajena.Estado);
        Assert.Equal(EstadoOperacion.NoEncontrado, inexistente.Estado);
    }

    [Fact]
    public async Task AprobarV3_ReasignaLineasQueSeguianEnV1()
    {
        var creado = await PresupuestoDeObraAsync("Obra cadena", "1.01");
        await _servicio.AprobarAsync(creado.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var v1 = (await ItemsDeAsync(creado.Id))["1.01"].Id;
        var v2 = await _servicio.NuevaVersionAsync(creado.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        await _servicio.AprobarAsync(v2.Valor!.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var itemV2 = (await ItemsDeAsync(v2.Valor.Id))["1.01"].Id;
        var conceptoId = await _context.Set<PresupuestoItem>().Where(item => item.Id == v1).Select(item => item.ConceptoId!.Value).SingleAsync();
        var acta = await ActaConLineaAsync(creado.ObraId, conceptoId, v1, true, SemillaInicial.UsuarioAdminId);
        var v3 = await _servicio.NuevaVersionAsync(v2.Valor.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var cabeceraAntes = (await _context.Actas.AsNoTracking().SingleAsync(item => item.NumeroActa == acta.Numero)).RowVersion.ToArray();

        var tercera = await _servicio.AprobarAsync(v3.Valor!.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var itemV3 = (await ItemsDeAsync(v3.Valor.Id))["1.01"].Id;
        var linea = await _context.ActaDetalles.AsNoTracking().SingleAsync();
        var cabecera = await _context.Actas.AsNoTracking().SingleAsync(item => item.NumeroActa == acta.Numero);

        Assert.Equal(EstadoOperacion.Ok, tercera.Estado);
        Assert.Equal(itemV3, linea.PresupuestoItemId);
        Assert.NotEqual(itemV2, linea.PresupuestoItemId);
        Assert.True(linea.Aprobado);
        Assert.Equal(SemillaInicial.UsuarioAdminId, linea.RevisadaPorId);
        Assert.Equal(cabeceraAntes, cabecera.RowVersion);
    }

    [Fact]
    public async Task EditarLinea_ItemDePresupuestoCerrado_SinCambiarItem_Permitido()
    {
        var creado = await PresupuestoDeObraAsync("Obra cerrada", "1.01", "1.02", "1.03");
        await _servicio.AprobarAsync(creado.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var viejos = await ItemsDeAsync(creado.Id);
        var copia = await _servicio.NuevaVersionAsync(creado.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var quitar = await _context.Set<PresupuestoItem>()
            .Where(item => item.Capitulo.PresupuestoId == copia.Valor!.Id && item.Codigo != "1.03")
            .ToListAsync();
        _context.RemoveRange(quitar);
        await _context.SaveChangesAsync();
        await _servicio.AprobarAsync(copia.Valor!.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var conceptoId = await _context.Set<PresupuestoItem>().Where(item => item.Id == viejos["1.01"].Id).Select(item => item.ConceptoId!.Value).SingleAsync();
        var contratista = new Contratista { Nombre = "Contratista obra" };
        _context.Contratistas.Add(contratista);
        await _context.SaveChangesAsync();
        var usuario = new Usuario
        {
            NombreUsuario = "contratista-linea",
            Nombre = "Contratista",
            PasswordHash = "x",
            TipoUsuarioId = PerfilesUsuario.Contratista,
            ContratistaId = contratista.Id
        };
        _context.Usuarios.Add(usuario);
        await _context.SaveChangesAsync();
        var acta = await ActaConLineaAsync(creado.ObraId, conceptoId, viejos["1.01"].Id, true, null, tipoUsuarioId: PerfilesUsuario.Contratista);
        var cabecera = await _context.Actas.SingleAsync(item => item.NumeroActa == acta.Numero);
        cabecera.ContratistaId = contratista.Id;
        await _context.SaveChangesAsync();
        var detalle = await _context.ActaDetalles.SingleAsync();
        await _context.Entry(detalle).ReloadAsync();
        var operaciones = new OperacionesLineaActa(_context, SinAuditoria.Instancia);
        var actor = new ActorActa(usuario.Id, PerfilesUsuario.Contratista, null, contratista.Id, null);
        var solicitud = Linea(creado.ObraId, conceptoId, viejos["1.01"].Id, detalle.Id, "Texto nuevo");

        var editada = await operaciones.EditarAsync(acta.Numero, detalle.Id, Convert.ToBase64String(detalle.RowVersion), solicitud, actor, CancellationToken.None);
        Assert.Equal(EstadoActa.Ok, editada.Estado);
        var guardada = await _context.ActaDetalles.AsNoTracking().SingleAsync();
        solicitud.PresupuestoItemId = viejos["1.02"].Id;
        solicitud.Id = detalle.Id;
        var cambiada = await operaciones.EditarAsync(acta.Numero, detalle.Id, editada.Valor!.RowVersion, solicitud, actor, CancellationToken.None);
        var nueva = Linea(creado.ObraId, conceptoId, viejos["1.01"].Id, null, "Nueva");
        var rechazada = await ValidadorLineaActa.ValidarAsync(
            _context,
            nueva,
            new ReferenciaPrecioServicio(_context, Options.Create(new OpcionesDashboard())),
            CancellationToken.None);

        Assert.Equal(EstadoActa.Ok, editada.Estado);
        Assert.Equal("Texto nuevo", guardada.Descripcion);
        Assert.True(guardada.Aprobado);
        Assert.Equal(viejos["1.01"].Id, guardada.PresupuestoItemId);
        Assert.Equal(CrearActaValidador.MensajePresupuesto, cambiada.Mensaje);
        Assert.Equal(CrearActaValidador.MensajePresupuesto, rechazada);
    }

    private async Task<(int Id, int ObraId)> PresupuestoDeObraAsync(string obra, params string[] codigos)
    {
        var construccion = new Construccion { Descripcion = obra };
        _context.Construcciones.Add(construccion);
        await _context.SaveChangesAsync();
        var creado = await _servicio.CrearAsync(new PresupuestoSolicitud
        {
            ConstruccionId = construccion.Id,
            Nombre = obra,
            AreaConstruidaM2 = 10,
            Capitulos =
            [
                new CapituloPresupuestoSolicitud
                {
                    Numero = 1,
                    Nombre = "Capítulo",
                    Items = codigos.Select(codigo => new ItemPresupuestoSolicitud
                    {
                        Codigo = codigo,
                        Descripcion = codigo,
                        Unidad = "m2",
                        UnidadMedidaId = _unidadM2,
                        Cantidad = 4,
                        ValorMaterialUnitario = 10
                    }).ToList()
                }
            ]
        }, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        Assert.Equal(EstadoOperacion.Ok, creado.Estado);
        return (creado.Valor!.Id, construccion.Id);
    }

    private async Task<Dictionary<string, (int Id, int? Origen)>> ItemsDeAsync(int presupuestoId)
    {
        var filas = await _context.Set<PresupuestoItem>().AsNoTracking()
            .Where(item => item.Capitulo.PresupuestoId == presupuestoId)
            .Select(item => new { item.Codigo, item.Id, item.ItemOrigenId })
            .ToListAsync();
        return filas.ToDictionary(item => item.Codigo, item => (item.Id, item.ItemOrigenId));
    }

    private async Task<(int Numero, int LineaId)> ActaConLineaAsync(
        int obraId,
        int conceptoId,
        int itemId,
        bool? aprobado,
        int? revisadaPorId,
        decimal cantidad = 1,
        decimal precio = 100,
        int tipoUsuarioId = 1)
    {
        if (!await _context.Arquitectos.AnyAsync())
        {
            _context.AddRange(
                new Arquitecto { Nombre = "Arq" },
                new Revisor { Nombre = "Rev" },
                new Contratista { Nombre = "Con" });
            await _context.SaveChangesAsync();
        }

        var acta = new Acta
        {
            FechaInicial = new DateOnly(2026, 3, 1),
            FechaFinal = new DateOnly(2026, 3, 10),
            ArquitectoId = await _context.Arquitectos.Select(item => item.Id).FirstAsync(),
            RevisorId = await _context.Revisores.Select(item => item.Id).FirstAsync(),
            ContratistaId = await _context.Contratistas.Select(item => item.Id).FirstAsync(),
            FechaRegistro = DateTime.UtcNow,
            Detalles =
            [
                new ActaDetalle
                {
                    ConstruccionId = obraId,
                    ConceptoId = conceptoId,
                    UnidadMedidaId = _unidadM2,
                    PresupuestoItemId = itemId,
                    Cantidad = cantidad,
                    Precio = precio,
                    Descripcion = "Ejecutado",
                    TipoUsuarioId = tipoUsuarioId,
                    Aprobado = aprobado,
                    RevisadaPorId = revisadaPorId,
                    RevisadaEn = revisadaPorId is null ? null : DateTime.UtcNow
                }
            ]
        };
        _context.Actas.Add(acta);
        await _context.SaveChangesAsync();
        return (acta.NumeroActa, acta.Detalles.Single().Id);
    }

    private async Task<int> OrdenConLineaAsync(int obraId, int itemId)
    {
        var proveedor = new Proveedor { Nombre = "Proveedor" };
        var insumo = new Insumo { Descripcion = "Cemento", Tipo = TipoInsumo.Material, FechaPrecio = DateTime.UtcNow };
        _context.AddRange(proveedor, insumo);
        await _context.SaveChangesAsync();
        var orden = new OrdenCompra
        {
            Numero = 1,
            ProveedorId = proveedor.Id,
            ConstruccionId = obraId,
            Fecha = new DateOnly(2026, 3, 1),
            FechaRegistro = DateTime.UtcNow,
            Detalles =
            [
                new OrdenCompraDetalle
                {
                    ConstruccionId = obraId,
                    InsumoId = insumo.Id,
                    Cantidad = 1,
                    PrecioPactado = 10,
                    Descripcion = "Cemento",
                    Subtotal = 10,
                    PresupuestoItemId = itemId
                }
            ]
        };
        _context.OrdenesCompra.Add(orden);
        await _context.SaveChangesAsync();
        return orden.Detalles.Single().Id;
    }

    private LineaActaSolicitud Linea(int obraId, int conceptoId, int itemId, int? lineaId, string descripcion) =>
        new()
        {
            Id = lineaId,
            ConstruccionId = obraId,
            ConceptoId = conceptoId,
            UnidadMedidaId = _unidadM2,
            Cantidad = 1,
            Precio = 100,
            Descripcion = descripcion,
            TipoUsuarioId = PerfilesUsuario.Contratista,
            PresupuestoItemId = itemId
        };

    private PresupuestoSolicitud Solicitud(
        int obraId,
        decimal administracion,
        decimal utilidad,
        decimal iva,
        MedicionSolicitud medicion,
        ItemPresupuestoSolicitud? extra = null,
        int? primerId = null)
    {
        var primero = new ItemPresupuestoSolicitud
        {
            Id = primerId,
            Codigo = "1.01",
            Descripcion = "Muro",
            Unidad = "m2",
            UnidadMedidaId = _unidadM2,
            ValorMaterialUnitario = 10,
            Mediciones = [medicion]
        };
        var items = new List<ItemPresupuestoSolicitud> { primero };
        if (extra is not null)
        {
            items.Add(extra);
        }

        return new PresupuestoSolicitud
        {
            ConstruccionId = obraId,
            Nombre = "Prueba",
            AreaConstruidaM2 = 10,
            PctImprevistos = 0.05m,
            PctIncremento = 0.07m,
            PctAdministracion = administracion,
            PctUtilidad = utilidad,
            PctIvaUtilidad = iva,
            Capitulos = [new CapituloPresupuestoSolicitud { Numero = 1, Nombre = "Capítulo", Items = items }]
        };
    }

    private static MedicionSolicitud Medicion() => new() { Ubicacion = "Sala", Veces = 2, Largo = 3, Alto = 4 };

    public void Dispose()
    {
        _context.Dispose();
        _conexion.Dispose();
    }
}
