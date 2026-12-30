import { Bar, BarChart, CartesianGrid, ResponsiveContainer, Tooltip, XAxis, YAxis } from 'recharts'
import { ChartFrame, ChartTooltip } from '@/design-system'
import type { LegendItem } from '@/design-system'
import { formatDay } from '@/shared/lib/dates'
import type { DashboardSummary } from '../summary'

const LINES: LegendItem = { label: 'Productos recibidos', color: 'var(--chart-1)' }
const RECEIPTS: LegendItem = { label: 'Entradas', color: 'var(--chart-2)' }
const TICK = { fill: 'var(--color-text-muted)', fontSize: 12 }
type Week = DashboardSummary['weeks'][number]

/** Entradas por semana. Se cuentan productos, no cantidades: cada uno usa su propia unidad. */
export function ReceiptsChart({ weeks }: { weeks: readonly Week[] }) {
  return (
    <ChartFrame
      summary={`Entradas de mercadería por semana durante ${weeks.length} semanas`}
      legend={[RECEIPTS, LINES]}
      columns={['Semana del', RECEIPTS.label, LINES.label]}
      rows={weeks.map((week) => [formatDay(week.start), String(week.receipts), String(week.products)])}
      height={264}
    >
      <ResponsiveContainer width="100%" height="100%">
        <BarChart data={[...weeks]} barGap={2} barCategoryGap="28%" margin={{ top: 8, right: 0, bottom: 0, left: 0 }} accessibilityLayer={false}>
          <CartesianGrid vertical={false} stroke="var(--chart-grid)" />
          <XAxis dataKey="start" tickFormatter={formatDay} tickLine={false} axisLine={{ stroke: 'var(--color-border-strong)' }} tick={TICK} tickMargin={8} minTickGap={12} />
          <YAxis allowDecimals={false} tickLine={false} axisLine={false} tick={TICK} width={36} />
          <Tooltip
            cursor={{ fill: 'var(--color-bg-hover)' }}
            content={({ active, payload }) => {
              const week = payload[0]?.payload as Week | undefined
              if (!active || !week) return null
              return (
                <ChartTooltip
                  title={`Semana del ${formatDay(week.start)}`}
                  rows={[
                    { ...RECEIPTS, value: String(week.receipts) },
                    { ...LINES, value: String(week.products) },
                  ]}
                />
              )
            }}
          />
          <Bar dataKey="receipts" name={RECEIPTS.label} fill={RECEIPTS.color} radius={[4, 4, 0, 0]} maxBarSize={18} animationDuration={400} />
          <Bar dataKey="products" name={LINES.label} fill={LINES.color} radius={[4, 4, 0, 0]} maxBarSize={18} animationDuration={400} />
        </BarChart>
      </ResponsiveContainer>
    </ChartFrame>
  )
}
