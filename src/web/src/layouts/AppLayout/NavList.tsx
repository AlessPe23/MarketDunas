import { NavLink } from 'react-router'
import { Tooltip } from '@/design-system'
import { DESIGN_SYSTEM_ITEM, NAV_GROUPS } from '@/routes/navigation'
import { useSession } from '@/features/session/session'
import type { NavItem } from '@/routes/navigation'
import { cx } from '@/shared/lib/cx'
import styles from './NavList.module.css'

interface NavListProps {
  /** Barra contraída (solo iconos): el texto queda accesible pero oculto. */
  collapsed: boolean
  showDesignSystem: boolean
  /** Cifra junto a una opción (p. ej. sugerencias por evaluar), por id. */
  counts?: Readonly<Record<string, number>>
  onNavigate?: () => void
}

/** Lista de navegación compartida por la barra lateral y el cajón móvil. */
export function NavList({ collapsed, showDesignSystem, counts, onNavigate }: NavListProps) {
  const { can } = useSession()
  const allowed = (item: NavItem) => item.permissions === undefined || item.permissions.some(can)
  const groups = NAV_GROUPS.filter((group) => group.items.some(allowed))
  const renderItem = (item: NavItem) => {
    const Icon = item.icon
    const count = counts?.[item.id] ?? 0
    const link = (
      <NavLink to={item.path} end className={cx(styles.link, collapsed && styles.iconOnly)} onClick={onNavigate}>
        <Icon size={19} aria-hidden />
        <span className={collapsed ? 'sr-only' : styles.text}>{item.label}</span>
        {count > 0 ? (
          <span className={collapsed ? 'sr-only' : styles.count}>
            <span className="num">{count}</span>
            <span className="sr-only"> por evaluar</span>
          </span>
        ) : null}
      </NavLink>
    )
    return (
      <li key={item.id}>
        {collapsed ? (
          <Tooltip content={item.label} side="right">
            {link}
          </Tooltip>
        ) : (
          link
        )}
      </li>
    )
  }
  return (
    <div className={styles.groups}>
      {groups.map((group, index) => (
        <div key={group.label} className={styles.group}>
          <p className={collapsed ? 'sr-only' : styles.groupLabel}>{group.label}</p>
          {collapsed && index > 0 ? <span className={styles.divider} aria-hidden="true" /> : null}
          <ul className={styles.list} role="list" aria-label={group.label}>
            {group.items.filter(allowed).map(renderItem)}
            {showDesignSystem && index === groups.length - 1 ? renderItem(DESIGN_SYSTEM_ITEM) : null}
          </ul>
        </div>
      ))}
    </div>
  )
}
