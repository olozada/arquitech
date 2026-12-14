using Arquitectos.Application.Usuarios;
using Arquitectos.Domain.Entidades;
using Microsoft.EntityFrameworkCore;

namespace Arquitectos.Infrastructure.Persistence;

public static class SemillaInicial
{
    public const int TipoAdministradorId = PerfilesUsuario.Administrador;

    public const int TipoArquitectoId = PerfilesUsuario.Arquitecto;

    public const int TipoContratistaId = PerfilesUsuario.Contratista;

    public const int TipoRevisorId = PerfilesUsuario.Revisor;

    public const int TipoAlmacenistaId = PerfilesUsuario.Almacenista;

    public const int UsuarioAdminId = 1;

    internal const string AdminPasswordHash =
        "AQAAAAIAAYagAAAAEL0ccqOmHJF693FpHgqXvF0RaUM3+mkM0eAUTDbLMZ7ItRQKN6V2h0RqsGcQ0ovuXg==";

    /// <summary>
    /// Deja la opción Compras › Pricing (id 34) y el permiso del administrador.
    /// No toca el resto del menú. Sirve cuando la base ya existe y esa fila no se sembró.
    /// </summary>
    public static async Task AsegurarOpcionPricingAsync(
        ArquitectosDbContext contexto,
        CancellationToken cancellationToken = default)
    {
        if (!await contexto.MenuOpciones.AnyAsync(opcion => opcion.Id == 28, cancellationToken))
        {
            await InsertarOpcionAsync(contexto, 28, null, "Compras", null, "shopping-cart", 3, cancellationToken);
        }

        if (!await contexto.MenuOpciones.AnyAsync(opcion => opcion.Id == 34, cancellationToken))
        {
            await InsertarOpcionAsync(
                contexto, 34, 28, "Pricing", "/compras/pricing", "tags", 4, cancellationToken);
        }

        foreach (var menuId in new[] { 28, 34 })
        {
            var tienePermiso = await contexto.MenuOpcionTipoUsuario.AnyAsync(
                permiso => permiso.MenuOpcionId == menuId && permiso.TipoUsuarioId == TipoAdministradorId,
                cancellationToken);
            if (tienePermiso)
            {
                continue;
            }

            contexto.MenuOpcionTipoUsuario.Add(new MenuOpcionTipoUsuario
            {
                MenuOpcionId = menuId,
                TipoUsuarioId = TipoAdministradorId,
            });
        }

        await contexto.SaveChangesAsync(cancellationToken);
    }

    private static async Task InsertarOpcionAsync(
        ArquitectosDbContext contexto,
        int id,
        int? padreId,
        string descripcion,
        string? url,
        string icono,
        int orden,
        CancellationToken cancellationToken)
    {
        if (contexto.Database.IsSqlServer())
        {
            await contexto.Database.ExecuteSqlInterpolatedAsync(
                $"""
                SET IDENTITY_INSERT dbo.MenuOpciones ON;
                INSERT INTO dbo.MenuOpciones (Id, PadreId, Descripcion, Url, Icono, Orden)
                VALUES ({id}, {padreId}, {descripcion}, {url}, {icono}, {orden});
                SET IDENTITY_INSERT dbo.MenuOpciones OFF;
                """,
                cancellationToken);
            return;
        }

        await contexto.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO MenuOpciones (Id, PadreId, Descripcion, Url, Icono, Orden)
            VALUES ({id}, {padreId}, {descripcion}, {url}, {icono}, {orden});
            """,
            cancellationToken);
    }

    public static void Aplicar(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<TipoUsuario>().HasData(
            new TipoUsuario { Id = TipoAdministradorId, Nombre = "Administrador" },
            new TipoUsuario { Id = TipoArquitectoId, Nombre = "Arquitecto" },
            new TipoUsuario { Id = TipoContratistaId, Nombre = "Contratista" },
            new TipoUsuario { Id = TipoRevisorId, Nombre = "Revisor" },
            new TipoUsuario { Id = TipoAlmacenistaId, Nombre = "Almacenista" });

        modelBuilder.Entity<Usuario>().HasData(
            new Usuario
            {
                Id = UsuarioAdminId,
                NombreUsuario = "admin",
                Nombre = "Administrador",
                PasswordHash = AdminPasswordHash,
                TipoUsuarioId = TipoAdministradorId,
                Activo = true,
                DebeCambiarContrasena = true,
                PuedeAprobarCompras = true
            });

        var opciones = OpcionesMenu();
        modelBuilder.Entity<MenuOpcion>().HasData(opciones);
        var permisos = opciones
            .Where(opcion => opcion.Id is not (27 or 33))
            .Select(opcion => new MenuOpcionTipoUsuario
            {
                MenuOpcionId = opcion.Id,
                TipoUsuarioId = TipoAdministradorId
            })
            .ToList();
        foreach (var tipo in new[] { TipoArquitectoId, TipoContratistaId, TipoRevisorId })
        {
            permisos.Add(new MenuOpcionTipoUsuario { MenuOpcionId = 11, TipoUsuarioId = tipo });
            permisos.Add(new MenuOpcionTipoUsuario { MenuOpcionId = 16, TipoUsuarioId = tipo });
            permisos.Add(new MenuOpcionTipoUsuario { MenuOpcionId = 24, TipoUsuarioId = tipo });
        }

        permisos.Add(new MenuOpcionTipoUsuario { MenuOpcionId = 18, TipoUsuarioId = TipoArquitectoId });
        permisos.Add(new MenuOpcionTipoUsuario { MenuOpcionId = 19, TipoUsuarioId = TipoArquitectoId });
        foreach (var menu in new[] { 28, 30, 16 })
        {
            permisos.Add(new MenuOpcionTipoUsuario { MenuOpcionId = menu, TipoUsuarioId = TipoAlmacenistaId });
        }

        foreach (var tipo in new[] { TipoArquitectoId, TipoRevisorId })
        {
            permisos.Add(new MenuOpcionTipoUsuario { MenuOpcionId = 28, TipoUsuarioId = tipo });
            permisos.Add(new MenuOpcionTipoUsuario { MenuOpcionId = 29, TipoUsuarioId = tipo });
        }

        modelBuilder.Entity<MenuOpcionTipoUsuario>().HasData(permisos);
        SemillaMpsi.Aplicar(modelBuilder);
        modelBuilder.Entity<ParametroCompras>().HasData(
            new ParametroCompras
            {
                Clave = "ToleranciaPrecioLinea",
                Valor = 0,
                Descripcion = "Porcentaje de diferencia permitido entre el precio facturado y el pactado, por línea"
            },
            new ParametroCompras
            {
                Clave = "ToleranciaPrecioValor",
                Valor = 0,
                Descripcion = "Diferencia de precio por unidad que se acepta sin revisión, además del porcentaje"
            },
            new ParametroCompras
            {
                Clave = "ToleranciaRedondeo",
                Valor = 100,
                Descripcion = "Pesos de diferencia permitidos en el subtotal y el total del documento"
            },
            new ParametroCompras
            {
                Clave = "DiasOcSinRecibir",
                Valor = 15,
                Descripcion = "Días para alertar una orden emitida sin recepción"
            },
            new ParametroCompras
            {
                Clave = "DiasRecibidoSinFacturar",
                Valor = 30,
                Descripcion = "Días para alertar material recibido sin facturar"
            },
            new ParametroCompras
            {
                Clave = "UmbralAprobacionDiferencia",
                Valor = 500_000,
                Descripcion = "Pesos de diferencia de la factura desde los cuales solo aprueba un aprobador de compras"
            });
    }

    private static MenuOpcion[] OpcionesMenu() =>
    [
        new() { Id = 17, Descripcion = "Dashboard", Url = "/", Icono = "layout-dashboard", Orden = 0 },
        new() { Id = 1, Descripcion = "Administración", Icono = "settings", Orden = 1 },
        new() { Id = 2, PadreId = 1, Descripcion = "Arquitectos", Url = "/admin/arquitectos", Icono = "pencil-ruler", Orden = 1 },
        new() { Id = 3, PadreId = 1, Descripcion = "Revisores", Url = "/admin/revisores", Icono = "clipboard-check", Orden = 2 },
        new() { Id = 4, PadreId = 1, Descripcion = "Contratistas", Url = "/admin/contratistas", Icono = "hard-hat", Orden = 3 },
        new() { Id = 5, PadreId = 1, Descripcion = "Proveedores", Url = "/admin/proveedores", Icono = "truck", Orden = 4 },
        new() { Id = 6, PadreId = 1, Descripcion = "Construcciones", Url = "/admin/construcciones", Icono = "building-2", Orden = 5 },
        new() { Id = 7, PadreId = 1, Descripcion = "Conceptos", Url = "/admin/conceptos", Icono = "list-tree", Orden = 6 },
        new() { Id = 8, PadreId = 28, Descripcion = "Insumos", Url = "/presupuesto/insumos", Icono = "package", Orden = 5 },
        new() { Id = 9, PadreId = 28, Descripcion = "Unidades de medida", Url = "/admin/unidades-medida", Icono = "ruler", Orden = 6 },
        new() { Id = 10, PadreId = 28, Descripcion = "Productos por proveedor", Url = "/admin/productos-proveedor", Icono = "badge-dollar-sign", Orden = 9 },
        new() { Id = 27, PadreId = 28, Descripcion = "Cargue de productos", Url = "/admin/cargue-productos", Icono = "file-up", Orden = 7 },
        new() { Id = 33, PadreId = 28, Descripcion = "Listas de precios", Url = "/admin/listas-precio", Icono = "list-ordered", Orden = 8 },
        new() { Id = 32, PadreId = 1, Descripcion = "Parámetros de compras", Url = "/admin/parametros-compras", Icono = "sliders-horizontal", Orden = 12 },
        new() { Id = 15, PadreId = 1, Descripcion = "Usuarios", Url = "/admin/usuarios", Icono = "users", Orden = 10 },
        new() { Id = 16, PadreId = 1, Descripcion = "Cambiar contraseña", Url = "/cuenta/contrasena", Icono = "key-round", Orden = 11 },
        new() { Id = 11, Descripcion = "Actas", Url = "/actas", Icono = "file-pen-line", Orden = 2 },
        new() { Id = 28, Descripcion = "Compras", Icono = "shopping-cart", Orden = 3 },
        new() { Id = 29, PadreId = 28, Descripcion = "Órdenes de compra", Url = "/compras/ordenes", Icono = "clipboard-list", Orden = 1 },
        new() { Id = 30, PadreId = 28, Descripcion = "Recepciones", Url = "/compras/recepciones", Icono = "package-check", Orden = 2 },
        new() { Id = 31, PadreId = 28, Descripcion = "Facturas electrónicas", Url = "/compras/facturas-electronicas", Icono = "file-down", Orden = 3 },
        new() { Id = 34, PadreId = 28, Descripcion = "Pricing", Url = "/compras/pricing", Icono = "tags", Orden = 4 },
        new() { Id = 24, Descripcion = "Facturas", Url = "/facturas", Icono = "receipt", Orden = 4 },
        new() { Id = 13, Descripcion = "Informes", Icono = "chart-column", Orden = 5 },
        new() { Id = 14, PadreId = 13, Descripcion = "Reporte de actas", Url = "/informes/actas", Icono = "table", Orden = 1 },
        new() { Id = 23, PadreId = 13, Descripcion = "Reporte por materiales", Url = "/informes/materiales", Icono = "brick-wall", Orden = 2 },
        new() { Id = 26, PadreId = 13, Descripcion = "Reporte por conceptos", Url = "/informes/conceptos", Icono = "list-tree", Orden = 3 },
        new() { Id = 25, PadreId = 13, Descripcion = "Reporte de facturas", Url = "/informes/facturas", Icono = "receipt", Orden = 4 },
        new() { Id = 18, Descripcion = "Presupuestos", Icono = "wallet", Orden = 6 },
        new() { Id = 19, PadreId = 18, Descripcion = "Presupuestos de obra", Url = "/presupuestos", Icono = "file-spreadsheet", Orden = 1 },
        new() { Id = 20, PadreId = 18, Descripcion = "Insumos", Url = "/presupuesto/insumos", Icono = "package", Orden = 2 },
        new() { Id = 21, PadreId = 18, Descripcion = "Mano de obra", Url = "/presupuesto/mano-obra", Icono = "hammer", Orden = 3 },
        new() { Id = 22, PadreId = 18, Descripcion = "Análisis de precios", Url = "/presupuesto/apu", Icono = "calculator", Orden = 4 },
        new() { Id = 35, Descripcion = "MPSI", Url = "/mpsi", Icono = "package", Orden = 7 },
        new() { Id = 36, PadreId = 35, Descripcion = "Importaciones", Url = "/mpsi/importaciones", Icono = "file-up", Orden = 1 },
        new() { Id = 37, PadreId = 35, Descripcion = "Homologación", Url = "/mpsi/homologacion", Icono = "clipboard-check", Orden = 2 },
        new() { Id = 38, PadreId = 35, Descripcion = "Catálogo", Url = "/mpsi/catalogo", Icono = "ruler", Orden = 3 },
        new() { Id = 39, PadreId = 35, Descripcion = "Precios", Url = "/mpsi/precios", Icono = "tags", Orden = 4 }
    ];
}
