[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)]
    [ValidateSet('status','verify','provision','retire','rotate','admit')]
    [string]$Operation
)
$ErrorActionPreference='Stop'
# This development-only tool intentionally does not accept an arbitrary SQL target.
$target='DESKTOP-6BCK795'
$database='HamgamERP'
$configPath=Join-Path $env:ProgramData 'HamgamERP\customer-create-environment.txt'
if ([Environment]::MachineName -ine $target) { throw 'Unexpected machine; no operation performed.' }
$builder=New-Object System.Data.SqlClient.SqlConnectionStringBuilder
$builder['Data Source']=$target;$builder['Initial Catalog']=$database;$builder['Integrated Security']=$true;$builder['Encrypt']=$true;$builder['TrustServerCertificate']=$true
$connection=New-Object System.Data.SqlClient.SqlConnection($builder.ConnectionString)
try {
    $connection.Open()
    $command=$connection.CreateCommand()
    $command.CommandText="SELECT CONVERT(nvarchar(128),SERVERPROPERTY('MachineName')),DB_NAME(),CONVERT(nvarchar(128),SERVERPROPERTY('InstanceName'))"
    $reader=$command.ExecuteReader()
    try {
        if (!$reader.Read() -or $reader.GetString(0) -ine $target -or $reader.GetString(1) -cne $database -or !$reader.IsDBNull(2)) { throw 'Unexpected SQL target; no operation performed.' }
    } finally { $reader.Close() }
    $command.CommandText='SELECT [Generation],[Active] FROM [sales].[CustomerCreateEnvironment] WHERE [Id]=1'
    $reader=$command.ExecuteReader()
    try { $marker=$null;if($reader.Read()){$marker=[pscustomobject]@{Generation=$reader.GetGuid(0);Active=$reader.GetBoolean(1)}} } finally {$reader.Close()}
    $external=$null
    if(Test-Path -LiteralPath $configPath -PathType Leaf) {
        $raw=(Get-Content -LiteralPath $configPath -Raw).Trim()
        $parsed=[guid]::Empty
        if([guid]::TryParseExact($raw,'D',[ref]$parsed) -and $parsed -ne [guid]::Empty){$external=$parsed}
    }
    $matches=$null -ne $external -and $null -ne $marker -and $marker.Active -and $external -eq $marker.Generation
    Write-Output "Target: $target / $database"
    Write-Output "External identity: $(if($null -eq $external){'missing or invalid'}else{'present'})"
    Write-Output "Database marker: $(if($null -eq $marker){'absent'}elseif($marker.Active){'active'}else{'retired'})"
    Write-Output "Identity match: $matches"
    if($Operation -eq 'verify') {
        if(!$matches){throw 'Environment verification failed; recovery protocol must remain disabled.'}
        throw 'Environment activation remains disabled: file ACL and writer admission have not been verified.'
    }
    if($Operation -notin @('status','verify')) {
        throw 'Lifecycle mutation is disabled: protected external configuration, writer admission/drain and recoverable cross-store transition are not yet implemented.'
    }
} finally { $connection.Dispose() }
