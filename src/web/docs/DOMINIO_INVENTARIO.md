# Dominio de inventario

Documenta lo **implementado** en `src/features/inventory`. Las reglas aprobadas están en `CLAUDE.md`; el contrato, en `src/api/README.md`.

## Modelo (`domain/model.ts`)

```
UnitOfMeasure  { code, name, symbol, allowsFractions }
Category       { id, name }
Supplier       { id, name, leadTimeDays|null, isActive }
Product        { id, code, name, brand|null, presentation|null, categoryId|null, unitCode, supplierId|null,
                 purchasePrice|null, salePrice|null, isActive, version }
StockRecord    { productId, quantity, updatedAt }
InventoryItem  = vista de lectura (producto + categoría + unidad + proveedor + existencia)
```

- Cantidades y precios son **cadenas decimales** (3 y 2 decimales), nunca `Number`. Los cálculos usan BigInt (`shared/lib/decimal.ts`).
- **Sin dato ≠ cero.** Un producto sin movimientos no tiene `StockRecord`; «Agotado» es una existencia registrada de cero.
- Las fechas llegan en UTC y se muestran con la hora de Perú (`shared/lib/dates.ts`).

## Reglas

| Regla | Origen |
|---|---|
| Tres estados: En stock, Agotado y Sin dato | `domain/stock.ts` |
| No hay «Stock bajo»: falta definir a partir de qué cantidad (PR-04) | Pendiente |
| La existencia solo cambia con un movimiento: una entrada o una solicitud autorizada | Regla aprobada; la aplica el servidor |
| No hay existencias negativas | Regla aprobada; la aplica la base de datos |
| Ajustes, conteos y carga inicial (D11) | `features/adjustments/domain/model.ts`; reglas en `src/api/README.md` |
| Cantidad mayor que cero, hasta 3 decimales y solo si la unidad los admite | `domain/quantity.ts` y servidor |
| Búsqueda por nombre, código, marca y proveedor, sin tildes ni mayúsculas | Interfaz, `domain/query.ts` |

`readCatalog` rechaza una respuesta con datos incoherentes (duplicados, referencias inexistentes, decimales inválidos): es preferible un error visible a una cifra incorrecta.
