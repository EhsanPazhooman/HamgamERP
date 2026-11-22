[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
$repo=(Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
$hostDir=Join-Path $repo 'src/Host/Hamgam.ApiHost'
$dll=Join-Path $hostDir 'bin/Debug/net10.0/Hamgam.ApiHost.dll'
if(!(Test-Path -LiteralPath $dll -PathType Leaf)){throw 'Build the API Host before initializing the Development demo.'}
$previous=[Environment]::GetEnvironmentVariable('ASPNETCORE_ENVIRONMENT','Process')
Push-Location $hostDir
try {
    $env:ASPNETCORE_ENVIRONMENT='Development'
    & dotnet $dll --initialize-demo-data
    if($LASTEXITCODE -ne 0){throw 'Demo data initialization failed; inspect the non-sensitive diagnostic above.'}
} finally {
    Pop-Location
    [Environment]::SetEnvironmentVariable('ASPNETCORE_ENVIRONMENT',$previous,'Process')
}
