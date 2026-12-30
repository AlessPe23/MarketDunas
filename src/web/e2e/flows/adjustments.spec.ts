import AxeBuilder from '@axe-core/playwright'
import { expect, test as base } from '@playwright/test'
import type { Page } from '@playwright/test'
import { adjust, call, createProduct, open, overflow, settled, uniqueCode } from '../support/app.ts'
import type { SavedAdjustment } from '../support/app.ts'
import { ADMIN, AUTHORIZER, AUTHORIZER_STATE } from '../support/environment.ts'

/** D11 con dos personas: `page` solicita y `authorizer` decide. Cada paso se comprueba en lo que quedó en SQL Server. */
const test = base.extend<{ authorizer: Page }>({
  authorizer: async ({ browser }, provide) => {
    const context = await browser.newContext({ storageState: AUTHORIZER_STATE })
    await provide(await context.newPage())
    await context.close()
  },
})

const stockOf = async (page: Page, id: number) =>
  (await call<{ stock: { productId: number; quantity: string }[] }>(page.request, 'GET', '/inventory/catalog')).stock.find((entry) => entry.productId === id)?.quantity ?? null
const saved = (page: Page, id: number) => call<SavedAdjustment>(page.request, 'GET', `/stock-adjustments/${id}`)
const idOf = (page: Page) => Number(/\/ajustes\/(\d+)/.exec(page.url())?.[1])
const receive = (page: Page, productId: number, quantity: string) => call(page.request, 'POST', '/goods-receipts', { clientRequestId: crypto.randomUUID(), supplierId: null, documentReference: null, lines: [{ productId, quantity }] })

async function loaded(page: Page, authorizer: Page, prefix: string, quantity: string) {
  const product = await createProduct(page.request, uniqueCode(prefix))
  await adjust(page.request, 'carga_inicial', [{ productId: product.id, countedQuantity: quantity }], { authorizer: authorizer.request })
  return product
}

async function start(page: Page, reason: string, fill: { document?: string; notes?: string }) {
  await open(page, '/ajustes')
  await page.getByRole('button', { name: 'Nueva solicitud' }).click()
  const dialog = page.getByRole('dialog')
  await dialog.getByLabel('Motivo').selectOption({ label: reason })
  if (fill.document) await dialog.getByLabel(/Planilla|Documento/).fill(fill.document)
  if (fill.notes) await dialog.getByLabel('Observación').fill(fill.notes)
  await dialog.getByRole('button', { name: 'Continuar' }).click()
  await expect(page).toHaveURL(/\/ajustes\/\d+$/)
  await settled(page)
  return idOf(page)
}

async function submit(page: Page) {
  await page.getByRole('button', { name: 'Ver vista previa' }).click()
  await expect(page.getByRole('heading', { level: 2, name: 'Vista previa' })).toBeVisible()
  await page.getByRole('button', { name: 'Presentar para autorización' }).click()
  await expect(page.getByRole('main').getByText('Por autorizar', { exact: true })).toBeVisible()
}

async function authorize(authorizer: Page, id: number) {
  await open(authorizer, `/ajustes/${id}`)
  await authorizer.getByRole('button', { name: 'Autorizar', exact: true }).click()
  await authorizer.getByRole('dialog').getByRole('button', { name: 'Autorizar y aplicar' }).click()
  await expect(authorizer.getByRole('main').getByText('Aplicada', { exact: true })).toBeVisible()
}

test('carga inicial: se cuenta con el teclado, se revisa, otra persona autoriza y lo no contado sigue «Sin dato»', async ({ page, authorizer }) => {
  const [counted, zero, skipped] = [await createProduct(page.request, uniqueCode('CAR')), await createProduct(page.request, uniqueCode('CAR')), await createProduct(page.request, uniqueCode('CAR'))]
  await page.goto('/ajustes?nuevo=carga_inicial')
  await page.getByRole('dialog').getByRole('button', { name: 'Continuar' }).click()
  await expect(page.getByRole('dialog')).toContainText('Escribe el número o nombre de la planilla')
  await page.getByRole('dialog').getByRole('button', { name: 'Cancelar' }).click()
  const id = await start(page, 'Carga inicial', { document: 'PLANILLA-7' })

  const search = page.getByRole('searchbox', { name: 'Agregar producto' })
  for (const [product, quantity] of [[counted, '12'], [zero, '0']] as const) {
    await search.fill(product.code)
    await page.keyboard.press('Enter')
    await expect(page.getByLabel('Cantidad contada (und)')).toBeFocused()
    await page.keyboard.type(quantity)
    await expect(page.getByRole('main')).toContainText(new RegExp(`Quedaría en ${quantity}\\s+und`))
    await page.keyboard.press('Enter')
    await expect(search).toBeFocused()
  }
  // Lo anotado ya está en SQL Server: recargar no pierde el conteo.
  await page.reload()
  await expect(page.locator('tbody tr')).toHaveCount(2)
  expect(await stockOf(page, counted.id)).toBeNull()
  await submit(page)
  // Quien la presentó tiene también el permiso de autorizar, pero no sobre lo suyo.
  await expect(page.getByText('La presentaste tú: debe decidirla otra persona.')).toBeVisible()
  await expect(page.getByRole('button', { name: 'Autorizar', exact: true })).toHaveCount(0)
  expect(await stockOf(page, counted.id)).toBeNull()

  await open(authorizer, '/autorizaciones')
  await authorizer.getByRole('link', { name: `Carga inicial · Solicitud ${id}` }).click()
  await expect(authorizer.getByRole('main')).toContainText('PLANILLA-7')
  await authorize(authorizer, id)
  expect([await stockOf(page, counted.id), await stockOf(page, zero.id), await stockOf(page, skipped.id)]).toEqual(['12', '0', null])
  await open(page, `/movimientos?producto=${counted.id}`)
  await expect(page.locator('tbody tr')).toContainText(`Solicitó ${ADMIN.displayName}. Autorizó ${AUTHORIZER.displayName}.`)
  await page.getByRole('link', { name: new RegExp(`Solicitud ${id}`) }).click()
  await expect(page.getByRole('main')).toContainText(AUTHORIZER.displayName)
})

test('un conteo con diferencia queda con la causa sin confirmar y nunca como merma', async ({ page, authorizer }) => {
  const product = await loaded(page, authorizer, 'DIF', '20')
  const id = await start(page, 'Diferencia de conteo', {})
  await page.getByRole('searchbox', { name: 'Agregar producto' }).fill(product.code)
  await page.keyboard.press('Enter')
  await page.getByLabel('Cantidad contada (und)').fill('17')
  await expect(page.getByRole('main')).toContainText(/−3\s+und/)
  await page.getByRole('button', { name: 'Anotar', exact: true }).click()
  await expect(page.getByRole('main')).toContainText('Un faltante puede incluir ventas')
  await submit(page)
  await authorize(authorizer, id)
  expect(await stockOf(page, product.id)).toBe('17')
  await open(authorizer, '/diferencias')
  await expect(authorizer.getByRole('main')).toContainText(product.name)
  await expect(authorizer.getByRole('main')).toContainText('todo coincide')
  await authorizer.getByRole('button', { name: 'Merma' }).click()
  await settled(authorizer)
  await expect(authorizer.getByRole('main')).not.toContainText(product.name)
})

test('un conteo desactualizado no se autoriza; el rechazo exige observación y no cambia nada', async ({ page, authorizer }) => {
  const product = await loaded(page, authorizer, 'DES', '10')
  const id = await adjust(page.request, 'diferencia_conteo', [{ productId: product.id, countedQuantity: '9' }])
  await open(authorizer, `/ajustes/${id}`)
  await expect(authorizer.getByRole('button', { name: 'Autorizar', exact: true })).toBeEnabled()
  // Llega mercadería con la solicitud ya abierta en pantalla.
  await receive(page, product.id, '5')
  await authorizer.getByRole('button', { name: 'Autorizar', exact: true }).click()
  await authorizer.getByRole('dialog').getByRole('button', { name: 'Autorizar y aplicar' }).click()
  await expect(authorizer.getByRole('alert').first()).toContainText('Hubo movimientos después del conteo')
  await expect(authorizer.getByRole('button', { name: 'Autorizar', exact: true })).toBeDisabled()
  await authorizer.getByRole('button', { name: 'Rechazar', exact: true }).click()
  const note = authorizer.getByLabel('Observación')
  await expect(note).toBeFocused()
  await expect(authorizer.getByRole('main')).toContainText('Explica por qué rechazas')
  expect((await saved(page, id)).request.status).toBe('pendiente')
  await note.fill('Volver a contar')
  await authorizer.getByRole('button', { name: 'Rechazar', exact: true }).click()
  await expect(authorizer.getByRole('main').getByText('Rechazada', { exact: true })).toBeVisible()
  expect((await saved(page, id)).request).toMatchObject({ status: 'rechazada', decisionNote: 'Volver a contar' })
  expect(await stockOf(page, product.id)).toBe('15')
})

test('merma con su observación, corrección de una entrada y movimiento original intacto', async ({ page, authorizer }) => {
  const product = await loaded(page, authorizer, 'COR', '20')
  await receive(page, product.id, '50')
  await page.goto('/ajustes?nuevo=merma')
  await page.getByRole('dialog').getByRole('button', { name: 'Continuar' }).click()
  await expect(page.getByRole('dialog')).toContainText('Explica qué pasó')
  await page.getByRole('dialog').getByRole('button', { name: 'Cancelar' }).click()
  const loss = await start(page, 'Merma', { notes: 'Envases rotos al descargar' })
  const search = page.getByRole('searchbox', { name: 'Agregar producto' })
  await search.fill(product.code)
  await page.keyboard.press('Enter')
  const lost = page.getByLabel('Cantidad perdida (und)')
  await lost.fill('71')
  await page.getByRole('button', { name: 'Anotar', exact: true }).click()
  await expect(page.getByRole('main')).toContainText('por debajo de cero')
  await lost.fill('2')
  await expect(page.getByRole('main')).toContainText(/Quedaría en 68\s+und/)
  await page.getByRole('button', { name: 'Anotar', exact: true }).click()
  await expect(page.locator('tbody tr')).toHaveCount(1)
  await submit(page)
  await authorize(authorizer, loss)

  const fix = await start(page, 'Error de registro', {})
  await search.fill(product.code)
  await page.keyboard.press('Enter')
  const movement = page.getByLabel('Movimiento equivocado')
  const original = (await movement.locator('option', { hasText: 'Entrada de mercadería' }).getAttribute('value')) ?? ''
  await movement.selectOption(original)
  await page.getByLabel('Cantidad correcta (und)').fill('5')
  await expect(page.getByRole('main')).toContainText(/Quedaría en 23\s+und/)
  await page.getByRole('button', { name: 'Anotar', exact: true }).click()
  await submit(page)
  // Otra solicitud para el mismo movimiento queda pendiente a la vez: al aplicar la primera, la segunda explica por qué ya no procede.
  const twin = await adjust(page.request, 'error_registro', [{ productId: product.id, correctQuantity: '5', correctedMovementId: Number(original) }])
  await authorize(authorizer, fix)
  await open(authorizer, `/ajustes/${twin}`)
  await expect(authorizer.getByRole('main')).toContainText('Ese movimiento ya se corrigió una vez')
  await expect(authorizer.getByRole('main')).not.toContainText('por debajo de cero')
  await expect(authorizer.getByRole('button', { name: 'Autorizar', exact: true })).toBeDisabled()
  expect(await stockOf(page, product.id)).toBe('23')
  await open(page, `/movimientos?producto=${product.id}`)
  const rows = page.locator('tbody tr')
  await expect(rows).toHaveCount(4)
  await expect(rows.nth(0)).toContainText(/−45\s+und/)
  await expect(rows.nth(0)).toContainText('Corrige el movimiento')
  await expect(rows.nth(2)).toContainText(/\+50\s+und/)
  await expect(rows.nth(2)).toContainText('Corregido por el movimiento')
  await page.getByLabel('Clase de movimiento').selectOption('merma')
  await expect(rows).toHaveCount(1)
})

test('dos pantallas abiertas no autorizan dos veces, y un borrador descartado no cambia nada', async ({ page, authorizer }) => {
  const product = await loaded(page, authorizer, 'DOS', '20')
  const id = await adjust(page.request, 'merma', [{ productId: product.id, lostQuantity: '4' }])
  const second = await authorizer.context().newPage()
  await open(second, `/ajustes/${id}`)
  await authorize(authorizer, id)
  await second.getByRole('button', { name: 'Autorizar', exact: true }).click()
  await second.getByRole('dialog').getByRole('button', { name: 'Autorizar y aplicar' }).click()
  await expect(second.getByRole('main').getByText('Aplicada', { exact: true })).toBeVisible()
  expect(await stockOf(page, product.id)).toBe('16')

  const draft = await adjust(page.request, 'merma', [{ productId: product.id, lostQuantity: '1' }], { submit: false })
  await open(page, `/ajustes/${draft}`)
  await page.getByRole('button', { name: `Quitar ${product.name}` }).click()
  await expect(page.locator('tbody tr')).toHaveCount(0)
  await page.getByRole('button', { name: 'Descartar', exact: true }).click()
  await page.getByRole('dialog').getByRole('button', { name: 'Descartar borrador' }).click()
  await expect(page.getByRole('main').getByText('Descartada', { exact: true })).toBeVisible()
  expect(await stockOf(page, product.id)).toBe('16')
})

test('la cuenta que autoriza no puede solicitar, y la que no autoriza no ve la bandeja', async ({ page, authorizer, browser }) => {
  await open(authorizer, '/ajustes')
  await expect(authorizer.getByRole('button', { name: 'Nueva solicitud' })).toHaveCount(0)
  const refused = await authorizer.request.post('/api/v1/stock-adjustments', { headers: { 'X-MarketDunas': '1' }, data: { clientRequestId: crypto.randomUUID(), reason: 'diferencia_conteo' } })
  expect(refused.status()).toBe(403)

  const userName = uniqueCode('cuenta')
  const role = await call<{ id: number }>(page.request, 'POST', '/roles', { name: `Rol ${userName}`, permissions: ['inventory.adjust'] })
  await call(page.request, 'POST', '/users', { userName, displayName: 'Persona que cuenta', password: AUTHORIZER.password, roleIds: [role.id] })
  const context = await browser.newContext({ storageState: { cookies: [], origins: [] } })
  const counter = await context.newPage()
  await call(counter.request, 'POST', '/auth/login', { userName, password: AUTHORIZER.password })
  const id = await adjust(page.request, 'diferencia_conteo', [{ productId: (await loaded(page, authorizer, 'PER', '5')).id, countedQuantity: '4' }])
  await open(counter, '/autorizaciones')
  await expect(counter.getByRole('main')).toContainText('Tu cuenta no autoriza ajustes')
  await expect(counter.getByRole('link', { name: 'Autorizaciones' })).toHaveCount(0)
  await open(counter, `/ajustes/${id}`)
  await expect(counter.getByRole('button', { name: 'Autorizar', exact: true })).toHaveCount(0)
  expect((await counter.request.post(`/api/v1/stock-adjustments/${id}/authorize`, { headers: { 'X-MarketDunas': '1' }, data: {} })).status()).toBe(403)
  await context.close()
})

for (const width of [320, 390, 768, 1440]) {
  test(`hoja de conteo, vista previa, diálogos y decisión a ${width} px: axe y sin desbordes`, async ({ page, authorizer }) => {
    const check = async (target: Page, name: string) => {
      // A mitad de una transición los colores todavía no son los finales.
      await target.evaluate(() => Promise.all(document.getAnimations().map((animation) => animation.finished.catch(() => null))).then(() => null))
      const { violations } = await new AxeBuilder({ page: target }).withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa']).analyze()
      expect(violations.map((violation) => `${violation.id}: ${violation.nodes.map((node) => node.target.join(' ')).join(' | ')}`), name).toEqual([])
      expect(await overflow(target), name).toBeLessThanOrEqual(0)
    }
    const product = await loaded(page, authorizer, `ANCHO-LARGO-${width}`, '20')
    await receive(page, product.id, '3')
    const draft = await adjust(page.request, 'error_registro', [], { submit: false })
    await open(page, `/ajustes/${draft}`, width)
    await page.getByRole('searchbox', { name: 'Agregar producto' }).fill(product.code)
    await page.keyboard.press('Enter')
    await expect(page.getByLabel('Movimiento equivocado')).toBeVisible()
    await page.getByRole('button', { name: 'Anotar', exact: true }).click()
    await check(page, 'corrección con errores')

    const id = await adjust(page.request, 'diferencia_conteo', [{ productId: product.id, countedQuantity: '21' }], { submit: false })
    await receive(page, product.id, '1')
    await open(page, `/ajustes/${id}`, width)
    await check(page, 'borrador con un conteo desactualizado')
    await page.getByRole('button', { name: 'Ver vista previa' }).click()
    await expect(page.getByRole('button', { name: 'Presentar para autorización' })).toBeDisabled()
    await check(page, 'vista previa')
    await page.getByRole('button', { name: 'Editar datos' }).click()
    await expect(page.getByRole('dialog')).toBeVisible()
    await check(page, 'editar datos')

    const pending = await adjust(page.request, 'merma', [{ productId: product.id, lostQuantity: '1' }])
    await open(authorizer, `/ajustes/${pending}`, width)
    await authorizer.getByRole('button', { name: 'Rechazar', exact: true }).click()
    await check(authorizer, 'decisión')
    await authorizer.getByRole('button', { name: 'Autorizar', exact: true }).click()
    await expect(authorizer.getByRole('dialog')).toBeVisible()
    await check(authorizer, 'confirmación')
  })
}
