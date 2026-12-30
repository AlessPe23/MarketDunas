import { useState } from 'react'
import type { CSSProperties, ReactNode } from 'react'
import { cx } from '@/shared/lib/cx'
import { Button } from '../Button/Button'
import { DataTable } from '../DataTable/DataTable'
import styles from './ChartFrame.module.css'

export interface LegendItem {
  label: string
  /** Color CSS (token de gráfico). */
  color: string
  kind?: 'solid' | 'hatched' | 'line'
}

function Swatch({ item }: { item: LegendItem }) {
  const style: CSSProperties & Record<'--swatch', string> = { '--swatch': item.color, background: item.color }
  return <span aria-hidden="true" className={cx(styles.swatch, item.kind === 'hatched' && styles.hatched, item.kind === 'line' && styles.line)} style={style} />
}

export interface ChartFrameProps {
  /** Resumen textual del gráfico para tecnologías de asistencia. */
  summary: string
  legend: readonly LegendItem[]
  columns: readonly string[]
  rows: readonly (readonly string[])[]
  height: number
  children: ReactNode
}

/** Marco común de gráficos: leyenda, gráfico y alternativa en tabla con los mismos datos. */
export function ChartFrame({ summary, legend, columns, rows, height, children }: ChartFrameProps) {
  const [table, setTable] = useState(false)
  return (
    <div className={styles.frame}>
      <div className={styles.bar}>
        <div className={styles.legend}>
          {legend.map((item) => (
            <span key={item.label} className={styles.item}>
              <Swatch item={item} />
              {item.label}
            </span>
          ))}
        </div>
        <Button
          size="sm"
          variant="ghost"
          className={styles.toggle}
          aria-pressed={table}
          onClick={() => {
            setTable((current) => !current)
          }}
        >
          Ver en tabla
        </Button>
      </div>
      {table ? (
        <div className={styles.table} style={{ maxHeight: height }}>
          <DataTable caption={summary}>
            <thead>
              <tr>
                {columns.map((column, index) => (
                  <th key={column} scope="col" className={index > 0 ? 'end' : undefined}>
                    {column}
                  </th>
                ))}
              </tr>
            </thead>
            <tbody>
              {rows.map((row) => (
                <tr key={row[0]}>
                  {row.map((cell, index) => (
                    <td key={columns[index]} className={index > 0 ? 'end num' : undefined}>
                      {cell}
                    </td>
                  ))}
                </tr>
              ))}
            </tbody>
          </DataTable>
        </div>
      ) : (
        <div className={styles.plot} style={{ height }} role="img" aria-label={summary}>
          {children}
        </div>
      )}
    </div>
  )
}

export interface ChartTooltipRow extends LegendItem {
  value: string
}

/** Contenido común de los tooltips de gráficos. */
export function ChartTooltip({ title, rows }: { title: string; rows: readonly ChartTooltipRow[] }) {
  return (
    <div className={styles.tooltip}>
      <strong>{title}</strong>
      {rows.map((row) => (
        <span key={row.label} className={styles.tooltipRow}>
          <Swatch item={row} />
          {row.label}
          <b className="num">{row.value}</b>
        </span>
      ))}
    </div>
  )
}
