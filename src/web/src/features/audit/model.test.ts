import { expect, test } from 'vitest'
import { auditTitle, changeText, fieldLabel } from './model'

test('muestra el valor anterior y el nuevo con palabras', () => {
  expect(changeText({ field: 'brand', from: null, to: 'Demo' }, 'modificado')).toBe('Vacío → Demo')
  expect(changeText({ field: 'isActive', from: 'true', to: 'false' }, 'modificado')).toBe('Activo → Inactivo')
  expect(changeText({ field: 'salePrice', from: '2.50', to: '3.00' }, 'modificado')).toMatch(/2\.50 → .*3\.00/)
  expect(changeText({ field: 'name', from: null, to: 'Té' }, 'creado')).toBe('Té')
})

test('de una contraseña solo dice que cambió', () => {
  expect(changeText({ field: 'password', from: null, to: null }, 'modificado')).toBe('Se cambió')
})

test('nombra la operación y el campo, y tolera valores que no conoce', () => {
  expect(auditTitle({ entityType: 'usuario', action: 'creado' })).toBe('Cuenta creada')
  expect(auditTitle({ entityType: 'otro', action: 'creado' })).toBe('creado')
  expect(fieldLabel('barcodes')).toBe('Códigos de barras')
  expect(fieldLabel('otro')).toBe('otro')
})
