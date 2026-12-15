[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
if([Environment]::MachineName -ine 'DESKTOP-6BCK795'){throw 'Unexpected test machine.'}
if(Test-Path -LiteralPath (Join-Path $root 'deploy/demo/.runtime/processes.json')){throw 'Demo writers must be stopped before this test.'}
$writers=Get-CimInstance Win32_Process | Where-Object { $_.Name -in @('dotnet.exe','Hamgam.ApiHost.exe') -and $_.CommandLine -match 'Hamgam\.ApiHost' }
if($writers){throw 'A Hamgam API writer is still running.'}
$connection=New-Object System.Data.SqlClient.SqlConnection('Server=DESKTOP-6BCK795;Database=HamgamERP;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;')
$envId=[guid]::NewGuid();$key='BUG001-HTTP-'+[guid]::NewGuid().ToString('N');$line='BUG001-LINE-'+[guid]::NewGuid().ToString('N');$started=$false;$markerCreated=$false
$keyStream=New-Object System.IO.MemoryStream;$keyWriter=New-Object System.IO.BinaryWriter($keyStream);$keyWriter.Write([int]$key.Length);foreach($c in $key.ToCharArray()){$keyWriter.Write([uint16][char]$c)};$keyWriter.Flush();$keyBytes=$keyStream.ToArray();$keyWriter.Dispose();$sha=[System.Security.Cryptography.SHA256]::Create();$hash=$sha.ComputeHash($keyBytes);$sha.Dispose()
function Sql([string]$text,[hashtable]$sqlParameters=@{}) {
    $cmd=$connection.CreateCommand();$cmd.CommandTimeout=15;$cmd.CommandText=$text
    foreach($name in $sqlParameters.Keys){$p=$cmd.Parameters.AddWithValue($name,$sqlParameters[$name]);if($sqlParameters[$name] -is [byte[]]){$p.SqlDbType=[System.Data.SqlDbType]::VarBinary;$p.Size=-1}}
    return $cmd.ExecuteScalar()
}
function Call([string]$method,[string]$path,$body,$headers) {
    try {$parameters=@{UseBasicParsing=$true;Method=$method;Uri=('http://127.0.0.1:5088'+$path);Headers=$headers;TimeoutSec=10};if($null -ne $body){$parameters.ContentType='application/json';$parameters.Body=($body|ConvertTo-Json -Depth 10 -Compress)};$r=Invoke-WebRequest @parameters;return [pscustomobject]@{Status=[int]$r.StatusCode;Body=($r.Content|ConvertFrom-Json)}}
    catch [System.Net.WebException] {return [pscustomobject]@{Status=[int]$_.Exception.Response.StatusCode;Body=$null}}
}
try {
    $connection.Open();if((Sql "SELECT CASE WHEN @@SERVERNAME=N'DESKTOP-6BCK795' AND DB_NAME()=N'HamgamERP' THEN 1 ELSE 0 END") -ne 1){throw 'Unexpected database target.'}
    if((Sql 'SELECT COUNT(*) FROM [sales].[CustomerCreateEnvironment]') -ne 0){throw 'Operational marker exists; test refuses to overwrite it.'}
    [void](Sql "INSERT INTO [sales].[CustomerCreateEnvironment] ([Id],[Generation],[Active],[UpdatedAt],[UpdatedBy]) VALUES (1,@env,1,SYSDATETIMEOFFSET(),0x010203); SELECT 1;" @{ '@env'=$envId });$markerCreated=$true
    $env:HAMGAM_CUSTOMER_CREATE_ENVIRONMENT=$envId.ToString('D');$env:CheckpointA__CustomerCreateIntent__TestOnlyEnabled='true'
    & (Join-Path $root 'deploy/demo/Start-Demo.ps1') -LocalDemo;$started=$true
    $credential=Get-Content -LiteralPath (Join-Path $root 'deploy/demo/.runtime/credentials.json') -Raw|ConvertFrom-Json;$secure=$credential.encryptedPassword|ConvertTo-SecureString;$password=(New-Object System.Net.NetworkCredential('',$secure)).Password
    $session=Invoke-RestMethod -Method Post -Uri 'http://127.0.0.1:5088/demo/session' -ContentType 'application/json' -Body (@{username=$credential.username;password=$password}|ConvertTo-Json -Compress);$headers=@{Authorization=('Bearer '+$session.access_token)};$password=$null;$secure=$null
    $cap=Call 'Get' '/candidate/checkpoint/customer-order-intents/capability' $null $headers;if($cap.Status -ne 200 -or $cap.Body.environmentId -ne $envId.ToString('D')){throw "Capability failed: $($cap.Status)"};Write-Output 'GET capability: 200'
    $request=@{relationshipId='DEMO-CUSTOMER';idempotencyKey=$key;lines=@(@{lineId=$line;productOrSalesLineId='DEMO-PRODUCT';amount='1';uom='EA'});environmentId=$envId.ToString('D');generation=0}
    $prepare=Call 'Post' '/candidate/checkpoint/customer-order-intents/prepare' $request $headers;if($prepare.Status -ne 200 -or $prepare.Body.state -ne 'Prepared'){throw "Prepare failed: $($prepare.Status)"};Write-Output 'POST prepare: 200'
    $repeated=Call 'Post' '/candidate/checkpoint/customer-order-intents/prepare' $request $headers;if($repeated.Status -ne 200){throw "Prepare replay failed: $($repeated.Status)"};Write-Output 'POST identical prepare: 200'
    $request.lines[0].amount='2';$conflict=Call 'Post' '/candidate/checkpoint/customer-order-intents/prepare' $request $headers;if($conflict.Status -ne 409){throw "Conflict failed: $($conflict.Status)"};$request.lines[0].amount='1';Write-Output 'POST conflicting prepare: 409'
    # Transport fault boundary: send the actual HTTP command, consume and discard
    # every response byte without parsing or retaining status/body. Recovery is
    # driven by the original key only, after independently querying SQL.
    $payload=[Text.Encoding]::UTF8.GetBytes(($request|ConvertTo-Json -Depth 10 -Compress));$tcp=New-Object System.Net.Sockets.TcpClient
    try {$tcp.Connect('127.0.0.1',5088);$stream=$tcp.GetStream();$stream.ReadTimeout=10000;$head=[Text.Encoding]::ASCII.GetBytes("POST /candidate/checkpoint/customer-order-intents/execute HTTP/1.1`r`nHost: 127.0.0.1:5088`r`nAuthorization: Bearer $($session.access_token)`r`nContent-Type: application/json`r`nContent-Length: $($payload.Length)`r`nConnection: close`r`n`r`n");$stream.Write($head,0,$head.Length);$stream.Write($payload,0,$payload.Length);$stream.Flush();$discard=New-Object byte[] 4096;do{$received=$stream.Read($discard,0,$discard.Length)}while($received -gt 0)}finally{$tcp.Dispose()}
    if((Sql 'SELECT COUNT(*) FROM [sales].[CustomerOrderCreateRequests] WHERE [KeyHash]=@hash AND [KeyBytes]=@key' @{ '@hash'=$hash;'@key'=$keyBytes }) -ne 1){throw 'Commit was not independently verified after response discard.'};Write-Output 'POST execute: response discarded; SQL commit independently confirmed'
    $recover=Call 'Post' '/candidate/checkpoint/customer-order-intents/recover' @{idempotencyKey=$key;environmentId=$envId.ToString('D')} $headers;if($recover.Status -ne 200 -or $recover.Body.state -ne 'Committed' -or !$recover.Body.id){throw "Recovery failed: $($recover.Status)"};Write-Output 'POST recover after response discard: 200'
    $again=Call 'Post' '/candidate/checkpoint/customer-order-intents/execute' $request $headers;if($again.Status -ne 200 -or $again.Body.id -ne $recover.Body.id){throw "Replay failed: $($again.Status)"};Write-Output 'POST repeated execute: 200'
    $request.generation=1;$stale=Call 'Post' '/candidate/checkpoint/customer-order-intents/execute' $request $headers;if($stale.Status -eq 200){throw 'Obsolete generation was accepted.'};$request.generation=0;Write-Output "POST obsolete generation: $($stale.Status)"
    $wrong=Call 'Post' '/candidate/checkpoint/customer-order-intents/recover' @{idempotencyKey=$key;environmentId=[guid]::NewGuid().ToString('D')} $headers;if($wrong.Status -eq 200){throw 'Environment mismatch was accepted.'};Write-Output "POST environment mismatch: $($wrong.Status)"
    $unauth=Call 'Post' '/candidate/checkpoint/customer-order-intents/recover' @{idempotencyKey=$key;environmentId=$envId.ToString('D')} @{};if($unauth.Status -ne 401){throw "Unexpected unauthenticated status: $($unauth.Status)"};Write-Output 'POST unauthenticated recovery: 401'
    $count=Sql 'SELECT COUNT(*) FROM [sales].[CustomerOrderCreateRequests] WHERE [KeyHash]=@hash AND [KeyBytes]=@key' @{ '@hash'=$hash;'@key'=$keyBytes };$intents=Sql 'SELECT COUNT(*) FROM [sales].[CustomerCreateIntents] WHERE [KeyHash]=@hash AND [KeyBytes]=@key AND [State]=1' @{ '@hash'=$hash;'@key'=$keyBytes };$orders=Sql 'SELECT COUNT(*) FROM [sales].[CustomerOrders] h JOIN [sales].[CustomerOrderCreateRequests] r ON h.[Id]=r.[OrderId] AND h.[Company]=r.[Company] WHERE r.[KeyHash]=@hash AND r.[KeyBytes]=@key' @{ '@hash'=$hash;'@key'=$keyBytes };if($count -ne 1 -or $intents -ne 1 -or $orders -ne 1){throw 'Persisted outcome mismatch.'};Write-Output 'SQL evidence: one order, one receipt and one committed intent'
} finally {
    if($started -or (Test-Path -LiteralPath (Join-Path $root 'deploy/demo/.runtime/processes.json'))){& (Join-Path $root 'deploy/demo/Stop-Demo.ps1')}
    Remove-Item Env:HAMGAM_CUSTOMER_CREATE_ENVIRONMENT -ErrorAction SilentlyContinue;Remove-Item Env:CheckpointA__CustomerCreateIntent__TestOnlyEnabled -ErrorAction SilentlyContinue
    if($connection.State -eq 'Open' -and $markerCreated){
        $remainingWriters=Get-CimInstance Win32_Process | Where-Object { $_.Name -in @('dotnet.exe','Hamgam.ApiHost.exe') -and $_.CommandLine -match 'Hamgam\.ApiHost' }
        if($remainingWriters){throw 'API writer remains active; temporary marker and evidence retained for review.'}
        $cleanup=$connection.BeginTransaction();try{$cmd=$connection.CreateCommand();$cmd.Transaction=$cleanup;$cmd.CommandText='DECLARE @id varbinary(258)=(SELECT [OrderId] FROM [sales].[CustomerOrderCreateRequests] WHERE [KeyHash]=@hash AND [KeyBytes]=@key); DELETE FROM [sales].[CustomerOrderLines] WHERE [OrderId]=@id; DELETE FROM [sales].[CustomerOrderCreateRequests] WHERE [KeyHash]=@hash AND [KeyBytes]=@key; DELETE FROM [sales].[CustomerOrders] WHERE [Id]=@id; DELETE FROM [sales].[CustomerCreateIntents] WHERE [KeyHash]=@hash AND [KeyBytes]=@key; DELETE FROM [sales].[CustomerCreateEnvironment] WHERE [Id]=1 AND [Generation]=@env AND [UpdatedBy]=0x010203;';[void]$cmd.Parameters.AddWithValue('@hash',$hash);[void]$cmd.Parameters.AddWithValue('@key',$keyBytes);[void]$cmd.Parameters.AddWithValue('@env',$envId);[void]$cmd.ExecuteNonQuery();$cleanup.Commit()}catch{$cleanup.Rollback();throw}
    }
    $connection.Dispose()
}
