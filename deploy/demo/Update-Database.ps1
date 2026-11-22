[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][string]$Server,
    [Parameter(Mandatory=$true)][string]$Database,
    [switch]$ConfirmDevelopmentTarget
)
$ErrorActionPreference='Stop'
if(!$ConfirmDevelopmentTarget){throw 'Confirm the known Development/Demo target with -ConfirmDevelopmentTarget; this script never targets an unknown environment.'}
if($env:COMPUTERNAME -ne 'DESKTOP-6BCK795' -or $Server -ne 'DESKTOP-6BCK795' -or $Database -ne 'HamgamERP'){throw 'This script is scoped to the independently verified local Development/Demo target DESKTOP-6BCK795 / HamgamERP.'}
if($Server -notmatch '^[A-Za-z0-9_-]+(\\[A-Za-z0-9_-]+)?$' -or $Database -notmatch '^[A-Za-z0-9_-]{1,120}$'){throw 'Use an explicit local SQL Server instance and database name.'}
$sqlcmd=(Get-Command sqlcmd -ErrorAction Stop).Source
$dotnet=(Get-Command dotnet -ErrorAction Stop).Source
$hostName=(& $sqlcmd -S $Server -d master -E -C -b -h -1 -W -Q "SET NOCOUNT ON; SELECT CONVERT(nvarchar(128),SERVERPROPERTY('MachineName'));" | Out-String).Trim()
if($LASTEXITCODE -ne 0 -or $hostName -ne $env:COMPUTERNAME){throw 'SQL Server is not the verified local computer; no changes made.'}
$target=(& $sqlcmd -S $Server -d $Database -E -C -b -h -1 -W -Q 'SET NOCOUNT ON; SELECT DB_NAME();' | Out-String).Trim()
if($LASTEXITCODE -ne 0 -or $target -ne $Database){throw 'Database identity could not be confirmed; no changes made.'}
$dir=(& $sqlcmd -S $Server -d master -E -C -b -h -1 -W -Q "SET NOCOUNT ON; SELECT CONVERT(nvarchar(4000),SERVERPROPERTY('InstanceDefaultBackupPath'));" | Out-String).Trim()
if($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($dir) -or ![System.IO.Path]::IsPathRooted($dir)){throw 'A local SQL Server backup path is unavailable; no changes made.'}
$backup=Join-Path $dir ($Database+'_before_demo_'+[guid]::NewGuid().ToString('N')+'.bak')
$escapedBackup=$backup.Replace("'","''")
$backupQuery="BACKUP DATABASE [$Database] TO DISK=N'$escapedBackup' WITH CHECKSUM, COMPRESSION; RESTORE VERIFYONLY FROM DISK=N'$escapedBackup' WITH CHECKSUM;"
& $sqlcmd -S $Server -d master -E -C -b -Q $backupQuery
if($LASTEXITCODE -ne 0){throw 'Backup or verification failed; no migration was attempted.'}
Write-Host "Verified backup: $backup"
$repo=(Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
$temp=Join-Path $env:TEMP ('HamgamDemoMigrations_'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $temp | Out-Null
$modules=@(
    @{Name='party';Project='src/Modules/Party/Hamgam.Party';Context='PartyDbContext'},
    @{Name='product';Project='src/Modules/Product/Hamgam.Product';Context='ProductDbContext'},
    @{Name='inventory';Project='src/Modules/Inventory/Hamgam.Inventory';Context='InventoryDbContext'},
    @{Name='sales';Project='src/Modules/Sales/Hamgam.Sales';Context='SalesOrderPersistenceContext'},
    @{Name='fulfillment';Project='src/Modules/Fulfillment/Hamgam.Fulfillment';Context='FulfillmentDbContext'}
)
Push-Location $repo
try {
    foreach($module in $modules){
        $file=Join-Path $temp ($module.Name+'.sql')
        & $dotnet ef migrations script --idempotent --project $module.Project --context $module.Context --output $file
        if($LASTEXITCODE -ne 0){throw "Could not generate $($module.Name) migration script; nothing was applied."}
        $content=Get-Content -LiteralPath $file -Raw
        if($content -match '(?im)^\s*(DROP\s+(TABLE|SCHEMA)|TRUNCATE\s+TABLE|DELETE\s+FROM|ALTER\s+TABLE[^\r\n]*\bDROP\s+COLUMN)\b'){throw "Potentially destructive statement in $file; review and migrate manually. No script was applied."}
    }
    foreach($module in $modules){
        $history="IF OBJECT_ID(N'[$($module.Name)].[__EFMigrationsHistory]',N'U') IS NOT NULL SELECT N'$($module.Name)' AS Module, [MigrationId] FROM [$($module.Name)].[__EFMigrationsHistory] ORDER BY [MigrationId];"
        & $sqlcmd -S $Server -d $Database -E -C -b -Q $history
        if($LASTEXITCODE -ne 0){throw "Could not inspect $($module.Name) migration history; no script was applied."}
    }
    foreach($module in $modules){
        $file=Join-Path $temp ($module.Name+'.sql');Write-Host "Applying reviewed $($module.Name) script to $Server / $Database"
        & $sqlcmd -S $Server -d $Database -E -C -I -b -i $file
        if($LASTEXITCODE -ne 0){throw "Migration stopped at $($module.Name). Earlier scripts may have committed; inspect history and restore/repair using the verified backup."}
    }
    Write-Host "Update commands completed. Inspect schema histories and application readiness; generated SQL retained at $temp."
} finally { Pop-Location }
