import { useId, useRef, useState } from 'react'
import type { SubmitEvent } from 'react'
import { Button, Dialog, FormAlert, Input, Select, Textarea, useToast } from '@/design-system'
import type { Product } from '@/features/inventory/domain/model'
import { useSubmit } from '@/shared/api/useSubmit'
import { barcodeKind, parseBarcodes } from '../domain/barcode'
import { LIMITS, toDraft, toFormValues, validateProduct } from '../domain/productForm'
import type { ProductFormValues } from '../domain/productForm'
import { useCatalog } from '../state/catalogContext'
import styles from './ProductFormDialog.module.css'

interface ProductFormDialogProps {
  /** Producto a editar; `null` para registrar uno nuevo. */
  product: Product | null
  onClose: () => void
}

/** Formulario de registro y edición. Valida al enviar y, desde entonces, mientras se corrige. */
export function ProductFormDialog({ product, onClose }: ProductFormDialogProps) {
  const { catalog, saveProduct, reload } = useCatalog()
  const { busy, error, submit: send } = useSubmit()
  const { notify } = useToast()
  const formId = useId()
  const formRef = useRef<HTMLFormElement>(null)
  const [values, setValues] = useState<ProductFormValues>(() => toFormValues(product))
  const [submitted, setSubmitted] = useState(false)
  const errors = submitted ? validateProduct(values, catalog.products, product?.id ?? null) : {}
  const doubtful = parseBarcodes(values.barcodes).filter((code) => barcodeKind(code) === 'wrongCheckDigit')
  const errorCount = Object.keys(errors).length

  const bind = (field: keyof ProductFormValues) => ({
    name: field,
    value: values[field],
    error: errors[field] ?? error?.fields[field],
    onChange: (event: { target: { value: string } }) => {
      const { value } = event.target
      setValues((current) => ({ ...current, [field]: value }))
    },
  })

  const submit = (event: SubmitEvent) => {
    event.preventDefault()
    setSubmitted(true)
    const found = validateProduct(values, catalog.products, product?.id ?? null)
    const first = Object.keys(values).find((field) => field in found)
    if (first) {
      formRef.current?.querySelector<HTMLElement>(`[name="${first}"]`)?.focus()
      return
    }
    const draft = toDraft(values)
    send(async () => {
      await saveProduct(product, draft)
      notify({ title: product ? 'Cambios guardados' : 'Producto registrado', description: draft.name })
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
      title={product ? 'Editar producto' : 'Registrar producto'}
      description="Los campos con asterisco son obligatorios."
      footer={
        <>
          <Button onClick={onClose}>Cancelar</Button>
          <Button variant="primary" type="submit" form={formId} disabled={busy}>
            {busy ? 'Guardando…' : product ? 'Guardar cambios' : 'Registrar producto'}
          </Button>
        </>
      }
    >
      <form ref={formRef} id={formId} noValidate onSubmit={submit} className={styles.form}>
        {errorCount > 0 ? (
          <FormAlert>{errorCount === 1 ? 'Revisa el campo marcado para continuar.' : `Revisa los ${errorCount} campos marcados para continuar.`}</FormAlert>
        ) : error ? (
          <FormAlert>
            {error.message}{' '}
            {error.code === 'product_changed' ? (
              <Button
                size="sm"
                onClick={() => {
                  reload()
                  onClose()
                }}
              >
                Cargar los datos actuales
              </Button>
            ) : null}
          </FormAlert>
        ) : null}
        <fieldset className={styles.section}>
          <legend>Identificación</legend>
          <Input label="Código interno (SKU) *" placeholder="Ejemplo: ABA-017" autoComplete="off" hint={`Hasta ${LIMITS.code} caracteres, sin repetir.`} {...bind('code')} />
          <Input label="Marca" autoComplete="off" {...bind('brand')} />
          <Textarea
            label="Códigos de barras"
            rows={2}
            className={styles.full}
            hint={
              doubtful.length > 0
                ? `Comprueba con el envase: el último dígito de ${doubtful.join(', ')} no coincide con el estándar. Puedes guardarlo si es un código interno.`
                : 'Opcional. Uno por línea; puedes usar el lector.'
            }
            {...bind('barcodes')}
          />
          <Input label="Nombre *" placeholder="Ejemplo: Leche entera lata 390 g" autoComplete="off" className={styles.full} {...bind('name')} />
          <Input label="Presentación" placeholder="Ejemplo: Lata 390 g" autoComplete="off" className={styles.full} {...bind('presentation')} />
        </fieldset>
        <fieldset className={styles.section}>
          <legend>Clasificación</legend>
          <Select label="Categoría" {...bind('categoryId')}>
            <option value="">Sin categoría</option>
            {catalog.categories.map((category) => (
              <option key={category.id} value={category.id}>
                {category.name}
              </option>
            ))}
          </Select>
          <Select label="Unidad de medida *" {...bind('unitCode')}>
            <option value="">Elegir unidad</option>
            {catalog.units.map((unit) => (
              <option key={unit.code} value={unit.code}>
                {unit.name}
              </option>
            ))}
          </Select>
          <Select label="Proveedor" className={styles.full} {...bind('supplierId')}>
            <option value="">Sin proveedor</option>
            {catalog.suppliers.filter((supplier) => supplier.isActive || String(supplier.id) === values.supplierId).map((supplier) => (
              <option key={supplier.id} value={supplier.id}>
                {supplier.name}
              </option>
            ))}
          </Select>
        </fieldset>
        <fieldset className={styles.section}>
          <legend>Precios en soles</legend>
          <Input label="Precio de compra (S/)" inputMode="decimal" placeholder="0.00" autoComplete="off" {...bind('purchasePrice')} />
          <Input label="Precio de venta (S/)" inputMode="decimal" placeholder="0.00" autoComplete="off" {...bind('salePrice')} />
        </fieldset>
      </form>
    </Dialog>
  )
}
