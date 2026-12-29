import { describe, expect, it, vi } from 'vitest'
import { classifyStock } from '../domain/stock'
import { createHttpRepository, INVENTORY_CATALOG_URL, InventoryRequestError } from './httpRepository'
import { InventoryDataError } from './repository'

/** Misma forma que comprueba `CatalogApiTests` en el backend: `stock` va vacío mientras no haya existencias (D11). */
const payload = {
  units: [{ code: 'und', name: 'Unidad', symbol: 'und', allowsFractions: false }],
  categories: [{ id: 1, name: 'Categoría Demo' }],
  suppliers: [{ id: 1, name: 'Proveedor Demo' }],
  products: [{ id: 7, code: 'DEMO-7', name: 'Producto Demo', brand: null, categoryId: 1, unitCode: 'und', supplierId: null, purchasePrice: null, salePrice: '9999999999999999.99' }],
  stock: [],
}

const respond = (body: string, status = 200) => vi.fn<typeof fetch>(() => Promise.resolve(new Response(body, { status })))

describe('createHttpRepository', () => {
  it('carga el catálogo del backend; un producto sin existencias queda «Sin dato», no en cero', async () => {
    const request = respond(JSON.stringify(payload))
    const load = await createHttpRepository(request).load()

    expect(request.mock.calls[0]?.[0]).toBe(INVENTORY_CATALOG_URL)
    expect(load.warnings).toEqual([])
    const item = load.items[0]
    expect(item).toMatchObject({ id: 7, stock: null, referenceLevel: null, updatedAt: null, salePrice: '9999999999999999.99', supplier: null })
    expect(item && classifyStock(item)).toBe('unknown')
  })

  it('distingue la falta de conexión, el error del servicio y una respuesta que no es JSON', async () => {
    await expect(createHttpRepository(() => Promise.reject(new TypeError('sin red'))).load()).rejects.toMatchObject({ name: 'InventoryRequestError', status: null })
    await expect(createHttpRepository(respond('{}', 500)).load()).rejects.toMatchObject({ status: 500 })
    await expect(createHttpRepository(respond('<html>')).load()).rejects.toBeInstanceOf(InventoryRequestError)
  })

  it('valida la respuesta con la misma frontera que los datos sintéticos', async () => {
    await expect(createHttpRepository(respond('{}')).load()).rejects.toBeInstanceOf(InventoryDataError)
  })
})
