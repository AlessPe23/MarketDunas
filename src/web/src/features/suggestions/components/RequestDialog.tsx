import { useMemo, useState } from 'react'
import { Button, Dialog, FormAlert, IconButton, useToast } from '@/design-system'
import { Trash2 } from '@/design-system/icons'
import { useCatalog } from '@/features/catalog/state/catalogContext'
import { ProductPicker } from '@/features/inventory/components/ProductPicker'
import type { InventoryItem } from '@/features/inventory/domain/model'
import { classifyStock } from '@/features/inventory/domain/stock'
import { useSubmit } from '@/shared/api/useSubmit'
import { pluralize } from '@/shared/lib/plural'
import { useSuggestions } from '../state/suggestionsContext'
import styles from './RequestDialog.module.css'

const MAX_PRODUCTS = 200

/** Elige los productos por evaluar. El servidor guarda la solicitud con la existencia y el pronóstico vigentes. */
export function RequestDialog({ initial, onSaved, onClose }: { initial: InventoryItem | null; onSaved: () => void; onClose: () => void }) {
  const { activeItems } = useCatalog()
  const { request } = useSuggestions()
  const { notify } = useToast()
  const { busy, error, submit } = useSubmit()
  const [clientRequestId] = useState(() => crypto.randomUUID())
  const [chosen, setChosen] = useState<readonly InventoryItem[]>(initial ? [initial] : [])
  const ids = useMemo(() => new Set(chosen.map((item) => item.id)), [chosen])
  const out = activeItems.filter((item) => classifyStock(item) === 'out' && !ids.has(item.id))

  const send = () => {
    submit(async () => {
      await request(clientRequestId, [...ids])
      notify({ title: 'Solicitud registrada', description: `${pluralize(ids.size, 'producto', 'productos')} por evaluar.` })
      onSaved()
      onClose()
    })
  }
  return (
    <Dialog
      open
      wide
      onOpenChange={(open) => {
        if (!open) onClose()
      }}
      title="Solicitar sugerencias"
      description="Elige los productos que piensas comprar para evaluarlos."
      footer={
        <>
          <Button onClick={onClose}>Cancelar</Button>
          <Button variant="primary" disabled={busy || chosen.length === 0} onClick={send}>
            {busy ? 'Guardando…' : 'Solicitar'}
          </Button>
        </>
      }
    >
      <div className={styles.stack}>
        {error ? <FormAlert>{error.message}</FormAlert> : null}
        <ProductPicker
          label="Agregar producto"
          action="Agregar"
          items={activeItems}
          exclude={ids}
          onPick={(item) => {
            setChosen((current) => (current.length < MAX_PRODUCTS ? [...current, item] : current))
          }}
        />
        {out.length > 0 ? (
          <Button
            onClick={() => {
              setChosen((current) => [...current, ...out].slice(0, MAX_PRODUCTS))
            }}
          >
            Agregar los agotados ({out.length})
          </Button>
        ) : null}
        <p role="status" className={styles.status}>
          {chosen.length === 0 ? 'Aún no elegiste productos.' : pluralize(chosen.length, 'producto elegido', 'productos elegidos')}
        </p>
        {chosen.length > 0 ? (
          <ul role="list" className={styles.chosen}>
            {chosen.map((item) => (
              <li key={item.id}>
                <span>{item.name}</span>
                <IconButton
                  label={`Quitar ${item.name}`}
                  icon={<Trash2 size={16} />}
                  onClick={() => {
                    setChosen((current) => current.filter((entry) => entry.id !== item.id))
                  }}
                />
              </li>
            ))}
          </ul>
        ) : null}
      </div>
    </Dialog>
  )
}
