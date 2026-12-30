import { createContext, useContext } from 'react'

/** Permisos que protege el servidor. Aquí solo sirven para no ofrecer acciones que rechazaría. */
export type Permission = 'catalog.manage' | 'catalog.import' | 'inventory.receive' | 'inventory.adjust' | 'inventory.authorize' | 'suggestions.manage' | 'access.manage'

export interface SessionUser {
  id: number
  userName: string
  displayName: string
  permissions: readonly string[]
}

export interface SessionState {
  /** Todavía no existe ninguna cuenta: hay que crear la primera. */
  needsSetup: boolean
  user: SessionUser | null
}

export interface SessionApi {
  user: SessionUser
  can: (permission: Permission) => boolean
  logout: () => Promise<void>
  /** Vuelve a leer la cuenta (p. ej. después de cambiar sus roles). */
  refresh: () => void
}

export const SessionContext = createContext<SessionApi | null>(null)

/** Sesión iniciada. Solo existe dentro de `SessionGate`. */
export function useSession(): SessionApi {
  const session = useContext(SessionContext)
  if (!session) throw new Error('useSession debe usarse dentro de <SessionGate>.')
  return session
}

export const PASSWORD = { min: 10, max: 128 } as const

/** Mismas reglas que el servidor, para avisar antes de enviar. */
export function passwordError(password: string, userName: string): string | undefined {
  if (password.length < PASSWORD.min) return `Usa al menos ${PASSWORD.min} caracteres.`
  if (password.length > PASSWORD.max) return `Usa como máximo ${PASSWORD.max} caracteres.`
  return userName.trim() !== '' && password.toLowerCase().includes(userName.trim().toLowerCase()) ? 'No debe contener el nombre de usuario.' : undefined
}
