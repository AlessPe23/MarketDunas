import { loadFromPayload } from './repository'
import type { InventoryRepository } from './repository'

/** Ruta relativa: en desarrollo, Vite la reenvía al backend (`vite.config.ts`). */
export const INVENTORY_CATALOG_URL = '/api/v1/inventory/catalog'

/** El servicio no respondió o respondió con un error. */
export class InventoryRequestError extends Error {
  readonly status: number | null

  constructor(status: number | null, options?: ErrorOptions) {
    super(status === null ? 'No se pudo conectar con el servicio de inventario.' : `El servicio de inventario respondió con un error (${status}).`, options)
    this.name = 'InventoryRequestError'
    this.status = status
  }
}

/**
 * Repositorio que lee el catálogo del backend ASP.NET Core y lo pasa por la misma frontera que los datos sintéticos.
 * PREPARADO, SIN USAR: `InventoryScreen` sigue con el repositorio sintético hasta que se autorice el cambio.
 */
export function createHttpRepository(request: typeof fetch = (input, init) => fetch(input, init)): InventoryRepository {
  return {
    load: async () => {
      let response: Response
      try {
        response = await request(INVENTORY_CATALOG_URL, { headers: { Accept: 'application/json' } })
      } catch (cause) {
        throw new InventoryRequestError(null, { cause })
      }
      if (!response.ok) throw new InventoryRequestError(response.status)
      let payload: unknown
      try {
        payload = await response.json()
      } catch (cause) {
        throw new InventoryRequestError(response.status, { cause })
      }
      return loadFromPayload(payload)
    },
  }
}
