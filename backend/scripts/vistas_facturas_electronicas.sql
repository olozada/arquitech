-- Contrato de lectura. Otro componente del sistema debe exponer estas columnas.
-- Mientras no exista, las vistas quedan vacías para poder desarrollar.
CREATE OR ALTER VIEW dbo.vw_FacturasElectronicas AS
SELECT
    CAST(NULL AS varchar(100))  AS Referencia,
    CAST(NULL AS varchar(96))   AS Cufe,
    CAST(NULL AS varchar(20))   AS NitEmisor,
    CAST(NULL AS varchar(200))  AS RazonSocialEmisor,
    CAST(NULL AS varchar(40))   AS Numero,
    CAST(NULL AS date)          AS Fecha,
    CAST(NULL AS decimal(18,2)) AS Subtotal,
    CAST(NULL AS decimal(18,2)) AS Iva,
    CAST(NULL AS decimal(18,2)) AS Total,
    CAST(NULL AS varchar(40))   AS OrdenCompraReferida
WHERE 1 = 0;
GO
CREATE OR ALTER VIEW dbo.vw_FacturasElectronicasDetalle AS
SELECT
    CAST(NULL AS varchar(100))  AS Referencia,
    CAST(NULL AS int)           AS Linea,
    CAST(NULL AS varchar(60))   AS CodigoProducto,
    CAST(NULL AS varchar(500))  AS Descripcion,
    CAST(NULL AS decimal(18,4)) AS Cantidad,
    CAST(NULL AS varchar(20))   AS Unidad,
    CAST(NULL AS decimal(18,4)) AS PrecioUnitario,
    CAST(NULL AS decimal(18,2)) AS PorcentajeIva,
    CAST(NULL AS decimal(18,2)) AS Subtotal
WHERE 1 = 0;
GO
