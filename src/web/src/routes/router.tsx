import { Navigate, createBrowserRouter } from 'react-router'
import { LoadingState } from '@/design-system'
import { AppLayout } from '@/layouts/AppLayout/AppLayout'
import { AccessPage } from '@/pages/AccessPage'
import { AdjustmentPage } from '@/pages/AdjustmentPage'
import { AdjustmentsPage } from '@/pages/AdjustmentsPage'
import { AuthorizationsPage } from '@/pages/AuthorizationsPage'
import { AuditPage } from '@/pages/AuditPage'
import { CatalogPage } from '@/pages/CatalogPage'
import { DifferencesPage } from '@/pages/DifferencesPage'
import { ImportPage } from '@/pages/ImportPage'
import { InventoryPage } from '@/pages/InventoryPage'
import { MovementsPage } from '@/pages/MovementsPage'
import { ReceiptsPage } from '@/pages/ReceiptsPage'
import { NotFoundPage } from '@/pages/NotFoundPage'
import { ReplenishmentPage } from '@/pages/ReplenishmentPage'
import { IndicatorsPage } from '@/pages/IndicatorsPage'
import { DESIGN_SYSTEM_PATH } from './navigation'

/** Las pantallas con gráficos se cargan aparte para no incluir Recharts en el paquete inicial de Inventario y Catálogo. */
export const router = createBrowserRouter([
  {
    path: '/',
    element: <AppLayout />,
    HydrateFallback: () => <LoadingState label="Cargando aplicación" rows={3} />,
    children: [
      { index: true, lazy: async () => ({ Component: (await import('@/pages/DashboardPage')).DashboardPage }) },
      { path: 'inventario', element: <InventoryPage /> },
      { path: 'entradas', element: <ReceiptsPage /> },
      { path: 'ajustes', element: <AdjustmentsPage /> },
      { path: 'ajustes/:id', element: <AdjustmentPage /> },
      { path: 'autorizaciones', element: <AuthorizationsPage /> },
      { path: 'diferencias', element: <DifferencesPage /> },
      { path: 'movimientos', element: <MovementsPage /> },
      { path: 'catalogo', element: <CatalogPage /> },
      { path: 'catalogo/importar', element: <ImportPage /> },
      { path: 'accesos', element: <AccessPage /> },
      { path: 'historial', element: <AuditPage /> },
      { path: 'sugerencias', lazy: async () => ({ Component: (await import('@/pages/SuggestionsPage')).SuggestionsPage }) },
      { path: 'evaluacion', lazy: async () => ({ Component: (await import('@/pages/EvaluationPage')).EvaluationPage }) },
      { path: 'pedidos', element: <Navigate to="/sugerencias" replace /> },
      { path: 'reposicion', element: <ReplenishmentPage /> },
      { path: 'indicadores', element: <IndicatorsPage /> },
      { path: DESIGN_SYSTEM_PATH.slice(1), lazy: async () => ({ Component: (await import('@/design-system/gallery/GalleryPage')).GalleryPage }) },
      { path: '*', element: <NotFoundPage /> },
    ],
  },
])
