import type { Page } from '@/shared/api/client'
import { formatMoney } from '@/shared/lib/decimal'

/** Contrato de `GET /audit-log`. */
export interface AuditChange {
  field: string
  from: string | null
  to: string | null
}

export interface AuditEntry {
  id: number
  occurredAt: string
  /** `null`: la primera cuenta, creada antes de que alguien pudiera iniciar sesión. */
  userName: string | null
  action: string
  entityType: string
  entityId: number | null
  entityLabel: string
  changes: readonly AuditChange[]
  importFile: string | null
}

export const readAudit = (json: unknown) => json as Page<AuditEntry>

export const TYPE_LABEL = { producto: 'Productos', importacion: 'Importaciones', usuario: 'Cuentas', rol: 'Roles y permisos' } as const
export type AuditType = keyof typeof TYPE_LABEL

const TITLE: Readonly<Record<string, string>> = {
  'producto creado': 'Producto registrado',
  'producto modificado': 'Producto modificado',
  'importacion importado': 'Archivo importado',
  'usuario creado': 'Cuenta creada',
  'usuario modificado': 'Cuenta modificada',
  'rol creado': 'Rol creado',
  'rol modificado': 'Rol modificado',
}
export const auditTitle = ({ entityType, action }: Pick<AuditEntry, 'entityType' | 'action'>) => TITLE[`${entityType} ${action}`] ?? action

const FIELD: Readonly<Record<string, string>> = {
  code: 'Código (SKU)',
  name: 'Nombre',
  brand: 'Marca',
  presentation: 'Presentación',
  category: 'Categoría',
  unit: 'Unidad de medida',
  supplier: 'Proveedor',
  purchasePrice: 'Precio de compra',
  salePrice: 'Precio de venta',
  barcodes: 'Códigos de barras',
  isActive: 'Estado',
  userName: 'Usuario',
  displayName: 'Nombre',
  password: 'Contraseña',
  roles: 'Roles',
  permissions: 'Permisos',
  fileHash: 'Huella del archivo (SHA-256)',
  rows: 'Filas leídas',
  products: 'Productos registrados',
  rejected: 'Filas rechazadas',
}
export const fieldLabel = (field: string) => FIELD[field] ?? field

function valueText(field: string, value: string | null): string {
  if (value === null) return 'Vacío'
  if (field === 'isActive') return value === 'true' ? 'Activo' : 'Inactivo'
  return field.endsWith('Price') ? formatMoney(value) : value
}

/** Texto del cambio. Una alta o una importación solo tienen valor nuevo; de una contraseña nunca se guarda el valor. */
export function changeText({ field, from, to }: AuditChange, action: string): string {
  if (field === 'password') return 'Se cambió'
  return action === 'modificado' ? `${valueText(field, from)} → ${valueText(field, to)}` : valueText(field, to)
}
