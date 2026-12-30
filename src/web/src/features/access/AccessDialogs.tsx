import { useId, useState } from 'react'
import type { ReactNode, SubmitEvent } from 'react'
import { Button, Checkbox, Dialog, FormAlert, Input, useToast } from '@/design-system'
import { PASSWORD, passwordError } from '@/features/session/session'
import { api } from '@/shared/api/client'
import type { ApiError } from '@/shared/api/client'
import { useSubmit } from '@/shared/api/useSubmit'
import type { PermissionInfo, Role, UserAccount } from './access'
import styles from './AccessScreen.module.css'

interface FormDialogProps {
  title: string
  description?: string
  busy: boolean
  error: ApiError | null
  onClose: () => void
  onSubmit: () => void
  children: ReactNode
}

function FormDialog({ title, description, busy, error, onClose, onSubmit, children }: FormDialogProps) {
  const formId = useId()
  return (
    <Dialog
      open
      title={title}
      description={description}
      onOpenChange={(open) => {
        if (!open) onClose()
      }}
      footer={
        <>
          <Button onClick={onClose}>Cancelar</Button>
          <Button variant="primary" type="submit" form={formId} disabled={busy}>
            {busy ? 'Guardando…' : 'Guardar'}
          </Button>
        </>
      }
    >
      <form
        id={formId}
        noValidate
        className={styles.form}
        onSubmit={(event: SubmitEvent) => {
          event.preventDefault()
          onSubmit()
        }}
      >
        {error ? <FormAlert>{error.message}</FormAlert> : null}
        {children}
      </form>
    </Dialog>
  )
}

const toggled = <T,>(values: readonly T[], value: T, on: boolean) => (on ? [...values, value] : values.filter((other) => other !== value))

interface DialogProps {
  onClose: () => void
  onSaved: () => void
}

export function AccountDialog({ account, roles, onClose, onSaved }: DialogProps & { account: UserAccount | null; roles: readonly Role[] }) {
  const { notify } = useToast()
  const { busy, error, submit } = useSubmit()
  const [userName, setUserName] = useState(account?.userName ?? '')
  const [displayName, setDisplayName] = useState(account?.displayName ?? '')
  const [password, setPassword] = useState('')
  const [isActive, setActive] = useState(account?.isActive ?? true)
  const [roleIds, setRoleIds] = useState<readonly number[]>(account?.roleIds ?? [])
  const [submitted, setSubmitted] = useState(false)
  const problem = account ? undefined : passwordError(password, userName)

  return (
    <FormDialog
      title={account ? 'Editar cuenta' : 'Crear cuenta'}
      busy={busy}
      error={error}
      onClose={onClose}
      onSubmit={() => {
        setSubmitted(true)
        if (problem) return
        submit(async () => {
          await (account ? api.put(`/users/${account.id}`, { displayName, isActive, roleIds }) : api.post('/users', { userName, displayName, password, roleIds }))
          notify({ title: account ? 'Cuenta actualizada' : 'Cuenta creada', description: displayName.trim() })
          onSaved()
        })
      }}
    >
      <Input
        label="Nombre de la persona"
        autoComplete="off"
        value={displayName}
        error={error?.fields.displayName}
        onChange={(event) => {
          setDisplayName(event.target.value)
        }}
      />
      <Input
        label="Usuario"
        autoComplete="off"
        autoCapitalize="none"
        spellCheck={false}
        disabled={account !== null}
        hint={account ? 'No se puede cambiar.' : 'Para entrar al sistema, sin espacios.'}
        value={userName}
        error={error?.fields.userName}
        onChange={(event) => {
          setUserName(event.target.value)
        }}
      />
      {account ? null : (
        <Input
          label="Contraseña inicial"
          type="password"
          autoComplete="new-password"
          hint={`Al menos ${PASSWORD.min} caracteres. La persona podrá cambiarla al entrar.`}
          value={password}
          error={submitted ? (problem ?? error?.fields.password) : undefined}
          onChange={(event) => {
            setPassword(event.target.value)
          }}
        />
      )}
      <fieldset className={styles.options}>
        <legend>Roles</legend>
        {roles.map((role) => (
          <Checkbox
            key={role.id}
            showLabel
            label={role.name}
            checked={roleIds.includes(role.id)}
            onChange={(event) => {
              setRoleIds(toggled(roleIds, role.id, event.target.checked))
            }}
          />
        ))}
        <p>Sin ningún rol, la cuenta solo puede consultar.</p>
      </fieldset>
      {account ? (
        <Checkbox
          showLabel
          label="Cuenta activa"
          checked={isActive}
          onChange={(event) => {
            setActive(event.target.checked)
          }}
        />
      ) : null}
    </FormDialog>
  )
}

export function ResetPasswordDialog({ account, onClose, onSaved }: DialogProps & { account: UserAccount }) {
  const { notify } = useToast()
  const { busy, error, submit } = useSubmit()
  const [password, setPassword] = useState('')
  const [submitted, setSubmitted] = useState(false)
  const problem = passwordError(password, account.userName)
  return (
    <FormDialog
      title="Cambiar contraseña"
      description={`Cuenta de ${account.displayName}. Sus sesiones abiertas se cerrarán.`}
      busy={busy}
      error={error}
      onClose={onClose}
      onSubmit={() => {
        setSubmitted(true)
        if (problem) return
        submit(async () => {
          await api.post(`/users/${account.id}/password`, { newPassword: password })
          notify({ title: 'Contraseña cambiada', description: account.displayName })
          onSaved()
        })
      }}
    >
      <Input
        label="Contraseña nueva"
        type="password"
        autoComplete="new-password"
        hint={`Al menos ${PASSWORD.min} caracteres.`}
        value={password}
        error={submitted ? (problem ?? error?.fields.newPassword) : undefined}
        onChange={(event) => {
          setPassword(event.target.value)
        }}
      />
    </FormDialog>
  )
}

export function RoleDialog({ role, permissions, onClose, onSaved }: DialogProps & { role: Role | null; permissions: readonly PermissionInfo[] }) {
  const { notify } = useToast()
  const { busy, error, submit } = useSubmit()
  const [name, setName] = useState(role?.name ?? '')
  const [granted, setGranted] = useState<readonly string[]>(role?.permissions ?? [])
  return (
    <FormDialog
      title={role ? 'Editar rol' : 'Crear rol'}
      busy={busy}
      error={error}
      onClose={onClose}
      onSubmit={() => {
        submit(async () => {
          await (role ? api.put(`/roles/${role.id}`, { name, permissions: granted }) : api.post('/roles', { name, permissions: granted }))
          notify({ title: role ? 'Rol actualizado' : 'Rol creado', description: name.trim() })
          onSaved()
        })
      }}
    >
      <Input
        label="Nombre"
        autoComplete="off"
        value={name}
        error={error?.fields.name}
        onChange={(event) => {
          setName(event.target.value)
        }}
      />
      <fieldset className={styles.options}>
        <legend>Puede</legend>
        {permissions.map((permission) => (
          <div key={permission.code}>
            <Checkbox
              showLabel
              label={permission.name}
              checked={granted.includes(permission.code)}
              onChange={(event) => {
                setGranted(toggled(granted, permission.code, event.target.checked))
              }}
            />
            <p>{permission.description}</p>
          </div>
        ))}
      </fieldset>
    </FormDialog>
  )
}
