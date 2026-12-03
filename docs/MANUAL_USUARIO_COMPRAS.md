# Manual de usuario – Compras

Cómo cargar la lista del proveedor, enviar una orden, recibirla en el celular, cruzarla con la factura y armar una cotización de precios de Homecenter.

Las imágenes ilustran las pantallas. Los nombres de botones y campos son los de la aplicación. El administrador trabaja en la web. El almacenista trabaja en el celular y no ve precios.

## 1. Cargar la lista de precios

Menú **Administración › Cargue de productos**.

1. Elija el proveedor.
2. Seleccione el Excel y pulse **Leer columnas**. Si el archivo tiene varias hojas, elija la que trae los productos.
3. Revise que Código, Descripción, Unidad y Precio apunten a la columna correcta.
4. Pulse **Cargar y guardar mapeo**.

El producto queda en **Productos del proveedor**, con el precio del archivo. Si vuelve a cargar el mismo producto con otro precio, la lista se actualiza. Si el Excel no trae código, el sistema le asigna uno.

![Cargue de productos](manual-compras/cargue-productos.jpg)

## 2. Crear y enviar la orden de compra

Menú **Compras › Órdenes de compra › nueva**.

1. Elija proveedor, obra y fecha.
2. Elija el insumo de ese proveedor. La cantidad y el precio pactado se toman de la lista. Si cambia el precio, escriba el motivo. Sin motivo, la línea no se agrega.
3. Pulse **+** y después **Guardar**. La orden queda en **Borrador** y todavía se puede corregir.
4. Pulse **Emitir**. La orden pasa a **Emitida**. Ese es el envío: el precio queda fijo y ya no se edita.

**PDF** muestra el documento. El administrador ve precios y total. El almacenista de esa obra ve descripción, unidad y cantidad, sin precios. Si la obra no es suya, no puede abrir la orden.

![Orden de compra en borrador](manual-compras/orden-compra.jpg)

## 3. Recibir la orden en el celular

El almacenista abre la app, sincroniza y entra a **Recepciones**. Solo aparecen las órdenes **Emitidas** de sus obras, con cantidades y sin precios.

![Lista de recepciones](manual-compras/recepciones-movil.jpg)

Al abrir la orden:

1. Elija el tipo de soporte (remisión o factura), el número y la fecha.
2. Escriba la cantidad conforme. Si algo se rechaza, indique la cantidad y el motivo.
3. Puede **Tomar foto** o **Elegir de galería**. El soporte es PDF o imagen (JPG, PNG o WEBP).
4. Pulse **Confirmar**.

![Registrar recepción](manual-compras/tomar-recepcion.jpg)

Sin señal, la recepción queda en **Pendientes** para enviarla al sincronizar. Con señal, la orden en la web pasa a **Recibida parcial** si aún falta cantidad, o a **Recibida** cuando llega todo lo pedido.

Una misma recepción no se duplica si el celular la envía dos veces. Un archivo que no sea PDF ni imagen no se acepta.

## 4. Registrar la factura

Menú **Facturas › nueva**. También puede importar una factura electrónica en **Compras › Facturas electrónicas**: el subtotal, el IVA y el total vienen del documento electrónico y el cruce es el mismo.

En una factura digitada, copie del papel estos tres valores, tal como están impresos:

- **Subtotal**
- **IVA**
- **Total**

Elija la orden recibida y agregue las líneas con la cantidad y el precio del papel. Debajo de la tabla verá la suma de las líneas y la diferencia contra el subtotal digitado. Si esa diferencia pasa de 100 pesos, se resalta.

### Cuando cuadra

La cantidad facturada no supera lo recibido, el precio es el pactado y el total del papel coincide con las líneas (hasta 100 pesos). La factura queda **Conciliada** y cuenta como costo en el informe de facturas. No hay que aprobarla.

![Factura conciliada](manual-compras/factura-conciliada.jpg)

### Cuando no cuadra

La factura queda **Con diferencias**. Pasa si el precio no es el pactado, si se factura más de lo recibido, si el total del papel no coincide, o si la factura no está ligada a una orden. En este último caso, antes de guardar aparece el aviso de que quedará con diferencias y deberá aprobarse con justificación. Cada línea sin orden queda como no pedida.

![Factura con diferencias](manual-compras/factura-diferencias.jpg)

El administrador decide:

- **Aprobar con justificación.** El texto tiene al menos 10 caracteres. La factura pasa a **Aprobada** y a partir de ahí cuenta como costo.
- **Rechazar.** Se indica el motivo. La factura pasa a **Rechazada**, no cuenta como costo y corresponde pedir nota crédito. Esa cantidad deja de verse como facturada, así que se puede cruzar de nuevo con otra factura.

Una factura conciliada, aprobada o rechazada ya no se edita.

## 5. Cotizar precios de Homecenter

Menú **Compras › Pricing**. Solo lo ve el administrador.

La pantalla muestra las cotizaciones ya guardadas, con número, nombre, fecha y total. El número y **Detalle** abren la cotización. **Eliminar** la borra. **Nueva cotización** abre el armado.

![Cotizaciones de pricing](manual-compras/pricing-lista.jpg)

### Armar la cotización

1. Elija la ciudad. El total usa el precio final de esa ciudad.
2. Busque por nombre o por número de Homecenter y pulse **Buscar**. Si escribe los dos, se busca por el número. **Agregar** suma el producto a la cotización. **Histórico** muestra el precio del último mes.
3. O cargue un Excel con Código, Descripción, Precio y Cantidad, y pulse **Cargar en la cotización**. Se usan el código y la cantidad del archivo. El precio del archivo no se usa: entra el precio de hoy. Si una fila no trae cantidad, entra con 1.
4. Revise los productos, cambie cantidades si hace falta y escriba el nombre. Por defecto es «Cotización» y la fecha.
5. Pulse **Guardar cotización**. Queda con un número CP- y se abre el detalle.

![Nueva cotización](manual-compras/pricing-nueva.jpg)

### Ver e imprimir

En el detalle, la ciudad aparece en el encabezado. La tabla trae código, producto, precio, cantidad y subtotal. Pulse el título de una columna para ordenar; otro clic invierte el orden.

**Imprimir** genera el informe con precios. **Imprimir sin precios** genera la solicitud de cotización: fecha, ciudad, código, descripción y cantidad, sin precio ni total. El nombre se cambia al salir del campo.

![Detalle de la cotización](manual-compras/pricing-detalle.jpg)

## 6. Qué revisar al terminar

| Lo que hizo | Lo que debe ver |
| --- | --- |
| Cargó el Excel | El producto y el precio están en la lista del proveedor |
| Emitió la orden | Estado Emitida. El almacenista no ve precios |
| Recibió en el celular | La orden queda Recibida o Recibida parcial |
| La factura coincide con lo recibido y con el papel | Conciliada, y suma en Informes › Facturas |
| La factura no coincide y se aprueba | Aprobada, y también suma |
| La factura no coincide y se rechaza | Rechazada, no suma, se pide nota crédito |
| Guardó una cotización de pricing | Número CP-. El detalle muestra código, cantidad y el precio de hoy |
| Imprimió sin precios | Solicitud de cotización, sin precio ni total |
