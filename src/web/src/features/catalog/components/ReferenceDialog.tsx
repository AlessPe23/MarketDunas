import { useId, useState } from 'react'
import type { SubmitEvent } from 'react'
import { Button, Checkbox, Dialog, FormAlert, Input, useToast } from '@/design-system'
import type { Category, Supplier, UnitOfMeasure } from '@/features/inventory/domain/model'
import { useSubmit } from '@/shared/api/useSubmit'
import { collapseSpaces } from '@/shared/lib/text'
import { LIMITS, validateName } from '../domain/productForm'
import { useCatalog } from '../state/catalogContext'
import styles from './ProductFormDialog.module.css'

/** Registro que se edita en este diálogo; `entry` nulo para crear. */
export type ReferenceTarget = { kind: 'category'; entry: Category | null } | { kind: 'supplier'; entry: Supplier | null } | { kind: 'unit'; entry: UnitOfMeasure | null }

const NOUN = { category: 'categoría', supplier: 'proveedor', unit: 'unidad de medida' } as const
const MAX_LEAD_TIME = 365

function leadTimeError(text: string): string | undefined {
  return text === '' || (/^\d+$/.test(text) && Number(text) <= MAX_LEAD_TIME) ? undefined : `Escribe un número entero de 0 a ${MAX_LEAD_TIME}, o déjalo vacío.`
}

/** Alta y edición de categorías, proveedores y unidades de medida. */
export function ReferenceDialog({ target, onClose }: { target: ReferenceTarget; onClose: () => void }) {
  const { catalog, saveCategory, saveSupplier, saveUnit } = useCatalog()
  const { notify } = useToast()
  const formId = useId()
  const { busy, error, submit } = useSubmit()
  const { kind, entry } = target
  const supplier = kind === 'supplier' ? entry : null
  const unit = kind === 'unit' ? entry : null
  const [name, setName] = useState(entry?.name ?? '')
  const [leadTime, setLeadTime] = useState(supplier?.leadTimeDays == null ? '' : String(supplier.leadTimeDays))
  const [active, setActive] = useState(supplier?.isActive ?? true)
  const [code, setCode] = useState(unit?.code ?? '')
  const [symbol, setSymbol] = useState(unit?.symbol ?? '')
  const [fractions, setFractions] = useState(unit?.allowsFractions ?? false)
  const [submitted, setSubmitted] = useState(false)

  const named = kind === 'category' ? catalog.categories : kind === 'supplier' ? catalog.suppliers : []
  const required = (text: string, max: number) => (collapseSpaces(text) === '' ? 'Es obligatorio.' : collapseSpaces(text).length > max ? `Usa como máximo ${max} caracteres.` : undefined)
  const problems = {
    name: validateName(name, LIMITS[kind], named, entry && 'id' in entry ? entry.id : null),
    leadTimeDays: kind === 'supplier' ? leadTimeError(leadTime.trim()) : undefined,
    code: kind === 'unit' && !unit ? required(code, LIMITS.unitCode) : undefined,
    symbol: kind === 'unit' ? required(symbol, LIMITS.unitSymbol) : undefined,
  }
  const errorOf = (field: keyof typeof problems) => (submitted ? (problems[field] ?? error?.fields[field]) : undefined)
  const title = `${entry ? 'Editar' : 'Registrar'} ${NOUN[kind]}`

  const send = (event: SubmitEvent) => {
    event.preventDefault()
    setSubmitted(true)
    if (Object.values(problems).some(Boolean)) return
    const clean = collapseSpaces(name)
    submit(async () => {
      if (kind === 'category') await saveCategory(entry?.id ?? null, clean)
      else if (kind === 'supplier') await saveSupplier(entry?.id ?? null, { name: clean, leadTimeDays: leadTime.trim() === '' ? null : Number(leadTime), isActive: active })
      else await saveUnit({ code: collapseSpaces(code), name: clean, symbol: collapseSpaces(symbol), allowsFractions: fractions }, !unit)
      notify({ title: 'Cambios guardados', description: clean })
      onClose()
    })
  }

  return (
    <Dialog
      open
      onOpenChange={(open) => {
        if (!open) onClose()
      }}
      title={title}
      footer={
        <>
          <Button onClick={onClose}>Cancelar</Button>
          <Button variant="primary" type="submit" form={formId} disabled={busy}>
            {busy ? 'Guardando…' : 'Guardar'}
          </Button>
        </>
      }
    >
      <form id={formId} noValidate onSubmit={send} className={styles.stack}>
        {error ? <FormAlert>{error.message}</FormAlert> : null}
        {kind === 'unit' ? (
          <Input
            label="Código"
            autoComplete="off"
            value={code}
            disabled={unit !== null}
            hint={unit ? 'Identifica a la unidad y no se puede cambiar.' : 'Corto y sin repetir, por ejemplo «saco». No se podrá cambiar.'}
            error={errorOf('code')}
            onChange={(event) => {
              setCode(event.target.value)
            }}
          />
        ) : null}
        <Input
          label="Nombre"
          value={name}
          autoComplete="off"
          hint={`Hasta ${LIMITS[kind]} caracteres.`}
          error={errorOf('name')}
          onChange={(event) => {
            setName(event.target.value)
          }}
        />
        {kind === 'supplier' ? (
          <>
            <Input
              label="Días que demora en entregar"
              inputMode="numeric"
              autoComplete="off"
              value={leadTime}
              hint="Opcional. Déjalo vacío si no lo sabes."
              error={errorOf('leadTimeDays')}
              onChange={(event) => {
                setLeadTime(event.target.value)
              }}
            />
            <Checkbox
              label="Proveedor activo"
              showLabel
              checked={active}
              onChange={(event) => {
                setActive(event.target.checked)
              }}
            />
          </>
        ) : null}
        {kind === 'unit' ? (
          <>
            <Input
              label="Símbolo"
              autoComplete="off"
              value={symbol}
              hint="Se muestra junto a las cantidades, por ejemplo «kg»."
              error={errorOf('symbol')}
              onChange={(event) => {
                setSymbol(event.target.value)
              }}
            />
            <Checkbox
              label="Admite decimales (por ejemplo, 2.5 kg)"
              showLabel
              checked={fractions}
              onChange={(event) => {
                setFractions(event.target.checked)
              }}
            />
          </>
        ) : null}
      </form>
    </Dialog>
  )
}
