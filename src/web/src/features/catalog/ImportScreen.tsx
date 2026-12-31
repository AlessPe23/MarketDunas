import { useRef, useState } from 'react'
import { Link } from 'react-router'
import { Button, Card, DataTable, EmptyState, FormAlert, PageHeader, StatCard, useToast } from '@/design-system'
import { AlertTriangle, CheckCircle2, FileSpreadsheet, MinusCircle, Package } from '@/design-system/icons'
import { useSession } from '@/features/session/session'
import { api } from '@/shared/api/client'
import { useSubmit } from '@/shared/api/useSubmit'
import { formatMoney } from '@/shared/lib/decimal'
import { pluralize } from '@/shared/lib/plural'
import { useCatalog } from './state/catalogContext'
import styles from './ImportScreen.module.css'

interface ImportIssue {
  row: number
  code: string | null
  name: string | null
  message: string
}

interface ImportReport {
  fileHash: string
  rows: number
  toCreate: number
  alreadyRegistered: number
  /** `null` mientras solo se revisó el archivo. */
  imported: number | null
  newCategories: readonly string[]
  mergedCategories: readonly { from: string; to: string }[]
  units: Readonly<Record<string, number>>
  /** Códigos de barras del archivo, los que reciben los productos nuevos y los que completan productos ya registrados. */
  barcodes: { inFile: number; forNew: number; forRegistered: number; gs1: number; internal: number; wrongCheckDigit: number }
  rejected: readonly ImportIssue[]
  warnings: readonly ImportIssue[]
  sample: readonly { code: string; barcode: string | null; name: string; category: string | null; unitCode: string; salePrice: string | null }[]
}

const NUMBER = new Intl.NumberFormat('es-PE')
const VISIBLE_ISSUES = 50

function Issues({ title, description, issues }: { title: string; description: string; issues: readonly ImportIssue[] }) {
  if (issues.length === 0) return null
  return (
    <Card flush title={title} description={issues.length > VISIBLE_ISSUES ? `${description} Se muestran las primeras ${VISIBLE_ISSUES} de ${NUMBER.format(issues.length)}.` : description}>
      <DataTable caption={title} minWidth="40rem">
        <thead>
          <tr>
            <th scope="col">Fila</th>
            <th scope="col">SKU</th>
            <th scope="col">Producto</th>
            <th scope="col">Detalle</th>
          </tr>
        </thead>
        <tbody>
          {issues.slice(0, VISIBLE_ISSUES).map((issue, index) => (
            <tr key={index}>
              <td className="num">{issue.row}</td>
              <td className="num">{issue.code ?? '—'}</td>
              <td>{issue.name ?? '—'}</td>
              <td>{issue.message}</td>
            </tr>
          ))}
        </tbody>
      </DataTable>
    </Card>
  )
}

function barcodeText({ barcodes }: ImportReport): string {
  if (barcodes.inFile === 0) return 'El archivo no trae códigos de barras'
  const assigned = barcodes.forNew + barcodes.forRegistered
  if (assigned === 0) return 'No hay códigos nuevos'
  const parts = [`${NUMBER.format(barcodes.forNew)} para productos nuevos`, `${NUMBER.format(barcodes.forRegistered)} para productos ya registrados que no tenían`]
  parts.push(`${NUMBER.format(barcodes.gs1)} GS1`, `${NUMBER.format(barcodes.internal)} internos`)
  if (barcodes.wrongCheckDigit > 0) parts.push(`${NUMBER.format(barcodes.wrongCheckDigit)} con un dígito de control que no es GS1`)
  return parts.join(' · ')
}

/** Lo que guardará la confirmación; `null` si el archivo no aporta nada. */
function pendingWork({ toCreate, barcodes }: ImportReport): string | null {
  if (toCreate > 0) return `Registrar ${pluralize(toCreate, 'producto', 'productos')}`
  return barcodes.forRegistered > 0 ? `Completar ${pluralize(barcodes.forRegistered, 'código de barras', 'códigos de barras')}` : null
}

function Report({ report }: { report: ImportReport }) {
  return (
    <>
      <div className={styles.stats}>
        <StatCard tone="brand" label={report.imported === null ? 'Productos nuevos' : 'Productos registrados'} value={NUMBER.format(report.imported ?? report.toCreate)} detail={`De ${pluralize(report.rows, 'fila leída', 'filas leídas')}`} icon={<Package size={18} />} />
        <StatCard label="Ya registrados" value={NUMBER.format(report.alreadyRegistered)} detail={report.barcodes.forRegistered > 0 ? `${pluralize(report.barcodes.forRegistered, 'recibe', 'reciben')} su código de barras` : 'Se conservan sin cambios'} icon={<CheckCircle2 size={18} />} />
        <StatCard label="Rechazados" value={NUMBER.format(report.rejected.length)} detail="No se registran" icon={<MinusCircle size={18} />} />
        <StatCard tone={report.warnings.length > 0 ? 'warning' : 'default'} label="Avisos" value={NUMBER.format(report.warnings.length)} detail="Se registran, pero conviene revisarlos" icon={<AlertTriangle size={18} />} />
      </div>
      <Card title="Clasificación">
        <dl className={styles.facts}>
          <div>
            <dt>Unidades de medida</dt>
            <dd>
              {Object.entries(report.units)
                .map(([unit, count]) => `${unit}: ${NUMBER.format(count)}`)
                .join(' · ') || 'Sin productos nuevos'}
            </dd>
          </div>
          <div>
            <dt>Códigos de barras</dt>
            <dd>{barcodeText(report)}</dd>
          </div>
          <div>
            <dt>Categorías nuevas ({report.newCategories.length})</dt>
            <dd>{report.newCategories.join(', ') || 'Ninguna'}</dd>
          </div>
          {report.mergedCategories.length > 0 ? (
            <div>
              <dt>Categorías unidas por ser la misma palabra</dt>
              <dd>{report.mergedCategories.map((entry) => `«${entry.from}» en «${entry.to}»`).join(', ')}</dd>
            </div>
          ) : null}
        </dl>
      </Card>
      <Issues title="Filas rechazadas" description="Corrige el archivo y vuelve a revisarlo para incluirlas." issues={report.rejected} />
      <Issues title="Avisos" description="Estos productos sí se registran." issues={report.warnings} />
      {report.sample.length > 0 ? (
        <Card flush title="Muestra" description="Así quedan los primeros productos nuevos">
          <DataTable caption="Muestra de productos" minWidth="40rem">
            <thead>
              <tr>
                <th scope="col">SKU</th>
                <th scope="col">Código de barras</th>
                <th scope="col">Producto</th>
                <th scope="col">Categoría</th>
                <th scope="col">Unidad</th>
                <th scope="col" className="end">
                  Venta
                </th>
              </tr>
            </thead>
            <tbody>
              {report.sample.map((product) => (
                <tr key={product.code}>
                  <td className="num">{product.code}</td>
                  <td className="num">{product.barcode ?? '—'}</td>
                  <td>{product.name}</td>
                  <td>{product.category ?? 'Sin categoría'}</td>
                  <td>{product.unitCode}</td>
                  <td className="end num">{product.salePrice === null ? 'Sin precio' : formatMoney(product.salePrice)}</td>
                </tr>
              ))}
            </tbody>
          </DataTable>
        </Card>
      ) : null}
    </>
  )
}

/** Importación en dos pasos: el archivo se revisa sin guardar nada y solo se registra al confirmarlo. */
export function ImportScreen() {
  const { can } = useSession()
  const { reload } = useCatalog()
  const { notify } = useToast()
  const { busy, error, submit } = useSubmit()
  const inputRef = useRef<HTMLInputElement>(null)
  const [file, setFile] = useState<File | null>(null)
  const [report, setReport] = useState<ImportReport | null>(null)
  const header = (
    <PageHeader
      title="Importar desde Excel"
      description="Registra productos nuevos desde el reporte de stock de tu sistema de ventas."
      actions={
        <Link to="/catalogo" className={styles.back}>
          Volver al catálogo
        </Link>
      }
    />
  )
  if (!can('catalog.import')) {
    return (
      <>
        {header}
        <Card>
          <EmptyState title="Tu cuenta no puede importar" description="Pide a quien administra el sistema que te asigne este permiso." />
        </Card>
      </>
    )
  }

  const review = (selected: File) => {
    setFile(selected)
    setReport(null)
    submit(async () => {
      setReport((await api.post('/catalog-imports/preview', selected)) as ImportReport)
    })
  }
  const confirm = () => {
    if (!file || !report) return
    submit(async () => {
      const result = (await api.post(`/catalog-imports?fileHash=${report.fileHash}&fileName=${encodeURIComponent(file.name)}`, file)) as ImportReport
      setReport(result)
      reload()
      const completed = result.barcodes.forRegistered
      notify({ title: pluralize(result.imported ?? 0, 'producto registrado', 'productos registrados'), description: completed > 0 ? `Se completaron ${pluralize(completed, 'código de barras', 'códigos de barras')}.` : 'Ya figuran en el catálogo.' })
    })
  }

  return (
    <>
      {header}
      <Card title="Archivo" description="Formato .xlsx con las columnas Tipo de Producto, Producto, Variante, SKU, Código de barras y Precio Venta Bruto">
        <div className={styles.file}>
          <input
            ref={inputRef}
            type="file"
            accept=".xlsx"
            className="sr-only"
            tabIndex={-1}
            aria-label="Archivo de Excel"
            onChange={(event) => {
              const selected = event.target.files?.[0]
              // Permite volver a elegir el mismo archivo después de corregirlo.
              event.target.value = ''
              if (selected) review(selected)
            }}
          />
          <Button
            variant={report ? 'secondary' : 'primary'}
            icon={<FileSpreadsheet size={16} />}
            disabled={busy}
            onClick={() => {
              inputRef.current?.click()
            }}
          >
            {file ? 'Elegir otro archivo' : 'Elegir archivo'}
          </Button>
          <p role="status">{busy ? 'Procesando…' : (file?.name ?? 'Primero se revisa. No se guarda nada hasta que lo confirmes.')}</p>
          {report?.imported === null ? (
            <Button variant="primary" className={styles.confirm} disabled={busy || pendingWork(report) === null} onClick={confirm}>
              {pendingWork(report) ?? 'No hay productos nuevos'}
            </Button>
          ) : null}
        </div>
        <p className={styles.note}>
          De un producto ya registrado solo se completa el código de barras si no tiene ninguno. No se importan las existencias, porque el reporte corresponde a una fecha pasada, ni los costos y márgenes. Las existencias se forman con las entradas de mercadería que registres.
        </p>
        {error ? <FormAlert>{[error.message, error.fields.file].filter(Boolean).join(' ')}</FormAlert> : null}
      </Card>
      {report ? <Report report={report} /> : null}
    </>
  )
}
