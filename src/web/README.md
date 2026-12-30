# MarketDunas · Frontend

Aplicación web (React 19 + TypeScript + Vite 8) del proyecto de tesis *«Desarrollo de una aplicación web para el proceso de adquisición de productos con integración de Inteligencia Artificial en el Minimarket Dunas de Ica, 2026»*.

**Estado:** conectado a la API (`src/api`) y a SQL Server. Ninguna vista declara productos, cifras ni historiales propios: lo que se ve está en la base de datos. Sin backend la aplicación muestra un error de conexión, no datos de relleno. **No hay modelo de IA**: el motor predictivo está pendiente de integración y no se muestra ninguna demanda ni cantidad sugerida. Las ventas tampoco están implementadas. La aplicación no emite órdenes de compra.

## Rutas

| Ruta | Vista |
|---|---|
| `/` | Panel general |
| `/inventario` | Existencias (`?estado=`, `?buscar=`) |
| `/entradas` | Entradas de mercadería (`?producto=<id>` abre el registro) |
| `/ajustes` | Conteos y solicitudes de ajuste (`?estado=`, `?motivo=`, `?nuevo=<motivo>`) |
| `/ajustes/:id` | Hoja de conteo, vista previa, detalle y decisión |
| `/autorizaciones` | Solicitudes por autorizar |
| `/diferencias` | Diferencias por motivo y comprobación de saldos (`?motivo=`) |
| `/movimientos` | Historial de existencias (`?producto=<id>`, `?clase=`) |
| `/catalogo` | Productos, categorías, proveedores y unidades (`?editar=<id>`) |
| `/catalogo/importar` | Importación desde Excel, con revisión previa |
| `/sugerencias` | Sugerencias por evaluar (`?sugerencia=<id>`, `?solicitar=<producto>`). `/pedidos` redirige aquí |
| `/evaluacion` | Evaluación (`?vista=anteriores` muestra las decisiones) |
| `/reposicion` | Productos agotados (consulta) |
| `/indicadores` | Cobertura, categorías y decisiones (consulta) |
| `/accesos` | Cuentas y roles |
| `/sistema-de-diseno` | Galería de componentes |

Sin sesión, cualquier ruta muestra el inicio de sesión y después continúa en la vista pedida. Si no existe ninguna cuenta, se crea la primera.

## Requisitos

- Node.js ≥ 22.13 (probado con 22.20) y npm ≥ 10.
- Para las pruebas E2E: Microsoft Edge instalado (el proyecto usa `channel: 'msedge'`). En otro equipo: `npx playwright install chromium` y cambiar `channel` en `playwright.config.ts`.

## Levantar el proyecto

```powershell
cd src/web
npm install
npm run dev
```

Abrir <http://localhost:5173>. Necesita el backend en `http://localhost:5080` (ver [`../api/README.md`](../api/README.md)); otra dirección: variable `MARKETDUNAS_API`.

## Scripts

| Comando | Acción |
|---|---|
| `npm run dev` | Servidor de desarrollo en <http://localhost:5173> |
| `npm run build` | Comprobación de tipos + compilación de producción (`dist/`) |
| `npm run typecheck` | TypeScript sin emitir |
| `npm run lint` | ESLint (tipado estricto) |
| `npm test` | Pruebas unitarias (Vitest) |
| `npm run test:e2e` | Pruebas del sistema completo y accesibilidad automática (Playwright) |

## Estructura

```
src/
  app/            composición de proveedores (tooltip, notificaciones, enrutador)
  routes/         definición de rutas y navegación
  layouts/        AppLayout: barra lateral, cabecera, contenido, cajón móvil
  pages/          páginas de ruta (finas); la lógica vive en features/
  features/       funcionalidades por dominio (session, access, catalog, inventory, suggestions, dashboard, replenishment, indicators)
  shared/         cliente de la API y utilidades sin dependencias de dominio (decimales, fechas, texto, hooks)
  design-system/  tokens, base, componentes, iconos, galería y DESIGN.md
e2e/              pruebas Playwright
```

No se crearon `components/`, `assets/` ni `styles/`: los componentes compartidos viven en `design-system/` (y los específicos en cada `feature`), y los estilos globales en `design-system/base`. Se añadirán cuando haya contenido real.

Documentación:

- Sistema de diseño: [`src/design-system/DESIGN.md`](src/design-system/DESIGN.md).
- Dominio de inventario: [`docs/DOMINIO_INVENTARIO.md`](docs/DOMINIO_INVENTARIO.md).

## Convenciones

Ver sección 5 de `DESIGN.md`. Resumen: TypeScript estricto sin `any`, CSS Modules con `@layer`, tokens semánticos, exportaciones nombradas, identificadores en inglés y texto de interfaz en español.

## Seguridad

- No hay secretos ni variables de entorno. Si en el futuro se necesitan, las variables `VITE_*` quedan **expuestas al navegador**: no colocar credenciales en ellas.
- `.env*` está ignorado en Git (solo se versionan plantillas `*.example`).
- `dangerouslySetInnerHTML` está prohibido por ESLint; todo el texto se renderiza escapado.

## Arquitectura de datos

- `shared/api/client.ts` es la única salida hacia el backend: agrega la cabecera `X-MarketDunas`, convierte `ProblemDetails` en `ApiError` y avisa si la sesión terminó.
- `SessionGate` → `CatalogProvider` → `SuggestionsProvider` → rutas. El catálogo se lee una vez, se valida (`features/inventory/data/dto.ts`) y se comparte. Las demás listas se consultan por página con `useQuery`.
- Un cambio se guarda primero en el servidor; la pantalla muestra lo que este confirmó.
- Los permisos en pantalla solo ocultan acciones. Quien autoriza es la API.

## Calidad

- Unitarias (Vitest, `src/**/*.test.ts`): dominio, contratos y cliente.
- E2E (Playwright, `e2e/`): navegador, API y SQL Server reales. Cada ejecución **borra y vuelve a crear** la base `MarketDunas_E2E`; no usa la de desarrollo. Levanta su propia API (5081) y su propio frontend (5174). Si se cambió el backend, hay que cerrar la API de desarrollo para que se pueda compilar.
  - `views/`: consulta, teclado, accesibilidad y anchos de 320 a 1920 px. Los valores extremos se prueban reemplazando la respuesta de la API solo dentro de la prueba.
  - `flows/`: registran datos en pantalla y comprueban en la API lo que quedó guardado.
- axe-core cubre las reglas WCAG A/AA automatizables. **No sustituye una auditoría de accesibilidad.**
- No hay Content-Security-Policy ni cabeceras de seguridad: corresponden al servidor que sirva `dist/` (pendiente para el despliegue).
