import type { CSSProperties, ReactNode } from 'react'
import { cx } from '@/shared/lib/cx'
import { normalizeText } from '@/shared/lib/text'
import styles from './ProductImage.module.css'

type Shape = 'bag' | 'bottle' | 'can' | 'carton' | 'jar' | 'pouch' | 'pack' | 'rolls' | 'bar' | 'tube' | 'cheese' | 'bread' | 'loose' | 'box'

/** Envases dibujados en un lienzo de 48 × 48 con tres tonos: envase, etiqueta y tapa. */
const ART: Record<Shape, ReactNode> = {
  bag: (
    <>
      <path className={styles.body} d="M13 9h22l-1.5 5 2 24a2 2 0 0 1-2 2h-19a2 2 0 0 1-2-2l2-24z" />
      <path className={styles.cap} d="M13 9h22l-1.2 4H14.2z" />
      <rect className={styles.label} x="17" y="20" width="14" height="11" rx="2" />
    </>
  ),
  bottle: (
    <>
      <path className={styles.body} d="M20.5 11h7v4c0 3 5 5 5 10v13a3 3 0 0 1-3 3h-11a3 3 0 0 1-3-3V25c0-5 5-7 5-10z" />
      <rect className={styles.cap} x="19.5" y="6" width="9" height="5" rx="1.5" />
      <rect className={styles.label} x="15.5" y="25" width="17" height="9" />
    </>
  ),
  can: (
    <>
      <rect className={styles.body} x="13" y="11" width="22" height="27" rx="3" />
      <ellipse className={styles.cap} cx="24" cy="11.5" rx="11" ry="3" />
      <rect className={styles.label} x="13" y="19" width="22" height="11" />
    </>
  ),
  carton: (
    <>
      <path className={styles.body} d="M15 16h18v23a1.5 1.5 0 0 1-1.5 1.5h-15A1.5 1.5 0 0 1 15 39z" />
      <path className={styles.cap} d="M19 8h10l4 8H15z" />
      <rect className={styles.label} x="18.5" y="21" width="11" height="12" rx="2" />
    </>
  ),
  jar: (
    <>
      <rect className={styles.body} x="13.5" y="14" width="21" height="26" rx="5" />
      <rect className={styles.cap} x="15" y="8" width="18" height="6" rx="2" />
      <rect className={styles.label} x="13.5" y="21" width="21" height="11" />
    </>
  ),
  pouch: (
    <>
      <path className={styles.body} d="M15 14h18l2 23a3 3 0 0 1-3 3H16a3 3 0 0 1-3-3z" />
      <rect className={styles.cap} x="20.5" y="7" width="7" height="7" rx="1.5" />
      <ellipse className={styles.label} cx="24" cy="26.5" rx="7" ry="6" />
    </>
  ),
  pack: (
    <>
      <rect className={styles.body} x="7" y="16" width="34" height="17" rx="2" />
      <path className={styles.cap} d="M7 16h4v17H7zM37 16h4v17h-4z" />
      <rect className={styles.label} x="16" y="20.5" width="16" height="8" rx="4" />
    </>
  ),
  rolls: (
    <>
      <rect className={styles.body} x="9" y="12" width="14" height="25" rx="4" />
      <rect className={styles.body} x="25" y="12" width="14" height="25" rx="4" />
      <ellipse className={styles.label} cx="16" cy="14.5" rx="7" ry="3.5" />
      <ellipse className={styles.label} cx="32" cy="14.5" rx="7" ry="3.5" />
      <circle className={styles.cap} cx="16" cy="14.5" r="1.8" />
      <circle className={styles.cap} cx="32" cy="14.5" r="1.8" />
    </>
  ),
  bar: (
    <>
      <rect className={styles.body} x="8" y="17" width="32" height="15" rx="4" />
      <ellipse className={styles.label} cx="24" cy="24.5" rx="9" ry="4.5" />
    </>
  ),
  tube: (
    <>
      <path className={styles.body} d="M8 15h3l24 4v11l-24 4H8z" />
      <rect className={styles.cap} x="35" y="20.5" width="6" height="8" rx="1.5" />
      <path className={styles.label} d="M14 20l14 2v5l-14 2z" />
    </>
  ),
  cheese: (
    <>
      <path className={styles.body} d="M7 25l27-11c4 1 7 5 7 11z" />
      <path className={styles.label} d="M7 25h34v11H7z" />
      <g className={styles.cap}>
        <circle cx="16" cy="30.5" r="2.4" />
        <circle cx="27" cy="31.5" r="1.8" />
        <circle cx="34" cy="29" r="1.6" />
      </g>
    </>
  ),
  bread: (
    <>
      <path className={styles.body} d="M9 20c0-5 4-8 15-8s15 3 15 8c0 2-1 3-2 4v11a2 2 0 0 1-2 2H13a2 2 0 0 1-2-2V24c-1-1-2-2-2-4z" />
      <rect className={styles.label} x="16" y="22" width="16" height="9" rx="2" />
    </>
  ),
  loose: (
    <>
      <g className={styles.body}>
        <circle cx="17" cy="21" r="6" />
        <circle cx="29" cy="19" r="6.5" />
        <circle cx="24" cy="25" r="6" />
      </g>
      <path className={styles.cap} d="M7 26h34l-3 11a2 2 0 0 1-2 1.5H12A2 2 0 0 1 10 37z" />
    </>
  ),
  box: (
    <>
      <rect className={styles.body} x="11" y="13" width="26" height="25" rx="3" />
      <rect className={styles.cap} x="21" y="13" width="6" height="9" />
    </>
  ),
}

/** El envase se deduce de la presentación y el nombre. La primera coincidencia gana; sin ninguna se dibuja una caja. */
const SHAPES: readonly (readonly [RegExp, Shape])[] = [
  [/\bpapel\b.*\b(higienico|toalla)\b|\brollos?\b/, 'rolls'],
  [/\bpan\b|\bpanes\b|\bpaneton\b/, 'bread'],
  [/\bqueso\b|\bmolde\b/, 'cheese'],
  [/\blatas?\b|\bcerveza\b|\batun\b/, 'can'],
  [/\bfrascos?\b|\bvasos?\b|\bpotes?\b|\bmermelada\b/, 'jar'],
  [/\bdoypack\b|\bsachets?\b/, 'pouch'],
  [/\btubos?\b|\bcrema dental\b|\bpasta dental\b/, 'tube'],
  [/\bgalletas?\b|\bpaquetes?\b|\bpaq\b|\bpack\b/, 'pack'],
  [/\bjabon\b|\bbarras?\b|\bchocolate\b/, 'bar'],
  [/\bcajas?\b|\btetrapack\b/, 'carton'],
  [/\bbotellas?\b|\d ?(ml|l|lt|ltr|lts)\b/, 'bottle'],
  [/x ?kg$|\bgranel\b/, 'loose'],
  [/\bbolsas?\b|\d ?(g|gr|grs|kg|k)\b/, 'bag'],
]
/** Tonos de la paleta de la marca; cada categoría conserva siempre el mismo. */
const TINTS = ['#2f8f6b', '#c98b4a', '#4f7fb0', '#c8574a', '#d8a92b', '#8a6a9c', '#5f8f3a', '#d0744a'] as const

interface PicturedProduct {
  name: string
  presentation: string | null
  category: { id: number } | null
}

function shapeOf({ name, presentation }: PicturedProduct): Shape {
  const text = normalizeText(`${presentation ?? ''} ${name}`)
  return SHAPES.find(([pattern]) => pattern.test(text))?.[1] ?? 'box'
}

/**
 * Ilustración propia del tipo de envase. No reproduce logotipos ni fotografías de las marcas. Es decorativa: el nombre
 * del producto siempre la acompaña.
 */
export function ProductImage({ product, size = 'sm' }: { product: PicturedProduct; size?: 'sm' | 'lg' }) {
  const style: CSSProperties & Record<'--tint', string> = { '--tint': TINTS[(product.category?.id ?? 0) % TINTS.length] ?? TINTS[0] }
  return (
    <span className={cx(styles.image, styles[size])} style={style} aria-hidden="true">
      <svg viewBox="0 0 48 48" focusable="false">
        {ART[shapeOf(product)]}
      </svg>
    </span>
  )
}
