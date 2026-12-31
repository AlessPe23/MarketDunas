import type { Permission } from '@/features/session/session'
import { BarChart3, Boxes, Clipboard, ClipboardCheck, History, LayoutDashboard, PencilLine, Palette, Repeat, Scale, ShieldCheck, ShoppingBasket, Tags, Truck, Users } from '@/design-system/icons'
import type { ComponentType } from 'react'

export interface NavItem {
  id: string
  label: string
  path: string
  icon: ComponentType<{ size?: number; 'aria-hidden'?: boolean }>
  /** Solo se muestra a las cuentas con alguno de estos permisos. */
  permissions?: readonly Permission[]
}

export interface NavGroup {
  label: string
  items: readonly NavItem[]
}

/**
 * Navegación principal. «Pedidos» pasó a «Sugerencias de compra»: la aplicación no emite órdenes de compra.
 * «Reposición» e «Indicadores» son vistas de consulta sobre los mismos datos y NO fijan el alcance funcional de la tesis.
 */
export const NAV_GROUPS: readonly NavGroup[] = [
  {
    label: 'Operación',
    items: [
      { id: 'dashboard', label: 'Panel general', path: '/', icon: LayoutDashboard },
      { id: 'inventory', label: 'Inventario', path: '/inventario', icon: Boxes },
      { id: 'receipts', label: 'Entradas', path: '/entradas', icon: Truck },
      { id: 'adjustments', label: 'Conteos y ajustes', path: '/ajustes', icon: PencilLine },
      { id: 'authorizations', label: 'Autorizaciones', path: '/autorizaciones', icon: ShieldCheck, permissions: ['inventory.authorize'] },
      { id: 'differences', label: 'Diferencias', path: '/diferencias', icon: Scale },
      { id: 'movements', label: 'Movimientos', path: '/movimientos', icon: History },
      { id: 'catalog', label: 'Catálogo', path: '/catalogo', icon: Tags },
    ],
  },
  {
    label: 'Compras',
    items: [
      { id: 'suggestions', label: 'Sugerencias', path: '/sugerencias', icon: ShoppingBasket },
      { id: 'evaluation', label: 'Evaluación', path: '/evaluacion', icon: ClipboardCheck },
    ],
  },
  {
    label: 'Seguimiento',
    items: [
      { id: 'replenishment', label: 'Reposición', path: '/reposicion', icon: Repeat },
      { id: 'indicators', label: 'Indicadores', path: '/indicadores', icon: BarChart3 },
    ],
  },
  {
    label: 'Administración',
    items: [
      { id: 'access', label: 'Accesos', path: '/accesos', icon: Users, permissions: ['access.manage'] },
      { id: 'audit', label: 'Historial de cambios', path: '/historial', icon: Clipboard, permissions: ['access.manage'] },
    ],
  },
]

export const NAV_ITEMS: readonly NavItem[] = NAV_GROUPS.flatMap((group) => group.items)

export const DESIGN_SYSTEM_PATH = '/sistema-de-diseno'

/** Entrada de desarrollo (galería del sistema de diseño); solo se muestra en `npm run dev`. */
export const DESIGN_SYSTEM_ITEM: NavItem = { id: 'design', label: 'Sistema de diseño', path: DESIGN_SYSTEM_PATH, icon: Palette }
