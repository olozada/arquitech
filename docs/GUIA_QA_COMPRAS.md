# Guía de QA – Flujo de compras

Recorrido para probar el módulo de punta a punta: lista de precios, orden de compra, recepción en el celular y factura, con los resultados de la imagen (cuadra, diferencias, aprobación y rechazo).

## Dónde probar

| Superficie | Dirección |
| --- | --- |
| Web publicada | Sitio Arquitech, menú **Compras** y **Administración** |
| Web local | `http://localhost:5173` con la API en `http://localhost:5190` |
| Celular | App Flutter con el usuario Almacenista. Debe apuntar a la misma API que la web |

El administrador entra por la web. El almacenista entra por el celular. En la web, el almacenista solo ve **Recepciones** y no ve precios.

Antes de la recepción móvil, confirme que el celular ya sincronizó después de emitir la orden. La orden tiene que estar **Emitida**. Un borrador no viaja al teléfono.

## Datos de la prueba

Use un proveedor de prueba, una obra asignada al almacenista y un producto de ese proveedor. Anote estos valores; los casos de factura los reutilizan.

| Dato | Valor de ejemplo |
| --- | --- |
| Producto | Cemento |
| Precio de lista y precio pactado | 10.000 |
| Cantidad pedida | 10 |
| Cantidad recibida conforme | 10 |
| Subtotal, IVA y total del papel | 100.000, 0 y 100.000 |

Parámetros vigentes en **Administración › Parámetros de compras**:

- `ToleranciaPrecioLinea` = 0 (el precio de la línea tiene que ser exacto).
- `ToleranciaRedondeo` = 100 (el subtotal y el total del documento pueden diferir hasta 100 pesos).

El usuario de almacén de prueba es `almacenista`. Tiene que tener la obra de la orden. Si entra a otra obra, la recepción debe quedar prohibida.

## Preparación

1. Entre como administrador.
2. Confirme que el proveedor y la obra están activos.
3. En **Administración › Usuarios**, el almacenista tiene marcada esa obra.
4. Tenga a mano un Excel del proveedor con columnas de código, descripción, unidad y precio. Si el archivo no trae código, el cargue asigna uno.

## Caso 1 – Lista de precios

**Quién:** administrador. **Pantalla:** Administración › Cargue de productos.

1. Elija el proveedor.
2. Seleccione el Excel y pulse leer. Elija la hoja si el archivo tiene varias.
3. Confirme las columnas sugeridas (código, descripción, unidad, precio) y cargue.
4. En la lista del mismo proveedor debe aparecer el producto con el precio del Excel.
5. Vuelva a cargar el mismo archivo con un precio distinto. El precio de la lista cambia y el anterior queda en el historial.

**Esperado:** el producto queda disponible para armar la orden. Un archivo sin las columnas obligatorias no se carga y muestra el aviso.

## Caso 2 – Orden de compra y envío

**Quién:** administrador. **Pantalla:** Compras › Órdenes de compra › nueva (`/compras/ordenes/nueva`).

1. Elija proveedor, obra y fecha.
2. Agregue el producto. La cantidad es 10 y el precio pactado es el de la lista (10.000).
3. Si escribe un precio distinto al de la lista, el guardado exige el motivo. Sin motivo, no guarda.
4. **Guardar.** El estado queda **Borrador**. Todavía se puede editar.
5. **Emitir.** El estado pasa a **Emitida**. Ya no se edita. Este es el envío: no hay un segundo aprobador.
6. Abra el PDF con el administrador. Debe verse precio, subtotal y valor total.
7. Descargue el mismo PDF con el almacenista (obra asignada). Solo se ven descripción, unidad y cantidad. No aparece la palabra Subtotal ni el precio.

**Esperado:** la orden emitida queda fija. El almacenista de otra obra recibe “No tiene acceso a esta obra” al abrir el PDF, los saldos o el soporte.

## Caso 3 – Recepción en el celular

**Quién:** almacenista. **Pantalla:** Inicio › Recepciones.

1. Sincronice. La orden emitida aparece en Recepciones, con cantidades y sin precios.
2. Ábrala. Compruebe pedido y saldo. No debe haber precio pactado ni valor.
3. Registre la recepción: tipo de soporte Remisión, número y fecha, cantidad conforme 10. Puede tomar foto o elegirla de la galería (PDF, JPG, PNG o WEBP).
4. Confirme. Si no hay red, queda en Pendientes como “Pendiente de enviar”.
5. Sincronice. La recepción sube y, si hay foto, la foto sube después.
6. En la web, la orden pasa a **Recibida**. El administrador ve el soporte. Un PNG se abre como imagen PNG, no como JPEG.

Repita una parte de la cantidad (por ejemplo 4 y luego 6) en otra orden. La primera deja la orden en **Recibida parcial** y la segunda en **Recibida**.

**Esperado adicional:**

- Enviar dos veces la misma recepción (mismo identificador, mismo usuario) no duplica el registro.
- El mismo identificador con otro usuario responde conflicto.
- Un archivo `.exe` no se guarda: “El soporte debe ser PDF o imagen.”
- Sin la obra asignada, la recepción se rechaza aunque el identificador ya exista.

La recepción también se puede hacer en la web, en Compras › Recepciones. El caso de la imagen es el del celular: cantidades, sin precios.

## Caso 4 – Factura que cuadra

**Quién:** administrador. **Pantalla:** Facturas › nueva.

Use la orden del caso 3, ya recibida por completo.

1. Elija el proveedor y la orden emitida o recibida.
2. Agregue la línea: cantidad 10, precio 10.000, ligada a la línea de la orden.
3. Digite el papel, sin recalcularlo a mano en otro lado: Subtotal 100.000, IVA 0, Total 100.000.
4. Guarde.

**Esperado:** estado **Conciliada**. El cruce de cada línea queda bien. En Informes › Facturas esa factura suma como costo. No hace falta que el administrador la apruebe.

## Caso 5 – No cuadra y el administrador aprueba

Arme otra orden, emítala y recíbala igual. Facture con una diferencia real:

- Precio de la línea 10.001 (con tolerancia de precio en 0), o
- Subtotal digitado 100.050 si la suma de las líneas es 100.000 y quiere probar solo el total, o
- Subtotal digitado 105.000 (supera la tolerancia de 100 pesos).

Guarde.

**Esperado:** estado **Con diferencias**. La línea marca diferencia de precio, cantidad facturada sin recibir, o el total no cuadra, según lo que haya cambiado. No suma como costo todavía.

Apruebe con el administrador. La justificación tiene al menos 10 caracteres:

`POST /api/facturas/{id}/aprobar` con `{ "justificacion": "Se acepta la diferencia de precio pactada con el proveedor." }`

En la pantalla de la factura todavía no hay botón Aprobar. Use el servicio con la sesión del administrador.

**Esperado:** estado **Aprobada**. Quedan guardados quién aprobó y la justificación. A partir de ahí sí cuenta como costo en el informe de facturas.

## Caso 6 – No cuadra y el administrador rechaza

Repita una factura con diferencias. Rechácela:

`POST /api/facturas/{id}/rechazar` con `{ "motivo": "Pedir nota crédito por el precio de más." }`

**Esperado:** estado **Rechazada**. No cuenta como costo. La cantidad de esa factura deja de verse como facturada, así que una factura nueva de la misma orden puede cruzarse de nuevo. El mensaje de negocio es pedir nota crédito.

## Caso 7 – Factura sin orden de compra

1. Nueva factura del mismo proveedor, sin elegir orden.
2. Antes de guardar, la pantalla advierte: “La factura no está ligada a una orden de compra. Quedará con diferencias y deberá aprobarse con justificación.”
3. Digite subtotal, IVA y total. Guarde.

**Esperado:** no queda aprobada sola. Estado **Con diferencias** y cada línea **No pedido**. Sigue el mismo camino del caso 5 o del caso 6.

## Caso 8 – Totales del papel

En una factura digitada, subtotal, IVA y total son los del documento, no la suma que calcula la pantalla.

| Líneas | Subtotal digitado | Total digitado | Resultado |
| --- | --- | --- | --- |
| Suman 100.000 y el precio y lo recibido coinciden | 100.050 | 100.050 | Cuadra: dentro de los 100 pesos |
| Suman 100.000 | 105.000 | 105.000 | Con diferencias: el total no cuadra |
| Cualquiera | 0 | 0 | No guarda: “Indique el subtotal, el IVA y el total de la factura.” |

Debajo de las líneas se ve la suma y la diferencia contra el subtotal digitado. Si pasa la tolerancia, la diferencia se resalta.

Una factura electrónica no se digita: subtotal, IVA y total vienen de la vista. El resto del cruce es el mismo.

## Caso 9 – Factura electrónica

**Pantalla:** Compras › Facturas electrónicas.

1. Abra una factura de la vista que todavía no se haya importado.
2. Asigne proveedor, obra, orden e insumos de cada línea.
3. Impórtela.

**Esperado:** la factura queda ligada a la orden y pasa por el mismo cruce. Si cuadra, **Conciliada**. Si no, **Con diferencias**. Importar otra vez el mismo CUFE no crea una segunda factura.

Si la vista está vacía en el ambiente, este caso se anota como bloqueado. No se inventan filas en la base del sitio.

## Tolerancia absoluta por línea

Antes de subir `ToleranciaPrecioValor` en producción, en **QA** (base con facturas electrónicas reales ya importadas):

1. Anote cuántas facturas electrónicas hay en cada estado (`PendienteCruce`, `ConDiferencias`, `Conciliada`, etc.).
2. Con `ToleranciaPrecioValor` = **0** (y el porcentaje actual), ejecute **Cruce** en lote o una a una sobre las pendientes y anote el estado resultante.
3. Repita el cruce (solo sobre las que sigan en `PendienteCruce` o `ConDiferencias` y permitan re-cruce) con valores **1**, **10** y **100**.
4. No cambie manualmente facturas ya `Conciliada` / `Aprobada` / `Rechazada`; deben permanecer igual sin re-cruce.

| `ToleranciaPrecioValor` | Total facturas electrónicas cruzadas | Pasaron a Conciliada | Pasaron a ConDiferencias | Sin cambio de estado |
| --- | --- | --- | --- | --- |
| 0 | | | | |
| 1 | | | | |
| 10 | | | | |
| 100 | | | | |

## Caso 10 – Lo que no debe volver a cambiar

- Una factura conciliada, aprobada o rechazada no se edita.
- Cambiar después la tolerancia no mueve una factura que ya quedó conciliada.
- Las facturas viejas, migradas como aprobadas, siguen aprobadas y no entran a este recorrido.

## Lista de comprobación

| # | Caso | Resultado |
| --- | --- | --- |
| 1 | Cargar el Excel del proveedor | El producto y el precio quedan en la lista |
| 2 | Guardar la orden y emitirla | Emitida, con precio fijo. El PDF del almacenista no tiene precios |
| 3 | Recibir en el celular y sincronizar | La orden queda recibida. Sin red, queda pendiente y luego sube |
| 4 | Factura igual a lo recibido y al precio, con total del papel | Conciliada, cuenta como costo |
| 5 | Factura que no cuadra y se aprueba con justificación | Aprobada, cuenta como costo |
| 6 | Factura que no cuadra y se rechaza | Rechazada, se pide nota crédito, no cuenta como costo |
| 7 | Factura sin orden | Con diferencias y líneas no pedidas. No queda aprobada sola |
| 8 | Subtotal del papel a más de 100 pesos de las líneas | Con diferencias |
| 9 | Importar factura electrónica | Mismo cruce. Un CUFE repetido no duplica |
| 10 | Almacenista de otra obra | No abre la orden, el PDF, los saldos ni el soporte |
