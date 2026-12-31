import AxeBuilder from '@axe-core/playwright'
import { expect, test } from '@playwright/test'
import type { Page } from '@playwright/test'
import { call, createProduct, open, overflow, settled, uniqueCode } from '../support/app.ts'
import { ADMIN, AUTHORIZER_STATE, WEB_URL } from '../support/environment.ts'
import { workbook } from '../support/xlsx.ts'

/** Las mismas reglas que las comprobaciones generales de `views/accessibility.spec.ts`. */
const TAGS = ['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa']
const main = (page: Page) => page.getByRole('main')
const newBarcode = () => `9${String(Math.floor(Math.random() * 1e13)).padStart(13, '0')}88`
interface WithBarcodes { id: number; code: string; barcodes: string[]; name: string; salePrice: string | null }
const read = (page: Page, id: number) => call<WithBarcodes>(page.request, 'GET', `/products/${id}`)

test('el código de barras se registra aparte del SKU, no se repite y sirve para buscar', async ({ page }) => {
  const product = await createProduct(page.request, uniqueCode('BAR'))
  const other = await createProduct(page.request, uniqueCode('BAR'))
  const [first, second] = [newBarcode(), newBarcode()]
  const dialog = page.getByRole('dialog')
  const field = dialog.getByLabel('Códigos de barras')
  const save = dialog.getByRole('button', { name: 'Guardar cambios' })
  await page.goto(`/catalogo?editar=${product.id}`)
  await field.fill('4006381333932')
  await expect(dialog).toContainText('no coincide con el estándar')
  // Un lector termina cada lectura con Enter: agrega una línea, no envía el formulario.
  await field.fill('')
  await field.pressSequentially(first)
  await page.keyboard.press('Enter')
  await field.pressSequentially(second)
  await save.click()
  await expect(dialog).toBeHidden()
  expect(await read(page, product.id)).toMatchObject({ code: product.code, barcodes: [first, second] })

  await page.goto(`/catalogo?editar=${other.id}`)
  await field.fill(first)
  await save.click()
  await expect(field).toHaveAttribute('aria-invalid', 'true')
  await expect(dialog).toContainText(`ya pertenece al producto ${product.code}`)
  expect((await read(page, other.id)).barcodes).toEqual([])

  for (const text of [second, product.code, product.name]) {
    await open(page, `/inventario?buscar=${encodeURIComponent(text)}`)
    await expect(page.locator('tbody tr')).toHaveCount(1)
    await expect(page.locator('tbody tr')).toContainText(product.name)
  }
  await open(page, '/catalogo')
  await main(page).getByRole('searchbox').fill(product.code)
  await expect(page.locator('tbody tr')).toContainText(`${first} · Interno`)
  await page.getByLabel('Código de barras').selectOption({ label: 'Dígito no GS1' })
  await expect(main(page)).toContainText('Ningún producto coincide')
  await page.getByLabel('Código de barras').selectOption({ label: 'Códigos internos' })
  await expect(page.locator('tbody tr')).toContainText(product.name)
  // En un buscador de producto, la lectura elige directamente.
  await open(page, '/movimientos')
  await main(page).getByRole('searchbox').fill(second)
  await page.keyboard.press('Enter')
  await expect(page).toHaveURL(new RegExp(`producto=${product.id}`))

  await open(page, `/historial?tipo=producto&producto=${product.id}`)
  const change = main(page).locator('details').first()
  await expect(change).toContainText(`Producto modificado: ${product.code}`)
  await expect(change).toContainText(ADMIN.displayName)
  await change.locator('summary').click()
  await expect(change).toContainText(`Vacío → ${[first, second].sort().join(', ')}`)
})

for (const [name, barcode] of [['inicio', () => ` ${newBarcode()}`], ['final', () => `${newBarcode()} `]] as const) {
  test(`editar otros datos conserva el espacio al ${name} del código de barras`, async ({ page }) => {
    const product = await createProduct(page.request, uniqueCode('ESP'))
    const original = barcode()
    await call(page.request, 'PUT', `/products/${product.id}`, { ...product, id: undefined, isActive: undefined, barcodes: [original] })
    const dialog = page.getByRole('dialog')
    await page.goto(`/catalogo?editar=${product.id}`)
    await expect(dialog.getByLabel('Códigos de barras')).toHaveValue(original)
    await dialog.getByLabel('Nombre *').fill('Nombre editado')
    await dialog.getByLabel('Precio de venta').fill('5.25')
    await dialog.getByRole('button', { name: 'Guardar cambios' }).click()
    await expect(dialog).toBeHidden()
    expect(await read(page, product.id)).toMatchObject({ code: product.code, name: 'Nombre editado', salePrice: '5.25', barcodes: [original] })
  })
}

test('volver a importar el Excel completa solo los códigos de barras que faltan y queda en el historial', async ({ page }) => {
  const product = await createProduct(page.request, uniqueCode('COM'))
  const barcode = newBarcode()
  const buffer = workbook([
    ['Tipo de Producto', 'Producto', 'Variante', 'Código de barras', 'SKU', 'Precio Venta Bruto'],
    ['Abarrotes', 'Otro nombre', '1 KG', barcode, product.code, '99.00'],
  ])
  const fileName = `${product.code}.xlsx`
  await open(page, '/catalogo/importar')
  await page.getByLabel('Archivo de Excel').setInputFiles({ name: fileName, mimeType: 'application/octet-stream', buffer })
  await page.getByRole('button', { name: 'Completar 1 código de barras' }).click()
  await expect(page.getByText('Se completaron 1 código de barras.').first()).toBeVisible()
  expect(await read(page, product.id)).toMatchObject({ code: product.code, name: product.name, salePrice: '4.50', barcodes: [barcode] })

  await open(page, '/historial?tipo=importacion')
  const entry = main(page).locator('details').filter({ hasText: fileName })
  await entry.locator('summary').click()
  await expect(entry).toContainText('Huella del archivo')
  await open(page, `/historial?tipo=producto&producto=${product.id}`)
  await expect(main(page)).toContainText(`Desde ${fileName}`)
})

test('movimientos y entradas se filtran por fecha, clase y proveedor, y los filtros siguen al recargar', async ({ page }) => {
  await open(page, '/movimientos')
  await page.getByLabel('Clase de movimiento').selectOption('recepcion')
  await page.getByLabel('Desde').fill('2024-01-01')
  await settled(page)
  const pager = page.getByRole('navigation', { name: 'Paginación de movimientos' })
  await expect(pager).toContainText('Página 1 de')
  await pager.getByRole('button', { name: 'Página siguiente' }).click()
  await expect(page).toHaveURL(/clase=recepcion&desde=2024-01-01&pagina=2/)
  await page.reload()
  await expect(pager).toContainText('Página 2 de')
  await expect(page.getByLabel('Clase de movimiento')).toHaveValue('recepcion')
  await page.getByLabel('Hasta').fill('2023-12-31')
  await expect(page.getByText('Debe ser igual o posterior a la fecha inicial.')).toBeVisible()
  await page.getByLabel('Desde').fill('')
  await expect(main(page)).toContainText('Ningún movimiento coincide')
  await page.getByRole('button', { name: 'Quitar filtros' }).click()
  await expect(page.locator('tbody tr').first()).toBeVisible()

  const supplier = await call<{ id: number }>(page.request, 'POST', '/suppliers', { name: `Proveedor ${uniqueCode('FIL')}`, leadTimeDays: null, isActive: true })
  await open(page, '/entradas')
  await expect(main(page).locator('details').filter({ hasText: 'GUIA-1' })).toBeVisible()
  await page.getByLabel('Proveedor').selectOption(String(supplier.id))
  await expect(main(page)).toContainText('Ninguna entrada coincide')
  await page.getByLabel('Proveedor').selectOption({ label: 'Proveedor de prueba' })
  const receipt = main(page).locator('details').filter({ hasText: 'GUIA-1' })
  await receipt.locator('summary').click()
  await expect(receipt).toContainText('BAS-001')
  await page.getByLabel('Hasta').fill('2024-01-01')
  await expect(main(page)).toContainText('Ninguna entrada coincide')
})

test('las sugerencias se paginan, buscan y ordenan en el servidor sin perder los filtros', async ({ page }) => {
  const mark = uniqueCode('PAG')
  const products = await Promise.all(Array.from({ length: 30 }, (_, index) => createProduct(page.request, `${mark}-${String(index + 1).padStart(2, '0')}`)))
  await call(page.request, 'POST', '/purchase-suggestions/requests', { clientRequestId: crypto.randomUUID(), productIds: products.map((product) => product.id) })
  await open(page, '/sugerencias')
  await page.getByRole('searchbox', { name: 'Buscar sugerencias' }).fill(`${mark}-`)
  await expect(main(page)).toContainText('30 productos por evaluar')
  await page.getByLabel('Ordenar').selectOption({ label: 'Producto, de la A a la Z' })
  const items = page.getByRole('region', { name: /por evaluar/ }).getByRole('button', { name: new RegExp(mark) })
  await expect(items).toHaveCount(25)
  await expect(items.first()).toContainText(`${mark}-01`)
  await page.getByRole('navigation', { name: 'Paginación de sugerencias' }).getByRole('button', { name: 'Página siguiente' }).click()
  await expect(items).toHaveCount(5)
  await expect(items.first()).toContainText(`${mark}-26`)
  await page.reload()
  await expect(items).toHaveCount(5)
  await expect(page.getByRole('searchbox', { name: 'Buscar sugerencias' })).toHaveValue(`${mark}-`)
  await items.nth(1).click()
  await expect(page.getByRole('heading', { level: 2, name: `Producto ${mark}-27` })).toBeVisible()
  await expect(items).toHaveCount(5)

  // Un enlace a una sugerencia que no está en la página visible muestra su detalle.
  const all = await call<{ id: number; productId: number }[]>(page.request, 'GET', '/purchase-suggestions/pending')
  const linked = all.find((entry) => entry.productId === products[2]?.id)?.id ?? 0
  await open(page, `/sugerencias?buscar=${mark}-30&sugerencia=${linked}`)
  await expect(page.getByRole('heading', { level: 2, name: `Producto ${mark}-03` })).toBeVisible()
  await page.getByRole('link', { name: 'Evaluar', exact: true }).click()
  await expect(page.getByRole('heading', { level: 2, name: `Producto ${mark}-03` })).toBeVisible()
  const next = page.getByRole('button', { name: 'Sugerencia siguiente' })
  await next.click()
  await expect(page.getByRole('heading', { level: 2, name: `Producto ${mark}-03` })).toHaveCount(0)
  await settled(page)
  await expect(next).toBeFocused()
})

test('una cuenta que no administra los accesos no ve el historial', async ({ browser }) => {
  const context = await browser.newContext({ storageState: AUTHORIZER_STATE })
  const page = await context.newPage()
  await open(page, '/historial')
  await expect(main(page)).toContainText('Tu cuenta no puede ver el historial')
  await expect(page.getByRole('link', { name: 'Autorizaciones' })).toBeVisible()
  await expect(page.getByRole('link', { name: 'Historial de cambios' })).toHaveCount(0)
  expect((await context.request.get('/api/v1/audit-log')).status()).toBe(403)
  await context.close()
})

test('después de cerrar sesión, una copia de la cookie ya no sirve', async ({ browser }) => {
  const context = await browser.newContext({ storageState: { cookies: [], origins: [] } })
  const page = await context.newPage()
  await page.goto('/')
  await page.getByLabel('Usuario').fill(ADMIN.userName)
  await page.getByLabel('Contraseña').fill(ADMIN.password)
  await page.getByRole('button', { name: 'Entrar' }).click()
  await expect(page.getByRole('heading', { level: 1, name: 'Panel general' })).toBeVisible()
  const copy = await browser.newContext({ baseURL: WEB_URL, storageState: await context.storageState() })
  expect((await copy.request.get('/api/v1/products')).status()).toBe(200)
  await page.getByRole('button', { name: ADMIN.displayName }).click()
  await page.getByRole('menuitem', { name: 'Cerrar sesión' }).click()
  await expect(page.getByRole('heading', { level: 1, name: 'Iniciar sesión' })).toBeVisible()
  expect((await copy.request.get('/api/v1/products')).status()).toBe(401)
  const stolen = await copy.newPage()
  await stolen.goto('/')
  await expect(stolen.getByRole('heading', { level: 1, name: 'Iniciar sesión' })).toBeVisible()
  await copy.close()
  await context.close()
})

for (const width of [1440, 390]) {
  test(`filtros, historial abierto y formulario con códigos a ${width} px: axe y sin desbordes`, async ({ page }) => {
    const product = await createProduct(page.request, uniqueCode('AXE'), 'Producto con un nombre bastante largo para comprobar que el historial no se desborda')
    const check = async () => {
      expect(await overflow(page)).toBeLessThanOrEqual(0)
      expect((await new AxeBuilder({ page }).withTags(TAGS).analyze()).violations.map((violation) => `${violation.id}: ${violation.nodes.map((node) => node.html).join(' ')}`)).toEqual([])
    }
    await open(page, `/historial?tipo=producto&producto=${product.id}`, width)
    await main(page).locator('summary').first().click()
    await check()
    await open(page, '/movimientos?desde=2026-12-02&hasta=2026-12-01', width)
    await check()
    await open(page, '/entradas?hasta=2020-01-01', width)
    await check()
    await page.goto(`/catalogo?editar=${product.id}`)
    await page.getByRole('dialog').getByLabel('Códigos de barras').fill('4006381333932')
    await check()
  })
}
