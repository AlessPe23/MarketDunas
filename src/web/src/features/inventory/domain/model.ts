import type { DecimalString } from '@/shared/lib/decimal'

/**
 * Modelo de lectura del catálogo y las existencias, con la forma que entrega la API.
 * Producto y existencia están separados: la existencia solo cambia con movimientos registrados en el servidor.
 */

export type ProductId = number
export type CategoryId = number
export type SupplierId = number

/** Unidad de medida. `allowsFractions` indica si sus cantidades admiten decimales. */
export interface UnitOfMeasure {
  code: string
  name: string
  symbol: string
  allowsFractions: boolean
}

export interface Category {
  id: CategoryId
  name: string
}

export interface Supplier {
  id: SupplierId
  name: string
  /** Días que demora en entregar; `null` si no se conoce. */
  leadTimeDays: number | null
  isActive: boolean
}

/** Identidad y datos de catálogo del producto. Los campos opcionales pueden faltar sin invalidar el registro. */
export interface Product {
  id: ProductId
  /** Código interno (SKU). No es un código de barras. */
  code: string
  /** Códigos de barras del envase: ninguno, uno o varios. Cada uno pertenece a un solo producto. */
  barcodes: readonly string[]
  name: string
  brand: string | null
  /** Presentación comercial («Bolsa 5 kg»). */
  presentation: string | null
  categoryId: CategoryId | null
  unitCode: string
  supplierId: SupplierId | null
  /** DECIMAL(18,2) como cadena. */
  purchasePrice: DecimalString | null
  salePrice: DecimalString | null
  isActive: boolean
  /** Versión del registro: el servidor rechaza una edición hecha sobre datos ya cambiados por otra persona. */
  version: string
}

/** Existencia de un producto con movimientos. Un producto que no figura no tiene existencia registrada (distinto de cero). */
export interface StockRecord {
  productId: ProductId
  /** DECIMAL(18,3) como cadena; el servidor nunca permite un valor negativo. */
  quantity: DecimalString
  /** Fecha y hora UTC (ISO 8601). */
  updatedAt: string
}

/** Instantánea normalizada del inventario (forma que devolvería una fuente de datos). */
export interface InventoryCatalog {
  units: readonly UnitOfMeasure[]
  categories: readonly Category[]
  suppliers: readonly Supplier[]
  products: readonly Product[]
  stock: readonly StockRecord[]
}

/** Vista de lectura que consume la interfaz: producto + categoría + unidad + proveedor + existencia ya unidos. */
export interface InventoryItem {
  id: ProductId
  code: string
  barcodes: readonly string[]
  name: string
  brand: string | null
  presentation: string | null
  category: Category | null
  unit: UnitOfMeasure
  supplier: Supplier | null
  /** `null`: sin existencia registrada. */
  stock: DecimalString | null
  purchasePrice: DecimalString | null
  salePrice: DecimalString | null
  /** Último movimiento de existencias; `null` si no tiene ninguno. */
  updatedAt: string | null
  isActive: boolean
  version: string
}
