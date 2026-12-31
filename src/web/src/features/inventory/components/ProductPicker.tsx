import { useMemo, useState } from 'react'
import { Button, SearchInput } from '@/design-system'
import { Plus } from '@/design-system/icons'
import { ProductImage } from '@/features/catalog/components/ProductImage'
import { matchesSearch } from '../domain/query'
import type { InventoryItem } from '../domain/model'
import styles from './ProductPicker.module.css'

const VISIBLE = 6

/** Un SKU o un código de barras completo identifica al producto, aunque otros también contengan ese texto. */
const isExact = (item: InventoryItem, text: string) => [item.code, ...item.barcodes].some((code) => code.toLowerCase() === text)

interface ProductPickerProps {
  label: string
  items: readonly InventoryItem[]
  /** Productos ya elegidos: no se vuelven a ofrecer. */
  exclude?: ReadonlySet<number>
  /** Verbo del botón de cada resultado. */
  action: string
  onPick: (item: InventoryItem) => void
}

/** Busca un producto por nombre, SKU, código de barras o marca. Enter elige el primer resultado: sirve para lectores de código. */
export function ProductPicker({ label, items, exclude, action, onPick }: ProductPickerProps) {
  const [query, setQuery] = useState('')
  const text = query.trim()
  const matches = useMemo(() => {
    if (!text) return []
    const exact = text.toLowerCase()
    return items
      .filter((item) => !exclude?.has(item.id) && matchesSearch(item, text))
      .sort((a, b) => Number(isExact(b, exact)) - Number(isExact(a, exact)) || a.name.localeCompare(b.name, 'es'))
  }, [items, exclude, text])
  const pick = (item: InventoryItem) => {
    onPick(item)
    setQuery('')
  }
  return (
    <div className={styles.picker}>
      <SearchInput
        label={label}
        placeholder="Nombre, SKU o código de barras"
        value={query}
        onChange={(event) => {
          setQuery(event.target.value)
        }}
        onKeyDown={(event) => {
          if (event.key !== 'Enter') return
          event.preventDefault()
          if (matches[0]) pick(matches[0])
        }}
      />
      <p className={styles.status} role="status">
        {text ? (matches.length === 0 ? 'Ningún producto activo coincide.' : matches.length > VISIBLE ? `${matches.length} coincidencias. Escribe más para acotar.` : null) : null}
      </p>
      {matches.length > 0 ? (
        <ul role="list" className={styles.results}>
          {matches.slice(0, VISIBLE).map((item) => (
            <li key={item.id}>
              <ProductImage product={item} />
              <span className={styles.text}>
                <span className={styles.name}>{item.name}</span>
                <span className={styles.code}>{item.code}</span>
              </span>
              <Button
                size="sm"
                icon={<Plus size={14} />}
                aria-label={`${action} ${item.name}`}
                onClick={() => {
                  pick(item)
                }}
              >
                {action}
              </Button>
            </li>
          ))}
        </ul>
      ) : null}
    </div>
  )
}
