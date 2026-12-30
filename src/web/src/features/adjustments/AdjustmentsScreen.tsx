import { useNavigate, useSearchParams } from 'react-router'
import { Button, Card, EmptyState, PageHeader, Select } from '@/design-system'
import { ClipboardCheck, Plus } from '@/design-system/icons'
import { useSession } from '@/features/session/session'
import { AdjustmentList } from './components/AdjustmentList'
import { PagedQuery } from './components/PagedQuery'
import { RequestDialog } from './components/RequestDialog'
import { REASONS, REASON_LABEL, STATUSES, STATUS_LABEL, readAdjustments } from './domain/model'
import styles from './Adjustments.module.css'

/** Conteos y solicitudes de ajuste. `?nuevo=<motivo>` abre una solicitud nueva. */
export function AdjustmentsScreen() {
  const { can } = useSession()
  const navigate = useNavigate()
  const [params, setParams] = useSearchParams()
  const allowed = can('inventory.adjust')
  const status = STATUSES.find((value) => value === params.get('estado'))
  const reason = REASONS.find((value) => value === params.get('motivo'))
  const set = (name: string, value: string | null) => {
    setParams(
      (current) => {
        if (value) current.set(name, value)
        else current.delete(name)
        return current
      },
      { replace: true },
    )
  }
  const filters = new URLSearchParams({ ...(status ? { status } : {}), ...(reason ? { reason } : {}) }).toString()
  const path = `/stock-adjustments${filters ? `?${filters}` : ''}`
  return (
    <>
      <PageHeader
        title="Conteos y ajustes"
        description="Carga inicial, conteos, mermas y correcciones. Las existencias cambian solo cuando otra persona autoriza la solicitud."
        actions={
          allowed ? (
            <Button
              variant="primary"
              icon={<Plus size={16} />}
              onClick={() => {
                set('nuevo', 'diferencia_conteo')
              }}
            >
              Nueva solicitud
            </Button>
          ) : null
        }
      />
      <Card flush>
        <div className={styles.filters}>
          <Select
            label="Estado"
            value={status ?? ''}
            onChange={(event) => {
              set('estado', event.target.value)
            }}
          >
            <option value="">Todos</option>
            {STATUSES.map((value) => (
              <option key={value} value={value}>
                {STATUS_LABEL[value]}
              </option>
            ))}
          </Select>
          <Select
            label="Motivo"
            value={reason ?? ''}
            onChange={(event) => {
              set('motivo', event.target.value)
            }}
          >
            <option value="">Todos</option>
            {REASONS.map((value) => (
              <option key={value} value={value}>
                {REASON_LABEL[value]}
              </option>
            ))}
          </Select>
        </div>
        <PagedQuery
          key={path}
          path={path}
          read={readAdjustments}
          label="solicitudes"
          empty={
            <EmptyState
              icon={<ClipboardCheck size={20} />}
              title={filters ? 'Ninguna solicitud coincide' : 'Todavía no hay solicitudes'}
              description={filters ? 'Cambia el estado o el motivo.' : 'Empieza con una carga inicial: cuenta los productos y anota lo que hay.'}
            />
          }
        >
          {(items) => <AdjustmentList items={items} />}
        </PagedQuery>
      </Card>
      {allowed && params.has('nuevo') ? (
        <RequestDialog
          reason={REASONS.find((value) => value === params.get('nuevo'))}
          onClose={() => {
            set('nuevo', null)
          }}
          onSaved={({ request }) => {
            void navigate(`/ajustes/${request.id}`, { replace: true })
          }}
        />
      ) : null}
    </>
  )
}
