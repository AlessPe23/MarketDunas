# MarketDunas · Backend

API de ASP.NET Core (.NET 10), Entity Framework Core 10 y SQL Server. Un solo proyecto dividido en módulos: `Access`, `Catalog`, `CatalogImport`, `Inventory`, `Forecasting`, `Suggestions` y `Dashboard`.

SQL Server es la única fuente de datos de la aplicación. La API solo arranca en desarrollo o pruebas y solo acepta conexiones del mismo equipo (`Infrastructure/Security/LocalDevelopmentOnly.cs`) mientras no se definan los perfiles de acceso (D9) y el alojamiento con HTTPS (D17).

## Preparación

Requiere el SDK de .NET 10 y una instancia local de SQL Server. Ejecutar todo desde `src/api`.

```powershell
dotnet tool restore
dotnet user-secrets --project MarketDunas.Api set "ConnectionStrings:MarketDunas" "Server=localhost;Database=MarketDunas_Dev;Integrated Security=True;Encrypt=True;TrustServerCertificate=True"
dotnet ef database update --project MarketDunas.Api
dotnet run --project MarketDunas.Api
```

La API queda en `http://localhost:5080` y `npm run dev`, en `src/web`, le reenvía `/api`. `TrustServerCertificate` es aceptable solo contra la instancia local.

La base se crea con seis unidades de medida (`und`, `kg`, `l`, `paq`, `caja`, `doc`) y sin productos ni cuentas. La primera cuenta se crea en el navegador al abrir la aplicación; no existe ninguna cuenta ni contraseña predeterminada.

## Migraciones

| Migración | Tablas |
|---|---|
| `InitialAccess` | `User`, `Role`, `UserRole` |
| `InitialCatalog` | `Category`, `Supplier`, `UnitOfMeasure`, `Product` |
| `AccessPermissionsAndPresentation` | `RolePermission`; columna `Product.Presentation`; unidades iniciales |
| `InventoryReceipts` | `GoodsReceipt`, `GoodsReceiptLine`, `StockBalance`, `StockMovement` |
| `ForecastStorage` | `ForecastRun`, `DemandForecast`, `ForecastMetric` |
| `PurchaseSuggestions` | `SuggestionRequest`, `PurchaseSuggestion`, `SuggestionDecision` |
| `InventoryAdjustments` | `StockAdjustment`, `StockAdjustmentLine`; origen y corrección en `StockMovement`; cuatro disparadores |
| `BarcodesSessionsAndAudit` | `ProductBarcode`, `UserSession`, `AuditEntry` (con disparador de inmutabilidad); índice de `StockMovement` por fecha |

## Pruebas

```powershell
dotnet test --solution MarketDunas.slnx
```

Las de integración crean una base `MarketDunas_Test_<identificador>` en `localhost` con las migraciones y la eliminan al terminar. No usan `MarketDunas_Dev`. Otro servidor: variable `MARKETDUNAS_TEST_SERVER`.

## Contrato (`/api/v1`)

Todas las rutas exigen sesión, salvo las de entrada. Las operaciones que modifican datos exigen además la cabecera `X-MarketDunas` y, según el caso, un permiso.

| Método y ruta | Uso | Permiso |
|---|---|---|
| `GET /auth/session`, `POST /auth/setup`, `POST /auth/login` | Estado de la sesión, primera cuenta (solo si no hay ninguna) e inicio de sesión | Público |
| `POST /auth/logout`, `POST /auth/password` | Cerrar sesión y cambiar la contraseña propia | Sesión |
| `GET, POST /users`, `PUT /users/{id}`, `POST /users/{id}/password` | Cuentas | `access.manage` |
| `GET, POST /roles`, `PUT /roles/{id}`, `GET /permissions` | Roles y permisos | `access.manage` |
| `GET /inventory/catalog?includeInactive=` | Catálogo con existencias, para las pantallas | Sesión |
| `GET /products`, `GET /products/{id}` | Lista paginada con filtros y un producto | Sesión |
| `POST /products`, `PUT /products/{id}`, `POST /products/{id}/activate`, `…/deactivate` | Mantener productos; las tres últimas exigen `version` | `catalog.manage` |
| `GET, POST /categories`, `/suppliers`, `/units`; `PUT …/{id}` | Datos de apoyo | `catalog.manage` para modificar |
| `POST /catalog-imports/preview`, `POST /catalog-imports?fileHash=&fileName=` | Revisar un Excel y registrarlo | `catalog.import` |
| `GET /goods-receipts?supplierId=&from=&to=`, `GET /stock-movements?productId=&kind=&from=&to=` | Entradas e historial | Sesión |
| `POST /goods-receipts` | Registrar mercadería recibida | `inventory.receive` |
| `GET /stock-adjustments?status=&reason=`, `GET /stock-adjustments/{id}` | Solicitudes y su detalle con vista previa; los borradores, solo su autor | Sesión |
| `POST /stock-adjustments`, `PUT /stock-adjustments/{id}`, `PUT, DELETE …/{id}/lines/{productId}`, `POST …/{id}/submit`, `…/discard` | Preparar y presentar lo propio | `inventory.adjust` |
| `POST /stock-adjustments/{id}/authorize`, `…/reject` | Decidir lo que presentó otra cuenta | `inventory.authorize` |
| `GET /stock-differences?reason=` | Diferencias de un motivo | Sesión |
| `GET /stock-reconciliation` | Existencias que no coinciden con sus movimientos | `inventory.authorize` |
| `GET /forecasts/status` | Estado del motor predictivo | Sesión |
| `GET /purchase-suggestions?decided=&search=&sort=`, `GET /purchase-suggestions/{id}` | Sugerencias y decisiones; `sort`: `date`, `-date`, `name`, `-name` | Sesión |
| `GET /purchase-suggestions/pending` | `id` y `productId` de todas las pendientes, sin paginar | Sesión |
| `POST /purchase-suggestions/requests`, `POST /purchase-suggestions/{id}/decision` | Solicitar y decidir | `suggestions.manage` |
| `GET /audit-log?type=&entityId=&from=&to=` | Historial de cambios completo | `access.manage` |
| `GET /dashboard` | Indicadores calculados en SQL Server | Sesión |

- Importes y cantidades son texto decimal (2 y 3 decimales). Un número JSON o más decimales se rechazan; nunca se redondea.
- Los campos desconocidos se rechazan. Los errores usan `ProblemDetails` con `code` estable y, si corresponde, `errors` por campo.
- `clientRequestId` hace que repetir una entrada o una solicitud no la duplique.

- Las listas paginadas aceptan `page` y `pageSize` (hasta 200) y devuelven `items`, `page`, `pageSize` y `total`. `from` y `to` son días de Perú (`AAAA-MM-DD`), ambos incluidos.

## Códigos de barras

`Product.Code` es el SKU interno. Los códigos de barras van aparte, en `ProductBarcode`: un producto puede tener ninguno, uno o varios (hasta 20), y cada código pertenece a un solo producto. En la API son la lista `barcodes`; al editar, enviarla reemplaza todos los códigos y omitirla los conserva. Cada código identifica un producto, sin convertir cajas o paquetes a unidades: esa regla se definirá con ventas.

Los códigos se guardan tal como llegan, con sus espacios, tanto al importar como al editar un producto. Su clase se calcula (`Barcode.Classify`) y se puede filtrar en el catálogo:

- **GS1:** 8, 12, 13 o 14 dígitos con dígito de control correcto.
- **Interno:** cualquier otro formato, o un prefijo que GS1 reserva para uso interno (02, 04, 20 a 29; en 8 dígitos, 0 y 2).
- **Dígito no GS1:** tiene la longitud de un GS1, pero el último dígito no coincide. Se acepta, porque puede ser interno, y queda identificado.

## Sesiones e historial

- La cookie lleva el identificador de una fila de `UserSession`, que se comprueba en cada solicitud. Cerrar sesión, cambiar o restablecer la contraseña y desactivar la cuenta la cierran en el servidor. Las cookies anteriores a este cambio obligan a entrar otra vez.
- `MarketDunasDbContext.SaveChangesAsync` registra en `AuditEntry` los cambios de productos, cuentas y roles, en la misma transacción. Un cambio hecho con SQL directo o con `ExecuteUpdate` no queda registrado. De una contraseña solo consta que cambió. Categorías, proveedores y unidades no se registran.
- **Acceso al historial (provisional, revisar con D9):** solo lo consulta, completo, quien tiene `access.manage`; hoy, el rol «Administrador». El rol «Encargado» no tiene acceso. No darle ese permiso mientras no se definan los perfiles.
- La migración `BarcodesSessionsAndAudit` no se revierte si ya hay códigos de barras o historial.

## Existencias

Una existencia solo cambia con un movimiento que tiene origen: una recepción o una solicitud autorizada. Movimiento y saldo se guardan en una transacción. La base impide saldos negativos, movimientos editados o borrados y ejecuciones sin autorización, también desde SQL directo.

**Carga inicial y ajustes (D11).** Un producto sin contar no tiene saldo («Sin dato», distinto de cero) y no admite entradas hasta que se autorice su carga inicial, que es única. Una cuenta con `inventory.adjust` prepara y presenta; otra con `inventory.authorize` autoriza o rechaza. Nadie decide lo que solicitó, aunque tenga ambos permisos. Autorizar aplica todo o nada, una sola vez; rechazar exige una observación y no cambia nada.

| Motivo | Se envía | Saldo que quedaría |
|---|---|---|
| `carga_inicial`, `diferencia_conteo` | `countedQuantity` | Lo contado |
| `merma`, `deterioro` (observación obligatoria) | `lostQuantity` | Saldo menos lo perdido |
| `error_registro` | `correctedMovementId`, `correctQuantity` (sin signo) | Saldo con el movimiento original corregido |

- `registeredQuantity` es el saldo al anotar, `correctedQuantity` el saldo que quedaría y `difference` lo que se suma. Si el saldo cambia antes de autorizar, a mermas y correcciones se les aplica la misma diferencia sobre el saldo vigente.
- Un conteo con movimientos posteriores no se aplica (`count_outdated`): se rechaza y se cuenta de nuevo.
- Una merma o un error que un conteo posterior ya absorbió no se aplica otra vez (`already_counted`).
- Una diferencia de conteo tiene la causa sin confirmar y nunca se convierte sola en merma ni deterioro. Mientras no se registren ventas, un faltante puede incluirlas; al implementarlas hará falta un conteo general.
- La migración `InventoryAdjustments` se detiene si ya hay existencias o movimientos, y no se revierte si ya hay solicitudes.

## Importación del Excel

Se hace desde **Catálogo → Importar desde Excel**. Primero se revisa sin guardar y después se confirma el mismo archivo (se compara su huella). No se importan existencias, costos ni márgenes. De un SKU ya registrado solo se completa el código de barras si no tiene ninguno, con el valor exacto del archivo, incluidos sus espacios; lo demás no cambia. Un código de barras inválido, repetido en el archivo o de otro producto no se importa y se avisa. En el historial quedan el nombre del archivo, su huella, quién lo importó y los totales. El archivo no se guarda en ninguna parte y **no debe copiarse al repositorio, que es público**.

Se cuenta por `kg` lo que termina en «X KG» sin número; el resto, por `und`. Ampliar las unidades: **Catálogo → Unidades**, o `POST /units`. Un producto con movimientos ya no puede cambiar de unidad.

## Conexión futura con Python

El contrato es `Modules/Forecasting/ForecastContract.cs` (`IForecastProvider`). Los módulos solo dependen de él y no saben cómo se genera un pronóstico. La implementación actual, `StoredForecastProvider`, lee `ForecastRun`, `DemandForecast` y `ForecastMetric`; con esas tablas vacías responde `not_integrated` y ninguna pantalla muestra demanda ni cantidades.

Sin decidir todavía entre las dos opciones (D4):

- **Por lote:** el proceso de Python escribe una corrida completa en esas tablas. No cambia nada más.
- **Servicio (FastAPI):** se agrega otra implementación de `IForecastProvider` y se cambia su registro en `Modules/Suggestions/SuggestionEndpoints.cs`.

En ambos casos, una corrida lleva nombre y versión del modelo, fecha de generación, producto, periodo, demanda estimada, estado y métricas. La cantidad sugerida seguirá vacía (`regla_pendiente`) hasta definir la regla (D16).

## Respaldo y recuperación

```powershell
sqlcmd -S localhost -E -C -Q "BACKUP DATABASE MarketDunas_Dev TO DISK = N'MarketDunas_Dev.bak' WITH INIT, CHECKSUM"
sqlcmd -S localhost -E -C -Q "RESTORE VERIFYONLY FROM DISK = N'MarketDunas_Dev.bak' WITH CHECKSUM"
```

El archivo queda en la carpeta de respaldos predeterminada de la instancia. Para recuperar, con la API detenida:

```powershell
sqlcmd -S localhost -E -C -Q "ALTER DATABASE MarketDunas_Dev SET SINGLE_USER WITH ROLLBACK IMMEDIATE; RESTORE DATABASE MarketDunas_Dev FROM DISK = N'MarketDunas_Dev.bak' WITH REPLACE, CHECKSUM; ALTER DATABASE MarketDunas_Dev SET MULTI_USER"
```

`RESTORE … WITH REPLACE` sustituye todo lo registrado después del respaldo.

## Decisiones pendientes que limitan este código

| Módulo | Falta | Efecto |
|---|---|---|
| Ventas y pagos | D8 | Sin tablas ni rutas. No hay cifras de ventas ni de rotación, y nada descuenta existencias |
| Usuarios | D9 | Permisos disponibles, pero sin perfiles definitivos: solo existe «Administrador» |
| Peticiones no atendidas | D12 | Sin tabla ni rutas |
| Vencimientos | D13 | Sin lotes ni fechas |
| Comprobantes | D14 | Sin emisión |
| Anulaciones y devoluciones | D19 | Sin rutas |
| Caja | D20 | Sin tablas ni rutas |
| Producto desactivado en una operación en curso | D21 | Hoy una entrada con un producto inactivo se rechaza |
| Predicción | D3, D4, D15 | Contrato y tablas listos; sin modelo |
| Cantidad sugerida | D16 | Nunca se calcula |

Las longitudes de texto y el rechazo de precios negativos son criterios técnicos, no reglas de negocio aprobadas.
