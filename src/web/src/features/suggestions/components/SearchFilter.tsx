import { useEffect, useRef, useState } from 'react'
import { SearchInput } from '@/design-system'

const DELAY_MS = 300

interface SearchFilterProps {
  label: string
  placeholder: string
  className?: string
  initial: string
  onSearch: (text: string) => void
}

/** Búsqueda en el servidor: espera una pausa al escribir para no consultar en cada tecla. */
export function SearchFilter({ initial, onSearch, ...rest }: SearchFilterProps) {
  const [text, setText] = useState(initial)
  const timer = useRef<ReturnType<typeof setTimeout>>(undefined)
  // La búsqueda usa los filtros vigentes cuando termina la pausa, no los de la última tecla.
  const search = useRef(onSearch)
  useEffect(() => {
    search.current = onSearch
  })
  useEffect(
    () => () => {
      clearTimeout(timer.current)
    },
    [],
  )
  return (
    <SearchInput
      {...rest}
      value={text}
      onChange={(event) => {
        const { value } = event.target
        setText(value)
        clearTimeout(timer.current)
        timer.current = setTimeout(() => {
          search.current(value.trim())
        }, DELAY_MS)
      }}
    />
  )
}
