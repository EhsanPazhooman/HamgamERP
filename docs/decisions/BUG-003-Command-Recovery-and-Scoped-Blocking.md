# BUG-003 — Command recovery and scoped blocking

**Status** — Accepted by the Product Owner and final post-acceptance verification completed on 2026-12-21. All 14 manual UI tests and six supplemental 7-A re-test steps passed by Product Owner confirmation. The original CO-000004 acceptance key was closed without recording acceptance. UI-019 manual acceptance awaits explicit Product Owner direction.

## Context and confirmed findings

The reference `c670751ad93b45b5a62e1e413eb2a0a9` is the Customer Order aggregate identifier for CO-000004 in HAMGAM-DEMO. Read-only evidence showed Open, version `AAAAAAACt3U=`, one creation receipt, 20 EA, no acceptance fact, no acceptance receipt and no derived Sales Order. The current API logs recorded a recovery 401 after the demo restart and three 503 responses from the receipt lookup. The original submission is absent from the available logs. Its receipt-free outcome is still uncertain. The browser's original key and payload could not be independently inspected. Existing pending evidence must remain available for the Product Owner.

The shared workflow previously derived a global disabled state from the presence of any unresolved request. The receipt-only acceptance recovery could never confirm non-execution. The demo's process-local signing key invalidates old tokens after restart. Authentication interruption is separate from command uncertainty and the existing authentication policy remains in effect.

## Approved correction

Under GOV-002, the Product Owner explicitly approved Sales-owned recovery using the BUG-002-B pattern and dependency-aware blocking. The existing SAL-04 authorization, command canonicalization, Company + operation + exact key identity, and immutable acceptance decision apply. Original lookup and explicit exact retry retain the target, original expected version and exact key. No replacement key is generated for recovery. The existing `accept` and `recover-acceptance` routes are retained. The new `close-acceptance-key` route uses the same original versioned request and current SAL-04 permission. See the [OpenAPI binding](../../prototypes/g12-rtl/contract/checkpoint-acceptance.openapi.yaml).

Submission, lookup and closure acquire the same exclusive transaction-owned SQL application lock scoped to Company and the exact acceptance key. The lock covers both actors and all request variants because the existing receipt uniqueness is Company + key. Existing receipts take precedence, original version and actor are checked, and committed results are replayed. A busy key is `InProgress`. Missing evidence is `UnknownOutcome`. Technical recovery failure is `RecoveryUnavailable`. Explicit authorized closure for an owned order inserts an append-only fence, then commits. Only committed closure establishes `NotApplied`. Late execution returns the closed-key outcome and cannot accept. Correlation conflicts leave the key intact. An uncertain closure commit must be recovered again. Business preconditions, version checking and all owner transaction validation remain authoritative for actual acceptance. No acceptance or derived Sales Order is created by closure.

Legacy receipt-free keys have no server-side admitted actor or payload record. The original browser identity provides correlation, and the server applies trusted Company/Actor context, existing permission, owned target, exact request, and the actor-attributed closure fence. Original initiator proof is unavailable for an unused legacy key. Once a receipt or closure exists, other actors cannot retrieve it. The company-wide fence prevents later execution for any actor. A stronger pre-admission protocol would require a separately approved scope.

## Shared client conflict classification

Every pending entry is scoped to the current Company and actor. The registry survives workspace changes, reload and authentication interruption. Authorized reads may continue. Corrupt or unavailable evidence fails closed for writes. The positive independence rules below apply cumulatively across all unresolved entries. Server validations continue to govern every action.

| Pending operation | Independent commands supported | Restrictions |
|---|---|---|
| CO-accept, CO-reject | Independent CO creation, direct SO creation, verified other CO decisions/derivation, verified unrelated Sales or execution source, CP-01 and CP-02 for another action | Same CO, unknown lineage, related Sales/execution, lifecycle and applicable approval/policy changes |
| CO-create | Independent creation for another verified relationship | Same relationship duplicate and unclassified writes |
| DerivedSalesCreate | Independent CO creation and other verified CO commands | Same source, unknown lineage and unclassified writers |
| DirectSalesCreate | Independent CO creation and verified CO decisions/derivation | Unclassified related or shared-resource writes |
| DirectSalesMaintain, SalesCommit, FulfillmentPlan, SAL-13/14/15 | Independent CO creation and verified CO commands where stored source establishes independence | Same/unknown source and unclassified Sales, capacity or inventory effects |
| SalesPrice | Above, plus different Sales Order pricing, commitment and planning | Same SO or unclassified writes |
| FulfillmentDestination | Independent CO creation and verified unrelated CO commands, destination/departure/delivery for a different verified Fulfillment | Same execution or unclassified writers |
| FulfillmentCancel, StockDeparture, SuccessfulDelivery, ShipmentRecord, ReservationCreate/Release | Independent CO creation and verified unrelated CO commands | Shared stock, allocations, same/unknown source, unclassified writes even across different aggregate IDs |
| ReservationPolicy | Independent CO creation and verified CO commands | Inventory and unclassified shared effects |
| RelationshipLifecycle, WF-01, WF-02, CFG-04 | Authorized read-only access | Unverified shared eligibility and workflow dependencies |

Unclassified pairs remain conservatively restricted. Existing owner recovery paths remain in effect. Pending selection shows business number where present or available via an authorized typed read, original Persian timestamp, recovery status and restrictions. Missing business reference is explicitly indicated. Each owner may require the original payload for its existing recovery. Acceptance provides original lookup, explicit same-key retry, and explicit closure. Authentication expiry routes to sign-in while retaining records.

## Persistence and rollout

Migration `20261220183834_CloseUnusedCustomerOrderAcceptanceKeys` adds `sales.ClosedCustomerOrderAcceptanceKeys` with Company + SHA-256 key hash primary key, exact key/request bytes, order FK, actor, timestamp and order index. Existing data and acceptance receipt schema are preserved. No backfill. The [migration and deployment plan](../../specs/work-items/BUG-003-command-recovery/plan.md) includes isolated schema verification, backup and rollback. Older acceptance writers do not enforce the fence, so stop all writers before migration and keep writes disabled if rolling back to incompatible binaries. The Product Owner approved the controlled live migration and deployment. The verified backup preceded migration, which added exactly the intended table and migration entry. All ten previously skipped BUG-001 tests passed on disposable SQL databases. The [verification record](../../specs/work-items/BUG-003-command-recovery/verification.md) includes the complete deployment evidence. CO-000004 remains Open and its original recovery awaits the Product Owner's choice.

## Manual acceptance defect 7-A — approved correction

The Product Owner observed that switching from the pending CO-000004 acceptance to independent CO-000005 left the warning and recovery actions visible. The journey stored the last unresolved operation in refs and used a workspace-wide uncertainty flag for rendering. Recovery used the saved target, expected version and idempotency key even while another order was selected. The advisory readiness label also described its `Unknown` state as a request requiring review, although the specific server read was a readiness assessment. Its `asOf` value is refreshed for each target.

The React recovery display and action entry now use the exact pending record for authenticated Company, actor, operation and selected business target. Global selection restores that record's target explicitly. The callback re-reads the registry and checks the original identity before submission. The original request timestamp remains the persisted `submittedAt`. Readiness `asOf` and the local latest recovery-check time have different labels. Independent read contexts can change without carrying another record's inline recovery controls. Owner panels identify their original target and keep their conservative dependency restrictions where independence is unverified. The approved Sales acceptance contract, persistence and migration are unchanged by this UI correction.

## Final post-acceptance verification — 2026-12-21

The Product Owner chose the authorized unused-key closure for CO-000004 and confirmed its terminal outcome, absence of recovery panels after reload, Open order state and enabled acceptance review. SELECT-only verification established exactly one acceptance closure with Company HAMGAM-DEMO, actor DEMO-ACTOR, the original target and version, and SHA-256 matching the persisted key bytes. CO-000004 retains its original line, 20 EA, CR-002, version and Open state, with zero decision facts, acceptance receipts and derived Sales Orders. All other 62 table data hashes, all 63 schemas and 43 migration rows match the post-correction baseline. The closure contract and previously executed SQL fencing test establish that the same key cannot execute later. The source of the original browser key correlation is Product Owner confirmation; the original key was unavailable for independent pre-closure capture. The [verification record](../../specs/work-items/BUG-003-command-recovery/verification.md) includes actual database evidence and focused regressions. T010 is complete.

## Traceability

BUG-001 / REC-14, BUG-002-B, API-D015, API-D016, API-D024, UI sections 16–17 and UI-AC-018, FSPEC-SALES-003, TAD-D020, GOV-002. The [work item](../../specs/work-items/BUG-003-command-recovery/spec.md) records the specified outcomes and verification. Help Center content and UI-019 changes are preserved. The Product Owner explicitly selected recovery for CO-000004 and confirmed acceptance of BUG-003.


### ADR-010 compatibility (2026-12-23)

SalesPrice is now a historical recovery-only operation. Existing pending entries retain exact actor, Company, order, version, request fingerprint and original receipt checks. New manual mutations are retired. Pending recovery and scoped blocking for all other operations remain governed by this decision.
