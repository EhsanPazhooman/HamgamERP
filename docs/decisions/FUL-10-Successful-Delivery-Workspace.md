# FUL-10 — Successful Delivery Workspace

Product Owner manual acceptance was paused before Delivery Document inspection after identifying the Gregorian native input. [UI-017](UI-017-Shared-Persian-Date-Time-Picker.md) records the shared Persian picker correction. Manual acceptance remains open.

The Product Owner approved a Persian RTL workspace for FUL-10. It replaces the technical command form, which exposed internal references, optimistic-concurrency tokens, idempotency keys and timestamps, and offered no preview of the Sales effects.

## Flow and authority

- Start with a company-scoped Fulfillment business-number picker or continue from INV-04. The workspace reads the current Fulfillment, the linked sales and originating customer-order numbers, the customer, the source warehouse, the registered destination and actual departures. Customer, warehouse and product names are scoped display labels. Delivery and document history retain their stored material facts.
- The operator provides the actual receiver and occurrence time. New receipts accept a nonblank receiver up to 200 UTF-16 code units with no control characters. The workspace trims surrounding whitespace after validation. The date-time control uses the device timezone, rejects invalid and future times, and sends an ISO timestamp with an explicit offset. Persian-calendar display and the stored occurrence instant support review and audit.
- DOC-01 already obtains receiver, actor, occurrence, protected destination and quantities from the Delivery fact. The owner allocates the document number. No separate documentary fields or document-creation action are required.
- Review reads the latest owner facts without creating a key, reserving a document number or writing business data. It presents the projected Completed state and the projected cumulative Sales fulfilled and remaining quantities for each affected line. The confirmed request freezes the reviewed Fulfillment version, actual receiver and occurrence. Projections are advisory and may change if other Fulfillments on the Sales Order change.
- FUL-10 revalidates using existing Fulfillment, Inventory and Sales authorities. Departure must be complete, the destination valid, and Fulfillment In Progress with no prior Delivery. Shipment remains optional. Delivery, delivered quantities, the linked document and Fulfillment completion commit atomically with replay evidence. Physical stock and Sales Order finalization have independent lifecycles.

## Checkpoint API and recovery

All paths below are under `/candidate/checkpoint`.

The [checkpoint OpenAPI binding](../../prototypes/g12-rtl/contract/checkpoint-delivery.openapi.yaml) describes the deployed-route shape. The original candidate proposal still describes its separate test harness.

| Method and path | Behavior |
|---|---|
| `GET /delivery-fulfillments` | Scoped business-number prefix search and pagination over Planned, In Progress and Completed Fulfillments. |
| `GET /fulfillments/{id}/delivery-workspace` | Current readiness and blocking reasons, departure progress, Sales effects and the persisted FUL-11 outcome when present. |
| `POST /fulfillments/{id}/delivery-review` | Read-only preview using expected version, receiver and occurrence. Returns stale conflict or current blockers and predicted effects. |
| `POST /fulfillments/{id}/delivery` | Existing FUL-10 operation. Validates new receiver and occurrence context and rejects closed keys. |
| `POST /fulfillments/{id}/recover-delivery-key` | Original outcome by trusted company, actor and key. Missing evidence yields UnknownOutcome. A recorded closure yields NotApplied. |
| `POST /fulfillments/{id}/close-delivery-key` | Returns a committed original receipt, or durably closes the unused key for the scoped Fulfillment. |

DOC-01 continues at `GET /candidate/delivery-documents/{id}` on the existing read-only document screen. Pending browser records carry the original receiver and timestamp for exact retry until authoritative resolution, under the authenticated company and actor scope. Legacy records without those inputs support lookup and explicit closure. Authorization remains server-side for both operations. Date or receiver validation on new writes runs after replay lookup so original receipts remain recoverable.

Submission, lookup and closure share the existing transaction-owned command-lock mechanism, scoped to operation, company and actor/key. Lock contention returns InProgress. A lost response, HTTP 503 or lookup miss leaves the pending key unresolved. The user can retry the identical payload or confirm closure. Closure first checks for a committed receipt, and returns it when present. Only committed closure evidence establishes NotApplied. A late submission for a closed key is rejected.

## Persistence and deployment

Migration `20261217153355_CloseUnusedDeliveryKeys` adds the append-only `fulfillment.ClosedDeliveryKeys` table. Delivery facts, document storage and existing replay records require no backfill or schema changes.

Use the isolated SQL fixture to validate the migration before deployment. For the existing demo, prepare the idempotent script offline from the verified current Fulfillment migration, expected to be `20261216184512_CloseUnusedFulfillmentCreateKeys`. Review the script and confirm it targets the approved database and adds only the closure table and migration entry.

```powershell
dotnet tool run dotnet-ef migrations script 20261216184512_CloseUnusedFulfillmentCreateKeys 20261217153355_CloseUnusedDeliveryKeys --project src/Modules/Fulfillment/Hamgam.Fulfillment --context FulfillmentDbContext --idempotent --output artifacts/FUL-10-migration.sql
```

In the separately approved demo maintenance window, stop the demo writer with `deploy/demo/Stop-Demo.ps1`. Verify the SQL Server, database and predecessor migration, take and verify a copy-only backup, and apply the reviewed script with SQL errors treated as failures. Verify the new migration entry and table before running `deploy/demo/Start-Demo.ps1 -LocalDemo` and checking `http://127.0.0.1:5088/health/ready`. Use the same credentials and browser profile at `http://127.0.0.1:4173/app`. Leave data initialization off. If rollback is needed after activation, retain the closure evidence and keep delivery writes disabled until a compatible writer checks that evidence.

## Verification and traceability

- `RecordSuccessfulDeliveryTests`, `DeliveryEligibilityTests` and `SequentialDepartureTests` exercise owner eligibility, historical document linkage and same-key replay.
- `PhysicalDepartureSqlTests` uses a uniquely named database and exercises the migrations, review without mutation, incomplete departure, invalid input, authorization and company scope, stale version, concurrent same-key submission, forced rollback, different-key rejection, durable closure, original receipt recovery, completed-state readback, and unchanged inventory and Sales finalization.
- `order-read-ui.test.mjs` exercises entry, review, back-to-edit, duplicate clicks, completed readback, document navigation and lost-response workflows. Existing commitment, planning, destination and departure cases remain part of the regression suite.
- The architecture test checks that enabled routes stay under the candidate surface, the delivery routes pass through the authenticated wrapper, and startup retains its terminal deny guard and no-migration policy. The G12 HTTP suite checks request binding, owner-read and document contracts, and fail-closed authorization.

## Implementation files

| Area | Added | Updated for FUL-10 |
|---|---|---|
| RTL workspace | `SuccessfulDelivery.tsx`, `delivery-client.ts` | `CheckpointCommands.tsx`, `OrderReadScreen.tsx`, `PendingOperationRegistryV2.ts`, `PendingOperationsPanel.tsx`, `usePendingSelection.ts` |
| Application | `SqlSuccessfulDeliveryWorkspace.cs` | `RecordSuccessfulDelivery.cs`, `SqlDeliveryOwnerCoordinator.cs`, `SqlDeliveryKeyRecovery.cs`, `SqlFulfillmentPlanBinding.cs` |
| Fulfillment owner | `ClosedDeliveryKeyRow.cs`, migration and generated designer | `DeliveryEligibility.cs`, `FulfillmentDbContext.cs`, `FulfillmentDbContextModelSnapshot.cs`, `SqlFulfillmentCreateKeys.cs`, `SqlFulfillmentDestinationCatalog.cs` |
| API | `checkpoint-delivery.openapi.yaml` | `Program.cs`, `G12CheckpointCommands.cs`, `DepartureOccurrenceJsonConverter.cs`, `candidate.openapi.json` |
| Verification | Delivery cases in the isolated departure SQL fixture | `PhysicalDepartureSqlTests.cs`, `RecordSuccessfulDeliveryTests.cs`, `PersistenceBoundaryTests.cs`, `Hamgam.G12ReadHttp.Tests/Program.cs`, `contract.test.mjs`, `order-read-ui.test.mjs`, `order-read-http.integration.mjs`, `jwt-read-http.integration.mjs` |
| Specifications | This decision record | API, functional, UI and technical architecture baselines, plus `Traceability_Matrix_v0.1.csv` |

## Product Owner acceptance

1. In the existing browser profile, open the order journey and locate `FUL-000001` from the Fulfillment selector, or use the Successful Delivery continuation from INV-04.
2. Verify `CO-000001`, `SO-000001`, `FUL-000001`, شرکت فناوری آریا, the Lenovo laptop line, the source warehouse and the protected destination. Confirm ۵۰ عدد planned, ۵۰ departed, zero remaining departure, zero on-hand in INV-04, and In Progress.
3. Check that blank receiver and future occurrence disable review. Enter the actual receiver and a valid local occurrence. Never use a placeholder receiver for a business record.
4. Open **بازبینی ثبت تحویل موفق**. Check the destination, item and projected Sales quantities, Completed projection and one expected linked document. Return to editing, verify input was retained, then reopen review. At this point no material action has occurred.
5. After the Product Owner authorizes recording the actual delivery, select **تأیید و ثبت تحویل موفق** once. Verify the recorded read-only outcome, actual receiver and time, Completed state, fulfilled quantity, remaining commitment and linked document number.
6. Open **مشاهده سند تحویل** and verify its typed linkage and historical facts. Return to the delivery workspace and use **مشاهده عملیات و پیشرفت اجرا** to confirm the same delivery and that the Sales Order remains open. Check the stock in the warehouse workspace, then reload the delivery workspace and verify its completed view.
7. Exercise simulated response loss and unused-key closure with disposable test data. Recover or close the original command through the pending-request controls before proceeding.
