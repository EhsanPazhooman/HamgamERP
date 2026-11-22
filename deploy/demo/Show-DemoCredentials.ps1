[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
$file=Join-Path $PSScriptRoot '.runtime/credentials.json'
if(!(Test-Path -LiteralPath $file -PathType Leaf)){throw 'Run Initialize-DemoIdentity.ps1 -EnableLocalDemo first.'}
$credential=Get-Content -LiteralPath $file -Raw | ConvertFrom-Json
$secure=$credential.encryptedPassword | ConvertTo-SecureString
$plain=(New-Object System.Net.NetworkCredential('', $secure)).Password
try {Write-Host "Development-only demo user: $($credential.username)";Write-Host "Password: $plain"}finally{$plain=$null;$secure=$null}
