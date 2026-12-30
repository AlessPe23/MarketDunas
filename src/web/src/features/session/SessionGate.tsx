import { useEffect, useMemo, useState } from 'react'
import type { ReactNode } from 'react'
import { LoadingState } from '@/design-system'
import { api, onSessionLost } from '@/shared/api/client'
import { QueryView } from '@/shared/api/QueryView'
import { useQuery } from '@/shared/api/useQuery'
import { AuthLayout, LoginForm, SetupForm } from './AuthForms'
import { SessionContext } from './session'
import type { SessionState } from './session'

const readSession = (json: unknown) => json as SessionState

/**
 * Protege toda la aplicación: sin sesión no se monta ninguna pantalla ni se piden datos. La dirección se conserva, así
 * que al iniciar sesión se llega a la vista solicitada. La autorización real la hace el servidor en cada solicitud.
 */
export function SessionGate({ children }: { children: ReactNode }) {
  const session = useQuery('/auth/session', readSession)
  const [ended, setEnded] = useState(false)
  const { update, reload } = session

  useEffect(() => {
    onSessionLost(() => {
      setEnded(true)
      update((state) => ({ ...state, user: null }))
    })
    return () => {
      onSessionLost(null)
    }
  }, [update])

  const user = session.data?.user ?? null
  const context = useMemo(
    () =>
      user && {
        user,
        can: (permission: string) => user.permissions.includes(permission),
        logout: async () => {
          await api.post('/auth/logout')
          setEnded(false)
          update((state) => ({ ...state, user: null }))
        },
        refresh: reload,
      },
    [user, update, reload],
  )
  if (context) return <SessionContext value={context}>{children}</SessionContext>

  const signedIn = (json: unknown) => {
    update(() => readSession(json))
  }
  return (
    <AuthLayout>
      {session.loading && !session.data ? (
        <LoadingState label="Comprobando la sesión" rows={3} />
      ) : (
        <QueryView query={session} label="Comprobando la sesión">
          {(state) => (state.needsSetup ? <SetupForm onDone={signedIn} onAlreadyConfigured={reload} /> : <LoginForm ended={ended} onDone={signedIn} />)}
        </QueryView>
      )}
    </AuthLayout>
  )
}
