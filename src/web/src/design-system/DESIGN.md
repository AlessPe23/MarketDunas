# Sistema de diseño «MarketDunas Premium Retail» — versión 0.2

Sistema de diseño de MarketDunas. Identidad verde bosque con acentos lima, fondos claros, tarjetas blancas y títulos en Manrope. El verde marca la identidad (menú lateral, acción principal y cifra destacada) sin cubrir la pantalla. Reemplaza a «Duna» (versión 0.1).

> **Estado:** primera versión, **no auditada**. Los contrastes están *calculados* a partir de los valores aprobados; no se declara cumplimiento de WCAG 2.2 AA (falta una auditoría real con lector de pantalla, teclado en varios navegadores y dispositivos táctiles).

## 1. Principios

1. **Tokens semánticos, no colores sueltos.** Los componentes solo usan variables de `tokens/tokens.css` (`--color-*`, `--space-*`, …). Los primitivos (`--leaf-*`, `--forest-*`, `--lime-*`) existen únicamente para definir los semánticos.
2. **Estado ≠ solo color.** Todo estado combina color + icono o texto (`Badge`, indicadores, advertencias).
3. **Teclado y foco primero.** Foco visible con anillo doble en todos los controles; controles reales (`button`, `input`, `select`, `table`) antes que ARIA personalizado.
4. **Datos tabulares estables.** Cifras tabulares (`.num`), decimales exactos (sin `Number`), cantidades y montos sin saltos de línea.
5. **Movimiento mínimo.** Transiciones cortas con `transform`/`opacity`; `prefers-reduced-motion` desactiva el movimiento no esencial.
6. **Sin dependencias visuales completas.** Solo se usan primitivas sin estilo (Radix) y un conjunto de iconos (Lucide). Recharts dibuja los gráficos.
7. **Cada cifra dice qué es.** Los rótulos describen el cálculo real («promedio de las últimas 4 semanas»), nunca se atribuye nada a la IA y el origen de los datos se explica en «Acerca de los datos».

## 2. Estructura

```
design-system/
  tokens/      tokens.css (variables) · breakpoints.ts (puntos de ruptura para TypeScript)
  base/        layers.css (orden de capas) · reset.css · base.css (tipografía, foco, .num, .sr-only)
  components/  un directorio por componente: Componente.tsx + Componente.module.css
  icons/       reexporta los iconos Lucide usados + BrandMark (marca provisional)
  gallery/     GalleryPage (ruta /sistema-de-diseno; enlace solo en `npm run dev`)
  fonts.css    Inter y Manrope locales (@fontsource-variable)
  index.css    punto de entrada de estilos globales · index.ts  punto de entrada de componentes
```

Se mantiene la estructura propuesta. Desviaciones: se añade `fonts.css`, `index.css`/`index.ts` como puntos de entrada y `components/Field` (estructura común etiqueta + ayuda + error que reutilizan `Input`, `SearchInput` y `Select`; no se exporta).

### Capas CSS

`@layer reset, tokens, base, components, features;` (en `base/layers.css`). Los CSS Modules de componentes del sistema viven en la capa `components`; los de pantallas y plantillas en `features`. Así el orden de cascada es explícito y una pantalla puede ajustar un componente sin aumentar la especificidad. Los CSS Modules aíslan los nombres de clase.

## 3. Fundamentos

### Color (referencias aprobadas)

| Token | Valor | Uso |
|---|---|---|
| `--color-bg-app` | `#F5F7F3` | Fondo general |
| `--color-bg-surface` | `#FFFFFF` | Tarjetas, paneles y tablas |
| `--color-nav-bg` · `--color-text-brand` | `#173F35` | Menú lateral, títulos y cifra destacada |
| `--color-action-bg` / `-hover` / `-active` | `#2F7D5B` / `#27694C` / `#1F5640` | Acción principal |
| `--color-accent` | `#B5D66B` | Acento lima: marca, contador e icono activo del menú |
| `--color-text-primary` | `#28332F` | Texto principal |
| `--color-text-secondary` | `#43504A` | Texto secundario |
| `--color-text-muted` | `#5C6A62` | Texto atenuado pequeño |
| `--color-icon-muted` | `#718078` | Iconos secundarios. No llega a 4.5:1, por eso no se usa en texto pequeño |
| `--color-border-subtle` · `-control` | `#E5EBE5` · `#84928A` | Bordes de tarjetas · de controles |
| `--color-success-*` | `#1F6B46` sobre `#E8F4EC` | Éxito |
| `--color-warning-*` | `#8A5406` sobre `#FDF3DF` | Advertencia |
| `--color-danger-*` | `#A13427` sobre `#FBECEA` | Error o rechazo |
| `--color-info-*` | `#4B569F` sobre `#EEF0FA` | Información, modificación y demanda creciente |
| `--chart-1` · `--chart-2` | `#1F8258` · `#5B6BC0` | Series de gráficos (validadas para daltonismo). Lo estimado usa trama |

#### Contrastes calculados (WCAG, relación de luminancia)

| Par | Relación | Mínimo | Resultado |
|---|---|---|---|
| Texto principal / fondo · superficie | 12.14 · 13.09 | 4.5 | cumple |
| Texto secundario `#43504A` / fondo | 7.84 | 4.5 | cumple |
| Texto atenuado `#5C6A62` / fondo · superficie · neutro | 5.28 · 5.69 · 5.02 | 4.5 | cumple |
| Referencia `#718078` / fondo (solo iconos, no texto pequeño) | 3.85 | 3 | cumple |
| Blanco / acción · hover · activo | 4.99 · 6.54 · 8.52 | 4.5 | cumple |
| Menú: texto · texto atenuado · lima / verde bosque | 8.44 · 5.82 · 7.11 | 4.5 | cumple |
| Verde bosque / lima (contador) | 7.11 | 4.5 | cumple |
| Borde de control / superficie · fondo | 3.25 · 3.02 | 3 | cumple |
| Éxito · advertencia · error · información / su fondo | 5.72 · 5.69 · 6.02 · 5.90 | 4.5 | cumple |
| Gráfico 1 · 2 / superficie | 4.78 · 4.87 | 3 | cumple |

Estos valores se calcularon con la fórmula WCAG 2.x; no sustituyen una medición sobre pantallas reales ni una auditoría.

#### Tema oscuro

Los tokens oscuros existen en `[data-theme='dark']`, **sin conmutador y sin verificación de contraste**. No usarlos en producto hasta auditarlos.

### Tipografía

- **Manrope** (títulos y cifras destacadas, `--font-display`) e **Inter** (textos, `--font-sans`), SIL OFL 1.1, paquetes `@fontsource-variable/manrope` y `…/inter`. Se sirven desde el propio bundle (sin CDN). `--font-mono` usa la fuente monoespaciada del sistema.
- El CSS de `@fontsource` declara todos los subconjuntos con `unicode-range`: el navegador solo descarga los necesarios (latino); los demás figuran en `dist/` pero no se solicitan.
- Escala (rem): `--text-xs` 12 · `--text-sm` 13 (datos de tabla) · `--text-md` 14 (cuerpo) · `--text-lg` 16 · `--text-xl` 20 · `--text-2xl` 26 (título de página) · `--text-3xl` 32 (cifra principal). Pesos: 400, 500, 600, 700.
- Cifras tabulares: clase `.num`.

### Espaciado, radios, bordes, elevación, capas

- Espaciado base 4 px: `--space-1` 4 · `2` 8 · `3` 12 · `4` 16 · `5` 20 · `6` 24 · `8` 32 · `10` 40 · `12` 48 · `16` 64.
- Radios: `--radius-xs` 6 · `sm` 10 · `md` 16 · `lg` 20 · `full`.
- Bordes: `--border-width` 1 px; colores `--color-border-subtle | strong | control | focus`.
- Elevación: `--shadow-card`, `--shadow-popover`, `--shadow-dialog`, `--shadow-toast`.
- z-index: `sticky` 10 · `sidebar` 20 · `overlay` 40 · `dialog` 50 · `popover` 60 · `toast` 70 · `tooltip` 80.

### Breakpoints

Las consultas CSS no admiten variables; los valores se repiten en rem y en `tokens/breakpoints.ts`.

| Nombre | Valor | Efecto |
|---|---|---|
| compact | 768 px | Debajo: listas compactas en lugar de columnas (inventario, catálogo, historial), sin menú ⋮ en filas (acciones en el panel de detalle) y navegación en cajón |
| sidebarExpanded | 1100 px | Desde aquí barra lateral expandida (248 px); debajo, contraída (72 px) |
| detailDocked | 1440 px | Desde aquí el detalle se acopla a la tabla; debajo es hoja modal |
| (tarjeta de estados) | 576 px | Tres columnas; debajo, la etiqueta va sobre la cifra |

Dimensiones de aplicación: sidebar 248/72 px, cabecera 60 px, contenido máx. 1440 px, márgenes 24 px (<768) / 32 px (≥768). Con puntero grueso (`pointer: coarse`) `--control-h` pasa de 38 a 44 px y `--row-h` de 56 a 60 px.

### Movimiento

Curvas `--ease-out` y `--ease-drawer`; duraciones 120–250 ms. Solo `transform`/`opacity`. `prefers-reduced-motion` elimina desplazamientos y animaciones decorativas (el esqueleto de carga deja de animarse).

### Foco visible

`:focus-visible { outline: 2px solid transparent; box-shadow: var(--focus-ring) }`: anillo doble (2 px de separación + 2 px del verde principal). El contorno transparente se hace visible en modo de colores forzados (Windows alto contraste).

## 4. Componentes

| Componente | API principal | Notas |
|---|---|---|
| `Button` | `variant` primary/secondary/ghost/danger · `size` md/sm · `icon` | Texto visible obligatorio |
| `IconButton` | `label` (obligatorio) · `icon` · `variant` | El nombre accesible es obligatorio por tipo |
| `Input` | `label` · `hideLabel` · `hint` · `error` | `aria-describedby`/`aria-invalid` automáticos |
| `SearchInput` | `label` (oculto visualmente) | `type="search"` |
| `Select` | `label` · `hint` · `error` + `<option>` | **Nativo** (ver decisiones) |
| `Checkbox` | `label` · `showLabel` · `indeterminate` | Objetivo táctil ≥ `--control-h` |
| `Badge` | `tone` success/warning/danger/info/neutral · `icon` | Icono recomendado |
| `Tooltip` / `TooltipProvider` | `content` · `side` | Radix Tooltip; solo texto complementario |
| `Dialog` | `open` · `onOpenChange` · `title` · `variant` modal/sheet/drawer · `wide` · `footer` · `returnFocus` | Radix Dialog: foco atrapado, Escape, devolución de foco (al elemento enfocado al abrir o al que indique `returnFocus`); el cuerpo desplazable es enfocable |
| `DropdownMenu` (+ `Item`, `Separator`) | `trigger` · `label` · `align` · `onCloseAutoFocus` | Radix, **no modal**: flechas, Inicio/Fin, Escape |
| `Popover` | `trigger` · `label` | Radix; contenido interactivo no modal |
| `ToastProvider` / `useToast` | `notify({ title, description })` | Radix Toast; anuncio educado |
| `Skeleton` | `width` · `height` | Decorativo (`aria-hidden`) |
| `Card` | `title` · `description` · `action` · `flush` | Superficie común de todas las vistas |
| `PageHeader` | `title` · `description` · `actions` | Encabezado de página (`h1`) |
| `StatCard` | etiqueta · valor · detalle · icono | Indicador; una sola destacada por vista |
| `Segmented` | `label` · `value` · `options` (icono, conteo) | Cambio de vista o filtro excluyente |
| `DataTable` | `caption` + filas | Tabla base; clase `end` para cifras |
| `Pager` | `label` · `pageSizes` | Paginación compartida |
| `Textarea` | igual que `Input` | |
| `StockBar` · `Meter` | segmentos · valor | Composición de existencias · cobertura |
| `ChartFrame` · `ChartTooltip` | leyenda · tabla alternativa | Todo gráfico ofrece «Ver en tabla» |
| `EmptyState` · `ErrorState` · `LoadingState` | título · descripción · acción | `ErrorState` usa `role="alert"`; `LoadingState` `role="status"` |

La galería (`/sistema-de-diseno`) muestra todos con sus estados.

## 5. Convenciones de código

- **Archivos:** componentes en `PascalCase.tsx` junto a su `PascalCase.module.css`; hooks `useCamelCase.ts`; utilidades `camelCase.ts`; pruebas `*.test.ts` junto al código; pruebas E2E en `e2e/`.
- **Identificadores** en inglés (`stock`, `price`, `supplier`); **texto de interfaz** en español neutro e imperativo.
- **Exportaciones:** nombradas, sin `default` (salvo configuración). Cada directorio de librería expone un `index.ts`.
- **Importaciones** con alias `@/` (`src`). Un componente no importa de `features/` ni de `pages/`.
- **Tipos:** TypeScript estricto (`strict`, `noUncheckedIndexedAccess`, `verbatimModuleSyntax`); sin `any`; sin aserciones no nulas; `import type` obligatorio.
- **Estilos:** CSS Modules + `@layer`; colores/espaciados solo mediante tokens; `rem` para tamaños de texto.
- **Seguridad:** `dangerouslySetInnerHTML` prohibido por ESLint (`no-restricted-syntax`).

## 6. Decisiones relevantes

1. **`<select>` nativo** en lugar de una lista personalizada: teclado, lectores de pantalla y selector nativo móvil sin código. Se reevaluará si se necesita búsqueda dentro de la lista.
2. **Radix solo donde aporta valor**: `dialog`, `dropdown-menu`, `popover`, `tooltip`, `toast` (gestión de foco, capas, teclado). No se usan `select` ni `checkbox` de Radix.
3. **Iconos Lucide** reexportados desde `icons/index.ts` para sustituirlos en un solo lugar.
4. **Fechas DATETIME2 sin zona horaria**: se formatean desde sus componentes y nunca se convierten a UTC/zona local.
5. **Decimales exactos**: `shared/lib/decimal.ts` (BigInt); `Number` no se usa para montos ni cantidades.
6. **Menú no modal** (`modal={false}`): el modo modal de Radix marca el resto de la página como `aria-hidden` con elementos aún enfocables, lo que axe señala (`aria-hidden-focus`); el menú de acciones no necesita bloquear el fondo.
7. **Regiones desplazables enfocables** (`useScrollable`): el cuerpo del panel de detalle y de los diálogos recibe `tabindex=0` solo cuando realmente se desplaza (WCAG 2.1.1).
8. **Estilos activos de navegación** mediante `aria-current` (no mediante `className` en función): un `className` funcional se pierde al envolver el enlace en un `Tooltip` (Radix `asChild`).
9. **Tabla de inventario**: sin cuadrícula ARIA; semántica nativa de tabla, 2 controles por fila, cabecera fija con `overflow-y: clip`, columnas opcionales por *container query*.

## 7. Pendiente / no verificado

- Auditoría de accesibilidad real (lector de pantalla, teclado en varios navegadores, táctil, zoom/tamaño de texto).
- Contraste del tema oscuro y su conmutador.
- Firefox y Safari (`overflow-y: clip` junto a `overflow-x: auto`: si se trata como `hidden`, la cabecera de la tabla deja de ser fija, sin perder contenido).
- Marca definitiva (la actual es provisional).
