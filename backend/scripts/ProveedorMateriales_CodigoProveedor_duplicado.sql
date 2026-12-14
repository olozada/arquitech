-- Lista duplicados de (ProveedorId, CodigoProveedor) antes del índice
-- UX_ProveedorMateriales_Proveedor_CodigoProveedor.
-- Solo lectura. Corrido en ARQUITECTOS el 2026-12-14: ningún duplicado;
-- 2106 filas con CodigoProveedor NULL.
SELECT ProveedorId, CodigoProveedor, COUNT(*) AS Cantidad
FROM dbo.ProveedorMateriales
WHERE CodigoProveedor IS NOT NULL
GROUP BY ProveedorId, CodigoProveedor
HAVING COUNT(*) > 1;

SELECT COUNT(*) AS SinCodigo
FROM dbo.ProveedorMateriales
WHERE CodigoProveedor IS NULL;
