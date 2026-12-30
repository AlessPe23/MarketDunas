import { Card, EmptyState, PageHeader } from '@/design-system'
import { ShieldCheck } from '@/design-system/icons'
import { useSession } from '@/features/session/session'
import { AdjustmentList } from './components/AdjustmentList'
import { PagedQuery } from './components/PagedQuery'
import { readAdjustments } from './domain/model'

/** Bandeja de quien autoriza: lo que espera una decisión. */
export function AuthorizationsScreen() {
  const { user, can } = useSession()
  return (
    <>
      <PageHeader title="Autorizaciones" description="Solicitudes de inventario que esperan una decisión. Nadie decide las que presentó." />
      <Card flush>
        {can('inventory.authorize') ? (
          <PagedQuery
            path="/stock-adjustments?status=pendiente"
            read={readAdjustments}
            label="autorizaciones"
            empty={<EmptyState icon={<ShieldCheck size={20} />} title="No hay solicitudes por autorizar" description="Aparecerán aquí cuando alguien las presente." />}
          >
            {(items) => <AdjustmentList items={items} ownId={user.id} />}
          </PagedQuery>
        ) : (
          <EmptyState icon={<ShieldCheck size={20} />} title="Tu cuenta no autoriza ajustes" description="Pide el permiso a quien administra los accesos." />
        )}
      </Card>
    </>
  )
}
