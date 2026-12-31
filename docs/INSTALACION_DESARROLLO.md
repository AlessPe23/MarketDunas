# Instalación para otro desarrollador

Guía para ejecutar MarketDunas en un equipo propio con Windows 10 u 11. Cada persona usa su propia base local: ninguna instalación se conecta a la base de otra.

Los comandos son para PowerShell. Salvo que se indique otra carpeta, se ejecutan en la raíz del repositorio.

## 1. Programas necesarios

| Programa | Versión | Instalación |
|---|---|---|
| Git | Reciente | `winget install --id Git.Git -e` |
| SDK de .NET | 10.0.405 o un parche posterior de 10.0.4xx (`src/api/global.json`) | `winget install --id Microsoft.DotNet.SDK.10 -e` |
| Node.js | 22.13 o superior; probado con 22.20 | `winget install --id OpenJS.NodeJS.22 -e` |
| SQL Server | 2022 o posterior | Sección 2 |
| Microsoft Edge | Solo para las pruebas del navegador | Incluido en Windows |

Cierra y vuelve a abrir PowerShell, y comprueba:

```powershell
git --version
dotnet --list-sdks
node --version
```

## 2. SQL Server

El respaldo es de SQL Server 2022, así que una versión anterior no puede restaurarlo.

```powershell
winget install --id Microsoft.SQLServer.2022.Developer -e
```

La edición Developer es gratuita, solo para desarrollo y pruebas. Durante la instalación:

- Instala el servicio **Motor de base de datos** con la **instancia predeterminada**. Así el servidor se llama `localhost`.
- En la configuración del motor, elige **autenticación de Windows** y pulsa **Agregar usuario actual** para administrar la instancia.

Si usas una instancia con nombre, por ejemplo Express, reemplaza `localhost` por `localhost\SQLEXPRESS` en el resto de la guía.

SQL Server Management Studio es opcional: `winget install --id Microsoft.SQLServerManagementStudio -e`.

## 3. Clonar el proyecto

```powershell
git clone --branch Alecho https://github.com/AlessPe23/MarketDunas.git
cd MarketDunas
```

La etiqueta `d11-estable` marca la versión del control de inventario, pero es anterior a esta guía. Trabaja con la rama `Alecho`.

## 4. Obtener el respaldo

El archivo `MarketDunas_Companero_D11_20261230.bak` se entrega por un canal privado, junto con su huella SHA-256. **Nunca lo subas a GitHub**: el repositorio es público y el archivo contiene el catálogo del minimarket.

Guárdalo en una carpeta que el servicio de SQL Server pueda leer. La carpeta Descargas no suele servir.

```powershell
New-Item -ItemType Directory C:\MarketDunas_BK
Move-Item "$HOME\Downloads\MarketDunas_Companero_D11_20261230.bak" C:\MarketDunas_BK
```

## 5. Restaurar la base

```powershell
powershell -ExecutionPolicy Bypass -File scripts\restaurar-base.ps1 -Respaldo C:\MarketDunas_BK\MarketDunas_Companero_D11_20261230.bak -Sha256 "HUELLA_RECIBIDA"
```

El script crea `MarketDunas_Dev_Companero`. Comprueba la huella y la integridad, lee los nombres lógicos del respaldo, usa las carpetas de datos de tu instancia y revisa la base restaurada. No reemplaza bases existentes ni acepta el nombre `MarketDunas_Dev`.

| Parámetro | Uso | Predeterminado |
|---|---|---|
| `-Respaldo` | Ruta del archivo `.bak` | Obligatorio |
| `-Base` | Nombre de la base que se crea | `MarketDunas_Dev_Companero` |
| `-Servidor` | Instancia de SQL Server | `localhost` |
| `-Sha256` | Huella esperada | Sin comparar |

Debe terminar con 2618 productos, 121 categorías, 6 unidades, 2 roles, 0 cuentas y la migración `20261230042345_InventoryAdjustments`. Si tu código trae migraciones posteriores al respaldo, aplícalas a tu base restaurada antes de abrir la aplicación (ver `src/api/README.md`).

<details>
<summary>Restaurar a mano desde SQL Server Management Studio</summary>

Primero mira los nombres lógicos (`LogicalName`) y las carpetas de tu instancia:

```sql
RESTORE VERIFYONLY FROM DISK = N'C:\MarketDunas_BK\MarketDunas_Companero_D11_20261230.bak' WITH CHECKSUM;
RESTORE FILELISTONLY FROM DISK = N'C:\MarketDunas_BK\MarketDunas_Companero_D11_20261230.bak';
SELECT SERVERPROPERTY('InstanceDefaultDataPath'), SERVERPROPERTY('InstanceDefaultLogPath');
```

Después restaura, reemplazando `<datos>` y `<registro>` por esas carpetas:

```sql
RESTORE DATABASE MarketDunas_Dev_Companero
FROM DISK = N'C:\MarketDunas_BK\MarketDunas_Companero_D11_20261230.bak'
WITH CHECKSUM,
     MOVE N'MarketDunas_Dev' TO N'<datos>\MarketDunas_Dev_Companero.mdf',
     MOVE N'MarketDunas_Dev_log' TO N'<registro>\MarketDunas_Dev_Companero_log.ldf';
```

</details>

## 6. Configurar la conexión

La cadena de conexión se guarda con .NET User Secrets, en tu perfil de Windows y fuera del repositorio:

```powershell
dotnet user-secrets --project src\api\MarketDunas.Api set "ConnectionStrings:MarketDunas" "Server=localhost;Database=MarketDunas_Dev_Companero;Integrated Security=True;Encrypt=True;TrustServerCertificate=True"
dotnet user-secrets --project src\api\MarketDunas.Api list
```

Usa tu cuenta de Windows, sin contraseña. `TrustServerCertificate` es aceptable solo con una instancia local.

- El repositorio no trae ninguna conexión predeterminada. Sin este paso, la API responde con error y registra «Falta la cadena de conexión».
- No hace falta `appsettings.Development.json` ni `.env`. El frontend no usa secretos, y encuentra la API en `http://localhost:5080` sin configurar nada.
- `.gitignore` ya excluye `appsettings.*.json`, `.env`, `secrets.json` y `*.bak`.

## 7. Instalar dependencias

```powershell
cd src\api
dotnet tool restore
dotnet restore MarketDunas.slnx
cd ..\web
npm ci
cd ..\..
```

## 8. Iniciar el sistema

Usa dos ventanas de PowerShell, ambas en la raíz del repositorio.

Backend, en `http://localhost:5080`:

```powershell
cd src\api
dotnet run --project MarketDunas.Api
```

Frontend, en `http://localhost:5173`:

```powershell
cd src\web
npm run dev
```

Abre <http://localhost:5173>. Para detener cada uno, pulsa `Ctrl+C` en su ventana.

## 9. Crear el primer administrador

El respaldo no trae cuentas. La primera vez aparece **Crear la primera cuenta**: escribe tu nombre, un usuario y una contraseña de al menos 10 caracteres que no contenga el usuario. No existe ninguna contraseña predeterminada.

Esa cuenta recibe el rol «Administrador», con todos los permisos. En **Accesos** puedes crear otras cuentas; el rol «Encargado» ya existe y solo puede contar y solicitar ajustes. Para probar el flujo de inventario hacen falta dos cuentas, porque nadie autoriza lo que solicitó.

Todos los productos aparecen como «Sin dato» hasta que se autorice su carga inicial. Es lo esperado.

## 10. Ejecutar las pruebas

Con el backend detenido:

```powershell
cd src\api
dotnet test --solution MarketDunas.slnx
cd ..\web
npm run typecheck
npm run lint
npm test
npm run test:e2e
cd ..\..
```

Las pruebas del servidor crean y eliminan su propia base. Las del navegador vuelven a crear `MarketDunas_E2E` en cada ejecución. Ninguna usa `MarketDunas_Dev_Companero`. Para una instancia con nombre, define antes `$env:MARKETDUNAS_TEST_SERVER` y `$env:MARKETDUNAS_E2E_SERVER`.

## 11. Actualizar el proyecto

Detén el backend y el frontend, y guarda tus cambios en un commit.

```powershell
git pull --ff-only
cd src\api
dotnet tool restore
dotnet restore MarketDunas.slnx
dotnet ef migrations list --project MarketDunas.Api
cd ..\web
npm ci
cd ..\..
```

Si alguna migración aparece como `(Pending)`, respalda tu base y aplícala. Se usa la conexión de la sección 6, así que comprueba antes con `dotnet user-secrets … list` que sea la tuya:

```powershell
cd src\api
dotnet ef database update --project MarketDunas.Api
cd ..\..
```

Si `git pull --ff-only` se detiene, tu rama tiene commits que no están en GitHub. Coordina antes de integrar.

## Problemas frecuentes

| Mensaje | Qué hacer |
|---|---|
| «SQL Server no puede leer…» | Mueve el respaldo a `C:\MarketDunas_BK` |
| «El respaldo es de SQL Server 16.x…» | Instala SQL Server 2022 o posterior |
| «Falta la cadena de conexión» | Repite la sección 6 |
| `Login failed` o «Error de inicio de sesión» | Agrega tu cuenta de Windows como administradora de la instancia |
| `Port 5173 is already in use` | Cierra el otro frontend. El puerto es fijo |
| No se puede compilar porque un archivo está en uso | Detén el backend |
