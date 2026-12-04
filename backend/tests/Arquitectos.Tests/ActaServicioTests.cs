using System.Data.Common;
using Arquitectos.Application.Actas;
using Arquitectos.Domain.Entidades;
using Arquitectos.Infrastructure.Actas;
using Arquitectos.Infrastructure.Auditoria;
using Arquitectos.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http;
using QuestPDF.Infrastructure;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Arquitectos.Tests;

public sealed class ActaServicioTests : IDisposable
{
    private readonly SqliteConnection _conexion;
    private readonly ArquitectosDbContext _context;
    private readonly ActaServicio _servicio;
    private readonly CapturaSql _captura = new();

    public ActaServicioTests()
    {
        _conexion = new SqliteConnection("Data Source=:memory:");
        _conexion.Open();
        var opciones = new DbContextOptionsBuilder<ArquitectosDbContext>()
            .UseSqlite(_conexion)
            .AddInterceptors(_captura)
            .Options;
        _context = new ArquitectosDbContext(opciones);
        _context.Database.EnsureCreated();
        _servicio = new ActaServicio(_context);
    }

    [Fact]
    public async Task Una_linea_puede_omitir_unidad_material_y_descripcion()
    {
        var catalogos = await SembrarCatalogosAsync();
        var solicitud = Solicitud(catalogos);
        solicitud.Detalles[0].UnidadMedidaId = null;
        solicitud.Detalles[0].InsumoId = null;
        solicitud.Detalles[0].Descripcion = "";

        var creada = await _servicio.CrearAsync(solicitud, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var acta = await _servicio.ObtenerAsync(creada.Valor!.NumeroActa, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var linea = acta.Valor!.Detalles.Single();

        Assert.Null(linea.UnidadMedidaId);
        Assert.Equal("", linea.UnidadMedida);
        Assert.Null(linea.InsumoId);
        Assert.Equal("", linea.Descripcion);
    }

    [Fact]
    public async Task LineaNueva_QuedaPendiente()
    {
        var catalogos = await SembrarCatalogosAsync();
        var creada = await _servicio.CrearAsync(Solicitud(catalogos), SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var acta = await _servicio.ObtenerAsync(creada.Valor!.NumeroActa, SemillaInicial.UsuarioAdminId, CancellationToken.None);

        Assert.Equal(EstadoActa.Ok, creada.Estado);
        Assert.Null(Assert.Single(acta.Valor!.Detalles).Aprobado);
        Assert.Equal(0m, acta.Valor.Total);
        Assert.Equal(200m, acta.Valor.TotalPendiente);
    }

    [Fact]
    public async Task AdministradorEditaPrecio_LineaAprobada_VuelveAPendiente()
    {
        var catalogos = await SembrarCatalogosAsync();
        var creada = await _servicio.CrearAsync(Solicitud(catalogos), SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var numero = creada.Valor!.NumeroActa;
        var linea = (await _servicio.ObtenerAsync(numero, SemillaInicial.UsuarioAdminId, CancellationToken.None)).Valor!.Detalles.Single();
        var detalle = await _context.ActaDetalles.SingleAsync(item => item.Id == linea.Id);
        detalle.Aprobado = true;
        detalle.RevisadaPorId = SemillaInicial.UsuarioAdminId;
        detalle.RevisadaEn = DateTime.UtcNow;
        await _context.SaveChangesAsync();

        var servicio = new ActaServicio(_context, new AuditoriaServicio(_context, new HttpContextAccessor()));
        var vigente = await servicio.ObtenerAsync(numero, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var solicitud = Solicitud(catalogos);
        solicitud.RowVersion = vigente.Valor!.RowVersion;
        solicitud.Detalles[0].Id = linea.Id;
        solicitud.Detalles[0].Precio = 150;

        var actualizada = await servicio.ActualizarAsync(numero, solicitud, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var guardada = await _context.ActaDetalles.AsNoTracking().SingleAsync(item => item.Id == linea.Id);
        var auditoria = await _context.Auditorias.SingleAsync(registro =>
            registro.Accion == AccionAuditoria.Modificar
            && registro.CambiosJson != null
            && registro.CambiosJson.Contains("Pendiente"));

        Assert.Equal(EstadoActa.Ok, actualizada.Estado);
        Assert.Null(actualizada.Valor!.Detalles.Single().Aprobado);
        Assert.Equal(150m, guardada.Precio);
        Assert.Null(guardada.Aprobado);
        Assert.Null(guardada.RevisadaPorId);
        Assert.Null(guardada.RevisadaEn);
        Assert.Contains("100", auditoria.CambiosJson);
        Assert.Contains("150", auditoria.CambiosJson);
    }

    [Fact]
    public async Task El_total_es_la_suma_de_cantidad_por_precio()
    {
        var catalogos = await SembrarCatalogosAsync();
        var solicitud = Solicitud(catalogos);
        solicitud.Detalles.Add(new LineaActaSolicitud
        {
            ConstruccionId = catalogos.ConstruccionId,
            ConceptoId = catalogos.ConceptoId,
            UnidadMedidaId = catalogos.UnidadMedidaId,
            Cantidad = 1,
            Precio = 50,
            Descripcion = "Repello"
        });

        var creada = await _servicio.CrearAsync(solicitud, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var consulta = await _servicio.ConsultarAsync(
            new DateOnly(2026, 11, 1),
            new DateOnly(2026, 11, 30),
            catalogos.ArquitectoId,
            null,
            null,
            null,
            null,
            SemillaInicial.UsuarioAdminId,
            CancellationToken.None);
        var acta = await _servicio.ObtenerAsync(creada.Valor!.NumeroActa, SemillaInicial.UsuarioAdminId, CancellationToken.None);

        Assert.Equal(EstadoActa.Ok, creada.Estado);
        Assert.Equal(0m, consulta.Valor!.TotalGeneral);
        Assert.Equal(0m, consulta.Valor.Items.Single().Total);
        Assert.Equal(0m, acta.Valor!.Total);
        Assert.Equal(250m, acta.Valor.TotalPendiente);
        Assert.All(acta.Valor.Detalles, detalle => Assert.Null(detalle.Aprobado));
        Assert.Equal(200m, acta.Valor.Detalles[0].Subtotal);
        Assert.Equal(50m, acta.Valor.Detalles[1].Subtotal);
        Assert.Equal(SemillaInicial.UsuarioAdminId, acta.Valor.UsuarioRegistroId);
    }

    [Fact]
    public async Task Rechaza_fechas_invalidas_sin_guardar_el_acta()
    {
        var catalogos = await SembrarCatalogosAsync();
        var solicitud = Solicitud(catalogos);
        solicitud.FechaFinal = solicitud.FechaInicial.AddDays(-1);

        var creada = await _servicio.CrearAsync(solicitud, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var consulta = await _servicio.ConsultarAsync(
            solicitud.FechaInicial,
            solicitud.FechaFinal,
            catalogos.ArquitectoId,
            null,
            null,
            null,
            null,
            SemillaInicial.UsuarioAdminId,
            CancellationToken.None);

        Assert.Equal(EstadoActa.Invalido, creada.Estado);
        Assert.Equal(CrearActaValidador.MensajeFechas, creada.Mensaje);
        Assert.Equal(EstadoActa.Invalido, consulta.Estado);
        Assert.Equal(CrearActaValidador.MensajeFechas, consulta.Mensaje);
        Assert.Equal(0, await _context.Actas.CountAsync());
    }

    [Fact]
    public async Task Crea_un_acta_sin_items()
    {
        var catalogos = await SembrarCatalogosAsync();
        var solicitud = Solicitud(catalogos);
        solicitud.Detalles = [];

        var creada = await _servicio.CrearAsync(solicitud, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var acta = await _servicio.ObtenerAsync(creada.Valor!.NumeroActa, SemillaInicial.UsuarioAdminId, CancellationToken.None);

        Assert.Equal(EstadoActa.Ok, creada.Estado);
        Assert.Empty(acta.Valor!.Detalles);
        Assert.Equal(0m, acta.Valor.Total);
    }

    [Fact]
    public async Task Actualizar_conserva_el_numero_y_agrega_items()
    {
        var catalogos = await SembrarCatalogosAsync();
        var solicitud = Solicitud(catalogos);
        var creada = await _servicio.CrearAsync(solicitud, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var original = await _servicio.ObtenerAsync(creada.Valor!.NumeroActa, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var linea = original.Valor!.Detalles.Single();

        solicitud.Observacion = "Se agregó un ítem";
        solicitud.Detalles =
        [
            new LineaActaSolicitud
            {
                Id = linea.Id,
                ConstruccionId = linea.ConstruccionId,
                ConceptoId = linea.ConceptoId,
                UnidadMedidaId = linea.UnidadMedidaId,
                Cantidad = 3,
                Precio = linea.Precio,
                Descripcion = linea.Descripcion
            },
            new LineaActaSolicitud
            {
                ConstruccionId = catalogos.ConstruccionId,
                ConceptoId = catalogos.ConceptoId,
                UnidadMedidaId = catalogos.UnidadMedidaId,
                Cantidad = 4,
                Precio = 25,
                Descripcion = "Piso"
            }
        ];

        var actualizada = await _servicio.ActualizarAsync(
            creada.Valor.NumeroActa,
            solicitud,
            SemillaInicial.UsuarioAdminId,
            CancellationToken.None);

        Assert.Equal(EstadoActa.Ok, actualizada.Estado);
        Assert.Equal(creada.Valor.NumeroActa, actualizada.Valor!.NumeroActa);
        Assert.Equal(original.Valor.FechaRegistro, actualizada.Valor.FechaRegistro);
        Assert.Equal(2, actualizada.Valor.Detalles.Count);
        Assert.Equal(0m, actualizada.Valor.Total);
        Assert.Equal(400m, actualizada.Valor.TotalPendiente);
        Assert.Contains(actualizada.Valor.Detalles, detalle => detalle.Id == linea.Id && detalle.Cantidad == 3);
        Assert.Contains(actualizada.Valor.Detalles, detalle => detalle.Descripcion == "Piso");
    }

    [Fact]
    public async Task Dos_actualizaciones_con_la_misma_version_la_segunda_responde_conflicto()
    {
        var catalogos = await SembrarCatalogosAsync();
        var creada = await _servicio.CrearAsync(Solicitud(catalogos), SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var numero = creada.Valor!.NumeroActa;
        var original = await _servicio.ObtenerAsync(numero, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var linea = original.Valor!.Detalles.Single();
        var solicitud = Solicitud(catalogos);
        solicitud.RowVersion = original.Valor.RowVersion;
        solicitud.Observacion = "Primera edición";
        solicitud.Detalles[0].Id = linea.Id;

        var primera = await _servicio.ActualizarAsync(numero, solicitud, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        solicitud.Observacion = "Segunda edición";
        var segunda = await _servicio.ActualizarAsync(numero, solicitud, SemillaInicial.UsuarioAdminId, CancellationToken.None);

        Assert.Equal(EstadoActa.Ok, primera.Estado);
        Assert.NotEqual(original.Valor.RowVersion, primera.Valor!.RowVersion);
        Assert.Equal(EstadoActa.Conflicto, segunda.Estado);
    }

    [Fact]
    public async Task Actualizar_rechaza_un_item_de_otra_acta()
    {
        var catalogos = await SembrarCatalogosAsync();
        var primera = await _servicio.CrearAsync(Solicitud(catalogos), null, CancellationToken.None);
        var segunda = await _servicio.CrearAsync(Solicitud(catalogos), null, CancellationToken.None);
        var ajena = (await _servicio.ObtenerAsync(primera.Valor!.NumeroActa, SemillaInicial.UsuarioAdminId, CancellationToken.None)).Valor!.Detalles.Single();
        var solicitud = Solicitud(catalogos);
        solicitud.Detalles[0].Id = ajena.Id;

        var actualizada = await _servicio.ActualizarAsync(
            segunda.Valor!.NumeroActa,
            solicitud,
            SemillaInicial.UsuarioAdminId,
            CancellationToken.None);
        var intacta = await _servicio.ObtenerAsync(segunda.Valor.NumeroActa, SemillaInicial.UsuarioAdminId, CancellationToken.None);

        Assert.Equal(EstadoActa.Invalido, actualizada.Estado);
        var unica = Assert.Single(intacta.Valor!.Detalles);
        Assert.NotEqual(ajena.Id, unica.Id);
    }

    [Fact]
    public async Task El_contratista_agrega_su_trabajo_sin_cambiar_el_del_arquitecto()
    {
        var catalogos = await SembrarCatalogosAsync();
        var creada = await _servicio.CrearAsync(Solicitud(catalogos), SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var numero = creada.Valor!.NumeroActa;
        var usuario = new Usuario
        {
            NombreUsuario = "contratista",
            Nombre = "Usuario contratista",
            PasswordHash = "x",
            TipoUsuarioId = SemillaInicial.TipoContratistaId,
            ContratistaId = catalogos.ContratistaId
        };
        var otro = new Contratista { Nombre = "Otro contratista" };
        _context.AddRange(usuario, otro);
        await _context.SaveChangesAsync();
        var intruso = new Usuario
        {
            NombreUsuario = "intruso",
            Nombre = "Intruso",
            PasswordHash = "x",
            TipoUsuarioId = SemillaInicial.TipoContratistaId,
            ContratistaId = otro.Id
        };
        _context.Usuarios.Add(intruso);
        await _context.SaveChangesAsync();

        var original = await _servicio.ObtenerAsync(numero, usuario.Id, CancellationToken.None);
        var lineaArquitecto = original.Valor!.Detalles.Single();
        var solicitud = Solicitud(catalogos);
        solicitud.Observacion = "No debe guardarse";
        solicitud.FechaInicial = new DateOnly(2026, 1, 1);
        solicitud.Detalles =
        [
            new LineaActaSolicitud
            {
                Id = lineaArquitecto.Id,
                ConstruccionId = lineaArquitecto.ConstruccionId,
                ConceptoId = lineaArquitecto.ConceptoId,
                UnidadMedidaId = lineaArquitecto.UnidadMedidaId,
                Cantidad = 99,
                Precio = 1,
                Descripcion = "Cambio ajeno"
            },
            new LineaActaSolicitud
            {
                ConstruccionId = catalogos.ConstruccionId,
                ConceptoId = catalogos.ConceptoId,
                UnidadMedidaId = catalogos.UnidadMedidaId,
                Cantidad = 2,
                Precio = 10,
                Descripcion = "Trabajo del contratista"
            }
        ];

        var actualizada = await _servicio.ActualizarAsync(numero, solicitud, usuario.Id, CancellationToken.None);
        var listado = await _servicio.ConsultarAsync(null, null, null, null, null, null, null, usuario.Id, CancellationToken.None);
        var ajeno = await _servicio.ObtenerAsync(numero, intruso.Id, CancellationToken.None);

        Assert.Equal(EstadoActa.Ok, actualizada.Estado);
        Assert.Equal(original.Valor.Observacion, actualizada.Valor!.Observacion);
        Assert.Equal(original.Valor.FechaInicial, actualizada.Valor.FechaInicial);
        Assert.Contains(actualizada.Valor.Detalles, detalle =>
            detalle.Id == lineaArquitecto.Id &&
            detalle.Cantidad == lineaArquitecto.Cantidad &&
            detalle.TipoUsuarioId == SemillaInicial.TipoArquitectoId);
        Assert.Contains(actualizada.Valor.Detalles, detalle =>
            detalle.Descripcion == "Trabajo del contratista" &&
            detalle.TipoUsuarioId == SemillaInicial.TipoContratistaId);
        Assert.Equal(numero, listado.Valor!.Items.Single().NumeroActa);
        Assert.Equal(EstadoActa.NoEncontrado, ajeno.Estado);
    }

    [Fact]
    public async Task El_total_suma_solo_los_items_aprobados()
    {
        var catalogos = await SembrarCatalogosAsync();
        var solicitud = Solicitud(catalogos);
        solicitud.Detalles.Add(new LineaActaSolicitud
        {
            ConstruccionId = catalogos.ConstruccionId,
            ConceptoId = catalogos.ConceptoId,
            UnidadMedidaId = catalogos.UnidadMedidaId,
            Cantidad = 3,
            Precio = 50,
            Descripcion = "Segunda"
        });
        var creada = await _servicio.CrearAsync(solicitud, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var numero = creada.Valor!.NumeroActa;
        var revisor = new Usuario
        {
            NombreUsuario = "revisor",
            Nombre = "Usuario revisor",
            PasswordHash = "x",
            TipoUsuarioId = SemillaInicial.TipoRevisorId,
            RevisorId = catalogos.RevisorId
        };
        _context.Usuarios.Add(revisor);
        await _context.SaveChangesAsync();
        Assert.Equal(EstadoActa.Ok, (await _servicio.EnviarRevisionAsync(numero, SemillaInicial.UsuarioAdminId, CancellationToken.None)).Estado);

        var original = await _servicio.ObtenerAsync(numero, revisor.Id, CancellationToken.None);
        var primera = original.Valor!.Detalles.Single(detalle => detalle.Descripcion == "Muro");
        var segunda = original.Valor.Detalles.Single(detalle => detalle.Descripcion == "Segunda");
        solicitud.Detalles[0].Id = primera.Id;
        solicitud.Detalles[0].Aprobado = false;
        solicitud.Detalles[1].Id = segunda.Id;
        solicitud.Detalles[1].Aprobado = true;
        solicitud.Detalles.Add(new LineaActaSolicitud
        {
            ConstruccionId = catalogos.ConstruccionId,
            ConceptoId = catalogos.ConceptoId,
            UnidadMedidaId = catalogos.UnidadMedidaId,
            Cantidad = 1,
            Precio = 10,
            Descripcion = "No debe agregarse"
        });

        var agregado = await _servicio.ActualizarAsync(numero, solicitud, revisor.Id, CancellationToken.None);
        solicitud.Detalles.RemoveAt(2);
        var revisada = await _servicio.ActualizarAsync(numero, solicitud, revisor.Id, CancellationToken.None);
        solicitud.Detalles[1].Aprobado = false;
        var todoRechazado = await _servicio.ActualizarAsync(numero, solicitud, revisor.Id, CancellationToken.None);
        var listado = await _servicio.ConsultarAsync(null, null, null, null, null, null, null, SemillaInicial.UsuarioAdminId, CancellationToken.None);

        Assert.Equal(CrearActaValidador.MensajeRevisorAgrega, agregado.Mensaje);
        Assert.Equal(150m, revisada.Valor!.Total);
        Assert.Equal(0m, revisada.Valor.Detalles.Single(detalle => detalle.Id == primera.Id).Subtotal);
        Assert.Equal(150m, revisada.Valor.Detalles.Single(detalle => detalle.Id == segunda.Id).Subtotal);
        Assert.Equal(primera.Cantidad, revisada.Valor.Detalles.Single(detalle => detalle.Id == primera.Id).Cantidad);
        Assert.Equal(0m, todoRechazado.Valor!.Total);
        Assert.Equal(0m, listado.Valor!.Items.Single().Total);
        Assert.Equal(0m, listado.Valor.TotalGeneral);
    }

    [Fact]
    public async Task Un_acta_cerrada_no_admite_cambios_hasta_que_el_administrador_la_abre()
    {
        var catalogos = await SembrarCatalogosAsync();
        var creada = await _servicio.CrearAsync(Solicitud(catalogos), SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var numero = creada.Valor!.NumeroActa;
        var arquitecto = new Usuario
        {
            NombreUsuario = "arquitecto",
            Nombre = "Usuario arquitecto",
            PasswordHash = "x",
            TipoUsuarioId = SemillaInicial.TipoArquitectoId,
            ArquitectoId = catalogos.ArquitectoId
        };
        _context.Usuarios.Add(arquitecto);
        await _context.SaveChangesAsync();

        var servicio = new ActaServicio(_context, new AuditoriaServicio(_context, new HttpContextAccessor()));
        var enviada = await servicio.EnviarRevisionAsync(numero, arquitecto.Id, CancellationToken.None);
        var linea = (await servicio.ObtenerAsync(numero, SemillaInicial.UsuarioAdminId, CancellationToken.None)).Valor!.Detalles.Single();
        var revisor = new Usuario
        {
            NombreUsuario = "revisor.cierre",
            Nombre = "Revisor cierre",
            PasswordHash = "x",
            TipoUsuarioId = SemillaInicial.TipoRevisorId,
            RevisorId = catalogos.RevisorId
        };
        _context.Usuarios.Add(revisor);
        await _context.SaveChangesAsync();
        var operaciones = new OperacionesLineaActa(_context, new AuditoriaServicio(_context, new HttpContextAccessor()));
        var version = Convert.ToBase64String((await _context.ActaDetalles.AsNoTracking().SingleAsync(item => item.Id == linea.Id)).RowVersion);
        Assert.Equal(EstadoActa.Ok, (await operaciones.RevisarAsync(numero, linea.Id, version, true, new ActorActa(revisor.Id, SemillaInicial.TipoRevisorId, null, null, catalogos.RevisorId), CancellationToken.None)).Estado);
        Assert.Equal(EstadoActa.Ok, (await servicio.TerminarRevisionAsync(numero, revisor.Id, CancellationToken.None)).Estado);
        var cerrada = await servicio.CambiarCierreAsync(numero, true, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var intentoAjeno = await servicio.CambiarCierreAsync(numero, false, arquitecto.Id, CancellationToken.None);
        var solicitud = Solicitud(catalogos);
        solicitud.Detalles[0].Id = cerrada.Valor!.Detalles.Single().Id;
        solicitud.Detalles.Add(new LineaActaSolicitud
        {
            ConstruccionId = catalogos.ConstruccionId,
            ConceptoId = catalogos.ConceptoId,
            Cantidad = 1,
            Precio = 10,
            Descripcion = "No debe agregarse"
        });
        var bloqueada = await servicio.ActualizarAsync(numero, solicitud, arquitecto.Id, CancellationToken.None);
        var abierta = await servicio.CambiarCierreAsync(numero, false, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var sigueBloqueada = await servicio.ActualizarAsync(numero, solicitud, arquitecto.Id, CancellationToken.None);

        Assert.Equal(EstadoActa.Ok, enviada.Estado);
        Assert.True(cerrada.Valor!.Cerrada);
        Assert.Equal(EtapaActa.Cerrada, cerrada.Valor.Etapa);
        Assert.Equal("Solo el administrador puede cerrar o abrir el acta.", intentoAjeno.Mensaje);
        Assert.Equal(CrearActaValidador.MensajeCerrada, bloqueada.Mensaje);
        Assert.Equal(EtapaActa.Revisada, abierta.Valor!.Etapa);
        Assert.Equal(CrearActaValidador.MensajeRevisada, sigueBloqueada.Mensaje);
    }

    [Fact]
    public async Task EditarLinea_FueraDeBorrador_Rechazada()
    {
        var catalogos = await SembrarCatalogosAsync();
        var numero = (await _servicio.CrearAsync(Solicitud(catalogos), SemillaInicial.UsuarioAdminId, CancellationToken.None)).Valor!.NumeroActa;
        var arquitecto = await UsuarioDeActaAsync("arq.etapa", SemillaInicial.TipoArquitectoId, catalogos.ArquitectoId);
        Assert.Equal(EstadoActa.Ok, (await _servicio.EnviarRevisionAsync(numero, arquitecto, CancellationToken.None)).Estado);
        var solicitud = Solicitud(catalogos);
        solicitud.Detalles[0].Id = (await _servicio.ObtenerAsync(numero, arquitecto, CancellationToken.None)).Valor!.Detalles.Single().Id;

        var editada = await _servicio.ActualizarAsync(numero, solicitud, arquitecto, CancellationToken.None);

        Assert.Equal(CrearActaValidador.MensajeEnRevision, editada.Mensaje);
    }

    [Theory]
    [InlineData(EtapaActa.Revisada, CrearActaValidador.MensajeRevisada)]
    [InlineData(EtapaActa.Cerrada, CrearActaValidador.MensajeCerrada)]
    public async Task EditarLinea_ActaRevisadaOCerrada_Rechazada(EtapaActa etapa, string mensaje)
    {
        var catalogos = await SembrarCatalogosAsync();
        var numero = (await _servicio.CrearAsync(Solicitud(catalogos), SemillaInicial.UsuarioAdminId, CancellationToken.None)).Valor!.NumeroActa;
        var acta = await _context.Actas.Include(item => item.Detalles).SingleAsync(item => item.NumeroActa == numero);
        acta.Etapa = etapa;
        await _context.SaveChangesAsync();
        var solicitud = Solicitud(catalogos);
        solicitud.Detalles[0].Id = acta.Detalles.Single().Id;

        var editada = await _servicio.ActualizarAsync(numero, solicitud, SemillaInicial.UsuarioAdminId, CancellationToken.None);

        Assert.Equal(mensaje, editada.Mensaje);
    }

    [Fact]
    public async Task EnviarRevision_SinLineas_Rechazada_Y_ConLineas_PasaAEnRevision()
    {
        var catalogos = await SembrarCatalogosAsync();
        var vacia = Solicitud(catalogos);
        vacia.Detalles.Clear();
        var sinLineas = (await _servicio.CrearAsync(vacia, SemillaInicial.UsuarioAdminId, CancellationToken.None)).Valor!.NumeroActa;
        var conLineas = (await _servicio.CrearAsync(Solicitud(catalogos), SemillaInicial.UsuarioAdminId, CancellationToken.None)).Valor!.NumeroActa;
        var servicio = ServicioConAuditoria();

        var rechazada = await servicio.EnviarRevisionAsync(sinLineas, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var enviada = await servicio.EnviarRevisionAsync(conLineas, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var auditoria = await _context.Auditorias.SingleAsync(registro => registro.Accion == AccionAuditoria.CambiarEtapa);

        Assert.Equal(CrearActaValidador.MensajeSinItems, rechazada.Mensaje);
        Assert.Equal(EtapaActa.EnRevision, enviada.Valor!.Etapa);
        Assert.Contains("EnRevision", auditoria.CambiosJson);
    }

    [Fact]
    public async Task RevisarLinea_FueraDeRevision_Rechazada()
    {
        var catalogos = await SembrarCatalogosAsync();
        var numero = (await _servicio.CrearAsync(Solicitud(catalogos), SemillaInicial.UsuarioAdminId, CancellationToken.None)).Valor!.NumeroActa;
        var revisor = await UsuarioDeActaAsync("rev.etapa", SemillaInicial.TipoRevisorId, catalogos.RevisorId);
        var linea = (await _servicio.ObtenerAsync(numero, revisor, CancellationToken.None)).Valor!.Detalles.Single();
        var version = Convert.ToBase64String((await _context.ActaDetalles.AsNoTracking().SingleAsync(item => item.Id == linea.Id)).RowVersion);
        var operaciones = new OperacionesLineaActa(_context, new AuditoriaServicio(_context, new HttpContextAccessor()));

        var revisada = await operaciones.RevisarAsync(
            numero, linea.Id, version, true, new ActorActa(revisor, SemillaInicial.TipoRevisorId, null, null, catalogos.RevisorId), CancellationToken.None);

        Assert.Equal(CrearActaValidador.MensajeNoEnRevision, revisada.Mensaje);
    }

    [Fact]
    public async Task Devolver_ExigeComentario_Y_VuelveABorrador()
    {
        var catalogos = await SembrarCatalogosAsync();
        var numero = (await _servicio.CrearAsync(Solicitud(catalogos), SemillaInicial.UsuarioAdminId, CancellationToken.None)).Valor!.NumeroActa;
        var revisor = await UsuarioDeActaAsync("rev.devuelve", SemillaInicial.TipoRevisorId, catalogos.RevisorId);
        var servicio = ServicioConAuditoria();
        Assert.Equal(EstadoActa.Ok, (await servicio.EnviarRevisionAsync(numero, SemillaInicial.UsuarioAdminId, CancellationToken.None)).Estado);

        var corta = await servicio.DevolverAsync(numero, "corta", revisor, CancellationToken.None);
        var devuelta = await servicio.DevolverAsync(numero, "Falta el detalle del muro", revisor, CancellationToken.None);

        Assert.Equal(CrearActaValidador.MensajeComentario, corta.Mensaje);
        Assert.Equal(EtapaActa.Borrador, devuelta.Valor!.Etapa);
        Assert.Equal("Falta el detalle del muro", devuelta.Valor.ComentarioDevolucion);
        Assert.Contains(
            await _context.Auditorias.Where(registro => registro.Accion == AccionAuditoria.CambiarEtapa).ToListAsync(),
            registro => registro.CambiosJson != null && registro.CambiosJson.Contains("Borrador"));
    }

    [Fact]
    public async Task TerminarRevision_ConPendientes_Rechazada_Y_SinPendientes_PasaARevisada()
    {
        var catalogos = await SembrarCatalogosAsync();
        var numero = (await _servicio.CrearAsync(Solicitud(catalogos), SemillaInicial.UsuarioAdminId, CancellationToken.None)).Valor!.NumeroActa;
        var revisor = await UsuarioDeActaAsync("rev.termina", SemillaInicial.TipoRevisorId, catalogos.RevisorId);
        var servicio = ServicioConAuditoria();
        Assert.Equal(EstadoActa.Ok, (await servicio.EnviarRevisionAsync(numero, SemillaInicial.UsuarioAdminId, CancellationToken.None)).Estado);

        var pendiente = await servicio.TerminarRevisionAsync(numero, revisor, CancellationToken.None);
        var linea = (await servicio.ObtenerAsync(numero, revisor, CancellationToken.None)).Valor!.Detalles.Single();
        var version = Convert.ToBase64String((await _context.ActaDetalles.AsNoTracking().SingleAsync(item => item.Id == linea.Id)).RowVersion);
        var operaciones = new OperacionesLineaActa(_context, new AuditoriaServicio(_context, new HttpContextAccessor()));
        Assert.Equal(EstadoActa.Ok, (await operaciones.RevisarAsync(
            numero, linea.Id, version, true, new ActorActa(revisor, SemillaInicial.TipoRevisorId, null, null, catalogos.RevisorId), CancellationToken.None)).Estado);
        var terminada = await servicio.TerminarRevisionAsync(numero, revisor, CancellationToken.None);
        var admin = await servicio.TerminarRevisionAsync(numero, SemillaInicial.UsuarioAdminId, CancellationToken.None);

        Assert.Equal(CrearActaValidador.MensajePendientes(1), pendiente.Mensaje);
        Assert.Equal(EtapaActa.Revisada, terminada.Valor!.Etapa);
        Assert.Equal("Solo el revisor puede terminar la revisión.", admin.Mensaje);
    }

    [Fact]
    public async Task Cerrar_SoloDesdeRevisada_Y_Reabrir_VuelveARevisada()
    {
        var catalogos = await SembrarCatalogosAsync();
        var numero = (await _servicio.CrearAsync(Solicitud(catalogos), SemillaInicial.UsuarioAdminId, CancellationToken.None)).Valor!.NumeroActa;
        var servicio = ServicioConAuditoria();

        var pronto = await servicio.CambiarCierreAsync(numero, true, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        Assert.Equal(EstadoActa.Ok, (await servicio.EnviarRevisionAsync(numero, SemillaInicial.UsuarioAdminId, CancellationToken.None)).Estado);
        var revisor = await UsuarioDeActaAsync("rev.cierra", SemillaInicial.TipoRevisorId, catalogos.RevisorId);
        var linea = (await servicio.ObtenerAsync(numero, revisor, CancellationToken.None)).Valor!.Detalles.Single();
        var version = Convert.ToBase64String((await _context.ActaDetalles.AsNoTracking().SingleAsync(item => item.Id == linea.Id)).RowVersion);
        var operaciones = new OperacionesLineaActa(_context, new AuditoriaServicio(_context, new HttpContextAccessor()));
        Assert.Equal(EstadoActa.Ok, (await operaciones.RevisarAsync(
            numero, linea.Id, version, true, new ActorActa(revisor, SemillaInicial.TipoRevisorId, null, null, catalogos.RevisorId), CancellationToken.None)).Estado);
        Assert.Equal(EstadoActa.Ok, (await servicio.TerminarRevisionAsync(numero, revisor, CancellationToken.None)).Estado);
        var cerrada = await servicio.CambiarCierreAsync(numero, true, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var reabierta = await servicio.CambiarCierreAsync(numero, false, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var etapas = await _context.Auditorias.CountAsync(registro => registro.Accion == AccionAuditoria.CambiarEtapa);

        Assert.Equal(CrearActaValidador.MensajeSoloRevisada, pronto.Mensaje);
        Assert.Equal(EtapaActa.Cerrada, cerrada.Valor!.Etapa);
        Assert.Equal(EtapaActa.Revisada, reabierta.Valor!.Etapa);
        Assert.True(etapas >= 4);
    }

    [Fact]
    public async Task La_consulta_filtra_por_construccion_contratista_y_estado()
    {
        var catalogos = await SembrarCatalogosAsync();
        var otraObra = new Construccion { Descripcion = "Otra obra", Propietario = "Otro" };
        var otroContratista = new Contratista { Nombre = "Otro contratista" };
        var otroRevisor = new Revisor { Nombre = "Otro revisor" };
        _context.AddRange(otraObra, otroContratista, otroRevisor);
        await _context.SaveChangesAsync();

        var incluida = Solicitud(catalogos);
        var creada = await _servicio.CrearAsync(incluida, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var cerrada = await _context.Actas.SingleAsync(acta => acta.NumeroActa == creada.Valor!.NumeroActa);
        cerrada.Etapa = EtapaActa.Cerrada;
        await _context.SaveChangesAsync();

        var otra = Solicitud(catalogos);
        otra.ContratistaId = otroContratista.Id;
        otra.RevisorId = otroRevisor.Id;
        otra.Detalles[0].ConstruccionId = otraObra.Id;
        otra.Detalles[0].Descripcion = "Otra";
        var creadaOtra = await _servicio.CrearAsync(otra, SemillaInicial.UsuarioAdminId, CancellationToken.None);

        var porObra = await Consultar(incluida, null, null, null, catalogos.ConstruccionId, null);
        var porContratista = await Consultar(incluida, null, null, catalogos.ContratistaId, null, null);
        var porRevisor = await Consultar(incluida, null, catalogos.RevisorId, null, null, null);
        var abiertas = await Consultar(incluida, null, null, null, null, false);
        var cerradas = await Consultar(incluida, null, null, null, null, true);

        Assert.Equal(creada.Valor.NumeroActa, porObra.Items.Single().NumeroActa);
        Assert.Equal(creada.Valor.NumeroActa, porContratista.Items.Single().NumeroActa);
        Assert.Equal(creada.Valor.NumeroActa, porRevisor.Items.Single().NumeroActa);
        Assert.Equal(creadaOtra.Valor!.NumeroActa, abiertas.Items.Single().NumeroActa);
        Assert.Equal(creada.Valor.NumeroActa, cerradas.Items.Single().NumeroActa);
    }

    [Fact]
    public async Task El_informe_detallado_incluye_el_acta_y_el_agrupado_suma_el_item()
    {
        var catalogos = await SembrarCatalogosAsync();
        var primera = Solicitud(catalogos);
        var creada = await _servicio.CrearAsync(primera, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var segunda = Solicitud(catalogos);
        segunda.Detalles[0].Cantidad = 3;
        segunda.Detalles[0].Descripcion = "Muro dos";
        var creadaOtra = await _servicio.CrearAsync(segunda, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var revisadas = await _context.ActaDetalles
            .Where(detalle => detalle.NumeroActa == creada.Valor!.NumeroActa || detalle.NumeroActa == creadaOtra.Valor!.NumeroActa)
            .ToListAsync();
        foreach (var detalle in revisadas)
        {
            detalle.Aprobado = true;
        }

        await _context.SaveChangesAsync();
        var otraObra = new Construccion { Descripcion = "Obra ajena", Propietario = "Otro" };
        _context.Add(otraObra);
        await _context.SaveChangesAsync();
        var acta = await _context.Actas.Include(item => item.Detalles)
            .SingleAsync(item => item.NumeroActa == creada.Valor!.NumeroActa);
        acta.Detalles.Add(new ActaDetalle
        {
            ConstruccionId = catalogos.ConstruccionId,
            ConceptoId = catalogos.ConceptoId,
            UnidadMedidaId = catalogos.UnidadMedidaId,
            Cantidad = 10,
            Precio = 100,
            Descripcion = "Rechazado",
            Aprobado = false,
            TipoUsuarioId = SemillaInicial.TipoArquitectoId
        });
        acta.Detalles.Add(new ActaDetalle
        {
            ConstruccionId = otraObra.Id,
            ConceptoId = catalogos.ConceptoId,
            UnidadMedidaId = catalogos.UnidadMedidaId,
            Cantidad = 7,
            Precio = 100,
            Descripcion = "Otra obra",
            TipoUsuarioId = SemillaInicial.TipoArquitectoId
        });
        await _context.SaveChangesAsync();

        var detallado = await ConsultarItems(primera, catalogos.ConstruccionId, false);
        var agrupado = await ConsultarItems(primera, catalogos.ConstruccionId, true);

        Assert.Equal(3, detallado.Items.Count);
        Assert.Equal(new[] { 300m, 200m, 0m }, detallado.Items.Select(item => item.Subtotal));
        Assert.Equal(creadaOtra.Valor!.NumeroActa, detallado.Items[0].NumeroActa);
        Assert.Equal(creada.Valor!.NumeroActa, detallado.Items[1].NumeroActa);
        Assert.Equal("Rechazado", detallado.Items[2].Descripcion);
        Assert.Contains(detallado.Items, item => item.NumeroActa == creada.Valor!.NumeroActa && item.Cantidad == 2 && item.Aprobado == true);
        Assert.Contains(detallado.Items, item => item.NumeroActa == creadaOtra.Valor!.NumeroActa && item.Descripcion == "Muro dos");
        Assert.Contains(detallado.Items, item => item.Descripcion == "Rechazado" && item.Aprobado == false && item.Subtotal == 0);
        Assert.Equal(500m, detallado.Total);
        var encabezado = detallado.Encabezado ?? [];
        Assert.Contains("Construcción: Obra prueba", encabezado);
        Assert.Contains("Del 01/11/2026 al 09/11/2026", encabezado);
        Assert.True(detallado.OcultarConstruccion);
        var porCantidad = await ConsultarItems(primera, catalogos.ConstruccionId, false, "cantidad", true);
        Assert.Equal(new[] { 10m, 3m, 2m }, porCantidad.Items.Select(item => item.Cantidad));
        Assert.Equal(2, agrupado.Items.Count);
        Assert.All(agrupado.Items, item => Assert.Null(item.NumeroActa));
        var aprobado = Assert.Single(agrupado.Items, item => item.Aprobado == true);
        var rechazado = Assert.Single(agrupado.Items, item => item.Aprobado == false);
        Assert.Equal(5m, aprobado.Cantidad);
        Assert.Equal(500m, aprobado.Subtotal);
        Assert.Equal(10m, rechazado.Cantidad);
        Assert.Equal(0m, rechazado.Subtotal);
        Assert.Equal(500m, agrupado.Total);

        var porActa = await ConsultarItems(primera, catalogos.ConstruccionId, true, romperPorActa: true);
        Assert.Equal(3, porActa.Items.Count);
        Assert.All(porActa.Items, item => Assert.NotNull(item.NumeroActa));
        Assert.Equal(creadaOtra.Valor!.NumeroActa, porActa.Items[0].NumeroActa);
        Assert.Equal(300m, porActa.Items.Where(item => item.NumeroActa == creadaOtra.Valor!.NumeroActa).Sum(item => item.Subtotal));
        Assert.Equal(200m, porActa.Items.Where(item => item.NumeroActa == creada.Valor!.NumeroActa).Sum(item => item.Subtotal));
        Assert.Equal(500m, porActa.Total);

        var porMaterial = await _servicio.ConsultarMaterialesAsync(
            primera.FechaInicial,
            primera.FechaFinal,
            null,
            null,
            null,
            catalogos.ConstruccionId,
            null,
            null,
            SemillaInicial.UsuarioAdminId,
            CancellationToken.None);
        Assert.Equal(EstadoActa.Ok, porMaterial.Estado);
        Assert.Empty(porMaterial.Valor!.Items);
        Assert.Equal(0m, porMaterial.Valor.Total);

        QuestPDF.Settings.License = LicenseType.Community;
        var pdfDetallado = await ImprimirItems(primera, catalogos.ConstruccionId, false);
        var pdfAgrupado = await ImprimirItems(primera, catalogos.ConstruccionId, true);
        var pdfPorActa = await ImprimirItems(primera, catalogos.ConstruccionId, false, true);
        Assert.True(pdfDetallado.Length > 500);
        Assert.True(pdfAgrupado.Length > 500);
        Assert.True(pdfPorActa.Length > 500);
    }

    [Fact]
    public async Task El_informe_por_materiales_suma_cantidades_y_promedia_el_precio()
    {
        var catalogos = await SembrarCatalogosAsync();
        var cemento = new Insumo
        {
            Codigo = "MAT-001",
            Descripcion = "Cemento gris 50 kg",
            Tipo = TipoInsumo.Material,
            UnidadCompra = "und",
            UnidadUso = "und",
            CantidadPorUnidad = 1,
            FechaPrecio = DateTime.UtcNow
        };
        _context.Add(cemento);
        await _context.SaveChangesAsync();
        var solicitud = Solicitud(catalogos);
        solicitud.Detalles =
        [
            new LineaActaSolicitud
            {
                ConstruccionId = catalogos.ConstruccionId,
                ConceptoId = catalogos.ConceptoId,
                UnidadMedidaId = catalogos.UnidadMedidaId,
                InsumoId = cemento.Id,
                Cantidad = 2,
                Precio = 100,
                Descripcion = "Primera"
            },
            new LineaActaSolicitud
            {
                ConstruccionId = catalogos.ConstruccionId,
                ConceptoId = catalogos.ConceptoId,
                UnidadMedidaId = catalogos.UnidadMedidaId,
                InsumoId = cemento.Id,
                Cantidad = 3,
                Precio = 200,
                Descripcion = "Segunda"
            },
            new LineaActaSolicitud
            {
                ConstruccionId = catalogos.ConstruccionId,
                ConceptoId = catalogos.ConceptoId,
                UnidadMedidaId = catalogos.UnidadMedidaId,
                InsumoId = cemento.Id,
                Cantidad = 10,
                Precio = 100,
                Descripcion = "Rechazado",
                Aprobado = false
            }
        ];

        var creada = await _servicio.CrearAsync(solicitud, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        Assert.Equal(EstadoActa.Ok, creada.Estado);
        var lineas = await _context.ActaDetalles.Where(detalle => detalle.NumeroActa == creada.Valor!.NumeroActa).ToListAsync();
        foreach (var detalle in lineas)
        {
            detalle.Aprobado = detalle.Descripcion != "Rechazado";
        }

        await _context.SaveChangesAsync();

        var informe = await _servicio.ConsultarMaterialesAsync(
            solicitud.FechaInicial,
            solicitud.FechaFinal,
            null,
            null,
            null,
            catalogos.ConstruccionId,
            null,
            null,
            SemillaInicial.UsuarioAdminId,
            CancellationToken.None);

        Assert.Equal(EstadoActa.Ok, informe.Estado);
        Assert.Equal(2, informe.Valor!.Items.Count);
        var aprobado = Assert.Single(informe.Valor.Items, item => item.Aprobado == true);
        var rechazadoInforme = Assert.Single(informe.Valor.Items, item => item.Aprobado == false);
        Assert.Equal("MAT-001", aprobado.Codigo);
        Assert.Equal("Cemento gris 50 kg", aprobado.Material);
        Assert.Equal(5m, aprobado.Cantidad);
        Assert.Equal(160m, aprobado.Precio);
        Assert.Equal(0m, rechazadoInforme.Subtotal);
        Assert.NotEqual(15m, aprobado.Cantidad);
        Assert.NotEqual(120m, aprobado.Precio);
        Assert.Equal(800m, aprobado.Subtotal);
        Assert.Equal(800m, informe.Valor.Total);
        Assert.True(informe.Valor.Agrupado);
        Assert.All(informe.Valor.Items, item => Assert.Null(item.NumeroActa));

        var detallado = await _servicio.ConsultarMaterialesAsync(
            solicitud.FechaInicial,
            solicitud.FechaFinal,
            null,
            null,
            null,
            catalogos.ConstruccionId,
            null,
            null,
            SemillaInicial.UsuarioAdminId,
            CancellationToken.None,
            agrupado: false);
        Assert.Equal(EstadoActa.Ok, detallado.Estado);
        Assert.False(detallado.Valor!.Agrupado);
        Assert.Equal(3, detallado.Valor.Items.Count);
        Assert.All(detallado.Valor.Items, item => Assert.Equal(creada.Valor!.NumeroActa, item.NumeroActa));
        Assert.Contains(detallado.Valor.Items, item => item.Aprobado == true && item.Cantidad == 2 && item.Precio == 100 && item.Subtotal == 200);
        Assert.Contains(detallado.Valor.Items, item => item.Aprobado == true && item.Cantidad == 3 && item.Precio == 200 && item.Subtotal == 600);
        Assert.Contains(detallado.Valor.Items, item => item.Aprobado == false && item.Cantidad == 10 && item.Subtotal == 0);
        Assert.Equal(800m, detallado.Valor.Total);

        var conceptos = await _servicio.ConsultarConceptosAsync(
            solicitud.FechaInicial,
            solicitud.FechaFinal,
            null,
            null,
            null,
            null,
            null,
            SemillaInicial.UsuarioAdminId,
            CancellationToken.None,
            agrupado: false);
        Assert.Equal(EstadoActa.Ok, conceptos.Estado);
        Assert.Equal(3, conceptos.Valor!.Items.Count);
        Assert.All(conceptos.Valor.Items, item => Assert.Equal("Concepto prueba", item.Material));
        Assert.All(conceptos.Valor.Items, item => Assert.Equal("Obra prueba", item.Construccion));
        Assert.Equal(800m, conceptos.Valor.Total);

        var excel = await _servicio.ExportarMaterialesAsync(
            solicitud.FechaInicial,
            solicitud.FechaFinal,
            null,
            null,
            null,
            null,
            null,
            null,
            SemillaInicial.UsuarioAdminId,
            CancellationToken.None);
        Assert.Equal(EstadoActa.Ok, excel.Estado);
        Assert.True(excel.Valor!.Length > 100);
        Assert.Contains("Construcción: Obra prueba", informe.Valor.Encabezado ?? []);

        var ferreteria = new Proveedor { Nombre = "Ferretería Central" };
        var otro = new Proveedor { Nombre = "Otro proveedor" };
        _context.AddRange(ferreteria, otro);
        await _context.SaveChangesAsync();
        _context.ProveedorMateriales.Add(new ProveedorMaterial { ProveedorId = ferreteria.Id, InsumoId = cemento.Id, Precio = 1 });
        await _context.SaveChangesAsync();

        var delProveedor = await _servicio.ConsultarMaterialesAsync(
            solicitud.FechaInicial,
            solicitud.FechaFinal,
            null,
            null,
            null,
            catalogos.ConstruccionId,
            null,
            ferreteria.Id,
            SemillaInicial.UsuarioAdminId,
            CancellationToken.None);
        Assert.Equal(EstadoActa.Ok, delProveedor.Estado);
        Assert.Equal(800m, delProveedor.Valor!.Total);
        Assert.Contains("Proveedor: Ferretería Central", delProveedor.Valor.Encabezado ?? []);

        var ajeno = await _servicio.ConsultarMaterialesAsync(
            solicitud.FechaInicial,
            solicitud.FechaFinal,
            null,
            null,
            null,
            null,
            null,
            otro.Id,
            SemillaInicial.UsuarioAdminId,
            CancellationToken.None);
        Assert.Equal(EstadoActa.Ok, ajeno.Estado);
        Assert.Empty(ajeno.Valor!.Items);

        QuestPDF.Settings.License = LicenseType.Community;
        var pdf = await _servicio.ImprimirMaterialesAsync(
            solicitud.FechaInicial,
            solicitud.FechaFinal,
            null,
            null,
            null,
            catalogos.ConstruccionId,
            null,
            ferreteria.Id,
            SemillaInicial.UsuarioAdminId,
            "material",
            false,
            CancellationToken.None);
        Assert.Equal(EstadoActa.Ok, pdf.Estado);
        Assert.True(pdf.Valor!.Length > 500);
        var pdfDetallado = await _servicio.ImprimirMaterialesAsync(
            solicitud.FechaInicial,
            solicitud.FechaFinal,
            null,
            null,
            null,
            catalogos.ConstruccionId,
            null,
            ferreteria.Id,
            SemillaInicial.UsuarioAdminId,
            "acta",
            false,
            CancellationToken.None,
            agrupado: false);
        Assert.Equal(EstadoActa.Ok, pdfDetallado.Estado);
        Assert.True(pdfDetallado.Valor!.Length > 500);
    }

    private async Task<byte[]> ImprimirItems(CrearActaSolicitud solicitud, int construccionId, bool agrupado, bool romperPorActa = false)
    {
        var resultado = await _servicio.ImprimirItemsAsync(
            solicitud.FechaInicial,
            solicitud.FechaFinal,
            null,
            null,
            null,
            construccionId,
            null,
            agrupado,
            SemillaInicial.UsuarioAdminId,
            null,
            false,
            romperPorActa,
            CancellationToken.None);
        Assert.Equal(EstadoActa.Ok, resultado.Estado);
        return resultado.Valor!;
    }

    private async Task<InformeItemsDto> ConsultarItems(
        CrearActaSolicitud solicitud,
        int construccionId,
        bool agrupado,
        string? orden = null,
        bool descendente = false,
        bool romperPorActa = false)
    {
        var resultado = await _servicio.ConsultarItemsAsync(
            solicitud.FechaInicial,
            solicitud.FechaFinal,
            null,
            null,
            null,
            construccionId,
            null,
            agrupado,
            SemillaInicial.UsuarioAdminId,
            orden,
            descendente,
            romperPorActa,
            CancellationToken.None);
        Assert.Equal(EstadoActa.Ok, resultado.Estado);
        return resultado.Valor!;
    }

    [Fact]
    public async Task La_pagina_3_de_mil_actas_sale_de_sql_y_el_total_es_solo_de_esa_pagina()
    {
        var catalogos = await SembrarCatalogosAsync();
        var actas = new List<Acta>(1000);
        for (var i = 0; i < 1000; i++)
        {
            actas.Add(new Acta
            {
                FechaInicial = new DateOnly(2026, 1, 1),
                FechaFinal = new DateOnly(2026, 1, 2),
                ArquitectoId = catalogos.ArquitectoId,
                RevisorId = catalogos.RevisorId,
                ContratistaId = catalogos.ContratistaId,
                FechaRegistro = DateTime.UtcNow,
                RowVersion = [1]
            });
        }

        _context.Actas.AddRange(actas);
        await _context.SaveChangesAsync();

        _captura.Consultas.Clear();
        var primera = await _servicio.ConsultarAsync(
            null, null, null, null, null, null, null,
            SemillaInicial.UsuarioAdminId,
            CancellationToken.None,
            pagina: 3,
            tamano: 50);
        var segunda = await _servicio.ConsultarAsync(
            null, null, null, null, null, null, null,
            SemillaInicial.UsuarioAdminId,
            CancellationToken.None,
            pagina: 3,
            tamano: 50);

        Assert.Equal(EstadoActa.Ok, primera.Estado);
        Assert.Equal(1000, primera.Valor!.Total);
        Assert.Equal(50, primera.Valor.Items.Count);
        Assert.Equal(3, primera.Valor.Pagina);
        var numeros = primera.Valor.Items.Select(acta => acta.NumeroActa).ToList();
        Assert.Equal(numeros, segunda.Valor!.Items.Select(acta => acta.NumeroActa));
        Assert.True(numeros.Zip(numeros.Skip(1), (anterior, siguiente) => anterior > siguiente).All(ordenado => ordenado));
        Assert.Contains(_captura.Consultas, sql => sql.Contains("OFFSET", StringComparison.OrdinalIgnoreCase));

        var enPagina = numeros[0];
        var paginaUno = await _servicio.ConsultarAsync(
            null, null, null, null, null, null, null,
            SemillaInicial.UsuarioAdminId,
            CancellationToken.None,
            pagina: 1,
            tamano: 50);
        var fuera = paginaUno.Valor!.Items[0].NumeroActa;
        Assert.DoesNotContain(numeros, numero => numero == fuera);
        _context.ActaDetalles.Add(new ActaDetalle
        {
            NumeroActa = enPagina,
            ConstruccionId = catalogos.ConstruccionId,
            ConceptoId = catalogos.ConceptoId,
            TipoUsuarioId = SemillaInicial.TipoAdministradorId,
            Cantidad = 4,
            Precio = 10,
            Descripcion = "En la página",
            Aprobado = true
        });
        _context.ActaDetalles.Add(new ActaDetalle
        {
            NumeroActa = fuera,
            ConstruccionId = catalogos.ConstruccionId,
            ConceptoId = catalogos.ConceptoId,
            TipoUsuarioId = SemillaInicial.TipoAdministradorId,
            Cantidad = 9,
            Precio = 111,
            Descripcion = "Fuera de la página",
            Aprobado = true
        });
        await _context.SaveChangesAsync();

        var pagina = await _servicio.ConsultarAsync(
            null, null, null, null, null, null, null,
            SemillaInicial.UsuarioAdminId,
            CancellationToken.None,
            pagina: 3,
            tamano: 50);
        Assert.Equal(40m, pagina.Valor!.Items.Single(acta => acta.NumeroActa == enPagina).Total);
        Assert.Equal(40m, pagina.Valor.TotalGeneral);
        Assert.DoesNotContain(pagina.Valor.Items, acta => acta.NumeroActa == fuera);
    }

    [Fact]
    public async Task El_filtro_lopez_encuentra_a_Lopez()
    {
        var catalogos = await SembrarCatalogosAsync();
        var arquitecto = await _context.Arquitectos.SingleAsync(item => item.Id == catalogos.ArquitectoId);
        arquitecto.Nombre = "López";
        await _context.SaveChangesAsync();
        await _servicio.CrearAsync(Solicitud(catalogos), SemillaInicial.UsuarioAdminId, CancellationToken.None);

        var consulta = await _servicio.ConsultarAsync(
            null, null, null, null, null, null, null,
            SemillaInicial.UsuarioAdminId,
            CancellationToken.None,
            nombreArquitecto: "lopez");

        Assert.Equal(EstadoActa.Ok, consulta.Estado);
        Assert.Equal("López", Assert.Single(consulta.Valor!.Items).Arquitecto);
    }

    [Fact]
    public async Task AgregarLinea_Traslapada_DevuelveAdvertencia()
    {
        var catalogos = await SembrarCatalogosAsync();
        var primera = await _servicio.CrearAsync(Solicitud(catalogos), SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var segunda = await _servicio.CrearAsync(Vacia(catalogos), SemillaInicial.UsuarioAdminId, CancellationToken.None);

        var resultado = await AgregarLineaAsync(catalogos, segunda.Valor!.NumeroActa, catalogos.ConceptoId, "arq.traslape");

        Assert.Equal(EstadoActa.Ok, resultado.Estado);
        var aviso = Assert.Single(resultado.Valor!.Advertencias);
        Assert.Equal("A3", aviso.Codigo);
        Assert.Equal(primera.Valor!.NumeroActa, aviso.NumeroActaRelacionada);
        Assert.Equal(resultado.Valor.Id, aviso.LineaId);
        Assert.Equal(catalogos.ConstruccionId, aviso.ConstruccionId);
        Assert.Equal(catalogos.ConceptoId, aviso.ConceptoId);
        Assert.Contains("Concepto prueba", aviso.Mensaje);
        Assert.Contains("Obra prueba", aviso.Mensaje);
        Assert.Contains("01/11/2026 a 09/11/2026", aviso.Mensaje);
        Assert.Equal(1, await _context.ActaDetalles.CountAsync(detalle => detalle.NumeroActa == segunda.Valor.NumeroActa));
    }

    [Fact]
    public async Task AgregarLinea_Traslapada_LineaRechazadaNoCuenta()
    {
        var catalogos = await SembrarCatalogosAsync();
        var primera = await _servicio.CrearAsync(Solicitud(catalogos), SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var linea = await _context.ActaDetalles.SingleAsync(detalle => detalle.NumeroActa == primera.Valor!.NumeroActa);
        linea.Aprobado = false;
        await _context.SaveChangesAsync();
        var segunda = await _servicio.CrearAsync(Vacia(catalogos), SemillaInicial.UsuarioAdminId, CancellationToken.None);

        var resultado = await AgregarLineaAsync(catalogos, segunda.Valor!.NumeroActa, catalogos.ConceptoId, "arq.rechazo");

        Assert.Equal(EstadoActa.Ok, resultado.Estado);
        Assert.Empty(resultado.Valor!.Advertencias);
        Assert.Equal(1, await _context.ActaDetalles.CountAsync(detalle => detalle.NumeroActa == segunda.Valor.NumeroActa));
    }

    [Fact]
    public async Task AgregarLinea_OtroConcepto_NoAdvierte()
    {
        var catalogos = await SembrarCatalogosAsync();
        await _servicio.CrearAsync(Solicitud(catalogos), SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var otro = new Concepto { Descripcion = "Otro concepto", Unidad = "m2" };
        _context.Conceptos.Add(otro);
        await _context.SaveChangesAsync();
        var segunda = await _servicio.CrearAsync(Vacia(catalogos), SemillaInicial.UsuarioAdminId, CancellationToken.None);

        var resultado = await AgregarLineaAsync(catalogos, segunda.Valor!.NumeroActa, otro.Id, "arq.otro");

        Assert.Equal(EstadoActa.Ok, resultado.Estado);
        Assert.Empty(resultado.Valor!.Advertencias);
    }

    [Fact]
    public async Task AgregarLinea_MismaActa_NoAdvierte()
    {
        var catalogos = await SembrarCatalogosAsync();
        var creada = await _servicio.CrearAsync(Solicitud(catalogos), SemillaInicial.UsuarioAdminId, CancellationToken.None);

        var resultado = await AgregarLineaAsync(catalogos, creada.Valor!.NumeroActa, catalogos.ConceptoId, "arq.misma");

        Assert.Equal(EstadoActa.Ok, resultado.Estado);
        Assert.Empty(resultado.Valor!.Advertencias);
        Assert.Equal(2, await _context.ActaDetalles.CountAsync(detalle => detalle.NumeroActa == creada.Valor.NumeroActa));
    }

    [Fact]
    public async Task ObtenerActa_IncluyeAdvertencias()
    {
        var catalogos = await SembrarCatalogosAsync();
        var primera = await _servicio.CrearAsync(Solicitud(catalogos), SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var segunda = await _servicio.CrearAsync(Solicitud(catalogos), SemillaInicial.UsuarioAdminId, CancellationToken.None);

        var actaCreada = segunda.Valor!;
        var lineaCreada = await _context.ActaDetalles.AsNoTracking()
            .SingleAsync(detalle => detalle.NumeroActa == actaCreada.NumeroActa);
        Assert.Equal(lineaCreada.Id, Assert.Single(actaCreada.Advertencias).LineaId);
        Assert.Equal(primera.Valor!.NumeroActa, actaCreada.Advertencias[0].NumeroActaRelacionada);

        var acta = await _servicio.ObtenerAsync(actaCreada.NumeroActa, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var linea = Assert.Single(acta.Valor!.Detalles);
        var aviso = Assert.Single(acta.Valor.Advertencias);
        Assert.Equal("A3", aviso.Codigo);
        Assert.Equal(linea.Id, aviso.LineaId);
        Assert.Equal(linea.ConstruccionId, aviso.ConstruccionId);
        Assert.Equal(linea.ConceptoId, aviso.ConceptoId);
        Assert.Contains($"acta {primera.Valor.NumeroActa}", aviso.Mensaje);
    }

    [Fact]
    public async Task ObtenerActa_SoloAdvierteLaLineaDeLaObraTraslapada()
    {
        var catalogos = await SembrarCatalogosAsync();
        var otra = new Construccion { Descripcion = "Otra obra", Propietario = "Dueño" };
        _context.Construcciones.Add(otra);
        await _context.SaveChangesAsync();
        await _servicio.CrearAsync(Solicitud(catalogos), SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var solicitud = Solicitud(catalogos);
        solicitud.Detalles.Add(Linea(catalogos, catalogos.ConceptoId, otra.Id));
        var creada = await _servicio.CrearAsync(solicitud, SemillaInicial.UsuarioAdminId, CancellationToken.None);

        var acta = await _servicio.ObtenerAsync(creada.Valor!.NumeroActa, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var traslapada = acta.Valor!.Detalles.Single(detalle => detalle.ConstruccionId == catalogos.ConstruccionId);
        var ajena = acta.Valor.Detalles.Single(detalle => detalle.ConstruccionId == otra.Id);
        var aviso = Assert.Single(acta.Valor.Advertencias);

        Assert.Equal(traslapada.Id, aviso.LineaId);
        Assert.Equal(catalogos.ConstruccionId, aviso.ConstruccionId);
        Assert.Equal(catalogos.ConceptoId, aviso.ConceptoId);
        Assert.NotEqual(ajena.Id, aviso.LineaId);
    }

    [Fact]
    public async Task Buscar_ConVariasCombinaciones_HaceUnaSolaConsulta()
    {
        var catalogos = await SembrarCatalogosAsync();
        var segundo = new Concepto { Descripcion = "Segundo", Unidad = "m2" };
        var tercero = new Concepto { Descripcion = "Tercero", Unidad = "m2" };
        _context.Conceptos.AddRange(segundo, tercero);
        await _context.SaveChangesAsync();
        var solicitud = Solicitud(catalogos);
        solicitud.Detalles.Add(Linea(catalogos, segundo.Id));
        solicitud.Detalles.Add(Linea(catalogos, tercero.Id));
        var creada = (await _servicio.CrearAsync(solicitud, SemillaInicial.UsuarioAdminId, CancellationToken.None)).Valor!;
        var propias = await _context.ActaDetalles.AsNoTracking()
            .Where(detalle => detalle.NumeroActa == creada.NumeroActa)
            .Select(detalle => new { detalle.Id, detalle.ConstruccionId, detalle.ConceptoId })
            .ToListAsync();

        _captura.Consultas.Clear();
        var avisos = await new DetectorTraslape(_context).BuscarAsync(
            creada.NumeroActa + 1,
            catalogos.ContratistaId,
            solicitud.FechaInicial,
            solicitud.FechaFinal,
            [
                (catalogos.ConstruccionId, catalogos.ConceptoId),
                (catalogos.ConstruccionId, segundo.Id),
                (catalogos.ConstruccionId, tercero.Id)
            ],
            CancellationToken.None,
            propias.Select(detalle => (detalle.Id, detalle.ConstruccionId, detalle.ConceptoId)));

        Assert.Equal(3, avisos.Count);
        Assert.All(avisos, aviso => Assert.NotNull(aviso.LineaId));
        Assert.Single(_captura.Consultas);
    }

    private async Task<ResultadoActa<LineaAplicadaDto>> AgregarLineaAsync(
        CatalogosActa catalogos,
        int numeroActa,
        int conceptoId,
        string usuario)
    {
        var usuarioId = await UsuarioDeActaAsync(usuario, SemillaInicial.TipoArquitectoId, catalogos.ArquitectoId);
        var operaciones = new OperacionesLineaActa(_context, SinAuditoria.Instancia);
        return await operaciones.AgregarAsync(
            numeroActa,
            Guid.NewGuid(),
            Linea(catalogos, conceptoId),
            new ActorActa(usuarioId, SemillaInicial.TipoArquitectoId, catalogos.ArquitectoId, null, null),
            CancellationToken.None);
    }

    private static CrearActaSolicitud Vacia(CatalogosActa catalogos)
    {
        var solicitud = Solicitud(catalogos);
        solicitud.Detalles = [];
        return solicitud;
    }

    private static LineaActaSolicitud Linea(CatalogosActa catalogos, int conceptoId, int? construccionId = null) => new()
    {
        ConstruccionId = construccionId ?? catalogos.ConstruccionId,
        ConceptoId = conceptoId,
        UnidadMedidaId = catalogos.UnidadMedidaId,
        Cantidad = 1,
        Precio = 10,
        Descripcion = "Traslape"
    };

    private async Task<ConsultaActasDto> Consultar(
        CrearActaSolicitud solicitud,
        int? arquitectoId,
        int? revisorId,
        int? contratistaId,
        int? construccionId,
        bool? cerrada)
    {
        var resultado = await _servicio.ConsultarAsync(
            solicitud.FechaInicial,
            solicitud.FechaFinal,
            arquitectoId,
            revisorId,
            contratistaId,
            construccionId,
            cerrada,
            SemillaInicial.UsuarioAdminId,
            CancellationToken.None);
        Assert.Equal(EstadoActa.Ok, resultado.Estado);
        return resultado.Valor!;
    }

    public void Dispose()
    {
        _context.Dispose();
        _conexion.Dispose();
    }

    private ActaServicio ServicioConAuditoria() =>
        new(_context, new AuditoriaServicio(_context, new HttpContextAccessor()));

    private async Task<int> UsuarioDeActaAsync(string nombre, int tipo, int perfilId)
    {
        var usuario = new Usuario
        {
            NombreUsuario = nombre,
            Nombre = nombre,
            PasswordHash = "x",
            TipoUsuarioId = tipo
        };
        if (tipo == SemillaInicial.TipoArquitectoId)
        {
            usuario.ArquitectoId = perfilId;
        }
        else if (tipo == SemillaInicial.TipoContratistaId)
        {
            usuario.ContratistaId = perfilId;
        }
        else
        {
            usuario.RevisorId = perfilId;
        }

        _context.Usuarios.Add(usuario);
        await _context.SaveChangesAsync();
        return usuario.Id;
    }

    private async Task<CatalogosActa> SembrarCatalogosAsync()
    {
        var arquitecto = new Arquitecto { Nombre = "Arquitecto prueba" };
        var revisor = new Revisor { Nombre = "Revisor prueba" };
        var contratista = new Contratista { Nombre = "Contratista prueba" };
        var construccion = new Construccion { Descripcion = "Obra prueba", Propietario = "Dueño" };
        var concepto = new Concepto { Descripcion = "Concepto prueba", Unidad = "m2" };
        var unidad = new UnidadMedida { Nombre = "m2", Descripcion = "Metro cuadrado" };

        _context.AddRange(arquitecto, revisor, contratista, construccion, concepto, unidad);
        await _context.SaveChangesAsync();

        return new CatalogosActa(
            arquitecto.Id,
            revisor.Id,
            contratista.Id,
            construccion.Id,
            concepto.Id,
            unidad.Id);
    }

    private static CrearActaSolicitud Solicitud(CatalogosActa catalogos) => new()
    {
        FechaInicial = new DateOnly(2026, 11, 1),
        FechaFinal = new DateOnly(2026, 11, 9),
        ArquitectoId = catalogos.ArquitectoId,
        RevisorId = catalogos.RevisorId,
        ContratistaId = catalogos.ContratistaId,
        Observacion = "Acta de prueba",
        Detalles =
        [
            new LineaActaSolicitud
            {
                ConstruccionId = catalogos.ConstruccionId,
                ConceptoId = catalogos.ConceptoId,
                UnidadMedidaId = catalogos.UnidadMedidaId,
                Cantidad = 2,
                Precio = 100,
                Descripcion = "Muro"
            }
        ]
    };

    private sealed class CapturaSql : DbCommandInterceptor
    {
        public List<string> Consultas { get; } = [];

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            Consultas.Add(command.CommandText);
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }

    private sealed record CatalogosActa(
        int ArquitectoId,
        int RevisorId,
        int ContratistaId,
        int ConstruccionId,
        int ConceptoId,
        int UnidadMedidaId);
}
