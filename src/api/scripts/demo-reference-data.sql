-- DATOS 100 % SINTÉTICOS, solo para desarrollo local. No provienen del minimarket ni definen sus unidades,
-- categorías o proveedores. No se ejecuta automáticamente. No agrega productos ni existencias.
-- Uso (desde src/api): sqlcmd -S localhost -E -C -d MarketDunas_Dev -f 65001 -i scripts/demo-reference-data.sql
-- Se puede repetir: solo agrega lo que falte.
SET NOCOUNT ON;
SET XACT_ABORT ON;

IF DB_NAME() NOT LIKE N'MarketDunas[_]Dev' AND DB_NAME() NOT LIKE N'MarketDunas[_]Test[_]%'
    THROW 50000, N'Este script solo se ejecuta en MarketDunas_Dev o en una base de pruebas.', 1;

BEGIN TRANSACTION;

INSERT INTO [UnitOfMeasure] ([Code], [Name], [Symbol], [AllowsFractions])
SELECT demo.[Code], demo.[Name], demo.[Symbol], demo.[AllowsFractions]
FROM (VALUES (N'und', N'Unidad', N'und', 0), (N'kg', N'Kilogramo', N'kg', 1)) AS demo ([Code], [Name], [Symbol], [AllowsFractions])
WHERE NOT EXISTS (SELECT 1 FROM [UnitOfMeasure] AS existing WHERE existing.[Code] = demo.[Code]);

INSERT INTO [Category] ([Name])
SELECT demo.[Name]
FROM (VALUES (N'Categoría Demo A'), (N'Categoría Demo B')) AS demo ([Name])
WHERE NOT EXISTS (SELECT 1 FROM [Category] AS existing WHERE existing.[Name] = demo.[Name]);

INSERT INTO [Supplier] ([Name], [LeadTimeDays], [IsActive])
SELECT demo.[Name], NULL, 1
FROM (VALUES (N'Proveedor Demo Uno'), (N'Proveedor Demo Dos')) AS demo ([Name])
WHERE NOT EXISTS (SELECT 1 FROM [Supplier] AS existing WHERE existing.[Name] = demo.[Name]);

COMMIT TRANSACTION;
