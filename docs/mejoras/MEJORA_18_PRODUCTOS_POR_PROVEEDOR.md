# Mejora 18 – La lista de precios es el catálogo de productos del proveedor

> Documento para **Cursor**. Alcance: backend (`ProveedorMateriales`, `CargueProductosProveedor`), web (menú y pantalla única). Sin cambios al contrato móvil.
> Decisión de Oscar Lozada (2026-12-14): cada Excel que se carga **se convierte de inmediato en productos del proveedor**. Los productos se **acumulan**; un producto repetido se **unifica por el código de ese proveedor**.

## Problema

| Severidad | Falla | Archivos |
| --- | --- | --- |
| Alta | El cargue busca primero el código del Excel contra el **código interno** de `Insumos` (de todos los proveedores) y luego por descripción exacta. Un código de Hierros de Occidente puede caer sobre un insumo de otro proveedor, y una descripción con una letra distinta crea un producto nuevo | `Infrastructure/ProveedorMateriales/CargueProductosProveedor.cs` (diccionarios `porCodigo` y `porDescripcion` de `insumos`, ~L118–180) |
| Media | Tres opciones de menú editan lo mismo (`ProveedorMateriales`): «Materiales por proveedor», «Cargue de productos» y «Listas de precios» | `MaterialesProveedor.tsx`, `CargueProductos.tsx`, `PaginasCompras.tsx` (`ListasPrecio`) |

## Regla (debe ser)

1. **Llave del producto = (Proveedor, Código del proveedor).** Índice único filtrado `UX_ProveedorMateriales_Proveedor_CodigoProveedor (ProveedorId, CodigoProveedor) WHERE CodigoProveedor IS NOT NULL`.
2. **Cargar un Excel = upsert por esa llave, solo dentro de ese proveedor:**
   - Código nuevo → producto nuevo.
   - Código que ya existe → **se unifica**: se actualizan descripción, unidad y precio; si el precio cambió, se registra en `ProveedorMaterialHistorial`; queda `Activo = true`.
   - Productos que **no** vienen en el archivo → **se conservan** (el catálogo se acumula). Ejemplo: archivo 1 con 10 productos + archivo 2 con 10 códigos distintos = 20 productos. Si el archivo 2 repite 1 código, quedan 19 y ese uno queda con el precio del archivo 2.
3. **Nunca se cruza contra otro proveedor** ni contra `Insumo.Codigo` para decidir si un producto ya existe.
4. **Código repetido dentro del mismo archivo** → una sola fila; gana la última y se informa en avisos («Código X repetido en las filas 12 y 40; se tomó la fila 40»).
5. **Archivo sin columna de código** → se busca por descripción normalizada **dentro del mismo proveedor**; si no existe, se genera el código del proveedor como hoy (`HOMEC-0001`) y se guarda en `CodigoProveedor`, para que el siguiente cargue lo reconozca.
6. **Insumo interno:** cada producto nuevo sigue creando su `Insumo` (como hoy) para que órdenes de compra, recepciones, facturas y presupuesto sigan funcionando sin cambios. El insumo de un producto que ya existe **no se toca** salvo descripción/unidad si el insumo fue creado por el cargue. El precio del proveedor **no** cambia `Insumo.PrecioBase` de un insumo que ya existía.
7. **Unidad:** si la unidad del Excel no existe en Unidades de medida, el producto se carga y se avisa (no se rechaza).
8. **Factura electrónica** sigue casando por `CodigoProveedor` del mismo proveedor (ya es así); con la llave única deja de haber ambigüedad.

## Datos existentes

Consulta de solo lectura en `ARQUITECTOS` (2026-12-14), antes de escribir la migración:

- `SELECT ProveedorId, CodigoProveedor, COUNT(*) … HAVING COUNT(*) > 1` (con `CodigoProveedor IS NOT NULL`): **ningún duplicado**.
- Filas con `CodigoProveedor` NULL: **2106**. Las 2106 tienen `Insumo.Codigo`, y copiar ese código no choca con otro código ya usado del mismo proveedor.

Migración `ProductosProveedorLlaveCodigo`:
- Completa `CodigoProveedor` vacío con el `Insumo.Codigo` cuando ese insumo fue creado por el cargue de ese proveedor (prefijo del proveedor) o, si no, con `Insumo.Codigo`.
- Detecta duplicados `(ProveedorId, CodigoProveedor)`: conserva el de `FechaPrecio` más reciente, pasa el historial y las referencias de los demás (`OrdenCompraDetalle`, facturas, recepciones vía `InsumoId` no cambian; solo `ProveedorMaterial`) y marca los otros `Activo = false` con `CodigoProveedor = NULL`. Reporta en el log cuántos unificó por proveedor.
- Luego crea el índice único filtrado.
- Antes de escribirla, Cursor corre en `ARQUITECTOS` un `SELECT ProveedorId, CodigoProveedor, COUNT(*) … HAVING COUNT(*) > 1` y anota el resultado en este archivo.

## Pantalla única

Menú: «Materiales por proveedor», «Cargue de productos» y «Listas de precios» se reemplazan por **«Productos por proveedor»** (`/admin/productos-proveedor`; las tres rutas viejas redirigen). Selector de proveedor arriba y tres pestañas:

| Pestaña | Contenido |
| --- | --- |
| Productos | Lista con código del proveedor, descripción, unidad, precio, fecha del precio, activo. Buscar, editar precio, inactivar, agregar a mano (código del proveedor obligatorio) e historial de precio por producto |
| Cargar Excel | El asistente actual (hoja, mapeo, vista previa). La vista previa muestra por fila: **Nuevo / Actualiza precio / Sin cambio / Omitido** y el total que quedará («Quedarán 19 productos») |
| Historial de cargues | La lista actual de `ListaPrecioProveedor`: fecha, archivo, nuevos, precios cambiados, **unificados** |

Menú: migración de datos idempotente que reusa el Id de «Materiales por proveedor» para la nueva opción y quita las otras dos de `MenuOpcionTipoUsuario` (sin borrar Ids).

## Pruebas

| Prueba | Archivo |
| --- | --- |
| Dos archivos de 10 códigos distintos → 20 productos | `CargueProductosProveedorTests` |
| Segundo archivo repite 1 código → 19 productos, precio actualizado, historial con 1 cambio | `CargueProductosProveedorTests` |
| Mismo código en otro proveedor → no se unifica | `CargueProductosProveedorTests` |
| Código del Excel igual al `Insumo.Codigo` de otro proveedor → producto nuevo, no se cruza | `CargueProductosProveedorTests` |
| Código repetido en el mismo archivo → una fila, aviso | `CargueProductosProveedorTests` |
| Archivo sin código → segundo cargue reconoce por descripción y conserva el código generado | `CargueProductosProveedorTests` |
| Producto existente no cambia `Insumo.PrecioBase` | `CargueProductosProveedorTests` |
| Migración unifica duplicados y crea el índice | `ProductosProveedorMigracionTests` |
| Vista previa clasifica Nuevo / Actualiza / Sin cambio / Omitido | `CargueProductosProveedorTests` |
| Web: textos de la vista previa y total resultante | `productosProveedor.test.ts` |

## Criterios de aceptación

- [x] El cargue unifica por (proveedor, código del proveedor) y acumula los productos.
- [x] No hay cruce con otros proveedores ni con el código interno de insumos.
- [x] Índice único filtrado creado; duplicados existentes unificados y reportados.
- [ ] Una sola opción de menú «Productos por proveedor» con tres pestañas; rutas viejas redirigen. El menú ya reutiliza el id 10 y quita el acceso a «Cargue de productos» y «Listas de precios»; la pantalla y las redirecciones quedan para el frontend.
- [x] Órdenes de compra, recepciones y facturas siguen funcionando (pruebas existentes en verde).
- [x] `verificar` en verde.
