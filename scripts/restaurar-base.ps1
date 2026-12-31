<#
.SYNOPSIS
  Restaura el respaldo de desarrollo de MarketDunas en la instancia local de SQL Server, con un nombre propio.
.DESCRIPTION
  Usa la cuenta de Windows de quien lo ejecuta, que debe administrar la instancia. No guarda contraseñas.
  Nunca reemplaza una base existente ni usa el nombre MarketDunas_Dev.
.EXAMPLE
  powershell -ExecutionPolicy Bypass -File scripts\restaurar-base.ps1 -Respaldo C:\MarketDunas_BK\MarketDunas_Companero_D11_20261230.bak
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $Respaldo,
    [string] $Base = 'MarketDunas_Dev_Companero',
    [string] $Servidor = 'localhost',
    [string] $Sha256
)
$ErrorActionPreference = 'Stop'

if ($Base -notmatch '^[A-Za-z][A-Za-z0-9_]{0,99}$') { throw 'El nombre de la base solo admite letras, números y guion bajo.' }
if ($Base -in 'MarketDunas_Dev', 'MarketDunas_E2E', 'master', 'model', 'msdb', 'tempdb') { throw "«$Base» está reservado. Elige otro nombre." }
if (-not (Test-Path -LiteralPath $Respaldo -PathType Leaf)) { throw "No existe el archivo «$Respaldo»." }
$Respaldo = (Resolve-Path -LiteralPath $Respaldo).ProviderPath

$huella = (Get-FileHash -LiteralPath $Respaldo -Algorithm SHA256).Hash
Write-Host "Base destino: $Base en $Servidor (se crea nueva; no se reemplaza ninguna)."
Write-Host "SHA-256: $huella"
if ($Sha256 -and $huella -ne $Sha256.Trim()) { throw 'La huella no coincide: el archivo está incompleto o no es el correcto. Descárgalo otra vez.' }

$conexion = New-Object System.Data.SqlClient.SqlConnection "Server=$Servidor;Database=master;Integrated Security=true;Encrypt=true;TrustServerCertificate=true"
function Invoke-Consulta([string] $Sql, [hashtable] $Valores = @{}) {
    $comando = $conexion.CreateCommand()
    $comando.CommandText = $Sql
    $comando.CommandTimeout = 600
    foreach ($nombre in $Valores.Keys) { [void] $comando.Parameters.AddWithValue($nombre, $Valores[$nombre]) }
    $tabla = New-Object System.Data.DataTable
    $lector = $comando.ExecuteReader()
    try { $tabla.Load($lector) } finally { $lector.Dispose() }
    , $tabla
}

try {
    $conexion.Open()
    $instancia = (Invoke-Consulta "SELECT CONVERT(int, SERVERPROPERTY('ProductMajorVersion')) AS Version, CONVERT(nvarchar(400), SERVERPROPERTY('InstanceDefaultDataPath')) AS Datos, CONVERT(nvarchar(400), SERVERPROPERTY('InstanceDefaultLogPath')) AS Registro").Rows[0]
    if ((Invoke-Consulta 'SELECT DB_ID(@base) AS Id' @{ '@base' = $Base }).Rows[0].Id -isnot [DBNull]) {
        throw "Ya existe la base «$Base». Este script no reemplaza bases: usa otro nombre con -Base."
    }

    try { $cabecera = (Invoke-Consulta 'RESTORE HEADERONLY FROM DISK = @archivo' @{ '@archivo' = $Respaldo }).Rows[0] }
    catch { throw "SQL Server no puede leer «$Respaldo». Cópialo a una carpeta que el servicio pueda leer, como C:\MarketDunas_BK. Detalle: $($_.Exception.Message)" }
    if ($cabecera.SoftwareVersionMajor -gt $instancia.Version) {
        throw "El respaldo es de SQL Server $($cabecera.SoftwareVersionMajor).x y esta instancia es $($instancia.Version).x. Se necesita la misma versión o una posterior."
    }

    [void] (Invoke-Consulta 'RESTORE VERIFYONLY FROM DISK = @archivo WITH CHECKSUM' @{ '@archivo' = $Respaldo })
    Write-Host 'Respaldo íntegro.'

    # Los nombres lógicos salen del propio respaldo; las rutas, de esta instancia.
    $valores = @{ '@archivo' = $Respaldo }
    $mover = @()
    foreach ($archivo in (Invoke-Consulta 'RESTORE FILELISTONLY FROM DISK = @archivo' @{ '@archivo' = $Respaldo }).Rows) {
        $n = $mover.Count
        $ruta = if ($archivo.Type -eq 'L') { Join-Path $instancia.Registro "${Base}_$n.ldf" } else { Join-Path $instancia.Datos "${Base}_$n.mdf" }
        $valores["@logico$n"] = $archivo.LogicalName
        $valores["@fisico$n"] = $ruta
        $mover += "MOVE @logico$n TO @fisico$n"
        Write-Host "$($archivo.LogicalName) -> $ruta"
    }
    [void] (Invoke-Consulta "RESTORE DATABASE [$Base] FROM DISK = @archivo WITH CHECKSUM, $($mover -join ', ')" $valores)

    $estado = (Invoke-Consulta 'SELECT state_desc AS Estado FROM sys.databases WHERE name = @base' @{ '@base' = $Base }).Rows[0].Estado
    if ($estado -ne 'ONLINE') { throw "La base quedó en estado $estado." }
    [void] (Invoke-Consulta "DBCC CHECKDB ([$Base]) WITH NO_INFOMSGS")
    $resumen = (Invoke-Consulta "SELECT (SELECT COUNT(*) FROM [$Base].dbo.Product) AS Productos, (SELECT COUNT(*) FROM [$Base].dbo.Category) AS Categorias, (SELECT COUNT(*) FROM [$Base].dbo.UnitOfMeasure) AS Unidades, (SELECT COUNT(*) FROM [$Base].dbo.[Role]) AS Roles, (SELECT COUNT(*) FROM [$Base].dbo.[User]) AS Cuentas, (SELECT MAX(MigrationId) FROM [$Base].dbo.__EFMigrationsHistory) AS UltimaMigracion").Rows[0]
    $resumen | Format-List Productos, Categorias, Unidades, Roles, Cuentas, UltimaMigracion
    Write-Host "Restauración terminada: $Base en $Servidor."
}
finally { $conexion.Dispose() }
