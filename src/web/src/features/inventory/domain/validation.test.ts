import { describe, expect, it } from 'vitest'
import { assembleInventory } from './assemble'
import type { InventoryCatalog } from './model'
import { validateCatalog } from './validation'

const base = (): InventoryCatalog => ({
  units: [{ code: 'und', name: 'Unidad', symbol: 'und', allowsFractions: false }],
  categories: [{ id: 1, name: 'Abarrotes' }],
  suppliers: [{ id: 1, name: 'Proveedor Demo', leadTimeDays: null, isActive: true }],
  products: [{ id: 1, code: 'DEMO-1', barcodes: [], name: 'Producto', brand: null, presentation: null, categoryId: 1, unitCode: 'und', supplierId: 1, purchasePrice: '1.00', salePrice: '2.00', isActive: true, version: 'AAAA' }],
  stock: [{ productId: 1, quantity: '5', updatedAt: '2026-01-01T00:00:00Z' }],
})

const codes = (catalog: InventoryCatalog) => validateCatalog(catalog).map((issue) => `${issue.severity}:${issue.code}`)

describe('validateCatalog', () => {
  it('un catálogo coherente no genera avisos', () => {
    expect(validateCatalog(base())).toEqual([])
  })

  it('detecta duplicados, referencias rotas y existencias huérfanas como errores', () => {
    const catalog = base()
    const dup = { ...catalog.products[0]!, id: 1 }
    const broken = { ...catalog, products: [...catalog.products, dup, { ...dup, id: 2, code: 'demo-1', unitCode: 'xx', categoryId: 99, supplierId: 99 }], stock: [...catalog.stock, { productId: 77, quantity: '1', updatedAt: '2026-01-01T00:00:00Z' }] }
    expect(codes(broken)).toEqual(expect.arrayContaining(['error:duplicate-id', 'error:duplicate-code', 'error:missing-unit', 'error:missing-category', 'error:missing-supplier', 'error:orphan-stock']))
  })

  it('detecta decimales y fechas inválidos', () => {
    const catalog = base()
    const bad = { ...catalog, stock: [{ productId: 1, quantity: '1e3', updatedAt: 'ayer' }] }
    expect(codes(bad)).toEqual(expect.arrayContaining(['error:invalid-decimal', 'error:invalid-date']))
  })

  it('el stock negativo es un error', () => {
    const catalog = base()
    const negative = { ...catalog, stock: [{ ...catalog.stock[0]!, quantity: '-3' }] }
    expect(codes(negative)).toEqual(['error:negative-stock'])
  })

  it('superar los límites solo genera avisos', () => {
    const catalog = base()
    const beyond: InventoryCatalog = {
      ...catalog,
      products: [{ ...catalog.products[0]!, name: 'x'.repeat(151), code: 'C'.repeat(31), salePrice: '1.005' }],
      stock: [{ ...catalog.stock[0]!, quantity: '2.5' }],
    }
    expect(codes(beyond).sort()).toEqual(['warning:code-too-long', 'warning:fraction-on-integer-unit', 'warning:name-too-long', 'warning:scale-exceeded'])
  })

  it('no exige existencia para cada producto ni categoría o proveedor', () => {
    const catalog = base()
    const sparse = { ...catalog, products: [{ ...catalog.products[0]!, categoryId: null, supplierId: null, purchasePrice: null, salePrice: null }], stock: [] }
    expect(validateCatalog(sparse)).toEqual([])
    const [item] = assembleInventory(sparse)
    expect(item).toMatchObject({ category: null, supplier: null, stock: null, updatedAt: null, salePrice: null })
  })
})

describe('assembleInventory', () => {
  it('une producto, categoría, unidad, proveedor y existencia', () => {
    const [item] = assembleInventory(base())
    expect(item).toMatchObject({ id: 1, code: 'DEMO-1', category: { name: 'Abarrotes' }, unit: { symbol: 'und' }, supplier: { name: 'Proveedor Demo', leadTimeDays: null, isActive: true }, stock: '5', salePrice: '2.00' })
  })

  it('descarta productos con unidad inexistente y deja en null categorías/proveedores rotos', () => {
    const catalog = base()
    const items = assembleInventory({ ...catalog, products: [{ ...catalog.products[0]!, categoryId: 9, supplierId: 9 }, { ...catalog.products[0]!, id: 2, unitCode: 'zz' }] })
    expect(items).toHaveLength(1)
    expect(items[0]).toMatchObject({ category: null, supplier: null })
  })
})
