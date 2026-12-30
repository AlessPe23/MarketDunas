import { expect, test } from '@playwright/test'
import { SEEDED_PRODUCTS, SEEDED_WITH_STOCK, call } from './support/app.ts'
import type { SavedProduct } from './support/app.ts'
import { ADMIN, STORAGE_STATE } from './support/environment.ts'

test('crea la primera cuenta desde la pantalla y registra los datos de prueba', async ({ page }) => {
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
  await call(request, 'POST', '/goods-receipts', { clientRequestId: crypto.randomUUID(), supplierId: supplier.id, documentReference: 'GUIA-1', lines: ids.slice(0, SEEDED_WITH_STOCK).map((productId, index) => ({ productId, quantity: String(index + 1) })) })
  await call(request, 'POST', '/purchase-suggestions/requests', { clientRequestId: crypto.randomUUID(), productIds: ids.slice(0, 6) })
  await page.context().storageState({ path: STORAGE_STATE })
})
