# MarketDunas · Backend

API de ASP.NET Core (.NET 10), Entity Framework Core 10 y SQL Server. Un solo proyecto dividido en módulos.

**Estado: primera fase.** Catálogo de productos funcional y persistencia inicial de usuarios y roles. **No hay inicio de sesión ni permisos**, por lo que la API solo arranca en desarrollo o pruebas y solo acepta conexiones del mismo equipo (`Infrastructure/Security/LocalDevelopmentOnly.cs`).

## Preparación

Requiere el SDK de .NET 10 y una instancia local de SQL Server. Ejecutar todo desde `src/api`.

```powershell
dotnet tool restore
dotnet user-secrets --project MarketDunas.Api set "ConnectionStrings:MarketDunas" "Server=localhost;Database=MarketDunas_Dev;Integrated Security=True;Encrypt=True;TrustServerCertificate=True"
dotnet ef database update --project MarketDunas.Api
dotnet run --project MarketDunas.Api
```

La API queda en `http://localhost:5080`. `npm run dev` en `src/web` reenvía `/api` a esa dirección. `TrustServerCertificate` es aceptable solo contra la instancia local.

La base se crea vacía. Para registrar productos hace falta al menos una unidad de medida, y todavía no hay rutas para crearlas. `scripts/demo-reference-data.sql` agrega, solo si se ejecuta a mano, unidades, categorías y proveedores **ficticios**.

## Pruebas

```powershell
dotnet test --solution MarketDunas.slnx
```

Las de integración crean una base `MarketDunas_Test_<identificador>` en `localhost` con las migraciones y la eliminan al terminar. No usan `MarketDunas_Dev`. Otro servidor: variable `MARKETDUNAS_TEST_SERVER`.

## Contrato (`/api/v1`)

| Método y ruta | Uso |
|---|---|
| `GET /inventory/catalog` | Productos activos con la forma que lee `parseInventoryCatalog` en el frontend |
| `GET /products` | Lista paginada: `page`, `pageSize` (1 a 200), `sort` (`name`, `-name`, `code`, `-code`), `search`, `categoryId`, `supplierId`, `isActive` |
| `GET /products/{id}` | Un producto |
| `POST /products` | Registrar |
| `PUT /products/{id}` | Reemplazar los datos; exige `version` |
| `POST /products/{id}/deactivate` y `/activate` | Desactivar sin borrar y reactivar; exigen `{ "version": "…" }` |
| `GET /categories`, `GET /suppliers`, `GET /units` | Listas de apoyo |

```json
{
  "code": "DEMO-001", "name": "Producto Demo", "brand": null, "categoryId": null,
  "unitCode": "und", "supplierId": null, "purchasePrice": "2.00", "salePrice": "2.50"
}
```

- Los importes son texto decimal con hasta 2 decimales. Un número JSON o más decimales se rechazan; nunca se redondea.
- La respuesta agrega `id`, `isActive` y `version`. Los campos desconocidos se rechazan.
- `stock` siempre llega vacío: no hay existencias registradas y la pantalla muestra «Sin dato», no cero.
- Los errores usan `ProblemDetails` con `code` estable y, si corresponde, `errors` por campo:

| HTTP | `code` |
|---|---|
| 400 | `invalid_request`, `invalid_product`, `invalid_query` |
| 404 | `not_found`, `product_not_found` |
| 409 | `product_code_exists`, `product_changed` |
| 422 | `unknown_reference` |

## Decisiones pendientes que limitan este código

| ID | Qué falta | Efecto |
|---|---|---|
| D8 | IGV, afectación y redondeo | `Product` no tiene `TaxCategoryCode` |
| D9 | Usuarios, roles y permisos | Solo existen las tablas `User`, `Role` y `UserRole`, vacías. Sin cuentas predeterminadas ni inicio de sesión |
| D11 | Carga inicial, ajustes y conteos | Sin tablas ni rutas de existencias |

Las longitudes de texto (`CatalogLimits`) y el rechazo de precios negativos son criterios técnicos, no reglas de negocio aprobadas.
