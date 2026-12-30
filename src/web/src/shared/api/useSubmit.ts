import { useState } from 'react'
import { ApiError } from './client'

/** Envío de un formulario o una acción: impide repetirlo mientras está en curso y conserva el error para mostrarlo. */
export function useSubmit() {
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<ApiError | null>(null)
  const run = async (action: () => Promise<void>) => {
    setBusy(true)
    setError(null)
    try {
      await action()
    } catch (cause) {
      if (!(cause instanceof ApiError)) throw cause
      setError(cause)
    } finally {
      setBusy(false)
    }
  }
  return {
    busy,
    error,
    submit: (action: () => Promise<void>) => {
      if (!busy) void run(action)
    },
  }
}
