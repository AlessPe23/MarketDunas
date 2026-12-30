import { expect, test } from 'vitest'
import { passwordError } from './session'

test('exige longitud y que no contenga el usuario', () => {
  expect(passwordError('corta', 'ana')).toContain('10')
  expect(passwordError('x'.repeat(129), 'ana')).toContain('128')
  expect(passwordError('mi-ANA-segura', ' ana ')).toContain('usuario')
  expect(passwordError('frase larga y propia', 'ana')).toBeUndefined()
})
