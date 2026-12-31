import { isDecimalString } from '@/shared/lib/decimal'
import { validateCatalog } from '../domain/validation'
import type { Category, InventoryCatalog, Product, StockRecord, Supplier, UnitOfMeasure } from '../domain/model'

/**
 * Frontera de datos de `GET /inventory/catalog`: convierte el JSON sin tipar en el modelo de dominio. Solo comprueba la
 * estructura y los tipos; la coherencia entre entidades se revisa en `validateCatalog`.
 */

export interface DtoIssue {
  path: string
  message: string
}

export type ParseResult = { ok: true; catalog: InventoryCatalog } | { ok: false; issues: DtoIssue[] }

type Raw = Record<string, unknown>
const isRecord = (value: unknown): value is Raw => typeof value === 'object' && value !== null && !Array.isArray(value)

class Reader {
  readonly issues: DtoIssue[] = []

  string(source: Raw, key: string, path: string): string {
    const value = source[key]
    if (typeof value === 'string') return value
    this.issues.push({ path: `${path}.${key}`, message: 'Se esperaba texto.' })
    return ''
  }

  nullableString(source: Raw, key: string, path: string): string | null {
    const value = source[key]
    if (value === null || value === undefined) return null
    if (typeof value === 'string') return value
    this.issues.push({ path: `${path}.${key}`, message: 'Se esperaba texto o nulo.' })
    return null
  }

  integer(source: Raw, key: string, path: string): number {
    const value = source[key]
    if (typeof value === 'number' && Number.isSafeInteger(value)) return value
    this.issues.push({ path: `${path}.${key}`, message: 'Se esperaba un entero.' })
    return 0
  }

  nullableInteger(source: Raw, key: string, path: string): number | null {
    const value = source[key]
    if (value === null || value === undefined) return null
    if (typeof value === 'number' && Number.isSafeInteger(value)) return value
    this.issues.push({ path: `${path}.${key}`, message: 'Se esperaba un entero o nulo.' })
    return null
  }

  boolean(source: Raw, key: string, path: string): boolean {
    const value = source[key]
    if (typeof value === 'boolean') return value
    this.issues.push({ path: `${path}.${key}`, message: 'Se esperaba verdadero o falso.' })
    return false
  }

  decimal(source: Raw, key: string, path: string): string {
    const value = source[key]
    if (isDecimalString(value)) return value
    this.issues.push({ path: `${path}.${key}`, message: 'Se esperaba un decimal como texto (p. ej. "12.50"); los números JSON no se admiten por pérdida de precisión.' })
    return '0'
  }

  nullableDecimal(source: Raw, key: string, path: string): string | null {
    const value = source[key]
    if (value === null || value === undefined) return null
    if (isDecimalString(value)) return value
    this.issues.push({ path: `${path}.${key}`, message: 'Se esperaba un decimal como texto o nulo.' })
    return null
  }

  strings(source: Raw, key: string, path: string): string[] {
    const value: unknown = source[key]
    if (Array.isArray(value) && value.every((entry): entry is string => typeof entry === 'string')) return value
    this.issues.push({ path: `${path}.${key}`, message: 'Se esperaba una lista de textos.' })
    return []
  }

  list<T>(source: Raw, key: string, build: (item: Raw, path: string) => T): T[] {
    const value = source[key]
    if (!Array.isArray(value)) {
      this.issues.push({ path: key, message: 'Se esperaba una lista.' })
      return []
    }
    const items: unknown[] = value
    return items.flatMap((item, index) => {
      const path = `${key}[${index}]`
      if (!isRecord(item)) {
        this.issues.push({ path, message: 'Se esperaba un objeto.' })
        return []
      }
      return [build(item, path)]
    })
  }
}

export function parseInventoryCatalog(input: unknown): ParseResult {
  if (!isRecord(input)) return { ok: false, issues: [{ path: '', message: 'La carga no es un objeto.' }] }
  const read = new Reader()

  const units = read.list<UnitOfMeasure>(input, 'units', (item, path) => ({
    code: read.string(item, 'code', path),
    name: read.string(item, 'name', path),
    symbol: read.string(item, 'symbol', path),
    allowsFractions: read.boolean(item, 'allowsFractions', path),
  }))
  const categories = read.list<Category>(input, 'categories', (item, path) => ({ id: read.integer(item, 'id', path), name: read.string(item, 'name', path) }))
  const suppliers = read.list<Supplier>(input, 'suppliers', (item, path) => ({ id: read.integer(item, 'id', path), name: read.string(item, 'name', path), leadTimeDays: read.nullableInteger(item, 'leadTimeDays', path), isActive: read.boolean(item, 'isActive', path) }))
  const products = read.list<Product>(input, 'products', (item, path) => ({
    id: read.integer(item, 'id', path),
    code: read.string(item, 'code', path),
    barcodes: read.strings(item, 'barcodes', path),
    name: read.string(item, 'name', path),
    brand: read.nullableString(item, 'brand', path),
    presentation: read.nullableString(item, 'presentation', path),
    categoryId: read.nullableInteger(item, 'categoryId', path),
    unitCode: read.string(item, 'unitCode', path),
    supplierId: read.nullableInteger(item, 'supplierId', path),
    purchasePrice: read.nullableDecimal(item, 'purchasePrice', path),
    salePrice: read.nullableDecimal(item, 'salePrice', path),
    isActive: read.boolean(item, 'isActive', path),
    version: read.string(item, 'version', path),
  }))
  const stock = read.list<StockRecord>(input, 'stock', (item, path) => ({
    productId: read.integer(item, 'productId', path),
    quantity: read.decimal(item, 'quantity', path),
    updatedAt: read.string(item, 'updatedAt', path),
  }))

  return read.issues.length > 0 ? { ok: false, issues: read.issues } : { ok: true, catalog: { units, categories, suppliers, products, stock } }
}

/** Lee y comprueba el catálogo. Lanza un error si los datos no son utilizables: es mejor que mostrar cifras incorrectas. */
export function readCatalog(input: unknown): InventoryCatalog {
  const parsed = parseInventoryCatalog(input)
  const problems = parsed.ok ? validateCatalog(parsed.catalog).filter((issue) => issue.severity === 'error').map((issue) => `${issue.message} (${issue.entity} ${issue.id})`) : parsed.issues.map((issue) => `${issue.path}: ${issue.message}`)
  if (!parsed.ok || problems.length > 0) throw new Error(`El catálogo recibido tiene datos incoherentes. ${problems[0] ?? ''}`)
  return parsed.catalog
}
