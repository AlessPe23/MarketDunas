import { readFile } from 'node:fs/promises'
import { expect, test } from '@playwright/test'
import type { Page } from '@playwright/test'
import { SEEDED_PRODUCTS, SEEDED_WITH_STOCK, open, overflow } from '../support/app.ts'
import { replaceCatalog } from '../support/catalogs.ts'

const results = (page: Page) => page.locator('p[aria-live="polite"]')
const pager = (page: Page) => page.getByRole('navigation', { name: 'Paginación de productos' })
const search = (page: Page) => page.getByRole('searchbox', { name: 'Buscar productos' })
const kebab = (page: Page) => page.getByRole('button', { name: /^Acciones para / }).first()

/** Texto de cada fila en una columna. */
async function column(page: Page, header: string): Promise<string[]> {
  const index = await page.getByRole('columnheader').evaluateAll((cells, name) => cells.findIndex((cell) => cell.textContent.trim() === name), header)
  expect(index, `columna «${header}» visible`).toBeGreaterThanOrEqual(0)
  return page.locator('tbody tr').evaluateAll((rows, position) => rows.map((row) => (row.children[position]?.textContent ?? '').replace(/\s+/g, ' ').trim()), index)
}

test.describe('datos de SQL Server', () => {
  test('los estados suman el total y distinguen «Sin dato»', async ({ page }) => {
    await open(page, '/inventario')
    const values = await page.getByRole('group', { name: 'Filtrar por estado de stock' }).getByRole('button').evaluateAll((buttons) => buttons.map((button) => Number(button.textContent.replace(/\D/g, ''))))
    expect(values).toEqual([SEEDED_WITH_STOCK, 0, SEEDED_PRODUCTS - SEEDED_WITH_STOCK])
  })

  test('pagina sin repetir ni omitir productos, y filtrar vuelve al inicio', async ({ page }) => {
    await open(page, '/inventario')
    await page.getByLabel('Filas por página').selectOption('25')
    await expect(pager(page)).toContainText('1–25 de 60 · Página 1 de 3')
    const seen: string[] = []
    for (let current = 1; current <= 3; current += 1) {
      if (current > 1) await pager(page).getByRole('button', { name: `Página ${current}` }).click()
      seen.push(...(await column(page, 'Producto')))
    }
    expect(new Set(seen).size).toBe(SEEDED_PRODUCTS)
    await search(page).fill('BAS-01')
    await expect(pager(page)).toContainText('1–10 de 10 · Página 1 de 1')
  })

  test('categoría y estado se combinan y «Quitar filtros» los restablece', async ({ page }) => {
    await open(page, '/inventario')
    const select = page.getByLabel('Filtrar por categoría')
    const labels = await select.locator('option').allTextContents()
    expect(labels.slice(1).reduce((total, label) => total + Number(/\((\d+)\)$/.exec(label)?.[1] ?? 0), 0)).toBe(SEEDED_PRODUCTS)
    await select.selectOption({ index: 1 })
    await expect(results(page)).toHaveText('20 resultados')
    await page.getByRole('button', { name: /Sin dato/ }).click()
    await expect(results(page)).toHaveText('4 resultados')
    await page.getByRole('button', { name: 'Quitar filtros' }).first().click()
    await expect(results(page)).toHaveText('60 resultados')
  })

  test('la selección persiste al filtrar y la exportación incluye lo no visible', async ({ page }) => {
    await open(page, '/inventario')
    await page.getByRole('checkbox', { name: 'Seleccionar los productos de esta página' }).check()
    await page.getByRole('button', { name: /Seleccionar los \d+ resultados/ }).click()
    await page.getByRole('button', { name: /Sin dato/ }).click()
    await expect(page.getByText('48 fuera del filtro actual')).toBeVisible()
    const download = page.waitForEvent('download')
    await page.getByRole('button', { name: 'Exportar selección (60)' }).click()
    const file = await (await download).path()
    expect((await readFile(file, 'utf8')).trim().split('\r\n')).toHaveLength(61)
  })
})

test.describe('teclado y detalle', () => {
  test('el menú ⋮ funciona con teclado y devuelve el foco', async ({ page }) => {
    await open(page, '/inventario')
    await kebab(page).focus()
    await page.keyboard.press('Enter')
    await expect(page.getByRole('menuitem', { name: 'Ver detalle' })).toBeFocused()
    await page.keyboard.press('ArrowDown')
    await expect(page.getByRole('menuitem', { name: 'Registrar entrada' })).toBeFocused()
    await page.keyboard.press('Escape')
    await expect(kebab(page)).toBeFocused()
  })

  for (const height of [900, 768, 480]) {
    test(`panel acoplado con ${height} px de alto: pie visible, Escape y foco`, async ({ page }) => {
      await open(page, '/inventario', 1440, height)
      await kebab(page).focus()
      await page.keyboard.press('Enter')
      await page.keyboard.press('Enter')
      const panel = page.getByRole('complementary', { name: /./ })
      await expect(page.getByRole('button', { name: 'Cerrar detalle' })).toBeFocused()
      await expect(panel).toContainText('Últimos movimientos')
      const box = await panel.getByRole('button', { name: 'Desactivar producto' }).boundingBox()
      expect((box?.y ?? Infinity) + (box?.height ?? 0)).toBeLessThanOrEqual(height + 1)
      await page.keyboard.press('Escape')
      await expect(panel).toBeHidden()
      await expect(kebab(page)).toBeFocused()
    })
  }

  test('a 1024 px el detalle es una hoja modal; a 480 px lo abre el nombre', async ({ page }) => {
    await open(page, '/inventario', 1024, 768)
    await kebab(page).focus()
    await page.keyboard.press('Enter')
    await page.keyboard.press('Enter')
    await expect(page.getByRole('dialog').getByRole('button', { name: 'Registrar entrada' })).toBeVisible()
    await page.keyboard.press('Escape')
    await expect(kebab(page)).toBeFocused()
    await open(page, '/inventario', 480, 800)
    await expect(kebab(page)).toHaveCount(0)
    const name = page.getByRole('button', { name: /^Ver detalle de / }).first()
    await name.focus()
    await page.keyboard.press('Enter')
    await expect(page.getByRole('dialog').getByRole('button', { name: 'Editar producto' })).toBeVisible()
    await page.keyboard.press('Escape')
    await expect(name).toBeFocused()
  })
})

test.describe('valores extremos y volumen', () => {
  test('búsqueda sin tildes, agotado, ausencias y texto hostil', async ({ page }) => {
    await replaceCatalog(page, 'extreme')
    await open(page, '/inventario', 1920)
    await search(page).fill('  AJI   panca  ')
    await expect(results(page)).toHaveText('1 resultado')
    await search(page).fill('zzzz')
    await expect(page.getByText('No hay productos para esta búsqueda')).toBeVisible()
    await page.getByRole('button', { name: 'Quitar filtros' }).first().click()
    await page.getByRole('button', { name: /Agotado/ }).click()
    await expect(page.locator('tbody tr')).toHaveCount(1)
    await expect(page.locator('tbody tr')).toContainText('S/ 0.00')
    await page.getByRole('button', { name: /Agotado/ }).click()
    const none = page.locator('tbody tr').filter({ hasText: 'Sin existencia registrada' })
    await expect(none).toContainText('Sin dato')
    await expect(none).toContainText('Sin precio')
    await expect(page.getByText('<script>alert(1)</script>', { exact: false }).first()).toBeVisible()
    expect(await page.locator('tbody script, tbody b').count()).toBe(0)
  })

  test('orden exacto en los límites del esquema, con los ausentes al final', async ({ page }) => {
    await replaceCatalog(page, 'extreme')
    await open(page, '/inventario', 1920)
    for (const [header, last] of [['Stock', 'Sin dato'], ['Precio', 'Sin precio']] as const) {
      await page.getByRole('button', { name: header, exact: true }).click()
      expect((await column(page, header)).at(-1)).toContain(last)
      await page.getByRole('button', { name: header, exact: true }).click()
      const values = await column(page, header)
      expect(values[0]).toContain(header === 'Stock' ? '999,999,999,999,999.999' : '9,999,999,999,999,999.99')
      expect(values.at(-1)).toContain(last)
    }
  })

  for (const width of [320, 480, 768, 1024, 1280, 1440, 1920]) {
    test(`valores extremos a ${width} px`, async ({ page }) => {
      await replaceCatalog(page, 'extreme')
      await open(page, '/inventario', width)
      const row = page.locator('tbody tr').first()
      const box = await row.locator('td').nth(1).boundingBox()
      expect((box?.width ?? 0) / 16).toBeGreaterThanOrEqual(13.9)
      await expect(width < 768 ? row.getByRole('button', { name: /^Ver detalle de / }) : row.getByRole('button', { name: /^Acciones para / })).toBeVisible()
      expect(await overflow(page)).toBeLessThanOrEqual(0)
    })
  }

  test('2 600 productos: filtra con fluidez', async ({ page }) => {
    await replaceCatalog(page, 'large')
    await open(page, '/inventario')
    await expect(pager(page)).toContainText('de 2,600 · Página 1 de 260')
    const started = Date.now()
    await search(page).fill('P-2599')
    await expect(results(page)).toHaveText('1 resultado')
    expect(Date.now() - started).toBeLessThan(1500)
  })

  test('Reposición lista los agotados y ofrece solicitar una sugerencia', async ({ page }) => {
    await replaceCatalog(page, 'extreme')
    await open(page, '/reposicion')
    await expect(page.locator('tbody tr')).toHaveCount(1)
    await page.getByRole('link', { name: /Solicitar sugerencia/ }).click()
    await expect(page.getByRole('dialog', { name: 'Solicitar sugerencias' })).toContainText('Existencia cero y precio cero')
  })
})
