import { RouterProvider } from 'react-router'
import { ToastProvider, TooltipProvider } from '@/design-system'
import { CatalogProvider } from '@/features/catalog/state/CatalogProvider'
import { SessionGate } from '@/features/session/SessionGate'
import { SuggestionsProvider } from '@/features/suggestions/state/SuggestionsProvider'
import { router } from '@/routes/router'

export function App() {
  return (
    <TooltipProvider>
      <ToastProvider>
        <SessionGate>
          <CatalogProvider>
            <SuggestionsProvider>
              <RouterProvider router={router} />
            </SuggestionsProvider>
          </CatalogProvider>
        </SessionGate>
      </ToastProvider>
    </TooltipProvider>
  )
}
