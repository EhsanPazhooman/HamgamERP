[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$OutputDirectory)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
$parent = Split-Path -Parent ([System.IO.Path]::GetFullPath($OutputDirectory))
if (!(Test-Path -LiteralPath $parent -PathType Container)) { throw 'Output parent directory must already exist.' }
if (Test-Path -LiteralPath $OutputDirectory) { throw 'Output directory already exists; choose a new empty destination.' }
$destination = [System.IO.Path]::GetFullPath($OutputDirectory)
New-Item -ItemType Directory -Path $destination | Out-Null
Push-Location $repo
try {
    dotnet build src/Host/Hamgam.ApiHost/Hamgam.ApiHost.csproj --no-restore -c Release
    if ($LASTEXITCODE -ne 0) { throw 'Backend build failed.' }
    $migrations = Join-Path $destination 'migrations'
    New-Item -ItemType Directory -Path $migrations | Out-Null
    $contexts = @(
        @{ Name='party'; Project='src/Modules/Party/Hamgam.Party'; Context='PartyDbContext' },
        @{ Name='product'; Project='src/Modules/Product/Hamgam.Product'; Context='ProductDbContext' },
        @{ Name='inventory'; Project='src/Modules/Inventory/Hamgam.Inventory'; Context='InventoryDbContext' },
        @{ Name='sales'; Project='src/Modules/Sales/Hamgam.Sales'; Context='SalesOrderPersistenceContext' },
        @{ Name='fulfillment'; Project='src/Modules/Fulfillment/Hamgam.Fulfillment'; Context='FulfillmentDbContext' }
    )
    foreach ($item in $contexts) {
        $file = Join-Path $migrations ($item.Name + '.sql')
        dotnet ef migrations script --idempotent --project $item.Project --context $item.Context --output $file
        if ($LASTEXITCODE -ne 0) { throw "Migration script generation failed: $($item.Name)" }
    }
    dotnet publish src/Host/Hamgam.ApiHost/Hamgam.ApiHost.csproj --no-restore -c Release -o (Join-Path $destination 'api')
    if ($LASTEXITCODE -ne 0) { throw 'Backend publish failed.' }
    Push-Location 'prototypes/g12-rtl'
    try { npm run build; if ($LASTEXITCODE -ne 0) { throw 'Frontend build failed.' }; Copy-Item -LiteralPath 'dist' -Destination (Join-Path $destination 'web') -Recurse }
    finally { Pop-Location }
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'README.md') -Destination $destination
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'environment.env.example') -Destination $destination
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'keycloak-settings.example.json') -Destination $destination
    Write-Host "Package prepared at $destination. Scripts have not been executed against a database."
} finally { Pop-Location }
