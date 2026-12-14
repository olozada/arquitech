import { tmpdir } from 'node:os'
import { join } from 'node:path'
import { expect, test, type Page } from '@playwright/test'
import { escribirLista } from './xlsx'

const usuarioAdmin = process.env.E2E_USUARIO ?? 'admin'
const claveInicial = process.env.E2E_CLAVE ?? ''
const claveNueva = process.env.E2E_CLAVE_NUEVA ?? 'Otra123456'
const marca = `E2E${Date.now().toString().slice(-8)}`
const producto = {
  proveedorId: '',
  codigo: marca,
  descripcion: `Material ${marca}`,
  precio: 10_000,
}

test.describe.configure({ mode: 'serial' })

test.beforeAll(() => {
  if (!claveInicial) {
    throw new Error('Defina E2E_CLAVE con la contraseña del usuario admin de la base de desarrollo.')
  }
})

test('carga la lista, emite la orden, recibe y concilia la factura', async ({ page }) => {
  test.setTimeout(180_000)
  await entrar(page)
  await cargarLista(page, 'lista-e2e.xlsx', producto.precio)
  const orden = await emitirOrden(page, 2)
  await recibir(page, orden.numero, orden.cantidad)
  await page.goto(orden.url)
  await expect(page.getByText('Estado: Recibida')).toBeVisible()

  const factura = await facturar(page, orden, orden.precio, `E2E-${Date.now()}`)
  await expect(page.getByText('Estado: Conciliada')).toBeVisible()
  expect(factura).toMatch(/\/facturas\/\d+$/)
})

test('una segunda carga cambia el precio y la factura que no cuadra se aprueba o se rechaza', async ({ page }) => {
  test.setTimeout(180_000)
  await entrar(page)
  producto.precio = 12_500
  await cargarLista(page, 'lista-e2e-actualizada.xlsx', producto.precio)
  const orden = await emitirOrden(page, 2)
  await recibir(page, orden.numero, orden.cantidad)

  const precioDistinto = redondear(orden.precio + 1)
  await facturar(page, orden, precioDistinto, `E2E-DIF-${Date.now()}`)
  await expect(page.getByText('Estado: ConDiferencias')).toBeVisible()
  const idDiferencia = Number(page.url().split('/').pop())
  const aprobada = await page.request.post(`/api/facturas/${idDiferencia}/aprobar`, {
    headers: { 'X-Requested-With': 'arquitectos' },
    data: { justificacion: 'Se acepta la diferencia de precio pactada con el proveedor.' },
  })
  expect(aprobada.ok()).toBeTruthy()
  await page.reload()
  await expect(page.getByText('Estado: Aprobada')).toBeVisible()

  await facturar(page, orden, precioDistinto, `E2E-REC-${Date.now()}`)
  await expect(page.getByText('Estado: ConDiferencias')).toBeVisible()
  const idRechazo = Number(page.url().split('/').pop())
  const rechazada = await page.request.post(`/api/facturas/${idRechazo}/rechazar`, {
    headers: { 'X-Requested-With': 'arquitectos' },
    data: { motivo: 'Pedir nota crédito por el precio de más.' },
  })
  expect(rechazada.ok()).toBeTruthy()
  await page.reload()
  await expect(page.getByText('Estado: Rechazada')).toBeVisible()
})

type OrdenEmitida = {
  url: string
  numero: string
  proveedorId: string
  obraId: string
  insumoId: string
  precio: number
  cantidad: number
}

async function cargarLista(page: Page, nombre: string, precio: number) {
  const ruta = join(tmpdir(), nombre)
  escribirLista(ruta, [
    ['Codigo', 'Descripcion', 'Unidad', 'Precio'],
    [producto.codigo, producto.descripcion, 'und', precio],
  ])
  await page.goto('/admin/cargue-productos')
  await page.getByRole('tab', { name: 'Cargar Excel' }).click()
  const proveedor = page.locator('#proveedor-cargue')
  await expect(proveedor.locator('option')).not.toHaveCount(1)
  await proveedor.selectOption(producto.proveedorId || { index: 1 })
  producto.proveedorId = await proveedor.inputValue()
  await page.locator('#archivo-productos').setInputFiles(ruta)
  await page.getByRole('button', { name: 'Leer columnas' }).click()
  const listo = page.getByRole('button', { name: 'Cargar y guardar mapeo' })
  const aviso = page.locator('.swal2-html-container')
  await Promise.race([
    listo.waitFor({ timeout: 30_000 }),
    aviso.waitFor({ timeout: 30_000 }).then(async () => {
      throw new Error(await aviso.innerText())
    }),
  ])
  await listo.click()
  await expect(page.locator('.swal2-title')).toHaveText('Cargue listo', { timeout: 30_000 })
  await page.locator('.swal2-confirm').click()
  await page.getByRole('tab', { name: 'Productos' }).click()
  await page.locator('#buscar-productos').fill(producto.codigo)
  const fila = page.locator('table.tabla-productos tbody tr', { hasText: producto.codigo })
  await expect(fila).toContainText(producto.descripcion)
  await expect(fila).toContainText(precioVisible(precio))
}

async function emitirOrden(page: Page, cantidad: number): Promise<OrdenEmitida> {
  await page.goto('/compras/ordenes/nueva')
  const proveedor = page.locator('select').nth(0)
  const obra = page.locator('select').nth(1)
  const insumo = page.locator('select').nth(2)
  await proveedor.selectOption(producto.proveedorId)
  await obra.selectOption({ index: 1 })
  const opcion = insumo.locator('option', { hasText: producto.descripcion })
  await expect(opcion).toHaveCount(1, { timeout: 15_000 })
  await insumo.selectOption({ label: producto.descripcion })
  await expect.poll(async () => Number(await page.getByPlaceholder('Precio pactado').inputValue())).toBe(producto.precio)
  const precio = Number(await page.getByPlaceholder('Precio pactado').inputValue())
  await page.getByPlaceholder('Cantidad').fill(String(cantidad))
  await page.getByRole('button', { name: '+', exact: true }).click()
  await expect(page.locator('table tbody tr')).toHaveCount(1)

  const datos: OrdenEmitida = {
    url: '',
    numero: '',
    proveedorId: await proveedor.inputValue(),
    obraId: await obra.inputValue(),
    insumoId: await insumo.inputValue(),
    precio,
    cantidad,
  }
  await page.getByRole('button', { name: 'Guardar' }).click()
  const aviso = page.locator('.swal2-html-container')
  await Promise.race([
    page.waitForURL(/\/compras\/ordenes\/\d+/, { timeout: 20_000 }),
    aviso.waitFor({ timeout: 20_000 }).then(async () => {
      throw new Error(await aviso.innerText())
    }),
  ])
  await expect(page.getByText('Estado: Borrador')).toBeVisible()
  datos.url = page.url()
  await page.getByRole('button', { name: 'Emitir' }).click()
  await expect(page.getByText('Estado: Emitida')).toBeVisible()
  datos.numero = (await page.locator('h1').innerText()).trim()
  return datos
}

async function recibir(page: Page, numero: string, cantidad: number) {
  await page.goto('/compras/recepciones')
  await page.getByRole('link', { name: numero }).click()
  await page.getByPlaceholder('Número de soporte').fill(`REM-${Date.now()}`)
  await page.locator('table input').first().fill(String(cantidad))
  await page.getByRole('button', { name: 'Confirmar' }).click()
  await expect(page.getByRole('heading', { name: 'Recepciones' })).toBeVisible()
}

async function facturar(page: Page, orden: OrdenEmitida, precio: number, numero: string) {
  await page.goto('/facturas/nueva')
  await page.locator('#factura-numero').fill(numero)
  await page.locator('#factura-proveedor').selectOption(orden.proveedorId)
  const ordenOpcion = page.locator('#factura-orden option', { hasText: orden.numero })
  await expect(ordenOpcion).toBeAttached({ timeout: 15_000 })
  await page.locator('#factura-orden').selectOption({ label: (await ordenOpcion.innerText()) })
  await expect(page.locator(`#linea-construccion option[value="${orden.obraId}"]`)).toHaveCount(1)
  await page.locator('#linea-construccion').selectOption(orden.obraId)
  await expect(page.locator(`#linea-insumo option[value="${orden.insumoId}"]`)).toHaveCount(1, { timeout: 30_000 })
  await page.locator('#linea-insumo').selectOption(orden.insumoId)
  await page.locator('#linea-cantidad').fill(String(orden.cantidad))
  await page.locator('#linea-precio').fill(String(precio))
  await page.getByRole('button', { name: 'Agregar material' }).click()
  const subtotal = redondear(precio * orden.cantidad)
  await page.locator('#factura-subtotal').fill(String(subtotal))
  await page.locator('#factura-iva').fill('0')
  await page.locator('#factura-total-doc').fill(String(subtotal))
  await page.getByRole('button', { name: 'Registrar' }).click()
  await expect(page.locator('.swal2-title')).toHaveText('Factura registrada')
  await page.locator('.swal2-confirm').click()
  await expect(page).toHaveURL(/\/facturas\/\d+$/)
  return page.url()
}

function redondear(valor: number) {
  return Math.round(valor * 100) / 100
}

function precioVisible(valor: number) {
  return new Intl.NumberFormat('es-CO', { minimumFractionDigits: 2, maximumFractionDigits: 2 }).format(valor)
}

async function entrar(page: Page) {
  if (!await intentarIngreso(page, claveInicial)) {
    await intentarIngreso(page, claveNueva)
  }
  await page.waitForURL((url) => !url.pathname.endsWith('/login'))
  if (page.url().includes('/cuenta/contrasena')) {
    throw new Error('El usuario admin tiene pendiente el cambio de contraseña. La prueba no la modifica.')
  }
}

async function intentarIngreso(page: Page, clave: string) {
  await page.goto('/login')
  await page.getByLabel('Usuario').fill(usuarioAdmin)
  await page.getByLabel('Contraseña', { exact: true }).fill(clave)
  await page.getByRole('button', { name: 'Ingresar' }).click()
  const error = page.locator('.swal2-title')
  const ok = await Promise.race([
    page.waitForURL((url) => !url.pathname.endsWith('/login'), { timeout: 8_000 }).then(() => true).catch(() => false),
    error.waitFor({ state: 'visible', timeout: 8_000 }).then(() => false).catch(() => false),
  ])
  if (!ok && await error.isVisible()) {
    await page.locator('.swal2-confirm').click()
  }
  return ok
}
