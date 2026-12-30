import { useState } from 'react'
import type { ReactNode, SubmitEvent } from 'react'
import { Button, FormAlert, Input } from '@/design-system'
import { BrandMark } from '@/design-system/icons'
import { api } from '@/shared/api/client'
import { useSubmit } from '@/shared/api/useSubmit'
import { useDocumentTitle } from '@/shared/hooks/useDocumentTitle'
import { PASSWORD, passwordError } from './session'
import styles from './AuthForms.module.css'

export function AuthLayout({ children }: { children: ReactNode }) {
  return (
    <main className={styles.page}>
      <div className={styles.panel}>
        <div className={styles.brand}>
          <BrandMark size={44} />
          <div>
            <p className={styles.brandName}>MarketDunas</p>
            <p className={styles.brandSub}>Minimarket · Ica, Perú</p>
          </div>
        </div>
        {children}
      </div>
    </main>
  )
}

export function LoginForm({ ended, onDone }: { ended: boolean; onDone: (session: unknown) => void }) {
  useDocumentTitle('Iniciar sesión')
  const { busy, error, submit } = useSubmit()
  const [userName, setUserName] = useState('')
  const [password, setPassword] = useState('')

  const send = (event: SubmitEvent) => {
    event.preventDefault()
    submit(async () => {
      onDone(await api.post('/auth/login', { userName, password }))
    })
  }
  return (
    <form className={styles.form} onSubmit={send}>
      <div>
        <h1>Iniciar sesión</h1>
        <p className={styles.lead}>{ended ? 'Tu sesión terminó. Vuelve a entrar para continuar donde estabas.' : 'Entra con la cuenta que te asignaron.'}</p>
      </div>
      {error ? <FormAlert>{error.message}</FormAlert> : null}
      <Input
        label="Usuario"
        autoComplete="username"
        autoCapitalize="none"
        spellCheck={false}
        required
        value={userName}
        onChange={(event) => {
          setUserName(event.target.value)
        }}
      />
      <Input
        label="Contraseña"
        type="password"
        autoComplete="current-password"
        required
        value={password}
        onChange={(event) => {
          setPassword(event.target.value)
        }}
      />
      <Button type="submit" variant="primary" disabled={busy}>
        {busy ? 'Entrando…' : 'Entrar'}
      </Button>
    </form>
  )
}

/** Primera cuenta del sistema. Solo aparece si no existe ninguna; la contraseña la elige quien la crea. */
export function SetupForm({ onDone, onAlreadyConfigured }: { onDone: (session: unknown) => void; onAlreadyConfigured: () => void }) {
  useDocumentTitle('Crear la primera cuenta')
  const { busy, error, submit } = useSubmit()
  const [values, setValues] = useState({ userName: '', displayName: '', password: '', repeat: '' })
  const [submitted, setSubmitted] = useState(false)
  const problems = {
    password: passwordError(values.password, values.userName),
    repeat: values.repeat === values.password ? undefined : 'Las contraseñas no coinciden.',
  }
  const bind = (field: keyof typeof values) => ({
    value: values[field],
    required: true,
    onChange: (event: { target: { value: string } }) => {
      const { value } = event.target
      setValues((current) => ({ ...current, [field]: value }))
    },
  })

  const send = (event: SubmitEvent) => {
    event.preventDefault()
    setSubmitted(true)
    if (problems.password ?? problems.repeat) return
    submit(async () => {
      onDone(await api.post('/auth/setup', { userName: values.userName, displayName: values.displayName, password: values.password }))
    })
  }
  return (
    <form className={styles.form} onSubmit={send}>
      <div>
        <h1>Crear la primera cuenta</h1>
        <p className={styles.lead}>Será la cuenta de administración. Desde ella podrás crear las demás y definir sus permisos.</p>
      </div>
      {error ? (
        <FormAlert>
          {error.message}{' '}
          {error.code === 'already_configured' ? (
            <button type="button" className={styles.inline} onClick={onAlreadyConfigured}>
              Ir a iniciar sesión
            </button>
          ) : null}
        </FormAlert>
      ) : null}
      <Input label="Tu nombre" autoComplete="name" error={error?.fields.displayName} {...bind('displayName')} />
      <Input label="Usuario" autoComplete="username" autoCapitalize="none" spellCheck={false} hint="Para entrar al sistema, sin espacios." error={error?.fields.userName} {...bind('userName')} />
      <Input label="Contraseña" type="password" autoComplete="new-password" hint={`Al menos ${PASSWORD.min} caracteres. Guárdala en un lugar seguro.`} error={submitted ? (problems.password ?? error?.fields.password) : undefined} {...bind('password')} />
      <Input label="Repetir contraseña" type="password" autoComplete="new-password" error={submitted ? problems.repeat : undefined} {...bind('repeat')} />
      <Button type="submit" variant="primary" disabled={busy}>
        {busy ? 'Creando…' : 'Crear cuenta y entrar'}
      </Button>
    </form>
  )
}
