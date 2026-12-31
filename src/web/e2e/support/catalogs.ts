/**
 * Catálogos que reemplazan la respuesta de la API para probar la pantalla con valores que la base no debe contener
 * (extremos, cero sin ventas, texto hostil) o con volúmenes grandes. Solo existen en las pruebas.
 */
import type { Page } from '@playwright/test'

const WHEN = '2026-12-01T15:00:00Z'
const base = {
  units: [
    { code: 'und', name: 'Unidad', symbol: 'und', allowsFractions: false },
    { code: 'kg', name: 'Kilogramo', symbol: 'kg', allowsFractions: true },
  ],
  categories: [{ id: 1, name: 'Categoría uno' }],
  suppliers: [{ id: 1, name: 'Distribuidora con un nombre bastante largo para la columna S. A. C.', leadTimeDays: 3, isActive: true }],
}
/** Lejos de los identificadores reales, para que no coincidan con sugerencias guardadas. */
const OFFSET = 900_000
const product = (id: number, values: object = {}) => ({
  id: OFFSET + id, code: `P-${String(id).padStart(4, '0')}`, barcodes: [], name: `Producto ${id}`, brand: null, presentation: null, categoryId: 1, unitCode: 'und', supplierId: 1, purchasePrice: '1.00', salePrice: '2.00', isActive: true, version: 'AAAAAAAAB9E=', ...values,
})

const extremeProducts = [
  product(1, { name: 'Aceite vegetal de soya en botella de un litro, caja por doce unidades, presentación institucional para bodegas, restaurantes y comedores de la región', salePrice: '12345678.90', purchasePrice: '9876543.21' }),
  product(2, { name: 'Té', supplierId: null }),
  product(3, { name: 'Gaseosa <b>zero</b> 500 ml &amp; promo **limón**' }),
  product(4, { name: '<script>alert(1)</script> Detergente "Brisa"' }),
  product(5, { name: 'Sin existencia registrada ni precios', categoryId: null, supplierId: null, salePrice: null, purchasePrice: null }),
  product(6, { name: 'Existencia cero y precio cero', salePrice: '0.00' }),
  product(7, { name: 'AJÍ PANCA MOLIDO ÑAÑA 100 G' }),
  product(8, { name: 'Límite del esquema', unitCode: 'kg', salePrice: '9999999999999999.99' }),
]
const quantities: Record<number, string> = { 1: '1284000', 2: '1', 3: '24', 4: '8', 6: '0', 7: '17', 8: '999999999999999.999' }

export const CATALOGS = {
  extreme: { ...base, products: extremeProducts, stock: Object.entries(quantities).map(([id, quantity]) => ({ productId: OFFSET + Number(id), quantity, updatedAt: WHEN })) },
  large: { ...base, products: Array.from({ length: 2600 }, (_, index) => product(index + 1)), stock: Array.from({ length: 2600 }, (_, index) => ({ productId: OFFSET + index + 1, quantity: String(index % 40), updatedAt: WHEN })) },
  empty: { ...base, products: [], stock: [] },
}

export async function replaceCatalog(page: Page, name: keyof typeof CATALOGS) {
  await page.route('**/api/v1/inventory/catalog*', (route) => route.fulfill({ json: CATALOGS[name] }))
}
