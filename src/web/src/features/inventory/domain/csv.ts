import type { InventoryItem } from './model'

const HEADERS = ['Código', 'Producto', 'Marca', 'Presentación', 'Categoría', 'Proveedor', 'Existencia', 'Unidad', 'Precio de compra', 'Precio de venta'] as const

/** Entrecomilla y neutraliza textos que una hoja de cálculo interpretaría como fórmula. */
const text = (value: string | null | undefined) => `"${(value ?? '').replace(/^(?=[=+\-@\t\r])/, "'").replace(/"/g, '""')}"`

/** CSV de la selección. Las cantidades y los precios se escriben como en origen, sin pasar por `Number`. */
export function toCsv(items: readonly InventoryItem[]): string {
  const rows = items.map((item) => [text(item.code), text(item.name), text(item.brand), text(item.presentation), text(item.category?.name), text(item.supplier?.name), item.stock ?? '', text(item.unit.symbol), item.purchasePrice ?? '', item.salePrice ?? ''].join(','))
  return [HEADERS.map(text).join(','), ...rows].join('\r\n')
}

export function downloadCsv(items: readonly InventoryItem[], fileName: string) {
  // La marca BOM hace que Excel reconozca las tildes.
  const url = URL.createObjectURL(new Blob([`\uFEFF${toCsv(items)}`], { type: 'text/csv;charset=utf-8' }))
  const link = document.createElement('a')
  link.href = url
  link.download = fileName
  link.click()
  URL.revokeObjectURL(url)
}
