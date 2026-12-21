# BUG-003 verification record

## Automated results (2026-12-21)

| Suite | Result |
|---|---|
| Frontend `npm test` | 114 passed, 0 failed, 0 skipped |
| Frontend type check and isolated build | Passed, output `.test-build/bug003-dist` |
| G07 build and complete suite (BUG-001 and BUG-003 isolated SQL opt-ins, final deployment gate) | 271 passed, 0 failed, 0 skipped |
| G09 isolated SQL and Fulfillment suite | 100 passed, 0 failed |
| G08 foundation | 72 passed, 0 failed |
| Architecture | 6 passed, 0 failed |
| G12 read and JWT HTTP integration fixture | 77 passed, 0 failed |
| Final checkpoint HTTP guards and OpenAPI targeted checks | 3 HTTP and 9 contract tests passed |
| G12 HTTP fixture build | Passed |
| Git whitespace check | Passed, existing line-ending warnings |

During implementation, ten G07 cases were skipped because the BUG-001 test fixture hardcoded the live catalog. For the approved deployment gate, that fixture was changed to create a unique `HamgamBug001_<GUID>` SQL database per test case, apply the Sales migrations, verify the exact database name before exercising the test, and dispose of the database afterwards. All original assertions were retained. All ten previously skipped cases passed, and the complete 271-case G07 suite passed with zero skips. BUG-003 acceptance fencing also ran on its own disposable `HamgamAcceptance_<GUID>` database. The test target review found only disposable catalogs or deliberately unused, connection-blocked fixtures. A SQL catalog query after the run confirmed that no `HamgamBug001_` or `HamgamAcceptance_` test catalogs remained. Build output included existing analyzer warnings and frontend fixtures emitted React `act` warnings.

The acceptance SQL test creates an isolated catalog, migrates to the previous Sales migration, persists a historical receipt, and applies the new migration. It verifies historical replay and original version preservation, pre-commit rollback and same-key retry, actor and Company isolation, mismatched request correlation, execution-first contention, closure-first contention, immutable terminal closure, and later execution prevention. The isolated catalog is removed after the test. The tests use real SQL Server locks and transactions.

Frontend cases cover lost response and restored original request, different Customer Order creation, temporary recovery unavailability, repeated unknown results, exact retry and closure confirmation, authentication interruption and subsequent recovery, multiple unresolved requests and scoped/released restrictions, unknown lineage and inventory conflicts. Reservation-policy recovery retains the exact request across reload. Existing reservation, planning, destination, physical departure, successful delivery, document selection/detail and Help Center regressions were exercised. The G07 Application test also verifies terminal closure status survives action result mapping. The G12 HTTP fixtures cover actual authentication middleware, read isolation and unavailable command binding. Manual browser acceptance remains pending.

## Demo evidence and deployment status

The preceding authenticated read-only diagnostic run on 2026-12-20 succeeded. The six UI-019 API-response hashes (choices, CO, SO, progress, execution/delivery views, documents) matched the prior accepted deployment baseline. Document number search, pagination, exact-number and ID lookup, authorization checks and API/frontend health passed at that time.

On 2026-12-21 the previous demo's recorded API and gateway processes were absent and the 5088/4173 listeners unavailable. Repeat authenticated checks could not connect. The existing maintenance start command builds current sources, so it remains gated with the BUG-003 deployment. Neither the live migration nor deployment took place.

Fresh Windows-integrated SELECT-only SQL checks on the live database confirmed the following.

| Business fact | Current evidence |
|---|---|
| CO-000001 | State 1 (Accepted) |
| CO-000004 | State 0 (Open), version `0x000000000002b775` / `AAAAAAACt3U=`, one creation receipt, zero acceptance receipts, zero derived Sales Orders |
| SO-000001 | State 1 (Committed) |
| FUL-000001 / DOC-000001 | Completed, receiver محمد احمدی, 50 EA delivered at 2026-12-17 17:21:00 +00:00; 50 EA departed at 2026-12-17 11:25:00 +00:00 |
| FUL-000002 / DOC-000002 | Completed, receiver محمد احمدی, 10 EA delivered at 2026-12-18 11:43:00 +00:00; 10 EA departed at 2026-12-17 06:30:00 +00:00 |
| Inventory | Six persisted on-hand rows contain quantities 100, 200, 150, 80, 0 and 0; prior authenticated execution views reported the relevant on-hand balances of zero |
| Sales migration | Latest `20261129192628_AddCustomerCreateEnvironment`; three acceptance receipts total; new closure table absent |

The quantity evidence uses the existing 16-byte decimal representation and the persisted EA unit key. The current authenticated API round trip and browser pending-key inspection remain unavailable. Browser storage was never cleared or modified during verification. No business commands, recovery mutations, database updates, reset or reseed were performed against the demo.

## Controlled deployment — 2026-12-21

**Product Owner-approved migration and deployment completed. Product Owner manual acceptance pending.**

### Regression and migration gate

- All ten BUG-001 SQL cases passed: both execution/reconciliation lock orders, independent reconciliation permission and fence, retirement concurrency, concrete environment authority, rollback, committed replay, concurrent prepare, committed legacy receipt and committed fence blocking both legacy writers. Complete G07 result: 271/271, zero skipped. [TRX evidence](../../../deploy/demo/.runtime/bug003-g07-deployment.trx).
- The EF Core design-time factory regenerated only the idempotent SQL from `20261129192628_AddCustomerCreateEnvironment` to `20261220183834_CloseUnusedCustomerOrderAcceptanceKeys`. Its SHA-256 exactly matched the approved script (`D76DCC726C6B9A251BF57D74936F0BEBEE8167858438D04973FB4648A8202F04`). The SQL contains an additive table, order index and migration history insert in one transaction.
- The previous recorded demo processes were stopped using the established maintenance procedure. Ports 5088 and 4173 had no listeners before the migration. SQL preflight verified server/instance/database identity, predecessor, absence of the new closure table, three acceptance receipts and absence of other sessions targeting the live catalog.

### Verified full backup and migration

| Item | Evidence |
|---|---|
| Server / database | `DESKTOP-6BCK795` / `HamgamERP` (default instance) |
| Backup file | `C:\Program Files\Microsoft SQL Server\MSSQL17.MSSQLSERVER\MSSQL\Backup\HamgamERP-BUG003-20261221T082104Z-522987def15346268389ce78bbff0211.bak` |
| Backup time | 2026-12-21 08:21:04 UTC (11:51:04 local) |
| Backup result | Full COPY_ONLY, CHECKSUM and compression. SQL Server processed 1,338 pages. Backup metadata `type=D`, `is_copy_only=1`, `has_backup_checksums=1`. |
| Backup verification | `RESTORE VERIFYONLY WITH CHECKSUM` succeeded. SQL Server reported the backup set valid. |
| Migration time | 2026-12-21 08:23:29 UTC |
| Migration execution | Exit 0, exactly one approved Sales migration record inserted, EF version 10.0.14 |
| Closure rows | 0 before startup and 0 after verification |
| Rollback | Keep compatible writers in service or stop them. Retain the additive table and closure evidence. Restore the verified backup only with separate destructive approval and assurance against loss of intervening writes. |

### Exact schema and data comparisons

| Check | Before | After migration | After startup and authenticated reads |
|---|---:|---:|---:|
| User tables | 62 | 63 | 63 |
| Migration history records across modules | 42 | 43 | 43 |
| Existing table schema fingerprints matching pre-migration | 62 | 62 | 62 |
| Existing table data hashes matching pre-migration | 62 | 61 | 61 |
| Acceptance receipt rows | 3 | 3 | 3 |

Every existing table's columns, type/length/nullability, defaults, indexes, foreign keys, checks and triggers matched. The only modified existing table data hash was `sales.__EFMigrationsHistory`, with exactly one new approved migration. All other 61 table data hashes matched in primary-key order. The new closure table has the seven approved non-nullable columns, composite `(Company, KeyHash)` primary key, trusted enabled FK `OrderId` to `sales.CustomerOrders.Id` with `NO_ACTION`, and the `OrderId` index. After startup and all read-only API/browser checks, all 63 table data hashes, all 63 schemas, all 43 migration rows, and all scoped business facts matched the post-migration snapshot exactly.

The original order, execution and stock evidence in the preceding table remains identical, including both receiver names and occurrence times, departures, 50 and 10 EA, and all six inventory quantities. CO-000004 remains Open, version `AAAAAAACt3U=`, one creation receipt, zero acceptance receipts and zero derived Sales Orders. The authenticated read reported 20 EA and current acceptance permission. Its readiness read remains advisory and returned `Unknown` / `AdditionalValidationRequired`; no acceptance result was inferred. The original browser record/key was never inspected, retried, closed or removed by these checks. Prior to migration the demo was offline, so the exact pre/post comparison uses the database snapshots and prior authenticated business facts rather than a new pre-migration API session.

### Deployment and authenticated verification

- Existing `Start-Demo.ps1 -LocalDemo` built the Host successfully (zero errors/warnings), ran frontend `tsc --noEmit` and production build successfully, and started the demo without initialization or reseeding.
- API `http://127.0.0.1:5088`, PID 8468 (`dotnet`), and frontend `http://127.0.0.1:4173/app`, PID 19144 (`node`), listening on loopback. Both processes started at 11:56:47 local time. Direct API liveness/readiness, gateway `/app` and `/app.js` all returned 200. Gateway health also returned 200.
- Existing demo login yielded `HAMGAM-DEMO` and `DEMO-ACTOR` and capability discovery worked. Authorized Customer Order, Sales Order, fulfillment progress, physical departure, inventory, delivery and document reads succeeded. Document pagination returned DOC-000001 and DOC-000002; exact-number/ID equality, literal prefix, empty search, case rules and trusted Company scope passed. Missing record 404, invalid query/limit 400, unauthenticated collection/exact/ID 401 behaved as expected.
- Real Chrome in a newly created isolated profile loaded the served, authenticated Delivery Document workspace and selected DOC-000001. Summary, historical destination, delivered items, structured traceability and read-only notice appeared. Help Center opened with three chapters, nine subsections and search. Browser observed 56 candidate GETs and zero non-GET candidate requests. The initially attempted isolated browser check timed out at navigation; enabling the CDP Page domain and retrying completed the check. The original user browser profile was untouched.
- Served assets matched the exact disk build SHA-256: `app.js` `2cf80a7de8cfdbda3f3cc0914abd0e699ad913a64c04dc056457850b636cef58`, `app.css` `fa5a0d1937cb05a53be67ef24d3e58da33703f2d75b6ae854e66ae8fc3cb780c`, `index.html` `837ae6ec6be9467fa7bf446f4005b36dd6053f511cb9142f49cd85788f130aca`.

Evidence retained in the ignored demo runtime: [backup](../../../deploy/demo/.runtime/bug003-backup-evidence.json), [migration](../../../deploy/demo/.runtime/bug003-migration-evidence.json), [pre-migration](../../../deploy/demo/.runtime/bug003-before.json), [post-migration](../../../deploy/demo/.runtime/bug003-after.json), [comparison](../../../deploy/demo/.runtime/bug003-comparison.json), [final snapshot](../../../deploy/demo/.runtime/bug003-after-start.json), [API preservation](../../../deploy/demo/.runtime/bug003-post-ui019.json), [document checks](../../../deploy/demo/.runtime/bug003-post-contract.json), [CO-000004](../../../deploy/demo/.runtime/bug003-post-incident.json), [browser evidence](../../../deploy/demo/.runtime/bug003-browser-evidence.json).

Outstanding work is the [Persian Product Owner checklist](manual-acceptance.md). UI-019 manual acceptance stays suspended.

### Continuation check — 2026-12-21, 16:48 Tehran time

- The demo processes were absent at the start of the continuation. The existing startup procedure rebuilt the Host and frontend successfully and restored the demo with API PID 1784 on loopback port 5088 and gateway PID 26584 on loopback port 4173. Liveness, readiness, `/app` and `/app.js` returned 200. The served JavaScript, CSS and HTML hashes matched both the built files and the original deployment hashes.
- Authenticated read-only verification returned the same Company and actor, all six original business-view hashes, and the same document pagination, lookup and access-control results. The original Chrome Help Center and Delivery Document workspace verification remains applicable to the byte-identical assets.
- The fresh SQL snapshot confirmed all 63 table schemas and 43 migration records match the original post-deployment baseline. All specifically protected orders, delivery documents, occurrence times, receiver facts, departures and all six inventory balances match. CO-000004 remains Open, version `AAAAAAACt3U=`, one creation receipt, zero acceptance receipts and zero derived Sales Orders. The closure table remains empty and three acceptance receipts remain.
- Since the recorded deployment, the live database contains an additional Open Customer Order, CO-000005, with one line, one creation receipt and zero acceptance receipts. Four table data hashes therefore differ: `sales.CustomerOrders`, `sales.CustomerOrderLines`, `sales.CustomerOrderCreateRequests`, and `sales.CustomerOrderNumberCounters`. The remaining 59 data hashes match. The Product Owner subsequently confirmed that CO-000005 was intentionally created during acceptance test 5, for شرکت فناوری آریا, 5 EA Lenovo laptop, state Open. The continuation used read-only business requests and preserved the additional order. This observation does not establish Product Owner manual acceptance.
- The new [read-only snapshot](../../../deploy/demo/.runtime/bug003-recheck.json) is retained alongside the original deployment evidence. The migration and verified backup from the original rollout remain recorded. The Product Owner's original browser request evidence still requires manual interaction.

## Test 7-A recovery context correction — 2026-12-21

Product Owner tests 1–6 passed and test 7 confirmed persistence through logout/login. Supplemental 7-A failed and tests 8–14 have not started. CO-000005 was intentionally created in test 5. The original CO-000004 request remains reserved for manual acceptance.

### Confirmed cause and correction

`CheckpointCommands` rendered the last unresolved operation using workspace-wide uncertainty and a saved action reference. The scoped blocking decision correctly permitted CO-000005 review, while the warning and recovery actions retained CO-000004. Before correction, recovery lookup, exact retry and closure used the original persisted target, expected version and idempotency key even when CO-000005 was selected. This was misleading presentation with a consequential action targeting risk. The server contract and original identity remain intact.

Shared selection now matches the authenticated Company, actor, operation and business target. Inline commands revalidate the displayed record against the authoritative original registry entry. Global selection restores that exact target. Retry and closure confirmations identify the business target. Readiness Unknown is an advisory result and has its own wording and authoritative `asOf` label. Persisted `submittedAt` is the original request time. The latest local recovery-check time is recorded separately for the corresponding pending record. Existing stale-read cancellation and target matching remain effective.

Correction files in `prototypes/g12-rtl/src`: `ActionReadiness.tsx`, `CheckpointCommands.tsx`, `CustomerOrderAcceptance.tsx`, `CustomerRejection.tsx`, `DirectSalesWorkspace.tsx`, `FulfillmentDestination.tsx`, `FulfillmentPlanning.tsx`, `FulfillmentProgress.tsx`, `PendingOperationsPanel.tsx`, `PhysicalDeparture.tsx`, `RelationshipLifecycle.tsx`, `ReservationWorkspace.tsx`, `SalesFinalization.tsx`, `SalesTermination.tsx`, `ShipmentWorkspace.tsx`, `SuccessfulDelivery.tsx`, `WorkflowDecisions.tsx`, `WorkflowPolicy.tsx`, `usePendingSelection.ts`, `useSalesRecovery.ts`. Some owner operations retain a pinned target when the saved command's dependencies cannot be independently established. Legacy records without a stored or authorized readable business number retain an identity fallback. No backend or database schema changes were required for 7-A.

### Final regression and build

`npm test` completed with 118 passed, 0 failed, 0 skipped (65.47 seconds). Four tests were added in `tests/order-read-ui.test.mjs` beyond the earlier 114-test baseline:

- Inline acceptance recovery scoped by operation and target, global registry preservation, clear/switch selection, multiple pending commands, original/readiness timestamps and stale readiness response.
- Customer rejection recovery follows the exact selected order after switching.
- Finalization recovery preserves explicitly selected operation for the same Sales Order.
- Destination recovery follows the selected fulfillment and retains the original registry entry.

Two existing acceptance retry/closure tests were strengthened to assert the target in confirmation text. The full suite includes prior authentication, reload, dependency-blocking, fulfillment, inventory, delivery, UI-019 and Help Center regressions. React test `act` warnings occurred; all assertions passed. The isolated production build and TypeScript check passed. The standard demo startup subsequently built the backend (0 warnings and 0 errors) and frontend successfully. The earlier backend SQL verification above remains applicable to the unchanged backend; SQL regression tests were not rerun for this frontend-only correction.

An intermediate build initially wrote to the served frontend output before verification. The demo was stopped, verification completed using isolated output, and only the final verified build is now served. No recovery mutation or business-data write was performed.

### Corrected deployment and preservation

- API `http://127.0.0.1:5088`, PID 7428, and gateway `http://127.0.0.1:4173/app`, PID 26552, listening on loopback. Liveness, readiness, frontend and bundle returned HTTP 200.
- Authenticated `HAMGAM-DEMO` / `DEMO-ACTOR` reads returned the same six business-view hashes recorded at original deployment. Document pagination, exact-number/ID equality, search and company scoping passed. Invalid input 400, missing 404 and anonymous reads 401 behaved as expected.
- Isolated Chrome verified DOC-000001 summary, historical destination, items, traceability and read-only notice. Help Center had three chapters, nine subsections and search. 56 candidate GET requests, zero non-GET candidates. The first browser probe timed out because the copied probe's Persian selector encoding was corrupted; the corrected probe passed. Served HTML, CSS and JavaScript hashes matched live disk and isolated verified build. New `app.js` SHA-256 `c87a577d232064dbc9edd4b25cb4cb71917e7547e189bcb554250e075d027d24`.
- Read-only SQL captures before and after deployment on `DESKTOP-6BCK795` / `HamgamERP` match all 63 table schemas and business-data hashes and all 43 migration rows, including orders, delivery facts, departures and six inventory balances. Three acceptance receipts and zero closure keys remain. CO-000004 and CO-000005 retain their original versions and Open status, one creation receipt each, zero acceptance receipts and zero derived Sales Orders. Authenticated reads confirmed CO-000004 20 EA Lenovo laptop and CO-000005 5 EA Lenovo laptop for شرکت فناوری آریا. Both delivery documents retain original receivers محمد احمدی, original times 2026-12-17T17:21:00+00:00 and 2026-12-18T11:43:00+00:00 and quantities 50 and 10 EA respectively. No migration reapplied.
- Evidence: [before correction](../../../deploy/demo/.runtime/bug003-7a-before.json), [after correction](../../../deploy/demo/.runtime/bug003-7a-after.json), [isolated browser](../../../deploy/demo/.runtime/bug003-7a-browser-evidence.json). Original Product Owner browser storage was preserved without inspection. Its original key, payload and visible pending entry require Product Owner re-test in that profile. No acceptance or closure was executed against either order.

**Status:** BUG-003 — Recovery Context Leakage Corrected / Awaiting Product Owner Re-test of 7-A. The [manual acceptance checklist](manual-acceptance.md) records the current progress. UI-019 manual acceptance remains suspended.

## Final post-acceptance verification — 2026-12-21

**BUG-003 accepted by the Product Owner and technically verified.** The Product Owner confirmed that all 14 manual UI tests and all six supplemental 7-A re-test steps passed. The original CO-000004 request was explicitly closed using «تعیین تکلیف بدون ثبت عملیات». The Product Owner confirmed the terminal UI message, absent recovery panels after browser reload, Open order state and enabled acceptance review. These UI results and original browser-key correlation are Product Owner evidence. The alternative terminal outcomes retain their separate isolated automated verification. The [manual checklist](manual-acceptance.md) records each step.

### Actual live SQL evidence

At 2026-12-21 16:01:02.3284501 UTC, Windows-integrated SELECT-only verification read the existing `HamgamERP` database on `DESKTOP-6BCK795` (default instance). The query used the mapped Sales persistence tables, the V1 identity and request encodings and existing decimal representation. The first read attempt failed on a binary-length decoding expression; a corrected SELECT-only query completed successfully. No database or browser state was modified by verification.

| Fact | CO-000004 | CO-000005 |
|---|---|---|
| Company | HAMGAM-DEMO | HAMGAM-DEMO |
| State | 0 (Open) | 0 (Open) |
| Version | `AAAAAAACt3U=` | `AAAAAAAC9dE=` |
| Customer relationship | CR-002 | CR-001 |
| Line identifier | `aa5cd79b-a74a-4cdf-9e5e-7cbb9c778e61` | `181c95b6-9a28-4d9f-9b75-a59663db4e0c` |
| Product reference / amount | DEMO-PRODUCT / 20 EA | DEMO-PRODUCT / 5 EA |
| Creation receipts | 1 | 1 |
| Acceptance receipts | 0 | 0 |
| Acceptance/rejection history facts | 0 | 0 |
| Derived Sales Orders | 0 | 0 |

### Authoritative closure

| Field | Verified result |
|---|---|
| Persistence table | `sales.ClosedCustomerOrderAcceptanceKeys` |
| Row count | Exactly 1 (previously 0) |
| Command scope | SAL-04 Customer Order Acceptance, by owner-specific closure table and contract |
| Company | HAMGAM-DEMO |
| Order ID | `c670751ad93b45b5a62e1e413eb2a0a9` (CO-000004) |
| Decoded original request | Same order ID, expected version `AAAAAAACt3U=` |
| Actor | DEMO-ACTOR |
| ClosedAt | `2026-12-21T15:51:29.8113925+00:00` (19:21:29 local) |
| Encoded key | V1, 36 UTF-16 code units, 77 bytes |
| SHA-256 | `B83E30DC2C0C3ED155F145581F446AD0742447C7FDC0F209A51D65E63894802D` |
| Hash integrity | `HASHBYTES('SHA2_256', KeyBytes) = KeyHash` |
| Same-identity closure rows | 1 |
| Contradictory acceptance receipts | 0 |
| Outcome | `NotApplied`, derived from committed closure and exact correlation per `ReadClosedAcceptanceAsync`; the schema has no separate outcome column |

The saved original browser key was unavailable for independent pre-closure fingerprint capture. The actual persisted closure identity and attribution are technically verified; correlation to the specific original browser request relies on the Product Owner's explicit confirmation of the original request selection and closure. The timestamp is after the prior snapshot, before the final capture and uses the UTC offset specified by the writer. Raw idempotency key content is omitted from evidence output.

### Preservation comparison

All 63 table schemas and all 43 migration rows matched every post-migration baseline. Compared with `bug003-recheck.json`, `bug003-7a-before.json` and `bug003-7a-after.json`, the sole data hash difference is `sales.ClosedCustomerOrderAcceptanceKeys` (0 → 1). The other 62 tables match exactly, including Customer Order headers and line bytes, all three original acceptance receipts, Sales Orders, Fulfillments, physical departures, successful delivery, both documents and six inventory balances. The initial deployment baseline `bug003-after-start.json` differs additionally in `sales.CustomerOrders` (4 → 5), `sales.CustomerOrderLines` (4 → 5), `sales.CustomerOrderCreateRequests` (4 → 5), and `sales.CustomerOrderNumberCounters` (1 row, updated number). Those four differences were already present in the continuation baseline and are attributable to Product Owner test 5 creating CO-000005. No unexpected differences against any compared baseline.

Original FUL-000001 / DOC-000001 and FUL-000002 / DOC-000002 remain Completed with receiver محمد احمدی, original occurrence times 2026-12-17T17:21:00+00:00 and 2026-12-18T11:43:00+00:00, quantities 50 and 10 EA, and original departure facts. No migration or business command was executed during final verification.

### Recovery guarantee evidence

- The persisted closure row is durable, with unique Company + key-hash PK and trusted order FK, exact key/request bytes, target and actor. The Acceptance writer acquires the same transaction-owned lock as closure, checks receipt replay and closed-key evidence before invoking business validation or acceptance. Exact closed-key execution returns `NotApplied`; cross-actor or mismatched correlation remains restricted. The recorded real SQL test `AcceptanceRecoverySqlTests.Migration_preserves_legacy_receipt_and_fences_original_and_retry_against_closure` is Passed in the 271/271 deployment TRX. It verifies both race orders, later execution prevention, committed replay, immutable closure and isolation. No SQL test was re-executed during this final read-only verification.
- A fresh legitimate acceptance requires current authorized review, generates a fresh `crypto.randomUUID()` and registers an original scoped pending request. The server lookup uses Company + acceptance key, with the original target/version enforced for that key. The closed key does not lock the entire order. Source inspection and Product Owner confirmation of enabled review after reload verify this path; successful new acceptance on the live order was intentionally not attempted.
- New post-acceptance focused frontend run: `node build-test.mjs` then `node --test --test-name-pattern='acceptance|7-A|isolat|independent|pending|restriction|conflict' tests/pending-blocking.test.mjs tests/order-read-ui.test.mjs` returned 18 passed, 0 failed, 0 skipped in 31.13 seconds. Local mocked transports and JSDOM exercise original target/key/version, closure confirmation, independent orders, actor/company scope, multiple pending operations, release of only the resolved record, and all four 7-A automated tests. Earlier full frontend verification remains 118/118. React act warnings occurred; all assertions passed. No live business command was submitted.

Evidence retained in ignored demo runtime: [final snapshot](../../../deploy/demo/.runtime/bug003-final-acceptance.json), [post-correction baseline](../../../deploy/demo/.runtime/bug003-7a-after.json), [continuation baseline](../../../deploy/demo/.runtime/bug003-recheck.json), [initial post-deployment baseline](../../../deploy/demo/.runtime/bug003-after-start.json), [isolated SQL test TRX](../../../deploy/demo/.runtime/bug003-g07-deployment.trx). The original browser profile was not inspected or cleared by this verification. No remaining BUG-003 acceptance blocker. T010 is complete. UI-019 acceptance awaits separate Product Owner direction.

### Recommended Git boundaries (pending approval)

1. BUG-003 recovery implementation, migration, SQL and frontend tests, decision and work-item evidence, including acceptance finalization. Include only BUG-003 hunks in the shared baseline specifications, matrix, routing, components and test files.
2. UI-019 document workspace and authorized DOC-01 read binding, documented decisions, OpenAPI, read-model and contract tests. Shared files such as `Program.cs`, `main.tsx`, `order-read-ui.test.mjs`, `journey.css`, baseline specifications and traceability require hunk-level review for separation. Any genuinely shared prerequisite should be grouped explicitly and validated before the dependent commit.
3. Keep any unrelated pre-existing changes separate after reviewing provenance. No staging, commit or push was performed.

## Working tree inventory

Branch `main`. 55 modified tracked files, 15 untracked files, zero staged files. Includes pre-existing UI-019 and original BUG-003 work. No commits or pushes.

```text
 M docs/baseline/Hamgam_ERP_API_Specifications_v0.1_Approved.md
 M docs/baseline/Hamgam_ERP_Functional_Specifications_v0.1.md
 M docs/baseline/Hamgam_ERP_UI_Specifications_v0.1.md
 M docs/planning/Traceability_Matrix_v0.1.csv
 M prototypes/g12-rtl/build-test.mjs
 M prototypes/g12-rtl/build.mjs
 M prototypes/g12-rtl/contract/checkpoint-delivery.openapi.yaml
 M prototypes/g12-rtl/src/ActionReadiness.tsx
 M prototypes/g12-rtl/src/CheckpointCommands.tsx
 M prototypes/g12-rtl/src/CustomerOrderAcceptance.tsx
 M prototypes/g12-rtl/src/CustomerRejection.tsx
 M prototypes/g12-rtl/src/DirectSalesWorkspace.tsx
 M prototypes/g12-rtl/src/FulfillmentDestination.tsx
 M prototypes/g12-rtl/src/FulfillmentPlanning.tsx
 M prototypes/g12-rtl/src/FulfillmentProgress.tsx
 M prototypes/g12-rtl/src/OrderReadScreen.tsx
 M prototypes/g12-rtl/src/PendingOperationRegistryV2.ts
 M prototypes/g12-rtl/src/PendingOperationsPanel.tsx
 M prototypes/g12-rtl/src/PhysicalDeparture.tsx
 M prototypes/g12-rtl/src/RelationshipLifecycle.tsx
 M prototypes/g12-rtl/src/ReservationWorkspace.tsx
 M prototypes/g12-rtl/src/SalesFinalization.tsx
 M prototypes/g12-rtl/src/SalesTermination.tsx
 M prototypes/g12-rtl/src/ShipmentWorkspace.tsx
 M prototypes/g12-rtl/src/SuccessfulDelivery.tsx
 M prototypes/g12-rtl/src/WorkflowDecisions.tsx
 M prototypes/g12-rtl/src/WorkflowPolicy.tsx
 M prototypes/g12-rtl/src/journey.css
 M prototypes/g12-rtl/src/main.tsx
 M prototypes/g12-rtl/src/order-read-client.ts
 M prototypes/g12-rtl/src/usePendingSelection.ts
 M prototypes/g12-rtl/src/useSalesRecovery.ts
 M prototypes/g12-rtl/src/workflow.tsx
 M prototypes/g12-rtl/tests/auth-ui.test.mjs
 M prototypes/g12-rtl/tests/contract.test.mjs
 M prototypes/g12-rtl/tests/order-read-ui.test.mjs
 M prototypes/g12-rtl/tests/order-read.test.mjs
 M src/Application/Hamgam.Application/Fulfillment/ReadDeliveryHistory.cs
 M src/Application/Hamgam.Application/Fulfillment/SqlFulfillmentPlanBinding.cs
 M src/Application/Hamgam.Application/Sales/CustomerOrderActions.cs
 M src/Application/Hamgam.Application/Sales/SqlCheckpointTerminationCoverageReader.cs
 M src/Host/Hamgam.ApiHost/G12CheckpointCommands.cs
 M src/Host/Hamgam.ApiHost/Program.cs
 M src/Host/Hamgam.ApiHost/SqlCustomerOrderMaintenanceAdapter.cs
 M src/Modules/Fulfillment/Hamgam.Fulfillment/Persistence/SqlFulfillmentDelivery.cs
 M src/Modules/Sales/Hamgam.Sales/Hamgam/Sales/Persistence/Migrations/SalesOrderPersistenceContextModelSnapshot.cs
 M src/Modules/Sales/Hamgam.Sales/Persistence/SalesOrderPersistenceContext.cs
 M src/Modules/Sales/Hamgam.Sales/Persistence/SqlCustomerOrderMaintenance.cs
 M tests/Hamgam.ArchitectureTests/PersistenceBoundaryTests.cs
 M tests/Hamgam.G07Foundation.Tests/CustomerCreateIntentSqlTests.cs
 M tests/Hamgam.G07Foundation.Tests/CustomerOrderLifecycleTests.cs
 M tests/Hamgam.G07Foundation.Tests/SqlCustomerOrderMaintenanceTests.cs
 M tests/Hamgam.G09Foundation.Tests/PhysicalDepartureSqlTests.cs
 M tests/Hamgam.G09Foundation.Tests/ReadDeliveryHistoryTests.cs
 M tests/Hamgam.G12ReadHttp.Tests/Program.cs
?? docs/decisions/BUG-003-Command-Recovery-and-Scoped-Blocking.md
?? docs/decisions/UI-019-Delivery-Document-Workspace.md
?? prototypes/g12-rtl/contract/checkpoint-acceptance.openapi.yaml
?? prototypes/g12-rtl/src/DeliveryDocumentWorkspace.tsx
?? prototypes/g12-rtl/src/useOrderSource.ts
?? prototypes/g12-rtl/tests/pending-blocking.test.mjs
?? specs/work-items/BUG-003-command-recovery/acceptance-closure.sql
?? specs/work-items/BUG-003-command-recovery/manual-acceptance.md
?? specs/work-items/BUG-003-command-recovery/plan.md
?? specs/work-items/BUG-003-command-recovery/spec.md
?? specs/work-items/BUG-003-command-recovery/tasks.md
?? specs/work-items/BUG-003-command-recovery/verification.md
?? src/Modules/Sales/Hamgam.Sales/Persistence/Migrations/20261220183834_CloseUnusedCustomerOrderAcceptanceKeys.Designer.cs
?? src/Modules/Sales/Hamgam.Sales/Persistence/Migrations/20261220183834_CloseUnusedCustomerOrderAcceptanceKeys.cs
?? tests/Hamgam.G07Foundation.Tests/AcceptanceRecoverySqlTests.cs
```
