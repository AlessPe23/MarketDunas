import { expect, test } from '@playwright/test'
import { SEEDED_PRODUCTS, call, open } from '../support/app.ts'

test('el menú marca la página actual, cambia de vista y empieza arriba', async ({ page }) => {
  await open(page, '/')
  const nav = page.getByRole('navigation', { name: 'Principal' })
  await expect(nav.getByRole('link', { name: 'Panel general' })).toHaveAttribute('aria-current', 'page')
  await page.evaluate(() => {
    window.scrollTo(0, 600)
  })
  await nav.getByRole('link', { name: /Sugerencias/ }).click()
  await expect(page.getByRole('heading', { level: 1, name: 'Sugerencias de compra' })).toBeVisible()
  expect(await page.evaluate(() => window.scrollY)).toBe(0)
})

test('«Saltar al contenido» es lo primero que se enfoca y el cajón móvil devuelve el foco', async ({ page }) => {
  await open(page, '/inventario')
  await page.keyboard.press('Tab')
  await expect(page.getByRole('link', { name: 'Saltar al contenido' })).toBeFocused()
  await open(page, '/inventario', 480, 800)
  const opener = page.getByRole('button', { name: 'Abrir navegación' })
  await opener.click()
  await expect(page.getByRole('dialog', { name: 'MarketDunas' })).toBeVisible()
  await page.keyboard.press('Escape')
  await expect(opener).toBeFocused()
})

test('las cifras del panel coinciden con la API', async ({ page, request }) => {
  const summary = await call<{ products: { active: number }; suggestions: { pending: number } }>(request, 'GET', '/dashboard')
  expect(summary).toMatchObject({ products: { active: SEEDED_PRODUCTS }, suggestions: { pending: 6 } })
  await open(page, '/')
  await expect(page.getByText(`${SEEDED_PRODUCTS} productos activos`)).toBeVisible()
  await expect(page.getByRole('link', { name: /^En stock/ })).toContainText('48')
  await page.getByRole('button', { name: 'Ver en tabla' }).click()
  const last = page.getByRole('table').locator('tbody tr').last()
  await expect(page.getByRole('table').locator('tbody tr')).toHaveCount(12)
  await expect(last.locator('td').nth(1)).toHaveText('1')
  await expect(last.locator('td').nth(2)).toHaveText('48')
})

test('sin motor predictivo no se muestra ninguna cantidad ni demanda', async ({ page }) => {
  await open(page, '/sugerencias')
  await expect(page.getByText('Motor predictivo: pendiente de integración.')).toBeVisible()
  await expect(page.getByText('la aplicación no envía pedidos al proveedor', { exact: false })).toBeVisible()
  const figures = page.getByRole('main').locator('dl').first()
  await expect(figures).toContainText('Sin pronóstico')
  await expect(figures).toContainText('Por definir')
  await open(page, '/evaluacion')
  await expect(page.getByRole('radio')).toHaveCount(2)
  await expect(page.getByRole('radio', { name: 'Aceptar' })).toHaveCount(0)
  await page.getByRole('button', { name: 'Confirmar decisión' }).click()
  await expect(page.getByRole('alert')).toContainText('Elige una opción')
  await open(page, '/sugerencias', 390)
  await page.getByRole('main').getByRole('list').getByRole('button').first().click()
  await expect(page.getByRole('dialog')).toContainText('Cantidad sugerida')
})

test('la ruta anterior de pedidos lleva a sugerencias', async ({ page }) => {
  await open(page, '/pedidos')
  await expect(page).toHaveURL(/\/sugerencias$/)
})
