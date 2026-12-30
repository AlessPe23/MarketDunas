import { useCallback, useEffect, useState } from 'react'
import { api } from './client'

export interface Query<T> {
  /** Últimos datos de esta ruta; se conservan mientras se vuelve a consultar. */
  data: T | null
  error: Error | null
  loading: boolean
  reload: () => void
  /** Aplica en pantalla lo que el servidor acaba de confirmar, sin repetir la consulta. */
  update: (change: (data: T) => T) => void
}

interface Settled<T> {
  path: string
  attempt: number
  data: T | null
  error: Error | null
}

/** Consulta de lectura. `read` interpreta la respuesta y debe ser una función estable (definida fuera del componente). */
export function useQuery<T>(path: string, read: (json: unknown) => T): Query<T> {
  const [attempt, setAttempt] = useState(0)
  const [settled, setSettled] = useState<Settled<T> | null>(null)

  useEffect(() => {
    let cancelled = false
    api
      .get(path)
      .then(read)
      .then(
        (data) => {
          if (!cancelled) setSettled({ path, attempt, data, error: null })
        },
        (reason: unknown) => {
          if (!cancelled) setSettled({ path, attempt, data: null, error: reason instanceof Error ? reason : new Error(String(reason)) })
        },
      )
    return () => {
      cancelled = true
    }
  }, [path, read, attempt])

  const reload = useCallback(() => {
    setAttempt((current) => current + 1)
  }, [])
  const update = useCallback((change: (data: T) => T) => {
    setSettled((current) => (current?.data == null ? current : { ...current, data: change(current.data) }))
  }, [])
  const current = settled?.path === path ? settled : null
  return { data: current?.data ?? null, error: current?.error ?? null, loading: current?.attempt !== attempt, reload, update }
}
