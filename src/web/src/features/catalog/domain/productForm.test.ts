import { describe, expect, it } from 'vitest'
import type { Product } from '@/features/inventory/domain/model'
import { toDraft, toFormValues, validateName, validateProduct } from './productForm'

const existing: Product = { id: 1, code: 'DEMO-1', barcodes: ['775'], name: 'Arroz', brand: null, presentation: null, categoryId: null, unitCode: 'kg', supplierId: null, purchasePrice: null, salePrice: '4.50', isActive: true, version: 'AAAA' }
const valid = { ...toFormValues(null), code: 'DEMO-2', name: 'Azúcar', unitCode: 'kg' }

describe('validateProduct', () => {
  it('exige código, nombre y unidad', () => {
    expect(Object.keys(validateProduct(toFormValues(null), [], null)).sort()).toEqual(['code', 'name', 'unitCode'])
  })
  it('rechaza un código repetido sin distinguir mayúsculas, salvo al editar el mismo producto', () => {
    expect(validateProduct({ ...valid, code: ' demo-1 ' }, [existing], null).code).toContain('Ya existe')
    expect(validateProduct(toFormValues(existing), [existing], 1)).toEqual({})
  })
  it('comprueba los códigos de barras contra los demás productos', () => {
    expect(validateProduct({ ...valid, barcodes: '775' }, [existing], null).barcodes).toContain('DEMO-1')
    expect(toDraft({ ...valid, barcodes: '776\n777\n' }).barcodes).toEqual(['776', '777'])
  })
  it.each([' 001', '4006381333931 ', 'AB 1  C'])('editar otro dato conserva exactamente el código de barras «%s»', (barcode) => {
    const values = { ...toFormValues({ ...existing, barcodes: [barcode, '775'] }), name: 'Otro nombre', salePrice: '5.00' }
    expect(validateProduct(values, [existing], 1)).toEqual({})
    expect(toDraft(values)).toMatchObject({ name: 'Otro nombre', barcodes: [barcode, '775'] })
  })
  it('acepta precios vacíos o con dos decimales y rechaza negativos, texto y tres decimales', () => {
    expect(validateProduct({ ...valid, salePrice: '12.50', purchasePrice: '' }, [], null)).toEqual({})
    for (const salePrice of ['-1', 'abc', '1.234']) expect(validateProduct({ ...valid, salePrice }, [], null).salePrice).toBeTruthy()
  })
  it('respeta las longitudes del contrato', () => {
    expect(validateProduct({ ...valid, code: 'x'.repeat(31) }, [], null).code).toContain('30')
  })
})

describe('toDraft y validateName', () => {
  it('normaliza espacios y convierte vacíos en nulos', () => {
    expect(toDraft({ ...valid, name: '  Azúcar   rubia ', categoryId: '3' })).toMatchObject({ name: 'Azúcar rubia', brand: null, presentation: null, categoryId: 3, salePrice: null })
  })
  it('detecta nombres vacíos o repetidos', () => {
    expect(validateName('  ', 100, [], null)).toBeTruthy()
    expect(validateName('lacteos', 100, [{ id: 2, name: 'Lácteos' }], null)).toBeTruthy()
    expect(validateName('Lácteos', 100, [{ id: 2, name: 'Lácteos' }], 2)).toBeUndefined()
  })
})
