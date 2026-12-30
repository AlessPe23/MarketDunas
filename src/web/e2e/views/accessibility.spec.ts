import AxeBuilder from '@axe-core/playwright'
import { expect, test } from '@playwright/test'
import type { Page } from '@playwright/test'
import { VIEWS, open, overflow, settled } from '../support/app.ts'
import { replaceCatalog } from '../support/catalogs.ts'

/**
 * Comprobaciones automáticas con axe-core (reglas WCAG 2.0/2.1/2.2 A y AA que axe puede evaluar).
 * NO sustituyen una auditoría de accesibilidad con lector de pantalla y personas.
 */
const TAGS = ['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa']

async function violations(page: Page) {
  const results = await new AxeBuilder({ page }).withTags(TAGS).analyze()
  return results.violations.map((violation) => `${violation.id}: ${violation.help} (${violation.nodes.map((node) => node.target.join(' ')).join(' | ')})`)
}

for (const width of [320, 390, 768, 1024, 1440, 1920]) {
  test(`todas las vistas a ${width} px: axe, sin desbordes, sin etiquetas de datos de relleno`, async ({ page }) => {
    test.slow()
    for (const path of VIEWS) {
      await open(page, path, width)
      expect(await overflow(page), path).toBeLessThanOrEqual(0)
      expect(await violations(page), path).toEqual([])
      await expect(page.locator('body'), path).not.toContainText(/simulad|demostraci|demostrativ|provisional|ficticio|prototipo|DEMO-/i)
    }
  })
}

test('menú, panel acoplado, hoja modal, selección y cajón de navegación', async ({ page }) => {
  await open(page, '/inventario')
  await page.getByRole('button', { name: /^Acciones para / }).first().click()
  await expect(page.getByRole('menu')).toBeVisible()
  expect(await violations(page)).toEqual([])
  await page.getByRole('menuitem', { name: 'Ver detalle' }).click()
  await expect(page.getByRole('complementary', { name: /./ })).toBeVisible()
  await settled(page)
  expect(await violations(page)).toEqual([])
  await page.keyboard.press('Escape')
  await page.getByRole('checkbox', { name: 'Seleccionar los productos de esta página' }).check()
  expect(await violations(page)).toEqual([])
  await open(page, '/inventario', 390)
  await page.getByRole('button', { name: /^Ver detalle de / }).first().click()
  await expect(page.getByRole('dialog')).toBeVisible()
  await settled(page)
  expect(await violations(page)).toEqual([])
  await page.keyboard.press('Escape')
  await page.getByRole('button', { name: 'Abrir navegación' }).click()
  await expect(page.getByRole('dialog')).toBeVisible()
  expect(await violations(page)).toEqual([])
})

for (const width of [390, 1440]) {
  test(`formularios a ${width} px`, async ({ page }) => {
    const cases: [string, string, string?][] = [
      ['/catalogo', 'Registrar producto', 'Registrar producto'],
      ['/entradas', 'Registrar entrada', 'Registrar entrada'],
      ['/sugerencias', 'Solicitar sugerencias'],
      ['/accesos', 'Crear cuenta', 'Guardar'],
    ]
    for (const [path, opener, submit] of cases) {
      await open(page, path, width)
      await page.getByRole('button', { name: opener }).click()
      const dialog = page.getByRole('dialog')
      await expect(dialog).toBeVisible()
      if (submit) await dialog.getByRole('button', { name: submit }).click()
      expect(await violations(page), opener).toEqual([])
      expect(await overflow(page), opener).toBeLessThanOrEqual(0)
    }
    await open(page, '/evaluacion', width)
    await page.getByRole('radio', { name: 'Definir cantidad' }).check()
    expect(await violations(page)).toEqual([])
  })
}

test('sin catálogo, con error de conexión y sin sesión', async ({ page, browser }) => {
  await replaceCatalog(page, 'empty')
  await open(page, '/inventario', 1024)
  await expect(page.getByText('Todavía no hay productos')).toBeVisible()
  expect(await violations(page)).toEqual([])
  await page.unroute('**/api/v1/inventory/catalog*')

  await page.route('**/api/v1/inventory/catalog*', (route) => route.abort())
  await page.goto('/inventario')
  await expect(page.getByRole('alert')).toContainText('No se pudo conectar con el servidor')
  expect(await violations(page)).toEqual([])
  await page.unroute('**/api/v1/inventory/catalog*')
  await page.getByRole('button', { name: 'Reintentar' }).click()
  await expect(page.getByRole('heading', { level: 1, name: 'Inventario' })).toBeVisible()

  const anonymous = await browser.newContext({ storageState: { cookies: [], origins: [] } })
  const login = await anonymous.newPage()
  await login.goto('/')
  await expect(login.getByRole('heading', { level: 1, name: 'Iniciar sesión' })).toBeVisible()
  expect(await violations(login)).toEqual([])
  await anonymous.close()
})

test('página no encontrada y galería del sistema de diseño', async ({ page }) => {
  for (const path of ['/no-existe', '/sistema-de-diseno']) {
    await page.goto(path)
    await expect(page.getByRole('heading', { level: 1 })).toBeVisible()
    expect(await violations(page), path).toEqual([])
  }
})

test('sin errores ni advertencias en consola', async ({ page }) => {
  const problems: string[] = []
  page.on('console', (message) => {
    if (['error', 'warning'].includes(message.type())) problems.push(`${message.type()}: ${message.text()}`)
  })
  page.on('pageerror', (error) => problems.push(`pageerror: ${error.message}`))
  for (const path of VIEWS) await open(page, path)
  expect(problems).toEqual([])
})
