import { expect, test } from 'vitest'
import { barcodeKind, barcodesError, parseBarcodes } from './barcode'

const products = [{ id: 1, code: 'DEMO-1', barcodes: ['AB123'] }]

test('lee un código por línea con sus espacios y descarta líneas vacías', () => {
  expect(parseBarcodes(' 001\r\n\n4006381333931 \n  \nA  1 B\n')).toEqual([' 001', '4006381333931 ', 'A  1 B'])
})

test('rechaza repetidos, inválidos y códigos de otro producto', () => {
  expect(barcodesError('111\n222', products, null)).toBeUndefined()
  expect(barcodesError('', products, null)).toBeUndefined()
  expect(barcodesError('a1\nA1', products, null)).toContain('repetido')
  expect(barcodesError('a1\nA1 ', products, null)).toContain('repetido')
  expect(barcodesError(' 7.75E+12', products, null)).toContain('científica')
  expect(barcodesError('AB123 ', products, null)).toContain('DEMO-1')
  expect(barcodesError('7.75E+12', products, null)).toContain('científica')
  expect(barcodesError('775ñ', products, null)).toContain('solo admite')
  expect(barcodesError('1'.repeat(49), products, null)).toContain('48')
  expect(barcodesError('ab123', products, null)).toContain('DEMO-1')
  expect(barcodesError('ab123', products, 1)).toBeUndefined()
})

test('distingue códigos GS1, internos y con otro dígito de control', () => {
  for (const code of ['4006381333931', '96385074', '036000291452', '10614141000415']) expect(barcodeKind(code)).toBe('gs1')
  for (const code of ['2000000000015', '0400000000015', '20000004', 'A1234567890123', '12345']) expect(barcodeKind(code)).toBe('internal')
  expect(barcodeKind('4006381333932')).toBe('wrongCheckDigit')
  expect(barcodeKind('4006381333931 ')).toBe('gs1')
})
