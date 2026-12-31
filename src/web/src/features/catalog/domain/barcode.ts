/** Mismas reglas que el servidor. El código de barras es independiente del código interno (SKU). */
export const BARCODE_LIMITS = { length: 48, perProduct: 20 } as const

/** Un código por línea, tal como está escrito, con sus espacios. Así también sirve un lector, que termina cada lectura con Enter. */
export const parseBarcodes = (text: string): string[] => text.split(/\r?\n/).filter((line) => line.trim() !== '')

/** SQL Server no distingue mayúsculas ni espacios finales al comparar: «A» y «a » serían el mismo código. */
const comparable = (code: string) => code.trimEnd().toLowerCase()

function barcodeProblem(code: string): string | undefined {
  if (code.length > BARCODE_LIMITS.length) return `supera ${BARCODE_LIMITS.length} caracteres.`
  if (!/^[\x20-\x7E]+$/.test(code)) return 'solo admite letras sin tilde, números y signos.'
  return /^\d(\.\d+)?E\+\d+$/i.test(code.trim()) ? 'está en notación científica: la hoja de cálculo perdió sus dígitos.' : undefined
}

interface Owner {
  id: number
  code: string
  barcodes: readonly string[]
}

export function barcodesError(text: string, products: readonly Owner[], editingId: number | null): string | undefined {
  const codes = parseBarcodes(text)
  if (codes.length > BARCODE_LIMITS.perProduct) return `Usa como máximo ${BARCODE_LIMITS.perProduct} códigos.`
  const seen = new Set<string>()
  for (const code of codes) {
    const problem = barcodeProblem(code)
    if (problem) return `«${code}» ${problem}`
    if (seen.has(comparable(code))) return `«${code}» está repetido.`
    seen.add(comparable(code))
  }
  if (codes.length === 0) return undefined
  for (const product of products) {
    const taken = product.id === editingId ? undefined : product.barcodes.find((code) => seen.has(comparable(code)))
    if (taken) return `«${taken}» ya pertenece al producto ${product.code}.`
  }
  return undefined
}

/** Clase de un código, con las mismas reglas que `Barcode.Classify` en el servidor. Se calcula; nunca cambia el código. */
export const BARCODE_KIND = { gs1: 'GS1', internal: 'Interno', wrongCheckDigit: 'Dígito no GS1' } as const
export type BarcodeKind = keyof typeof BARCODE_KIND

/** Prefijos que GS1 reserva para uso interno de cada negocio: 02, 04 y 20 a 29; en 8 dígitos, los que empiezan con 0 o 2. */
const isRestricted = (code: string) => (code.length === 8 ? /^[02]/ : /^\d(2|0[24])/).test(code.length === 8 ? code : code.padStart(14, '0'))

export function barcodeKind(original: string): BarcodeKind {
  const code = original.trim()
  if (!/^(\d{8}|\d{12,14})$/.test(code)) return 'internal'
  const digits = Array.from(code, Number).reverse()
  const sum = digits.slice(1).reduce((total, digit, index) => total + digit * (index % 2 === 0 ? 3 : 1), 0)
  if ((10 - (sum % 10)) % 10 !== digits[0]) return 'wrongCheckDigit'
  return isRestricted(code) ? 'internal' : 'gs1'
}
