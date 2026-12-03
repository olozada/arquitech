/*
    Crea el usuario admin si no existe. Si ya existe, le pone de nuevo la contraseña temporal,
    lo activa y le quita el bloqueo.

    Contraseña: Cambiar-Arquitectos-2026
    Al entrar, la aplicación pide cambiarla.

    Corre en la base ARQUITECTOS del sitio. Si Usuarios no está ahí, se detiene.
*/
USE [ARQUITECTOS];
GO
SET NOCOUNT ON;

IF OBJECT_ID(N'dbo.Usuarios', N'U') IS NULL OR OBJECT_ID(N'dbo.TiposUsuario', N'U') IS NULL
BEGIN
    RAISERROR(N'No están dbo.Usuarios ni dbo.TiposUsuario. Esta no es la base del sitio.', 16, 1);
    RETURN;
END;

IF NOT EXISTS (SELECT 1 FROM dbo.TiposUsuario WHERE Id = 1)
BEGIN
    SET IDENTITY_INSERT dbo.TiposUsuario ON;
    INSERT INTO dbo.TiposUsuario (Id, Nombre) VALUES (1, N'Administrador');
    SET IDENTITY_INSERT dbo.TiposUsuario OFF;
END;

IF NOT EXISTS (SELECT 1 FROM dbo.Usuarios WHERE Usuario = N'admin')
BEGIN
    INSERT INTO dbo.Usuarios
        (Usuario, Nombre, PasswordHash, TipoUsuarioId, Activo, IntentosFallidos, BloqueadoHasta, DebeCambiarContrasena)
    VALUES
        (
            N'admin',
            N'Administrador',
            N'AQAAAAIAAYagAAAAEMQfr7yc8F6E9ZjFyCkvl3Cej3sN5VsiHitqnjrjUerJBZAaGPXc5GdSdjZUfFQk6g==',
            1,
            1,
            0,
            NULL,
            1
        );
END
ELSE
BEGIN
    UPDATE dbo.Usuarios
    SET Activo = 1,
        IntentosFallidos = 0,
        BloqueadoHasta = NULL,
        DebeCambiarContrasena = 1,
        PasswordHash = N'AQAAAAIAAYagAAAAEMQfr7yc8F6E9ZjFyCkvl3Cej3sN5VsiHitqnjrjUerJBZAaGPXc5GdSdjZUfFQk6g=='
    WHERE Usuario = N'admin';
END;

SELECT Usuario, Nombre, Activo, IntentosFallidos, BloqueadoHasta, DebeCambiarContrasena
FROM dbo.Usuarios
WHERE Usuario = N'admin';

IF OBJECT_ID(N'dbo.MenuOpciones', N'U') IS NULL
BEGIN
    RAISERROR(N'admin quedó listo, pero esta base no tiene dbo.MenuOpciones. Pricing no puede aparecer hasta publicar esta versión y aplicar sus migraciones.', 16, 1);
    RETURN;
END;

IF NOT EXISTS (SELECT 1 FROM dbo.MenuOpciones WHERE Id = 28)
BEGIN
    SET IDENTITY_INSERT dbo.MenuOpciones ON;
    INSERT INTO dbo.MenuOpciones (Id, PadreId, Descripcion, Url, Icono, Orden)
    VALUES (28, NULL, N'Compras', NULL, N'shopping-cart', 3);
    SET IDENTITY_INSERT dbo.MenuOpciones OFF;
END;

IF NOT EXISTS (SELECT 1 FROM dbo.MenuOpciones WHERE Id = 34)
BEGIN
    SET IDENTITY_INSERT dbo.MenuOpciones ON;
    INSERT INTO dbo.MenuOpciones (Id, PadreId, Descripcion, Url, Icono, Orden)
    VALUES (34, 28, N'Pricing', N'/compras/pricing', N'tags', 4);
    SET IDENTITY_INSERT dbo.MenuOpciones OFF;
END;

IF NOT EXISTS (SELECT 1 FROM dbo.MenuOpcionTipoUsuario WHERE MenuOpcionId = 28 AND TipoUsuarioId = 1)
    INSERT INTO dbo.MenuOpcionTipoUsuario (MenuOpcionId, TipoUsuarioId) VALUES (28, 1);

IF NOT EXISTS (SELECT 1 FROM dbo.MenuOpcionTipoUsuario WHERE MenuOpcionId = 34 AND TipoUsuarioId = 1)
    INSERT INTO dbo.MenuOpcionTipoUsuario (MenuOpcionId, TipoUsuarioId) VALUES (34, 1);
