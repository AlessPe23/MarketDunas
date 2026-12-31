import type { Product, ProductId } from '@/features/inventory/domain/model'
import { decimalPlaces, isDecimalString } from '@/shared/lib/decimal'
import { collapseSpaces, normalizeText } from '@/shared/lib/text'
import { barcodesError, parseBarcodes } from './barcode'
import type { ProductDraft } from '../state/catalogContext'

/** Longitudes máximas del contrato de la API de catálogo. */
export const LIMITS = { code: 30, name: 150, brand: 100, presentation: 60, category: 100, supplier: 150, unit: 50, unitCode: 20, unitSymbol: 12 } as const

/** Valores del formulario tal como se escriben (todo texto). */
export interface ProductFormValues {
  code: string
  /** Uno por línea. */
  barcodes: string
  name: string
  brand: string
  presentation: string
  categoryId: string
  supplierId: string
  unitCode: string
  purchasePrice: string
  salePrice: string
}

export type ProductFormErrors = Partial<Record<keyof ProductFormValues, string>>

export function toFormValues(product: Product | null): ProductFormValues {
  return {
    code: product?.code ?? '',
    barcodes: product?.barcodes.join('\n') ?? '',
    name: product?.name ?? '',
    brand: product?.brand ?? '',
    presentation: product?.presentation ?? '',
    categoryId: product?.categoryId == null ? '' : String(product.categoryId),
    supplierId: product?.supplierId == null ? '' : String(product.supplierId),
    unitCode: product?.unitCode ?? '',
    purchasePrice: product?.purchasePrice ?? '',
    salePrice: product?.salePrice ?? '',
  }
}

function priceError(value: string): string | undefined {
  const text = value.trim()
  if (text === '') return undefined
  if (!isDecimalString(text) || /^[+-]/.test(text)) return 'Escribe un monto válido, por ejemplo 12.50.'
  return decimalPlaces(text) > 2 ? 'Usa como máximo dos decimales.' : undefined
}

/** Reglas del contrato: código, nombre y unidad obligatorios; código único; precios opcionales no negativos con dos decimales. */
export function validateProduct(values: ProductFormValues, products: readonly Product[], editingId: ProductId | null): ProductFormErrors {
  const errors: ProductFormErrors = {}
  const code = collapseSpaces(values.code)
  if (!code) errors.code = 'Escribe el código del producto.'
  else if (code.length > LIMITS.code) errors.code = `Usa como máximo ${LIMITS.code} caracteres.`
  else if (products.some((product) => product.id !== editingId && normalizeText(product.code) === normalizeText(code))) errors.code = 'Ya existe un producto con este código.'
  const barcodes = barcodesError(values.barcodes, products, editingId)
  if (barcodes) errors.barcodes = barcodes
  const name = collapseSpaces(values.name)
  if (!name) errors.name = 'Escribe el nombre del producto.'
  else if (name.length > LIMITS.name) errors.name = `Usa como máximo ${LIMITS.name} caracteres.`
  if (collapseSpaces(values.brand).length > LIMITS.brand) errors.brand = `Usa como máximo ${LIMITS.brand} caracteres.`
  if (collapseSpaces(values.presentation).length > LIMITS.presentation) errors.presentation = `Usa como máximo ${LIMITS.presentation} caracteres.`
  if (!values.unitCode) errors.unitCode = 'Elige la unidad de medida.'
  const purchase = priceError(values.purchasePrice)
  if (purchase) errors.purchasePrice = purchase
  const sale = priceError(values.salePrice)
  if (sale) errors.salePrice = sale
  return errors
}

export function toDraft(values: ProductFormValues): ProductDraft {
  return {
    code: collapseSpaces(values.code),
    barcodes: parseBarcodes(values.barcodes),
    name: collapseSpaces(values.name),
    brand: collapseSpaces(values.brand) || null,
    presentation: collapseSpaces(values.presentation) || null,
    categoryId: values.categoryId ? Number(values.categoryId) : null,
    supplierId: values.supplierId ? Number(values.supplierId) : null,
    unitCode: values.unitCode,
    purchasePrice: values.purchasePrice.trim() || null,
    salePrice: values.salePrice.trim() || null,
  }
}

export function validateName(value: string, limit: number, entries: readonly { id: number; name: string }[], editingId: number | null): string | undefined {
  const name = collapseSpaces(value)
  if (!name) return 'Escribe un nombre.'
  if (name.length > limit) return `Usa como máximo ${limit} caracteres.`
  return entries.some((entry) => entry.id !== editingId && normalizeText(entry.name) === normalizeText(name)) ? 'Ya existe un registro con este nombre.' : undefined
}
