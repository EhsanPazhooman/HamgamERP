# BUG-002-B — Fulfillment planning recovery

## Context and decision

The failed UX-007 transaction reached the Fulfillment write path, then rolled back when Inventory rejected the warehouse display-name migration. The BUG-002 fix restored that schema compatibility. A second defect remained. A success-only receipt table makes absence ambiguous after a rollback, a request that never reached the server, or a request still racing with recovery. The legacy browser record includes the original fingerprint and key. It lacks enough material to reconstruct the command.

Keep the atomic success receipt and add a durable, terminal closure for an unused planning key. The Fulfillment owner takes a transaction-owned SQL application lock scoped to Company, trusted actor, operation, and key for submission, lookup and closure. An active holder yields `InProgress`. After obtaining the lock, closure first checks and replays any existing result. Only the absence of a success receipt and a committed closure together establish `NotApplied`. A later request carrying the closed key cannot create a plan. The Company and actor come from the trusted security context. Closing additionally requires a Sales Order owned by the active Company and current planning permission.

Keeping an outcome-only lookup would leave legacy requests blocked. Retrying the same payload works when the original data are available. New browser entries persist only the canonical planning fields required for that explicitly confirmed retry. A complete durable queue with leases and worker takeover would add lifecycle and deployment overhead for a synchronous command. The solution uses one additive table and the existing owner transaction. It applies to planning first. Other commands need their own owner-level review before adopting closure semantics.

## Lifecycle and rollout

- Successful command creation, allocation, Inventory evidence and the original outcome commit atomically. Replay uses the original version and allocation snapshot even after the plan changes.
- Before commit, an exception can yield a technical error or a lost response. An absent receipt does not prove that the original request failed. Explicit closure records that this key can no longer produce a business effect. The record does not infer a historical failure cause.
- Read-only lookup can return missing/uncertain, busy, infrastructure unavailable, a committed plan or a durable closure. The browser keeps an uncertain pending entry. A confirmed closure permits a new review using current Sales and capacity information.
- Stop all older planning writers before rolling out migration `20261216184512_CloseUnusedFulfillmentCreateKeys` and the new Host. Keep the closure table when rolling back application binaries. Older binaries ignore closed keys and cannot safely be used for writes after closure has been enabled. No business rows are backfilled.
- Checkpoint responses include `X-Correlation-ID`. Logs record trace, operation, stage, outcome and safe exception classification. They omit raw request values, credentials, exception messages and connection parameters.

## Verification and outstanding UAT

G09 exercises SQL contention, rollback, closure persistence across a new context, original outcome replay and prevention of late writes in a disposable database. Frontend fixtures cover reload, an explicit same-key retry, a legacy entry, unavailable recovery and a confirmed result with unavailable secondary reads. The manual UAT database remains on the existing Sales Order. Closing the key and confirming any new plan are separate Product Owner actions.

The local rollout on 2026-12-16 verified a copy-only backup and applied only the Fulfillment migration. Before/after comparisons showed identical business-table hashes and read responses. The migration history gained one row and the closure table was empty. The historical key still returned `UnknownOutcome` on read-only lookup with a trace identifier. No closure or planning request was submitted for that key. Frontend tests passed 84/84, HTTP fixtures 10/10, G09 98/98 and JWT HTTP 19/19. G07 passed 259 with 10 SQL opt-in tests skipped. Read HTTP reproduced the same four unrelated failures.

Related decisions and acceptance criteria include TAD-D020, API-D015, API-D016, API-D024, FSPEC-FUL-001 and UI-AC-018. [Development governance](GOV-002-Evolutionary-Development.md)
