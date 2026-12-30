import { useState } from 'react'
import { Badge, Button, Card, EmptyState, IconButton, PageHeader, Segmented } from '@/design-system'
import { KeyRound, Pencil, Plus, ShieldCheck, UserRound, Users } from '@/design-system/icons'
import { useSession } from '@/features/session/session'
import { QueryView } from '@/shared/api/QueryView'
import { useQuery } from '@/shared/api/useQuery'
import { pluralize } from '@/shared/lib/plural'
import { AccountDialog, ResetPasswordDialog, RoleDialog } from './AccessDialogs'
import { readPermissions, readRoles, readUsers } from './access'
import type { Role, UserAccount } from './access'
import styles from './AccessScreen.module.css'

type Editing = { kind: 'user'; entry: UserAccount | null } | { kind: 'password'; entry: UserAccount } | { kind: 'role'; entry: Role | null }

/** Cuentas y roles. Cada rol reúne los permisos que quien administra decida; el sistema no propone roles definitivos. */
export function AccessScreen() {
  const { can } = useSession()
  return can('access.manage') ? (
    <AccessLists />
  ) : (
    <>
      <PageHeader title="Accesos" />
      <Card>
        <EmptyState title="Tu cuenta no administra los accesos" description="Pide a quien administra el sistema que haga el cambio que necesitas." />
      </Card>
    </>
  )
}

function AccessLists() {
  const { user, refresh } = useSession()
  const users = useQuery('/users', readUsers)
  const roles = useQuery('/roles', readRoles)
  const permissions = useQuery('/permissions', readPermissions)
  const [view, setView] = useState<'users' | 'roles'>('users')
  const [editing, setEditing] = useState<Editing | null>(null)
  const close = () => {
    setEditing(null)
  }
  const saved = () => {
    users.reload()
    roles.reload()
    // Un cambio puede afectar los permisos de la propia cuenta.
    refresh()
    close()
  }

  return (
    <>
      <PageHeader
        title="Accesos"
        description="Quién puede entrar al sistema y qué puede hacer."
        actions={
          <Button
            variant="primary"
            icon={<Plus size={16} />}
            disabled={!roles.data || !permissions.data}
            onClick={() => {
              setEditing({ kind: view === 'users' ? 'user' : 'role', entry: null })
            }}
          >
            {view === 'users' ? 'Crear cuenta' : 'Crear rol'}
          </Button>
        }
      />
      <div>
        <Segmented
          label="Sección de accesos"
          value={view}
          onChange={setView}
          options={[
            { value: 'users', label: 'Cuentas', icon: <Users size={16} />, count: users.data?.length },
            { value: 'roles', label: 'Roles', icon: <ShieldCheck size={16} />, count: roles.data?.length },
          ]}
        />
      </div>
      <QueryView query={roles} label="Cargando roles">
        {(allRoles) => (
          <QueryView query={permissions} label="Cargando permisos">
            {(allPermissions) => (
              <>
                {view === 'users' ? (
                  <Card flush>
                    <QueryView query={users} label="Cargando cuentas">
                      {(accounts) => (
                        <ul role="list" className={styles.list}>
                          {accounts.map((account) => (
                            <li key={account.id}>
                              <UserRound size={18} aria-hidden="true" />
                              <span className={styles.text}>
                                <strong>
                                  {account.displayName}
                                  {account.id === user.id ? ' (tú)' : null}
                                </strong>
                                <span>
                                  {account.userName} ·{' '}
                                  {allRoles
                                    .filter((role) => account.roleIds.includes(role.id))
                                    .map((role) => role.name)
                                    .join(', ') || 'Sin rol: solo consulta'}
                                </span>
                              </span>
                              {account.isActive ? null : <Badge>Inactiva</Badge>}
                              <IconButton
                                label={`Cambiar contraseña de ${account.displayName}`}
                                icon={<KeyRound size={16} />}
                                onClick={() => {
                                  setEditing({ kind: 'password', entry: account })
                                }}
                              />
                              <IconButton
                                label={`Editar ${account.displayName}`}
                                icon={<Pencil size={16} />}
                                onClick={() => {
                                  setEditing({ kind: 'user', entry: account })
                                }}
                              />
                            </li>
                          ))}
                        </ul>
                      )}
                    </QueryView>
                  </Card>
                ) : (
                  <Card flush>
                    <ul role="list" className={styles.list}>
                      {allRoles.map((role) => (
                        <li key={role.id}>
                          <ShieldCheck size={18} aria-hidden="true" />
                          <span className={styles.text}>
                            <strong>{role.name}</strong>
                            <span>
                              {pluralize(role.users, 'cuenta', 'cuentas')} ·{' '}
                              {allPermissions
                                .filter((permission) => role.permissions.includes(permission.code))
                                .map((permission) => permission.name)
                                .join(', ') || 'Solo consulta'}
                            </span>
                          </span>
                          <IconButton
                            label={`Editar rol ${role.name}`}
                            icon={<Pencil size={16} />}
                            onClick={() => {
                              setEditing({ kind: 'role', entry: role })
                            }}
                          />
                        </li>
                      ))}
                    </ul>
                  </Card>
                )}
                {editing?.kind === 'user' ? <AccountDialog account={editing.entry} roles={allRoles} onClose={close} onSaved={saved} /> : null}
                {editing?.kind === 'password' ? <ResetPasswordDialog account={editing.entry} onClose={close} onSaved={saved} /> : null}
                {editing?.kind === 'role' ? <RoleDialog role={editing.entry} permissions={allPermissions} onClose={close} onSaved={saved} /> : null}
              </>
            )}
          </QueryView>
        )}
      </QueryView>
    </>
  )
}
