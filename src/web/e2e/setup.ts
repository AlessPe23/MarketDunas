import { expect, test } from '@playwright/test'
import { SEEDED_PRODUCTS, SEEDED_WITH_STOCK, adjust, call } from './support/app.ts'
import type { SavedProduct } from './support/app.ts'
import { ADMIN, AUTHORIZER, AUTHORIZER_STATE, STORAGE_STATE } from './support/environment.ts'

test('crea la primera cuenta desde la pantalla y registra los datos de prueba', async ({ page, browser }) => {
  await page.goto('/')
  await expect(page.getByRole('heading', { name: 'Crear la primera cuenta' })).toBeVisible()
  const create = page.getByRole('button', { name: 'Crear cuenta y entrar' })
  await page.getByLabel('Tu nombre').fill(ADMIN.displayName)
  await page.getByLabel('Usuario').fill(ADMIN.userName)
  await page.getByLabel('Contraseña', { exact: true }).fill('corta')
  await page.getByLabel('Repetir contraseña').fill('otra')
  await create.click()
  await expect(page.getByText('Usa al menos 10 caracteres.')).toBeVisible()
  await expect(page.getByText('Las contraseñas no coinciden.')).toBeVisible()
  await page.getByLabel('Contraseña', { exact: true }).fill(ADMIN.password)
  await page.getByLabel('Repetir contraseña').fill(ADMIN.password)
  await create.click()
  await expect(page.getByRole('heading', { level: 1, name: 'Panel general' })).toBeVisible()
  // Con la base vacía, el panel lo dice en lugar de mostrar cifras de relleno.
  await expect(page.getByText('Sin entradas en las últimas 12 semanas')).toBeVisible()

  const { request } = page
  const categories: { id: number }[] = []
  for (const name of ['Abarrotes', 'Bebidas', 'Limpieza']) categories.push(await call(request, 'POST', '/categories', { name }))
  const supplier = await call<{ id: number }>(request, 'POST', '/suppliers', { name: 'Proveedor de prueba', leadTimeDays: 2, isActive: true })
  const ids: number[] = []
  for (let index = 1; index <= SEEDED_PRODUCTS; index += 1) {
    const number = String(index).padStart(3, '0')
    const { id } = await call<SavedProduct>(request, 'POST', '/products', {
      code: `BAS-${number}`, name: `Artículo ${number}`, brand: null, presentation: null, categoryId: categories[index % 3]?.id ?? null, unitCode: 'und', supplierId: index % 2 ? supplier.id : null, purchasePrice: null, salePrice: `${index}.50`,
    })
    ids.push(id)
  }
  const role = await call<{ id: number }>(request, 'POST', '/roles', { name: 'Autoriza inventario', permissions: ['inventory.authorize'] })
  await call(request, 'POST', '/users', { ...AUTHORIZER, roleIds: [role.id] })
  const context = await browser.newContext({ storageState: { cookies: [], origins: [] } })
  await call(context.request, 'POST', '/auth/login', { userName: AUTHORIZER.userName, password: AUTHORIZER.password })
  // Solicitud 1: carga inicial aplicada. 2: conteo por autorizar. 3: borrador de merma.
  const counted = ids.slice(0, SEEDED_WITH_STOCK)
  await adjust(request, 'carga_inicial', counted.map((productId) => ({ productId, countedQuantity: '0' })), { authorizer: context.request })
  await call(request, 'POST', '/goods-receipts', { clientRequestId: crypto.randomUUID(), supplierId: supplier.id, documentReference: 'GUIA-1', lines: counted.map((productId, index) => ({ productId, quantity: String(index + 1) })) })
  await adjust(request, 'diferencia_conteo', [{ productId: ids[9] ?? 0, countedQuantity: '8' }, { productId: ids[10] ?? 0, countedQuantity: '11' }])
  await adjust(request, 'merma', [{ productId: ids[11] ?? 0, lostQuantity: '1' }], { submit: false })
  await context.storageState({ path: AUTHORIZER_STATE })
  await context.close()
  await call(request, 'POST', '/purchase-suggestions/requests', { clientRequestId: crypto.randomUUID(), productIds: ids.slice(0, 6) })
  await page.context().storageState({ path: STORAGE_STATE })
})
