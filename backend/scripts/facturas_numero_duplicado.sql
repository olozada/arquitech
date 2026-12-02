-- Revisa facturas con el mismo proveedor y número antes de confiar en el índice único.
SELECT ProveedorId, Numero, COUNT(*) AS Repetidas
FROM dbo.Facturas
GROUP BY ProveedorId, Numero
HAVING COUNT(*) > 1;
