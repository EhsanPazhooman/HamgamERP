[CmdletBinding()]
param([int]$ApiPort=5088,[int]$WebPort=4173,[switch]$LocalDemo,[switch]$InitializeData,[switch]$EnableCustomerCreateClosure)
$ErrorActionPreference='Stop'
if ($InitializeData -and !$LocalDemo) { throw 'Demo data initialization requires -LocalDemo.' }
if ($EnableCustomerCreateClosure -and !$LocalDemo) { throw 'Customer creation closure requires -LocalDemo.' }
if ($ApiPort -lt 1 -or $ApiPort -gt 65535 -or $WebPort -lt 1 -or $WebPort -gt 65535 -or $ApiPort -eq $WebPort) { throw 'Choose two distinct valid ports.' }
$repo=(Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
$runtime=Join-Path $PSScriptRoot '.runtime'
$stateFile=Join-Path $runtime 'processes.json'
if (Test-Path -LiteralPath $stateFile) { throw 'Demo state already exists. Run Stop-Demo.ps1 before restarting.' }
foreach($port in @($ApiPort,$WebPort)) {
    $listener=[System.Net.Sockets.TcpListener]::new([System.Net.IPAddress]::Loopback,$port)
    try { $listener.Start() } catch { throw "Loopback port $port is not available." } finally { $listener.Stop() }
}
$dotnet=(Get-Command dotnet -ErrorAction Stop).Source
$node=(Get-Command node -ErrorAction Stop).Source
Push-Location $repo
try {
    & $dotnet build 'src/Host/Hamgam.ApiHost/Hamgam.ApiHost.csproj' --no-restore -c Debug -v:q
    if($LASTEXITCODE -ne 0) { throw 'API build failed.' }
    Push-Location 'prototypes/g12-rtl'
    try { & npm run build; if($LASTEXITCODE -ne 0) { throw 'Frontend build failed.' } }
    finally { Pop-Location }
} finally { Pop-Location }
if ($InitializeData) {
    $initialize=Join-Path $PSScriptRoot 'Initialize-DemoData.ps1'
    if (!(Test-Path -LiteralPath $initialize -PathType Leaf)) { throw 'Demo data initializer is unavailable; no services were started.' }
    & $initialize
    if (!$?) { throw 'Demo data initialization failed; no services were started.' }
}
New-Item -ItemType Directory -Path $runtime -Force | Out-Null
$overrides=@{ASPNETCORE_ENVIRONMENT='Development';ASPNETCORE_URLS="http://127.0.0.1:$ApiPort";HAMGAM_DEMO_WEB_PORT="$WebPort";HAMGAM_DEMO_API_PORT="$ApiPort"}
$overrides['CheckpointA__CustomerCreateIntent__LocalClosureEnabled']="$($EnableCustomerCreateClosure.IsPresent)"
if($LocalDemo) {
    $credentialFile=Join-Path $runtime 'credentials.json'
    if(!(Test-Path -LiteralPath $credentialFile -PathType Leaf)){throw 'First run Initialize-DemoIdentity.ps1 -EnableLocalDemo as this Windows user.'}
    $credential=Get-Content -LiteralPath $credentialFile -Raw | ConvertFrom-Json
    $secure=$credential.encryptedPassword | ConvertTo-SecureString
    $password=(New-Object System.Net.NetworkCredential('', $secure)).Password
    if($credential.username -ne 'demo-user' -or $password.Length -lt 20){throw 'Invalid local demo credential.'}
    $overrides['HAMGAM_DEMO_AUTH_MODE']='local';$overrides['HAMGAM_DEMO_USERNAME']=$credential.username;$overrides['HAMGAM_DEMO_PASSWORD']=$password
    $prefix='CheckpointA__DevelopmentSecurity__';$mapping=$prefix+'Mappings__0__'
    $overrides[$prefix+'Enabled']='true';$overrides[$prefix+'Authority']='https://demo.hamgam.invalid/realm';$overrides[$prefix+'Audience']='hamgam-api'
    $overrides[$mapping+'Subject']='demo-user';$overrides[$mapping+'ActorId']='DEMO-ACTOR';$overrides[$mapping+'CompanyId']='HAMGAM-DEMO'
    $overrides[$mapping+'AdditionalGrantsOwnerApproved']='true'
    $actions=@('AllowCreate','AllowAccept','AllowDerive','AllowPrice','AllowCustomerMasterCreate','AllowCustomerMasterRead','AllowCustomerMasterMaintain','AllowProductCreate','AllowProductPriceRead','AllowProductPriceMaintain','AllowCustomerRead','AllowSalesRead','AllowCommit','AllowPlan','AllowDestination','AllowDeparture','AllowDepartureRead','AllowDelivery','AllowDeliveryRead','AllowReservationCreate','AllowReservationRelease','AllowReservationRead','AllowReservationPolicy','AllowShipmentRecord','AllowShipmentRead','AllowDirectSalesCreate','AllowDirectSalesMaintain','AllowCustomerReject','AllowFulfillmentCancel','AllowRelationshipInactivate','AllowRelationshipReactivate','AllowRelationshipRead','AllowSalesTerminate','AllowSalesCancel','AllowSalesClose','AllowApprovalPolicyRead','AllowApprovalPolicyManage','AllowApprovalRecord','AllowApprovalRevoke','AllowApprovalApplicabilityRead','AllowApprovalHistoryRead','AllowSalesAttentionRead','AllowWarehouseAttentionRead','AllowManagementVisibilityRead','AllowDeliveryAttentionRead','AllowOperationsAttentionRead')
    foreach($action in $actions){$overrides[$mapping+$action]='true'}
    $unit='CheckpointA__DevelopmentUom__';$overrides[$unit+'Enabled']='true';$overrides[$unit+'OwnerApproved']='true';$overrides[$unit+'CompanyId']='HAMGAM-DEMO';$overrides[$unit+'ProductId']='DEMO-PRODUCT';$overrides[$unit+'UomId']='EA'
}
$priorEnv=@{}
foreach($name in $overrides.Keys) { $priorEnv[$name]=[Environment]::GetEnvironmentVariable($name,'Process') }
$api=$null;$web=$null
try {
    foreach($name in $overrides.Keys){[Environment]::SetEnvironmentVariable($name,$overrides[$name],'Process')}
    $dll=Join-Path $repo 'src/Host/Hamgam.ApiHost/bin/Debug/net10.0/Hamgam.ApiHost.dll'
    $api=Start-Process -FilePath $dotnet -ArgumentList @('"'+$dll+'"') -WorkingDirectory (Join-Path $repo 'src/Host/Hamgam.ApiHost') -RedirectStandardOutput (Join-Path $runtime 'api.out.log') -RedirectStandardError (Join-Path $runtime 'api.err.log') -WindowStyle Hidden -PassThru
    if($LocalDemo){[Environment]::SetEnvironmentVariable('HAMGAM_DEMO_USERNAME',$null,'Process');[Environment]::SetEnvironmentVariable('HAMGAM_DEMO_PASSWORD',$null,'Process')}
    $script=Join-Path $PSScriptRoot 'proxy.mjs'
    $web=Start-Process -FilePath $node -ArgumentList @('"'+$script+'"') -WorkingDirectory $repo -RedirectStandardOutput (Join-Path $runtime 'web.out.log') -RedirectStandardError (Join-Path $runtime 'web.err.log') -WindowStyle Hidden -PassThru
    $state=@{api=@{pid=$api.Id;startedTicks=$api.StartTime.ToUniversalTime().Ticks;name='dotnet'};web=@{pid=$web.Id;startedTicks=$web.StartTime.ToUniversalTime().Ticks;name='node'};apiPort=$ApiPort;webPort=$WebPort}
    $state | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $stateFile -Encoding UTF8
} catch {
    if($web -and !$web.HasExited){Stop-Process -Id $web.Id -ErrorAction SilentlyContinue}
    if($api -and !$api.HasExited){Stop-Process -Id $api.Id -ErrorAction SilentlyContinue}
    throw
} finally { foreach($name in $priorEnv.Keys) { [Environment]::SetEnvironmentVariable($name,$priorEnv[$name],'Process') };$password=$null;$secure=$null;if($LocalDemo){$overrides['HAMGAM_DEMO_PASSWORD']=$null} }
$live=$false;$frontend=$false
for($attempt=0;$attempt -lt 30;$attempt++) {
    try {if(!$live){$r=Invoke-WebRequest -UseBasicParsing -Uri "http://127.0.0.1:$ApiPort/health/live" -TimeoutSec 1;$live=$r.StatusCode -eq 200}}catch{}
    try {if(!$frontend){$r=Invoke-WebRequest -UseBasicParsing -Uri "http://127.0.0.1:$WebPort/" -TimeoutSec 1;$frontend=$r.StatusCode -eq 200}}catch{}
    if($live -and $frontend){break};Start-Sleep -Milliseconds 250
}
Write-Host "API liveness: http://127.0.0.1:$ApiPort/health/live (responding: $live)"
Write-Host "Frontend: http://127.0.0.1:$WebPort/ (responding: $frontend)"
Write-Host 'Readiness, identity provider, database migrations and business workflow must be checked separately.'
if(!$live -or !$frontend){throw "One service did not start. Inspect logs in $runtime and run Stop-Demo.ps1."}
