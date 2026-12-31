import { describe, expect, it } from 'vitest'
import { parseInventoryCatalog, readCatalog } from './dto'

const valid = {
  units: [{ code: 'und', name: 'Unidad', symbol: 'und', allowsFractions: false }],
  categories: [{ id: 1, name: 'Abarrotes' }],
  suppliers: [{ id: 1, name: 'Proveedor Demo', leadTimeDays: null, isActive: true }],
  products: [{ id: 1, code: 'DEMO-1', barcodes: ['775'], name: 'Producto', brand: null, categoryId: 1, unitCode: 'und', supplierId: null, purchasePrice: null, salePrice: '2.50', isActive: true, version: 'AAAA' }],
  stock: [{ productId: 1, quantity: '5', updatedAt: '2026-01-01T00:00:00Z' }],
}

describe('parseInventoryCatalog', () => {
  it('acepta una carga válida', () => {
    const result = parseInventoryCatalog(valid)
    expect(result.ok).toBe(true)
  })

  it('rechaza cargas que no son objetos o no tienen listas', () => {
    expect(parseInventoryCatalog(null).ok).toBe(false)
    expect(parseInventoryCatalog([]).ok).toBe(false)
    const result = parseInventoryCatalog({})
    expect(result.ok).toBe(false)
    if (!result.ok) expect(result.issues.map((issue) => issue.path)).toEqual(['units', 'categories', 'suppliers', 'products', 'stock'])
  })

  it('rechaza números JSON en campos decimales (pérdida de precisión) y los reporta con su ruta', () => {
    const result = parseInventoryCatalog({ ...valid, stock: [{ productId: 1, quantity: 5.5, updatedAt: '2026-01-01T00:00:00Z' }] })
    expect(result.ok).toBe(false)
    if (!result.ok) expect(result.issues).toEqual([expect.objectContaining({ path: 'stock[0].quantity' })])
  })

  it('rechaza tipos incorrectos en identificadores y textos', () => {
    const result = parseInventoryCatalog({ ...valid, products: [{ ...valid.products[0], id: '1', name: 12, categoryId: 1.5, barcodes: [775] }] })
    expect(result.ok).toBe(false)
    if (!result.ok) expect(result.issues.map((issue) => issue.path)).toEqual(['products[0].id', 'products[0].barcodes', 'products[0].name', 'products[0].categoryId'])
  })

  it('trata los campos opcionales ausentes como nulos', () => {
    const partial = { id: 1, code: 'DEMO-1', barcodes: ['775'], name: 'Producto', categoryId: 1, unitCode: 'und', purchasePrice: null, salePrice: '2.50', isActive: true, version: 'AAAA' }
    const result = parseInventoryCatalog({ ...valid, products: [partial] })
    expect(result.ok).toBe(true)
    if (result.ok) expect(result.catalog.products[0]).toMatchObject({ brand: null, supplierId: null })
  })
})

describe('readCatalog', () => {
  it('rechaza una estructura inválida', () => {
    expect(() => readCatalog('texto')).toThrow('incoherentes')
  })

  it('rechaza referencias rotas y existencias negativas, con el detalle', () => {
    expect(() => readCatalog({ ...valid, products: [{ ...valid.products[0], unitCode: 'zz' }] })).toThrow('product 1')
    expect(() => readCatalog({ ...valid, stock: [{ ...valid.stock[0], quantity: '-2' }] })).toThrow('negativa')
  })

  it('devuelve el catálogo coherente', () => {
    expect(readCatalog(valid).products).toHaveLength(1)
  })
})
