import { expect } from '@playwright/test'
import type { APIRequestContext, Page } from '@playwright/test'

/** Vistas de la aplicación que se recorren en las comprobaciones generales. */
export const VIEWS = ['/', '/inventario', '/entradas', '/movimientos', '/catalogo', '/catalogo/importar', '/sugerencias', '/evaluacion', '/evaluacion?vista=anteriores', '/reposicion', '/indicadores', '/accesos'] as const

export const SEEDED_PRODUCTS = 60
/** Los primeros de la lista reciben una entrada; el resto queda sin existencia registrada. */
export const SEEDED_WITH_STOCK = 48

/** Botón de una sección (Productos, Roles…), que además del nombre puede llevar un conteo. */
export const section = (page: Page, name: string) => page.getByRole('main').getByRole('button', { name: new RegExp(`^${name}( ?\\d+)?$`) })

export async function open(page: Page, path: string, width = 1440, height = 900) {
  await page.setViewportSize({ width, height })
  await page.goto(path)
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible()
  await settled(page)
}

/** Espera a que ninguna consulta siga cargando. */
export async function settled(page: Page) {
  await expect(page.locator('[aria-busy="true"]')).toHaveCount(0)
  await expect(page.getByText(/^(Cargando|Comprobando)/)).toHaveCount(0)
}

export const overflow = (page: Page) => page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth)

const headers = { 'X-MarketDunas': '1' }

/** Llama a la API real con la sesión del contexto. Sirve para preparar datos y para comprobar lo que quedó guardado. */
export async function call<T>(request: APIRequestContext, method: 'GET' | 'POST' | 'PUT', path: string, data?: unknown): Promise<T> {
  const response = await request.fetch(`/api/v1${path}`, { method, headers, data })
  expect(response.ok(), `${method} ${path}: ${response.status()} ${await response.text()}`).toBe(true)
  return (await response.json()) as T
}

export interface SavedProduct {
  id: number
  code: string
  name: string
  salePrice: string | null
  isActive: boolean
  version: string
}

let sequence = 0
/** Código que no se repite entre pruebas que corren a la vez. */
export const uniqueCode = (prefix: string) => `${prefix}-${process.pid}-${(sequence += 1)}`

export function createProduct(request: APIRequestContext, code: string, name = `Producto ${code}`) {
  return call<SavedProduct>(request, 'POST', '/products', { code, name, brand: null, presentation: null, categoryId: null, unitCode: 'und', supplierId: null, purchasePrice: null, salePrice: '4.50' })
}
