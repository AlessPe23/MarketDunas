import { afterEach, expect, test, vi } from 'vitest'
import { ApiError, api, onSessionLost, toApiError } from './client'

const respond = (status: number, body: string) => vi.stubGlobal('fetch', vi.fn(() => Promise.resolve(new Response(body, { status }))))

afterEach(() => {
  vi.unstubAllGlobals()
  onSessionLost(null)
})

test('usa el título, el código y los campos del problema', () => {
  const error = toApiError(400, { title: 'Hay datos que corregir.', code: 'invalid_product', errors: { name: 'Es obligatorio.', other: 3 } })
  expect(error).toMatchObject({ message: 'Hay datos que corregir.', status: 400, code: 'invalid_product', fields: { name: 'Es obligatorio.' } })
})

test('una respuesta que no viene de la API da un mensaje general', async () => {
  respond(502, '<html></html>')
  await expect(api.get('/x')).rejects.toMatchObject({ status: 502, code: null, message: expect.stringContaining('no pudo responder') as string })
})

test('sin conexión no hay código de estado', async () => {
  vi.stubGlobal('fetch', vi.fn(() => Promise.reject(new TypeError('failed'))))
  const error = await api.get('/x').catch((reason: unknown) => reason)
  expect(error).toBeInstanceOf(ApiError)
  expect(error).toMatchObject({ status: null })
})

test('solo la sesión perdida avisa, no una contraseña incorrecta', async () => {
  const lost = vi.fn()
  onSessionLost(lost)
  respond(401, JSON.stringify({ title: 'No coincide.', code: 'wrong_credentials' }))
  await expect(api.post('/auth/login', {})).rejects.toThrow('No coincide.')
  expect(lost).not.toHaveBeenCalled()
  respond(401, JSON.stringify({ title: 'Inicia sesión.', code: 'not_authenticated' }))
  await expect(api.get('/products')).rejects.toThrow()
  expect(lost).toHaveBeenCalledOnce()
})

test('envía la cabecera de la aplicación y el cuerpo en JSON', async () => {
  respond(200, '{"ok":true}')
  await expect(api.post('/x', { a: '1.50' })).resolves.toEqual({ ok: true })
  const init = vi.mocked(fetch).mock.calls[0]![1]!
  expect(init).toMatchObject({ method: 'POST', body: '{"a":"1.50"}', headers: { 'X-MarketDunas': '1' } })
})
