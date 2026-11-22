[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
$stateFile=Join-Path $PSScriptRoot '.runtime/processes.json'
if(!(Test-Path -LiteralPath $stateFile -PathType Leaf)){Write-Host 'No recorded demo processes.';return}
$state=Get-Content -LiteralPath $stateFile -Raw | ConvertFrom-Json
$unverified=$false
foreach($entry in @($state.web,$state.api)) {
    if(!$entry -or $entry.name -notin @('node','dotnet') -or $entry.pid -le 0){$unverified=$true;continue}
    $proc=Get-Process -Id ([int]$entry.pid) -ErrorAction SilentlyContinue
    if(!$proc){continue}
    try {$same=$proc.ProcessName -eq $entry.name -and $proc.StartTime.ToUniversalTime().Ticks -eq [long]$entry.startedTicks}catch{$same=$false}
    if(!$same){Write-Warning "Process $($entry.pid) identity changed; it was not stopped.";$unverified=$true;continue}
    Stop-Process -Id $proc.Id -ErrorAction Stop
}
if($unverified){throw 'State retained because one process could not be verified. Inspect it manually.'}
Remove-Item -LiteralPath $stateFile
Write-Host 'Recorded demo processes stopped.'
