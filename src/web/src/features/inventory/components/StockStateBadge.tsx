import { CheckCircle2, CircleSlash, MinusCircle } from '@/design-system/icons'
import { Badge } from '@/design-system'
import type { BadgeTone } from '@/design-system'
import { STOCK_STATE_LABEL } from '../domain/types'
import type { StockState } from '../domain/types'

const TONE: Record<StockState, BadgeTone> = { 'in-stock': 'success', out: 'danger', unknown: 'neutral' }
const ICON: Record<StockState, typeof CheckCircle2> = { 'in-stock': CheckCircle2, out: CircleSlash, unknown: MinusCircle }

/** Estado de la existencia. Icono + texto + color: nunca solo color. */
export function StockStateBadge({ state }: { state: StockState }) {
  const Icon = ICON[state]
  return (
    <Badge tone={TONE[state]} icon={<Icon size={12} />}>
      {STOCK_STATE_LABEL[state]}
    </Badge>
  )
}
