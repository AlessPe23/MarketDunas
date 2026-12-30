import { useLayoutEffect, useState } from 'react'
import { NavigationType, Outlet, useLocation, useNavigationType } from 'react-router'
import { Dialog, IconButton, MEDIA } from '@/design-system'
import { BrandMark, Menu } from '@/design-system/icons'
import { useSuggestions } from '@/features/suggestions/state/suggestionsContext'
import { UserMenu } from '@/features/session/UserMenu'
import { NAV_GROUPS } from '@/routes/navigation'
import { useMediaQuery } from '@/shared/hooks/useMediaQuery'
import { cx } from '@/shared/lib/cx'
import { AboutData } from './AboutData'
import { NavList } from './NavList'
import styles from './AppLayout.module.css'

function Brand({ compact = false }: { compact?: boolean }) {
  return (
    <div className={styles.brand}>
      <BrandMark size={36} />
      <span className={compact ? 'sr-only' : styles.brandText}>
        <span className={styles.brandName}>MarketDunas</span>
        <span className={styles.brandSub}>Minimarket · Ica, Perú</span>
      </span>
    </div>
  )
}

/**
 * Estructura general: barra lateral (248 px expandida / 72 px contraída), cabecera de 60 px y área de contenido
 * adaptable (máx. 1440 px). Por debajo de 768 px la navegación pasa a un cajón.
 */
export function AppLayout() {
  const regular = useMediaQuery(MEDIA.compact)
  const expanded = useMediaQuery(MEDIA.sidebarExpanded)
  const [drawerOpen, setDrawerOpen] = useState(false)
  const { pathname } = useLocation()
  const { pendingTotal } = useSuggestions()
  const navigationType = useNavigationType()

  // Al cambiar de vista se empieza arriba; con atrás/adelante y al recargar, el navegador repone la posición.
  // No se usa ScrollRestoration: su ajuste inicial puede llegar tarde y deshacer un desplazamiento de la persona.
  useLayoutEffect(() => {
    if (navigationType !== NavigationType.Pop) window.scrollTo(0, 0)
    // Solo depende de la ruta: cambiar parámetros (?sugerencia=…) no debe mover la página.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [pathname])
  const showDesignSystem = import.meta.env.DEV
  const group = NAV_GROUPS.find((entry) => entry.items.some((item) => item.path === pathname))
  const current = group?.items.find((item) => item.path === pathname)
  const navCounts = { evaluation: pendingTotal }

  return (
    <div className={styles.shell}>
      <a className={styles.skip} href="#contenido">
        Saltar al contenido
      </a>

      {regular ? (
        <div className={cx(styles.sidebar, expanded ? styles.expanded : styles.collapsed)}>
          <Brand compact={!expanded} />
          <nav aria-label="Principal" className={styles.nav}>
            <NavList collapsed={!expanded} showDesignSystem={showDesignSystem} counts={navCounts} />
          </nav>
          <AboutData compact={!expanded} />
        </div>
      ) : null}

      <div className={styles.column}>
        <header className={styles.topbar}>
          {regular ? null : (
            <IconButton
              label="Abrir navegación"
              icon={<Menu size={20} />}
              onClick={() => {
                setDrawerOpen(true)
              }}
            />
          )}
          <p className={styles.crumbs}>
            {group ? (
              <>
                <span className={styles.crumbGroup}>{group.label}</span>
                <span aria-hidden="true" className={styles.crumbSep}>
                  /
                </span>
                {current?.label}
              </>
            ) : (
              'MarketDunas'
            )}
          </p>
          <UserMenu />
        </header>
        <main id="contenido" tabIndex={-1} className={styles.main}>
          <div className={styles.content}>
            <Outlet />
          </div>
        </main>
      </div>

      {regular ? null : (
        <Dialog open={drawerOpen} onOpenChange={setDrawerOpen} variant="drawer" title="MarketDunas" description="Navegación principal" className={styles.drawer}>
          <nav aria-label="Principal">
            <NavList
              collapsed={false}
              showDesignSystem={showDesignSystem}
              counts={navCounts}
              onNavigate={() => {
                setDrawerOpen(false)
              }}
            />
          </nav>
          <AboutData />
        </Dialog>
      )}
    </div>
  )
}
