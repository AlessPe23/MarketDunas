import { Badge } from '@/design-system'
import type { BadgeTone } from '@/design-system'
import { Check, Clipboard, PencilLine, X } from '@/design-system/icons'
import { STATUS_LABEL } from '../domain/model'
import type { SuggestionStatus } from '../domain/model'

const TONE: Record<SuggestionStatus, BadgeTone> = { pending: 'neutral', accepted: 'success', modified: 'info', rejected: 'danger' }
const ICON: Record<SuggestionStatus, typeof Check> = { pending: Clipboard, accepted: Check, modified: PencilLine, rejected: X }

/** Estado de una sugerencia: icono + texto + color. */
export function StatusBadge({ status }: { status: SuggestionStatus }) {
  const Icon = ICON[status]
  return (
    <Badge tone={TONE[status]} icon={<Icon size={12} />}>
      {STATUS_LABEL[status]}
    </Badge>
  )
}
