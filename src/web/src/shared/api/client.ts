const BASE = '/api/v1'
const TIMEOUT_MS = 60_000

/** Error de la API o de la conexión. `message` está listo para mostrarse; `fields` trae los errores por campo. */
export class ApiError extends Error {
  /** Código HTTP; `null` si no hubo respuesta. */
  readonly status: number | null
  readonly code: string | null
  readonly fields: Readonly<Record<string, string>>

  constructor(message: string, status: number | null, code: string | null, fields: Readonly<Record<string, string>> = {}, options?: ErrorOptions) {
    super(message, options)
    this.name = 'ApiError'
    this.status = status
    this.code = code
    this.fields = fields
  }
}

const isRecord = (value: unknown): value is Record<string, unknown> => typeof value === 'object' && value !== null

/** Convierte un `ProblemDetails` del backend. Una respuesta sin ese formato (p. ej. del proxy) da un mensaje general. */
export function toApiError(status: number, body: unknown): ApiError {
  const problem = isRecord(body) ? body : {}
  const errors = isRecord(problem.errors) ? problem.errors : {}
  const fields = Object.fromEntries(Object.entries(errors).filter((entry): entry is [string, string] => typeof entry[1] === 'string'))
  if (typeof problem.code !== 'string' || typeof problem.title !== 'string') {
    return new ApiError(status >= 500 ? 'El servidor no pudo responder. Comprueba que esté encendido e inténtalo de nuevo.' : `El servidor rechazó la solicitud (${status}).`, status, null, fields)
  }
  return new ApiError(problem.title, status, problem.code, fields)
}

let sessionLost: (() => void) | null = null
/** Avisa cuando el servidor deja de reconocer la sesión (venció, se cerró o la cuenta se desactivó). */
export function onSessionLost(listener: (() => void) | null) {
  sessionLost = listener
}

async function send(method: string, path: string, body?: unknown): Promise<unknown> {
  const headers: Record<string, string> = { Accept: 'application/json', 'X-MarketDunas': '1' }
  let payload: BodyInit | null = null
  if (body instanceof Blob) {
    headers['Content-Type'] = 'application/octet-stream'
    payload = body
  } else if (body !== undefined) {
    headers['Content-Type'] = 'application/json'
    payload = JSON.stringify(body)
  }
  let response: Response
  try {
    response = await fetch(BASE + path, { method, headers, body: payload, credentials: 'same-origin', cache: 'no-store', signal: AbortSignal.timeout(TIMEOUT_MS) })
  } catch (cause) {
    throw new ApiError('No se pudo conectar con el servidor. Comprueba que esté encendido e inténtalo de nuevo.', null, null, {}, { cause })
  }
  const text = await response.text()
  let json: unknown = null
  try {
    json = text ? JSON.parse(text) : null
  } catch (cause) {
    if (response.ok) throw new ApiError('El servidor envió una respuesta que no se pudo leer.', response.status, null, {}, { cause })
  }
  if (response.ok) return json
  const error = toApiError(response.status, json)
  if (error.code === 'not_authenticated') sessionLost?.()
  throw error
}

/** Única puerta de salida hacia el backend. Quien llama declara la forma de la respuesta según el contrato. */
export const api = {
  get: (path: string) => send('GET', path),
  post: (path: string, body?: unknown) => send('POST', path, body),
  put: (path: string, body: unknown) => send('PUT', path, body),
  delete: (path: string) => send('DELETE', path),
}

/** Página de una lista del backend. */
export interface Page<T> {
  items: readonly T[]
  page: number
  pageSize: number
  total: number
}
