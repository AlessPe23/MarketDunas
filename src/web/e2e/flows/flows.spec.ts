import { expect, request, test } from '@playwright/test'
import type { Page } from '@playwright/test'
import { adjust, call, createProduct, open, section, uniqueCode } from '../support/app.ts'
import type { SavedProduct } from '../support/app.ts'
import { ADMIN, AUTHORIZER_STATE, WEB_URL } from '../support/environment.ts'
import { workbook } from '../support/xlsx.ts'

/** Cada flujo actúa en la pantalla y después comprueba en la API lo que quedó en SQL Server. */
interface Catalog {
  products: SavedProduct[]
  stock: { productId: number; quantity: string }[]
}
const saved = async (page: Page, code: string) => (await call<Catalog>(page.request, 'GET', '/inventory/catalog?includeInactive=true')).products.find((product) => product.code === code)
const search = (page: Page) => page.getByRole('main').getByRole('searchbox').first()

test('registra, edita, desactiva y reactiva un producto', async ({ page }) => {
  const code = uniqueCode('CAT')
  await open(page, '/catalogo')
  await page.getByRole('button', { name: 'Registrar producto' }).click()
  const dialog = page.getByRole('dialog')
  const save = dialog.getByRole('button', { name: 'Registrar producto' })
  await save.click()
  await expect(dialog.getByRole('alert')).toContainText('Revisa los 3 campos')
  await expect(dialog.getByLabel('Código interno (SKU) *')).toBeFocused()
  await dialog.getByLabel('Código interno (SKU) *').fill(code)
  await dialog.getByLabel('Nombre *').fill(`Nuevo ${code}`)
  await dialog.getByLabel('Unidad de medida *').selectOption('und')
  await dialog.getByLabel('Precio de venta').fill('4.50')
  await save.click()
  await expect(dialog).toBeHidden()
  expect(await saved(page, code)).toMatchObject({ salePrice: '4.50', isActive: true })

  // Se ve de inmediato en Inventario, sin existencia.
  await page.getByRole('navigation', { name: 'Principal' }).getByRole('link', { name: 'Inventario' }).click()
  await expect(page.getByRole('heading', { level: 1, name: 'Inventario' })).toBeVisible()
  await search(page).fill(code)
  await expect(page.locator('tbody tr')).toHaveCount(1)
  await expect(page.locator('tbody tr')).toContainText('Sin dato')

  await page.getByRole('navigation', { name: 'Principal' }).getByRole('link', { name: 'Catálogo' }).click()
  await expect(page.getByRole('heading', { level: 1, name: 'Catálogo de productos' })).toBeVisible()
  await search(page).fill(code)
  await page.getByRole('button', { name: `Nuevo ${code}`, exact: true }).click()
  await dialog.getByLabel('Precio de venta').fill('5.25')
  await dialog.getByRole('button', { name: 'Guardar cambios' }).click()
  await expect(dialog).toBeHidden()
  expect(await saved(page, code)).toMatchObject({ salePrice: '5.25' })

  await page.getByRole('button', { name: /^Acciones para / }).click()
  await page.getByRole('menuitem', { name: /Desactivar/ }).click()
  await page.getByText('Inactivos').click()
  await expect(page.locator('tbody')).toContainText(code)
  expect(await saved(page, code)).toMatchObject({ isActive: false })
  await page.reload()
  await page.getByText('Inactivos').click()
  await search(page).fill(code)
  await page.getByRole('button', { name: /^Acciones para / }).click()
  await page.getByRole('menuitem', { name: /Activar/ }).click()
  await expect.poll(async () => (await saved(page, code))?.isActive).toBe(true)
})

test('rechaza un código repetido y avisa si otra persona cambió el producto', async ({ page }) => {
  const code = uniqueCode('VER')
  const product = await createProduct(page.request, code)
  // El diálogo se abre con la vista y oculta el resto a la tecnología de asistencia.
  await page.goto(`/catalogo?editar=${product.id}`)
  const dialog = page.getByRole('dialog')
  await expect(dialog).toBeVisible()
  await call(page.request, 'POST', `/products/${product.id}/deactivate`, { version: product.version })
  await dialog.getByLabel('Precio de venta').fill('9.99')
  await dialog.getByRole('button', { name: 'Guardar cambios' }).click()
  await expect(dialog.getByRole('alert')).toContainText('cambió después de consultarlo')
  expect(await saved(page, code)).toMatchObject({ salePrice: '4.50', isActive: false })
  await dialog.getByRole('button', { name: 'Cargar los datos actuales' }).click()
  await expect(dialog).toBeHidden()
  const repeated = await page.request.post('/api/v1/products', { headers: { 'X-MarketDunas': '1' }, data: { code, name: 'Otro', brand: null, presentation: null, categoryId: null, unitCode: 'und', supplierId: null, purchasePrice: null, salePrice: null } })
  expect(repeated.status()).toBe(409)
})

test('registra categoría, proveedor y unidad, y los conserva al recargar', async ({ page }) => {
  const suffix = uniqueCode('REF')
  await open(page, '/catalogo')
  const dialog = page.getByRole('dialog')
  for (const [tab, opener, name, fill] of [
    ['Categorías', 'Registrar categoría', `Categoría ${suffix}`, async () => {}],
    ['Proveedores', 'Registrar proveedor', `Proveedor ${suffix}`, () => dialog.getByLabel('Días que demora en entregar').fill('4')],
    ['Unidades', 'Registrar unidad', `Unidad ${suffix}`, async () => {
      await dialog.getByLabel('Código').fill(suffix)
      await dialog.getByLabel('Símbolo').fill('sc')
    }],
  ] as const) {
    await section(page, tab).click()
    await page.getByRole('button', { name: opener }).click()
    await dialog.getByLabel('Nombre').fill(name)
    await fill()
    await dialog.getByRole('button', { name: 'Guardar' }).click()
    await expect(dialog).toBeHidden()
    await page.reload()
    await section(page, tab).click()
    await expect(page.getByRole('main').getByText(name)).toBeVisible()
  }
  await expect(page.getByText('Solo cantidades enteras').first()).toBeVisible()
})

test('una entrada aumenta la existencia, deja un movimiento y actualiza el panel', async ({ page }) => {
  const code = uniqueCode('ENT')
  const product = await createProduct(page.request, code)
  // «Sin dato» no recibe entradas: antes necesita su carga inicial.
  await page.goto(`/entradas?producto=${product.id}`)
  await expect(page.getByRole('dialog')).toContainText('necesita su carga inicial')
  const authorizer = await request.newContext({ baseURL: WEB_URL, storageState: AUTHORIZER_STATE })
  await adjust(page.request, 'carga_inicial', [{ productId: product.id, countedQuantity: '0' }], { authorizer })
  await authorizer.dispose()
  await open(page, '/inventario')
  await search(page).fill(code)
  await page.getByRole('button', { name: /^Acciones para / }).click()
  await page.getByRole('menuitem', { name: 'Registrar entrada' }).click()
  const dialog = page.getByRole('dialog')
  const quantity = dialog.getByLabel(`Cantidad de ${product.name} (und)`)
  const save = dialog.getByRole('button', { name: 'Registrar entrada' })
  await quantity.fill('2.5')
  await save.click()
  await expect(quantity).toHaveAttribute('aria-invalid', 'true')
  await expect(dialog).toContainText('no admite decimales')
  await quantity.fill('24')
  await dialog.getByLabel('Documento de referencia').fill(`G-${code}`)
  await save.click()
  await expect(dialog).toBeHidden()
  await expect(page.getByRole('main').getByRole('listitem').filter({ hasText: `G-${code}` })).toBeVisible()

  // Segunda entrada desde el buscador: el saldo se acumula.
  await page.getByRole('button', { name: 'Registrar entrada' }).click()
  await dialog.getByRole('searchbox', { name: 'Agregar producto' }).fill(code)
  await page.keyboard.press('Enter')
  await expect(quantity).toBeFocused()
  await quantity.fill('6')
  await save.click()
  await expect(dialog).toBeHidden()

  const catalog = await call<Catalog>(page.request, 'GET', '/inventory/catalog')
  expect(catalog.stock.find((entry) => entry.productId === product.id)).toMatchObject({ quantity: '30' })
  await open(page, `/movimientos?producto=${product.id}`)
  const rows = page.locator('tbody tr')
  await expect(rows).toHaveCount(3)
  await expect(rows.nth(0)).toContainText(/\+6\s+und/)
  await expect(rows.nth(0)).toContainText(/30\s+und/)
  await expect(rows.nth(1)).toContainText(/\+24\s+und/)
  await expect(rows.nth(1)).toContainText(ADMIN.displayName)
  await open(page, '/')
  await expect(page.getByRole('main')).toContainText(`de ${product.name}`)
})

test('solicita, define una cantidad y rechaza; las decisiones quedan guardadas', async ({ page }) => {
  const first = await createProduct(page.request, uniqueCode('SUG'))
  const second = await createProduct(page.request, uniqueCode('SUG'))
  await page.goto(`/sugerencias?solicitar=${first.id}`)
  const dialog = page.getByRole('dialog')
  await dialog.getByRole('searchbox').fill(second.code)
  await dialog.getByRole('button', { name: `Agregar ${second.name}` }).click()
  await dialog.getByRole('button', { name: 'Solicitar', exact: true }).click()
  await expect(dialog).toBeHidden()

  interface Item { id: number; productId: number; suggestedQuantity: string | null; unavailableReason: string; decision: { decision: string; finalQuantity: string | null } | null }
  const list = async (decided: boolean) => (await call<{ items: Item[] }>(page.request, 'GET', `/purchase-suggestions?decided=${decided}&pageSize=200`)).items
  const pending = await list(false)
  const ids = [first, second].map((product) => pending.find((entry) => entry.productId === product.id))
  expect(ids[0]).toMatchObject({ suggestedQuantity: null, unavailableReason: 'sin_pronostico' })

  await open(page, `/evaluacion?sugerencia=${ids[0]?.id ?? 0}`)
  await expect(page.getByRole('heading', { level: 2, name: first.name })).toBeVisible()
  await page.getByRole('radio', { name: 'Definir cantidad' }).check()
  const quantity = page.getByLabel(/^Cantidad \(/)
  await quantity.fill('abc')
  await page.getByRole('button', { name: 'Confirmar cantidad' }).click()
  await expect(quantity).toHaveAttribute('aria-invalid', 'true')
  await quantity.fill('7')
  await page.getByLabel('Motivo (opcional)').fill('Motivo de prueba')
  await page.getByRole('button', { name: 'Confirmar cantidad' }).click()
  await expect(page.getByRole('heading', { level: 2, name: first.name })).toHaveCount(0)
  await open(page, `/evaluacion?sugerencia=${ids[1]?.id ?? 0}`)
  await page.getByRole('radio', { name: 'Rechazar' }).check()
  await page.getByRole('button', { name: 'Confirmar rechazo' }).click()
  await expect.poll(async () => (await list(true)).filter((entry) => [first.id, second.id].includes(entry.productId)).map((entry) => entry.decision?.decision).sort()).toEqual(['modificada', 'rechazada'])

  await open(page, '/evaluacion?vista=anteriores')
  await expect(page.locator('tbody tr').filter({ hasText: first.name })).toContainText('Motivo de prueba')
  await expect(page.locator('tbody tr').filter({ hasText: second.name })).toContainText('No se compra')
})

test('revisa un Excel, confirma y registra solo lo válido', async ({ page }) => {
  const code = uniqueCode('IMP')
  const buffer = workbook([
    ['Tipo de Producto', 'Producto', 'Variante', 'SKU', 'Stock', 'Último costo', 'Precio Venta Bruto'],
    ['Abarrotes', 'Harina', '1 KG BOLSA', code, '55', '3.10', '4.20'],
    ['Abarrotes', 'Harina', 'repetida', code, '1', '1', '2'],
    ['Abarrotes', 'Papa', 'X KG', `${code}-K`, '9', '1', '3.5'],
  ])
  await open(page, '/catalogo/importar')
  await page.getByLabel('Archivo de Excel').setInputFiles({ name: 'prueba.xlsx', mimeType: 'application/octet-stream', buffer })
  await expect(page.getByRole('region', { name: 'Filas rechazadas' })).toContainText('SKU repetido')
  expect(await saved(page, code), 'revisar no guarda nada').toBeUndefined()
  await page.getByRole('button', { name: 'Registrar 2 productos' }).click()
  await expect(page.getByText('Productos registrados', { exact: true })).toBeVisible()
  const imported = await saved(page, code)
  expect(imported).toMatchObject({ salePrice: '4.20', isActive: true })
  const catalog = await call<Catalog>(page.request, 'GET', '/inventory/catalog')
  expect(catalog.stock.some((entry) => entry.productId === imported?.id), 'no importa existencias').toBe(false)
})

test('crea una cuenta con un rol limitado: la pantalla y el servidor aplican sus permisos', async ({ page, browser }) => {
  const userName = uniqueCode('almacen')
  const password = 'clave larga de prueba'
  const role = `Rol ${userName}`
  await open(page, '/accesos')
  await section(page, 'Roles').click()
  await page.getByRole('button', { name: 'Crear rol' }).click()
  const dialog = page.getByRole('dialog')
  await dialog.getByLabel('Nombre').fill(role)
  await dialog.getByRole('checkbox', { name: /entradas/i }).check()
  await dialog.getByRole('button', { name: 'Guardar' }).click()
  await expect(dialog).toBeHidden()
  await section(page, 'Cuentas').click()
  await page.getByRole('button', { name: 'Crear cuenta' }).click()
  await dialog.getByLabel('Nombre de la persona').fill('Persona de almacén')
  await dialog.getByLabel('Usuario').fill(userName)
  await dialog.getByLabel('Contraseña inicial').fill(password)
  await dialog.getByRole('checkbox', { name: role }).check()
  await dialog.getByRole('button', { name: 'Guardar' }).click()
  await expect(dialog).toBeHidden()

  const context = await browser.newContext({ storageState: { cookies: [], origins: [] } })
  const other = await context.newPage()
  expect((await other.request.get('/api/v1/products')).status(), 'sin sesión').toBe(401)
  await other.goto('/entradas')
  await other.getByLabel('Usuario').fill(userName)
  await other.getByLabel('Contraseña').fill('no es la clave')
  await other.getByRole('button', { name: 'Entrar' }).click()
  await expect(other.getByRole('alert')).toContainText('no son correctos')
  await other.getByLabel('Contraseña').fill(password)
  await other.getByRole('button', { name: 'Entrar' }).click()
  // Llega a la vista que había pedido.
  await expect(other.getByRole('heading', { level: 1, name: 'Entradas de mercadería' })).toBeVisible()
  await expect(other.getByRole('button', { name: 'Registrar entrada' })).toBeVisible()
  await expect(other.getByRole('link', { name: 'Accesos' })).toHaveCount(0)
  await other.goto('/catalogo')
  await expect(other.getByRole('heading', { level: 1, name: 'Catálogo de productos' })).toBeVisible()
  await expect(other.getByRole('button', { name: 'Registrar producto' })).toHaveCount(0)
  expect((await other.request.post('/api/v1/categories', { headers: { 'X-MarketDunas': '1' }, data: { name: 'No permitido' } })).status(), 'sin permiso').toBe(403)
  expect((await other.request.post('/api/v1/auth/logout')).status(), 'sin la cabecera de la aplicación').toBe(403)

  await other.getByRole('button', { name: 'Persona de almacén' }).click()
  await other.getByRole('menuitem', { name: 'Cerrar sesión' }).click()
  await expect(other.getByRole('heading', { level: 1, name: 'Iniciar sesión' })).toBeVisible()
  expect((await other.request.get('/api/v1/products')).status(), 'sesión cerrada').toBe(401)
  await context.close()
})
