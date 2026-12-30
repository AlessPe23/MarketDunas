import { useId, useState } from 'react'
import type { SubmitEvent } from 'react'
import { Button, Dialog, DropdownMenu, DropdownMenuItem, FormAlert, Input, useToast } from '@/design-system'
import { UserRound } from '@/design-system/icons'
import { api } from '@/shared/api/client'
import { useSubmit } from '@/shared/api/useSubmit'
import { PASSWORD, passwordError, useSession } from './session'
import styles from './UserMenu.module.css'

function PasswordDialog({ onClose }: { onClose: () => void }) {
  const { user } = useSession()
  const { notify } = useToast()
  const formId = useId()
  const { busy, error, submit } = useSubmit()
  const [current, setCurrent] = useState('')
  const [next, setNext] = useState('')
  const [submitted, setSubmitted] = useState(false)
  const problem = passwordError(next, user.userName)

  const send = (event: SubmitEvent) => {
    event.preventDefault()
    setSubmitted(true)
    if (problem) return
    submit(async () => {
      await api.post('/auth/password', { currentPassword: current, newPassword: next })
      notify({ title: 'Contraseña cambiada', description: 'Las demás sesiones de tu cuenta se cerraron.' })
      onClose()
    })
  }
  return (
    <Dialog
      open
      onOpenChange={(open) => {
        if (!open) onClose()
      }}
      title="Cambiar contraseña"
      footer={
        <>
          <Button onClick={onClose}>Cancelar</Button>
          <Button variant="primary" type="submit" form={formId} disabled={busy}>
            Guardar
          </Button>
        </>
      }
    >
      <form id={formId} noValidate onSubmit={send} className={styles.form}>
        {error ? <FormAlert>{error.message}</FormAlert> : null}
        <Input
          label="Contraseña actual"
          type="password"
          autoComplete="current-password"
          value={current}
          error={error?.fields.currentPassword}
          onChange={(event) => {
            setCurrent(event.target.value)
          }}
        />
        <Input
          label="Contraseña nueva"
          type="password"
          autoComplete="new-password"
          hint={`Al menos ${PASSWORD.min} caracteres.`}
          value={next}
          error={submitted ? (problem ?? error?.fields.newPassword ?? error?.fields.password) : undefined}
          onChange={(event) => {
            setNext(event.target.value)
          }}
        />
      </form>
    </Dialog>
  )
}

/** Cuenta con la sesión iniciada: cambiar contraseña y cerrar sesión. */
export function UserMenu() {
  const { user, logout } = useSession()
  const { notify } = useToast()
  const [changing, setChanging] = useState(false)
  return (
    <>
      <DropdownMenu
        label="Tu cuenta"
        trigger={
          <Button variant="ghost" icon={<UserRound size={18} />} className={styles.trigger}>
            <span className={styles.name}>{user.displayName}</span>
          </Button>
        }
      >
        <DropdownMenuItem
          onSelect={() => {
            setChanging(true)
          }}
        >
          Cambiar contraseña
        </DropdownMenuItem>
        <DropdownMenuItem
          onSelect={() => {
            logout().catch(() => {
              notify({ title: 'No se pudo cerrar la sesión', description: 'Comprueba la conexión con el servidor e inténtalo de nuevo.' })
            })
          }}
        >
          Cerrar sesión
        </DropdownMenuItem>
      </DropdownMenu>
      {changing ? (
        <PasswordDialog
          onClose={() => {
            setChanging(false)
          }}
        />
      ) : null}
    </>
  )
}
