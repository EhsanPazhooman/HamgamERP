[CmdletBinding()]
param([switch]$EnableLocalDemo)
$ErrorActionPreference='Stop'
if(!$EnableLocalDemo){throw 'Pass -EnableLocalDemo to explicitly create an isolated Development-only login.'}
if($env:OS -ne 'Windows_NT'){throw 'The demo credential requires Windows user-scoped DPAPI.'}
$dir=Join-Path $PSScriptRoot '.runtime';$file=Join-Path $dir 'credentials.json'
if(Test-Path -LiteralPath $file){throw 'A demo credential already exists; it will not be overwritten.'}
New-Item -ItemType Directory -Path $dir -Force | Out-Null
$bytes=New-Object byte[] 32;$rng=[System.Security.Cryptography.RandomNumberGenerator]::Create()
try {$rng.GetBytes($bytes)}finally{$rng.Dispose()}
$password=[Convert]::ToBase64String($bytes)
try {$secure=ConvertTo-SecureString $password -AsPlainText -Force;$encrypted=ConvertFrom-SecureString $secure
    @{username='demo-user';encryptedPassword=$encrypted} | ConvertTo-Json | Set-Content -LiteralPath $file -Encoding UTF8
}finally{[Array]::Clear($bytes,0,$bytes.Length);$password=$null;$secure=$null}
Write-Host 'Development-only credential created and encrypted for this Windows user. Run Show-DemoCredentials.ps1 locally to view it.'
Write-Host 'This does not create Company, Product, Warehouse, relationship, inventory, policy or other business records.'
