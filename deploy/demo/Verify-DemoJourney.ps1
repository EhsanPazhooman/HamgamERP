[CmdletBinding()]
param([switch]$Run)
$ErrorActionPreference='Stop'
if(!$Run){throw 'Pass -Run to explicitly create a new persisted demo order and delivery. This script never automatically retries a command.'}
$root='http://127.0.0.1:4173';$runtime=Join-Path $PSScriptRoot '.runtime';$credentialFile=Join-Path $runtime 'credentials.json'
if(!(Test-Path -LiteralPath $credentialFile -PathType Leaf)){throw 'Initialize the local demo identity first.'}
$credential=Get-Content -Raw -LiteralPath $credentialFile | ConvertFrom-Json
$secure=$credential.encryptedPassword | ConvertTo-SecureString
$password=(New-Object System.Net.NetworkCredential('', $secure)).Password
$session=$null;$headers=$null
try {
  $loginBody=@{username=$credential.username;password=$password} | ConvertTo-Json -Compress
  $session=Invoke-RestMethod -Method Post -Uri "$root/demo/session" -ContentType 'application/json' -Body $loginBody
  if(!$session.access_token){throw 'Demo login did not return a token.'}
  $headers=@{Authorization=('Bearer '+$session.access_token)}
  $cap=Invoke-RestMethod -Uri "$root/candidate/checkpoint/capabilities" -Headers $headers
  if($cap.companyId -ne 'HAMGAM-DEMO' -or $cap.actorId -ne 'DEMO-ACTOR'){throw 'Unexpected authenticated Company or Actor.'}
  $stock=Invoke-RestMethod -Uri "$root/candidate/checkpoint/warehouses/DEMO-WAREHOUSE/goods/DEMO-PRODUCT/reservations" -Headers $headers
  if($stock.onHand.uom -ne 'EA' -or [decimal]::Parse($stock.reservable.amount,[Globalization.CultureInfo]::InvariantCulture) -lt 1){throw 'Demo stock is unavailable or insufficient; no command sent.'}
  $policy=Invoke-RestMethod -Uri "$root/candidate/checkpoint/reservation-policy" -Headers $headers
  if($policy.policy.policy -notin @('Optional','Required')){throw 'Reservation policy unavailable; no command sent.'}
  $runId=[guid]::NewGuid().ToString('N');$journalFile=Join-Path $runtime ("journey-$runId.json");$events=New-Object System.Collections.ArrayList
  function Save-Journal { @($events) | ConvertTo-Json -Depth 30 | Set-Content -LiteralPath $journalFile -Encoding UTF8 }
  function Send-Command([string]$stage,[string]$path,[hashtable]$body) {
    $record=[ordered]@{stage=$stage;path=$path;request=$body;status='Pending'};[void]$events.Add($record);Save-Journal
    try {$result=Invoke-RestMethod -Method Post -Uri ($root+$path) -Headers $headers -ContentType 'application/json' -Body ($body|ConvertTo-Json -Depth 25 -Compress)
      $record.status='Success';$record.outcome=$result;Save-Journal;Write-Host ("Completed: "+$stage);return $result
    } catch {$record.status='UnknownOrFailed';$record.error=$_.Exception.Message;Save-Journal;Write-Host ("Stopped at $stage. Request evidence: $journalFile");throw}
  }
  function New-Key([string]$name){return ('demo-'+$name+'-'+[guid]::NewGuid().ToString('N'))}
  function Assert-Value($value,[string]$label){if($null -eq $value -or [string]::IsNullOrWhiteSpace([string]$value)){throw "Missing $label in response. Inspect $journalFile; do not resubmit automatically."}}
  $customerLine='CL-'+$runId
  $created=Send-Command 'customer-create' '/candidate/checkpoint/customer-orders' @{relationshipId='DEMO-CUSTOMER';idempotencyKey=(New-Key 'create');lines=@(@{lineId=$customerLine;productOrSalesLineId='DEMO-PRODUCT';amount='1';uom='EA'})}
  Assert-Value $created.id 'customer ID';Assert-Value $created.version 'customer version'
  $accepted=Send-Command 'customer-accept' "/candidate/checkpoint/customer-orders/$($created.id)/accept" @{expectedVersion=$created.version;idempotencyKey=(New-Key 'accept')}
  Assert-Value $accepted.version 'accepted customer version'
  $sales=Send-Command 'sales-derive' "/candidate/checkpoint/customer-orders/$($created.id)/derive-sales-order" @{expectedVersion=$accepted.version;idempotencyKey=(New-Key 'derive')}
  Assert-Value $sales.id 'sales ID';Assert-Value $sales.version 'sales version';if(@($sales.lines).Count -ne 1){throw 'Unexpected derived lines.'};$salesLine=$sales.lines[0].lineId;Assert-Value $salesLine 'sales line ID'
  $priced=Send-Command 'sales-price' "/candidate/checkpoint/sales-orders/$($sales.id)/line-price-correlated" @{expectedVersion=$sales.version;idempotencyKey=(New-Key 'price');lineId=$salesLine;amount='1000';currency='IRR'}
  Assert-Value $priced.version 'priced sales version'
  $committed=Send-Command 'sales-commit' "/candidate/checkpoint/sales-orders/$($sales.id)/commit" @{expectedVersion=$priced.version;idempotencyKey=(New-Key 'commit')}
  Assert-Value $committed.version 'committed sales version'
  $fulfillmentLine='FL-'+$runId
  $plan=Send-Command 'fulfillment-plan' '/candidate/checkpoint/fulfillments' @{salesOrderId=$sales.id;expectedVersion=$committed.version;warehouseId='DEMO-WAREHOUSE';requestKey=(New-Key 'plan');lines=@(@{lineId=$fulfillmentLine;productOrSalesLineId=$salesLine;amount='1';uom='EA'})}
  Assert-Value $plan.id 'fulfillment ID';Assert-Value $plan.version 'fulfillment version'
  $destination=Send-Command 'fulfillment-destination' "/candidate/checkpoint/fulfillments/$($plan.id)/destination-correlated" @{expectedVersion=$plan.version;idempotencyKey=(New-Key 'destination');context='Demo delivery';locality='Demo locality';fullAddress='Demonstration address'}
  Assert-Value $destination.version 'destination version';$departureVersion=$destination.version;$mappings=@()
  if($policy.policy.policy -eq 'Required') {
    $reservation=Send-Command 'reservation-create' "/candidate/checkpoint/fulfillments/$($plan.id)/reservations" @{expectedVersion=$departureVersion;idempotencyKey=(New-Key 'reservation');lineId=$fulfillmentLine;warehouseId='DEMO-WAREHOUSE';amount='1';uom='EA';occurredAt=[DateTimeOffset]::UtcNow.ToString('O')}
    Assert-Value $reservation.reservation.id 'reservation ID';$mappings=@(@{reservationId=$reservation.reservation.id;amount='1';uom='EA'})
  }
  $departure=Send-Command 'stock-departure' "/candidate/checkpoint/fulfillments/$($plan.id)/departures" @{expectedVersion=$departureVersion;idempotencyKey=(New-Key 'departure');lineId=$fulfillmentLine;warehouseId='DEMO-WAREHOUSE';amount='1';uom='EA';occurredAt=[DateTimeOffset]::UtcNow.ToString('O');reservations=$mappings}
  Assert-Value $departure.version 'departure version'
  $delivery=Send-Command 'successful-delivery' "/candidate/checkpoint/fulfillments/$($plan.id)/delivery" @{expectedVersion=$departure.version;idempotencyKey=(New-Key 'delivery');receiver='Demo receiver';occurredAt=[DateTimeOffset]::UtcNow.ToString('O')}
  Assert-Value $delivery.documentId 'delivery document ID'
  $document=Invoke-RestMethod -Uri "$root/candidate/delivery-documents/$($delivery.documentId)" -Headers $headers
  if($document.documentId -ne $delivery.documentId -or $document.fulfillmentId -ne $plan.id){throw 'Document owner references did not match the delivery.'}
  Write-Host 'Completed: persisted delivery document read'
  $management=Invoke-RestMethod -Uri "$root/candidate/visibility/management/committed-quantity" -Headers $headers
  if($management.companyId -ne 'HAMGAM-DEMO' -or $management.salesExecutionCoverage -ne 'Complete'){throw 'Management source coverage is unavailable.'}
  $productDimension=@($management.dimensions | Where-Object {$_.productId -eq 'DEMO-PRODUCT' -and $_.uom -eq 'EA'})
  if($productDimension.Count -ne 1 -or [decimal]::Parse($productDimension[0].successfullyDeliveredGood,[Globalization.CultureInfo]::InvariantCulture) -lt 1){throw 'Delivered quantity is absent from the management source.'}
  Write-Host ("Completed: management read (coverage $($management.coverage))")
  $directLine='DL-'+$runId
  $direct=Send-Command 'direct-sales-create' '/candidate/checkpoint/sales-orders/direct' @{relationshipId='DEMO-CUSTOMER';idempotencyKey=(New-Key 'direct');lines=@(@{lineId=$directLine;productId='DEMO-PRODUCT';amount='1';uom='EA';price='1000';currency='IRR'})}
  Assert-Value $direct.id 'direct Sales ID';Assert-Value $direct.version 'direct Sales version';if($direct.sourceOrderId){throw 'Direct Sales unexpectedly has a Customer Order source.'}
  $directCommit=Send-Command 'direct-sales-commit' "/candidate/checkpoint/sales-orders/$($direct.id)/commit" @{expectedVersion=$direct.version;idempotencyKey=(New-Key 'direct-commit')}
  Assert-Value $directCommit.version 'direct Sales committed version'
  Write-Host ("Document ID: "+$delivery.documentId);Write-Host ("Evidence: "+$journalFile)
} finally {$password=$null;$secure=$null;$loginBody=$null;$session=$null;$headers=$null}
