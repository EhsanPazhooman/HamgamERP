# INV-04 Physical Departure workspace

The shared Persian date/time picker supersedes the earlier native local date/time control under [UI-017](UI-017-Shared-Persian-Date-Time-Picker.md). The future-occurrence prohibition and review/confirmation semantics continue to apply.

G12 candidate implementation. Product Owner manual acceptance remains open.

The earlier journey action exposed internal command fields and required users to construct the departure request. The command already coordinated Inventory and Fulfillment in one serializable transaction. Key recovery could replay a committed receipt, but a missing receipt could mean the request was in flight, rolled back, or never reached the Host. The new workspace retains the material command and adds an owner-backed read and terminal key closure.

## Workflow and validation

- The company-scoped selector lists Planned and In Progress fulfillments by business number. The Destination action carries its selected fulfillment directly into the workspace. The browser rereads the current aggregate version, scope, destination and action conditions. Selection, reload and clear work independently of command confirmation.
- The workspace displays the registered address and registration time, Sales and origin order numbers, current customer and warehouse names, and the planned, departed and remaining quantities for every line. Product, customer, warehouse and unit labels may follow master data. Departure history uses the saved quantity, time and reservation consumption.
- Inventory provides physical on-hand and active reservation balances for the same product and warehouse. For Optional policy the maximum is the lesser of line remainder and physical stock minus other reservations, assuming eligible reservations on this line are consumed as needed. For Required policy the maximum is also limited to eligible reservations. The workspace withholds the maximum when it cannot verify compatible stock or line reservation coverage. Completed lines and business blockers disable new departures.
- Controls accept Persian, Arabic-Indic and Latin numerals. The native date/time control uses the device time zone. The browser submits an explicit UTC instant, and the API also accepts ISO timestamps with an explicit offset. The server validates that the occurrence is present and at or before server time for a new departure. Replays use the stored occurrence. The picker calendar follows browser/platform support. The event displays in the Persian calendar.
- The readiness call returns a preview of the remainder, physical stock, reservation split and resulting status. Current data can change between review and confirmation. The write revalidates the Fulfillment version, status and destination, the owning warehouse and Good, available stock, reservation coverage and policy.
- Maximum quantity fills both the departure amount and the required consumption inputs, consuming applicable reservations in registration-time order. Users can edit the split before review. Optional policy with zero applicable reservations hides consumption inputs. The workflow adds no CP-01 management or reservation creation capabilities.
- Inventory owns stock deduction and immutable departure and consumption facts. Fulfillment owns the atomic transition and protection of its warehouse and destination. The first departure moves the plan to In Progress. Later departures leave it In Progress, including when every line is fully departed. Shipment, successful delivery, delivered sales quantity and a delivery document remain separate, explicitly initiated outcomes.

## Checkpoint API

| Method and route | Result |
| --- | --- |
| `GET /candidate/checkpoint/departure-fulfillments?q=…&cursor=…&limit=…` | Fulfillment references and numbers for Planned and In Progress, at most 25 per page. Uses the existing Fulfillment progress read grant. |
| `GET /candidate/checkpoint/fulfillments/{id}/departure-workspace` | Scoped identity and version, Sales and warehouse context, destination, policy, line quantities, active reservations and departure history. Requires the established departure history, reservation and sales read grants. The departure action grant is reported as an eligibility condition. |
| `POST /candidate/checkpoint/fulfillments/{id}/departure-readiness` | Advisory preview. Takes the scoped command fields and reservation mapping, with no command key required. Writes no material or replay rows. |
| `POST /candidate/checkpoint/fulfillments/{id}/departures` | The existing command returns the persisted departure, original Fulfillment result version and consumption mapping. Typed business rejections distinguish destination, quantity, stock, reservation, occurrence and state failures. A stale version returns HTTP 409. |
| `POST /candidate/checkpoint/fulfillments/{id}/recover-departure-key` | Reads the original persisted result or reports its key state. |
| `POST /candidate/checkpoint/fulfillments/{id}/close-departure-key` | Replays a committed receipt or persistently closes an unused key. Requires departure authorization and a Fulfillment owned by the active Company. |

Key lookup and closure accept `{"idempotencyKey":"…"}`. The workspace uses the same durable pending registry as Planning. Before sending, it stores the key, original canonical command fields and fingerprint scoped to Company and trusted Actor. A same-key retry is an explicit action. Recovery verifies the original request and receipt, then separately refreshes current state. Older pending entries without a payload support key lookup and closure. They cannot reconstruct a retry.

The Inventory writer, lookup and closure use the same transaction-owned lock scoped to Company, trusted Actor, operation and key. Active execution returns `409 InProgress`. After obtaining the lock, lookup and closure check the original success receipt first. Only the durable closure is evidence that an unused key can no longer execute. Lookup or closure returns `200 NotApplied` for that key. The command returns `409 NotApplied` for a closed key. A missing receipt produces `503 UnknownOutcome`. Infrastructure failures preserve the pending request. Correlation IDs and sanitized stage and exception classifications support diagnosis.

The browser blocks conflicting submissions while its authenticated pending record is unresolved. Devices or browser profiles have independent registries. The authoritative safeguards across sessions are the owner version, scoped key, transaction and reservation checks. Keep the existing browser profile to recover a pending request.

## Implementation files

- Frontend under `prototypes/g12-rtl/src/`: `PhysicalDeparture.tsx`, `departure-client.ts`, `CheckpointCommands.tsx`, `FulfillmentProgress.tsx`, `OrderReadScreen.tsx`, `PendingOperationRegistryV2.ts`, `PendingOperationsPanel.tsx` and `journey.css`. The older technical readiness form in Fulfillment Progress links to the dedicated workspace.
- Application under `src/Application/Hamgam.Application/`: `Inventory/RecordStockDeparture.cs`, `Inventory/SqlDepartureProposalReader.cs`, `Inventory/SqlDepartureKeyRecovery.cs`, `Inventory/SqlStockDepartureReplay.cs`, `Inventory/SqlStockDepartureBinding.cs`, `Inventory/SqlInventoryReservationCoverage.cs` and `Fulfillment/SqlFulfillmentPlanBinding.cs`.
- Host under `src/Host/Hamgam.ApiHost/`: `Program.cs`, `G12CheckpointCommands.cs` and `DepartureOccurrenceJsonConverter.cs`. Fulfillment owner persistence extends `SqlFulfillmentDestinationCatalog.cs` and distinguishes invalid departure state in `SqlFulfillmentPlanStore.cs`.
- Inventory owner persistence changes `SqlStockDepartureStore.cs` and `InventoryDbContext.cs`, adds `ClosedStockDepartureKeyRow.cs`, and includes the closure migration, designer and model snapshot.
- Tests update `order-read-ui.test.mjs`, `order-read-http.integration.mjs`, the read HTTP fixture's `Program.cs`, `RecordStockDepartureTests.cs` and `SequentialDepartureTests.cs`. `PhysicalDepartureSqlTests.cs` migrates and exercises a new, GUID-named SQL database.
- Documentation updates the API, functional, UI and technical architecture baselines, both Persian user guides, and the demo README.

## Restart the existing local demo

Run the following from the repository root as the Windows user who operates the local demo. The backup and migration target is the already verified development instance `DESKTOP-6BCK795 / HamgamERP`. Stop older Host writers before enabling closure. The generated script adds only `[inventory].[ClosedStockDepartureKeys]` and its migration-history row.

```powershell
.\deploy\demo\Stop-Demo.ps1

$inventoryScript = Join-Path $env:TEMP 'hamgam-stock-departure-key-closure.sql'
dotnet ef migrations script 20261124135610_AddWarehouseDisplayName 20261217104721_CloseUnusedStockDepartureKeys --idempotent --project src/Modules/Inventory/Hamgam.Inventory/Hamgam.Inventory.csproj --context InventoryDbContext --output $inventoryScript
if ($LASTEXITCODE -ne 0) { throw 'Inventory migration script generation failed.' }
Get-Content -LiteralPath $inventoryScript

sqlcmd -S DESKTOP-6BCK795 -d HamgamERP -E -C -b -Q "IF DB_NAME() <> N'HamgamERP' OR CONVERT(nvarchar(128),SERVERPROPERTY('MachineName')) <> N'DESKTOP-6BCK795' THROW 50000, 'Unexpected demo target', 1; IF NOT EXISTS (SELECT 1 FROM inventory.__EFMigrationsHistory WHERE MigrationId=N'20261124135610_AddWarehouseDisplayName') THROW 50001, 'Inventory predecessor missing', 1; IF NOT EXISTS (SELECT 1 FROM fulfillment.__EFMigrationsHistory WHERE MigrationId=N'20261216184512_CloseUnusedFulfillmentCreateKeys') THROW 50002, 'Planning recovery migration missing', 1;"
if ($LASTEXITCODE -ne 0) { throw 'Demo target or migration prerequisites could not be verified.' }
$backupFolder = (sqlcmd -S DESKTOP-6BCK795 -d master -E -C -b -h -1 -W -Q "SET NOCOUNT ON; SELECT CONVERT(nvarchar(4000),SERVERPROPERTY('InstanceDefaultBackupPath'));" | Out-String).Trim()
if ($LASTEXITCODE -ne 0 -or ![System.IO.Path]::IsPathRooted($backupFolder)) { throw 'SQL backup directory is unavailable.' }
$backup = (Join-Path $backupFolder ("HamgamERP_before_departure_" + [guid]::NewGuid().ToString('N') + ".bak")).Replace("'","''")
sqlcmd -S DESKTOP-6BCK795 -d master -E -C -b -Q "BACKUP DATABASE [HamgamERP] TO DISK=N'$backup' WITH COPY_ONLY,CHECKSUM; RESTORE VERIFYONLY FROM DISK=N'$backup' WITH CHECKSUM;"
if ($LASTEXITCODE -ne 0) { throw 'Backup verification failed.' }

sqlcmd -S DESKTOP-6BCK795 -d HamgamERP -E -C -I -b -i $inventoryScript
if ($LASTEXITCODE -ne 0) { throw 'Inventory migration failed.' }
.\deploy\demo\Start-Demo.ps1 -LocalDemo
Invoke-RestMethod http://127.0.0.1:5088/health/ready
```

If the Stop script finds no recorded running process, continue after confirming the old Host is stopped. Start with the existing local identity and browser profile at `http://127.0.0.1:4173/app`. The commands above omit data initialization. If rollback is needed after activating closure, keep the closure evidence and keep departure writes disabled until a rollback build checks that evidence. An older writer cannot enforce closed keys.

## Manual acceptance

1. From Delivery Destination, open **بررسی خروج فیزیکی کالا**. Alternatively choose **ثبت خروج فیزیکی کالا** in the order journey and search for `FUL-000001`.
2. Verify `CO-000001`, `SO-000001`, شرکت فناوری آریا, انبار مرکزی, the registered address, the Lenovo laptop line, and the current 50 عدد remainder. Confirm the authoritative maximum before continuing.
3. Verify that ۰ and ۵۱ disable review when the remainder is 50. Enter ۲۰, review, verify the expected stock delta and remaining ۳۰, and return to editing once. Review again and explicitly confirm.
4. Verify the persisted ۲۰ departure, updated stock, In Progress state, and the history entry. Reload the page, reopen the same fulfillment, and verify the same facts. Open Delivery Destination and verify the recorded snapshot is protected.
5. Register ۳۰ through a fresh review and separate confirmation. Verify two history entries, zero line remainder, the cumulative stock deduction, and the In Progress state. Shipment, successful delivery, sales fulfilled quantity and delivery document should show no new facts.
6. If a submission response is lost, use the pending request's recovery action. Continue only after a correlated original result or an explicitly confirmed closure. Keep manual acceptance open until the Product Owner approves it.
