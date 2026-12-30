/** Contratos de `/users`, `/roles` y `/permissions`. */
export interface UserAccount {
  id: number
  userName: string
  displayName: string
  isActive: boolean
  roleIds: readonly number[]
}

export interface Role {
  id: number
  name: string
  permissions: readonly string[]
  users: number
}

export interface PermissionInfo {
  code: string
  name: string
  description: string
}

export const readUsers = (json: unknown) => json as readonly UserAccount[]
export const readRoles = (json: unknown) => json as readonly Role[]
export const readPermissions = (json: unknown) => json as readonly PermissionInfo[]
