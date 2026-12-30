/** Marca provisional de MarketDunas (duna estilizada). No es un logotipo aprobado. */
export function BrandMark({ size = 28 }: { size?: number }) {
  return (
    <svg width={size} height={size} viewBox="0 0 32 32" aria-hidden="true" focusable="false">
      <rect width="32" height="32" rx="10" fill="var(--color-accent)" />
      <path d="M6 20c3-5 6-5 10 0s7 5 10 0" fill="none" stroke="var(--forest-900)" strokeWidth="2.4" strokeLinecap="round" />
    </svg>
  )
}
