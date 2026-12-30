import { Badge } from '@/design-system'
import type { BadgeTone } from '@/design-system'
import { Check, CircleSlash, Clipboard, PencilLine, X } from '@/design-system/icons'
import { STATUS_LABEL } from '../domain/model'
import type { Status } from '../domain/model'

const TONE: Record<Status, BadgeTone> = { borrador: 'neutral', pendiente: 'warning', ejecutada: 'success', rechazada: 'danger', descartada: 'neutral' }
const ICON: Record<Status, typeof Check> = { borrador: PencilLine, pendiente: Clipboard, ejecutada: Check, rechazada: X, descartada: CircleSlash }

/** Estado de una solicitud: icono + texto + color. */
export function StatusBadge({ status }: { status: Status }) {
  const Icon = ICON[status]
  return (
    <Badge tone={TONE[status]} icon={<Icon size={12} />}>
      {STATUS_LABEL[status]}
    </Badge>
  )
}
