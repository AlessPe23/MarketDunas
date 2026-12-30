/** Indicadores que calcula el servidor (`GET /dashboard`). */
export interface DashboardSummary {
  products: { active: number; inactive: number; withoutPrice: number; withoutSupplier: number }
  stock: { inStock: number; out: number; unknown: number }
  receipts: { last30Days: number; productsLast30Days: number }
  suggestions: { pending: number; accepted: number; modified: number; rejected: number }
  /** Últimas doce semanas, de lunes a domingo. */
  weeks: readonly { start: string; receipts: number; products: number }[]
  categories: readonly { id: number | null; name: string | null; products: number; inStock: number }[]
}

export const readSummary = (json: unknown) => json as DashboardSummary
