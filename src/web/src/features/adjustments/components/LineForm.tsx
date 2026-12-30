import { useRef, useState } from 'react'
import type { SubmitEvent } from 'react'
import { Button, FormAlert, Input, Select } from '@/design-system'
import { useCatalog } from '@/features/catalog/state/catalogContext'
import { ProductPicker } from '@/features/inventory/components/ProductPicker'
import { MOVEMENT_KIND_LABEL, movementKind, readMovements } from '@/features/inventory/data/movements'
import type { StockMovement } from '@/features/inventory/data/movements'
import type { InventoryItem } from '@/features/inventory/domain/model'
import { quantityError, signedWithSymbol, withUnit } from '@/features/inventory/domain/quantity'
import { QueryView } from '@/shared/api/QueryView'
import { api } from '@/shared/api/client'
import { useQuery } from '@/shared/api/useQuery'
import { useSubmit } from '@/shared/api/useSubmit'
import { formatDateTime } from '@/shared/lib/dates'
import { fromLimaInput, isCorrectable, isCount, quantityField, readAdjustment, resultError, resultOf } from '../domain/model'
import type { AdjustmentDetail, Reason } from '../domain/model'
import styles from '../Adjustments.module.css'

interface LineFormProps {
  adjustment: AdjustmentDetail
  onSaved: (saved: AdjustmentDetail) => void
}

/** Anota un producto a la vez. Cada uno queda guardado en el servidor: el conteo no se pierde si se cierra la página. */
export function LineForm({ adjustment, onSaved }: LineFormProps) {
  const { items, activeItems } = useCatalog()
  const { request, lines } = adjustment
  const { reason } = request
  const ref = useRef<HTMLDivElement>(null)
  const [product, setProduct] = useState<InventoryItem | null>(null)
  const [observed, setObserved] = useState('')
  const chosen = new Set(lines.map((line) => line.productId))
  return (
    <div ref={ref} className={styles.lineForm}>
      <Input
        type="datetime-local"
        label={isCount(reason) ? 'Hora del conteo' : 'Hora en que se halló'}
        hint="Déjala vacía si lo anotas en este momento."
        className={styles.observed}
        value={observed}
        onChange={(event) => {
          setObserved(event.target.value)
        }}
      />
      {product ? (
        <QuantityForm
          key={product.id}
          product={product}
          reason={reason}
          requestId={request.id}
          observed={observed}
          onCancel={() => {
            setProduct(null)
          }}
          onSaved={(saved) => {
            onSaved(saved)
            setProduct(null)
            // Listo para el siguiente producto sin usar el ratón.
            requestAnimationFrame(() => ref.current?.querySelector<HTMLElement>('[type="search"]')?.focus())
          }}
        />
      ) : (
        <ProductPicker label="Agregar producto" action="Anotar" items={reason === 'carga_inicial' ? activeItems : items} exclude={chosen} onPick={setProduct} />
      )}
    </div>
  )
}

interface QuantityFormProps {
  product: InventoryItem
  reason: Reason
  requestId: number
  observed: string
  onCancel: () => void
  onSaved: (saved: AdjustmentDetail) => void
}

function QuantityForm(props: QuantityFormProps) {
  const { product, reason, onCancel } = props
  const blocked =
    reason === 'carga_inicial'
      ? product.stock === null ? null : 'Ya tiene su carga inicial. Usa una solicitud por diferencia de conteo.'
      : product.stock === null ? 'Está «Sin dato»: primero necesita su carga inicial.' : null
  return (
    <div className={styles.product}>
      <p className={styles.productName}>
        <strong>{product.name}</strong>
        <span>
          {product.code} · Saldo registrado: {product.stock === null ? 'Sin dato' : withUnit(product.stock, product.unit)}
        </span>
      </p>
      {blocked ? (
        <>
          <FormAlert>{blocked}</FormAlert>
          <div className={styles.actions}>
            <Button onClick={onCancel}>Elegir otro producto</Button>
          </div>
        </>
      ) : reason === 'error_registro' ? (
        <CorrectionFields {...props} />
      ) : (
        <QuantityFields {...props} original={null} />
      )}
    </div>
  )
}

/** Para corregir hay que señalar el movimiento equivocado: la solicitud queda enlazada a él. */
function CorrectionFields(props: QuantityFormProps) {
  const { product } = props
  const query = useQuery(`/stock-movements?productId=${product.id}&pageSize=200`, readMovements)
  const [movementId, setMovementId] = useState('')
  return (
    <QueryView query={query} label="Cargando movimientos" rows={1}>
      {({ items }) => {
        const options = items.filter(isCorrectable)
        if (options.length === 0) {
          return (
            <>
              <FormAlert>Este producto no tiene movimientos por corregir. Si el saldo no coincide, registra un conteo.</FormAlert>
              <div className={styles.actions}>
                <Button onClick={props.onCancel}>Elegir otro producto</Button>
              </div>
            </>
          )
        }
        return (
          <>
            <Select
              label="Movimiento equivocado"
              value={movementId}
              onChange={(event) => {
                setMovementId(event.target.value)
              }}
            >
              <option value="">Elige uno</option>
              {options.map((movement) => (
                <option key={movement.id} value={movement.id}>
                  {MOVEMENT_KIND_LABEL[movementKind(movement)] ?? movement.type}: {signedWithSymbol(movement.quantity, movement.unitSymbol)}, {formatDateTime(movement.occurredAt)}
                </option>
              ))}
            </Select>
            <QuantityFields {...props} original={options.find((movement) => String(movement.id) === movementId) ?? null} />
          </>
        )
      }}
    </QueryView>
  )
}

function QuantityFields({ product, reason, requestId, observed, original, onCancel, onSaved }: QuantityFormProps & { original: StockMovement | null }) {
  const { busy, error, submit } = useSubmit()
  const [quantity, setQuantity] = useState('')
  const [submitted, setSubmitted] = useState(false)
  const field = quantityField(reason)
  const invalid = quantityError(quantity, product.unit, { allowZero: field.name !== 'lostQuantity' })
  const result = invalid ? null : resultOf(reason, product.stock, quantity, original?.quantity)
  const problem = invalid ?? (result ? resultError(reason, product.unit, result) : undefined)
  const missing = reason === 'error_registro' && !original

  const send = (event: SubmitEvent) => {
    event.preventDefault()
    setSubmitted(true)
    if (problem || missing) return
    submit(async () => {
      onSaved(
        readAdjustment(
          await api.put(`/stock-adjustments/${requestId}/lines/${product.id}`, {
            [field.name]: quantity.trim(),
            correctedMovementId: original?.id ?? null,
            observedAt: fromLimaInput(observed),
          }),
        ),
      )
    })
  }

  return (
    <form noValidate onSubmit={send} className={styles.quantity}>
      {error ? <FormAlert>{error.fields.observedAt ? `Hora: ${error.fields.observedAt}` : error.message}</FormAlert> : submitted && missing ? <FormAlert>Elige el movimiento equivocado.</FormAlert> : null}
      <Input
        autoFocus
        label={`${field.label} (${product.unit.symbol})`}
        hint={original ? `Se registró ${signedWithSymbol(original.quantity, original.unitSymbol)}. Escribe la cantidad sin signo; cero la anula.` : undefined}
        inputMode="decimal"
        autoComplete="off"
        value={quantity}
        error={submitted ? (problem ?? error?.fields[field.name]) : undefined}
        onChange={(event) => {
          setQuantity(event.target.value)
        }}
      />
      <p className={styles.result} role="status">
        {result && !problem ? (
          <>
            Quedaría en <strong className="num">{withUnit(result.balance, product.unit)}</strong> ({result.difference === '0' ? 'sin diferencia' : signedWithSymbol(result.difference, product.unit.symbol)})
          </>
        ) : null}
      </p>
      <div className={styles.actions}>
        <Button onClick={onCancel}>Cancelar</Button>
        <Button type="submit" variant="primary" disabled={busy}>
          {busy ? 'Guardando…' : 'Anotar'}
        </Button>
      </div>
    </form>
  )
}
