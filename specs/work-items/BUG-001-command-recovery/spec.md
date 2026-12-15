# BUG-001 — Command recovery remediation

Status: **PARTIAL; Option B conditionally approved for implementation, beginning with CO-create.** See `owner-decision.md` for the subsequent Project Owner decision and its boundaries. No completed reconciliation contract or verified protocol is implied.

## Problem and evidence

The browser registers a pending record before submitting a command. Customer Order creation persists its receipt with the business result; a missing receipt can therefore mean either no committed result or an operation that has not yet committed. `RecoverByActorAndKeyAsync` returns recovery unavailable for missing or unsuitable evidence and the checkpoint maps that to `UnknownOutcome`. The registry conservatively blocks commands; recovery cannot resolve a record without validated authoritative evidence. The reported `CMD-001` fingerprint mismatch and lack of a receipt are incident observations, not proof of its historical cause or non-execution.

The registry is shared by 23 operation types, with owner-specific recovery implementations and different contracts. This is a shared architectural concern, not evidence that all operations have identical persistence or safe independence. Actor, Company, original request binding and original outcome validation remain mandatory.

## Authority and scope

Constitution principles II, IV, V, VI, VII and VIII; GOV-001; approved API §§5.2–5.6 and API-D015/016/024; relevant Sales, Inventory and Fulfillment business rules and functional specifications; ADR-004, ADR-006 and ADR-007. `G07-OD-BN-01/owner-decision-request.md` records unresolved C-R scope tension, evidence retention and reconciliation. Customer Order creation has a separately bounded approved same-key decision there; it must not be extrapolated to all C-R operations. Roadmap and Implementation Plan are sequencing guidance, not semantic authority.

## Required behavior and invariants

Successful recovery reads the original outcome and validates Company, Actor and original request; it never executes the action. Missing evidence, malformed responses, mismatches, unavailable services and stale environment records remain uncertain, not proof of rollback. The UI identifies the action, states that its outcome is unknown, offers recovery and support escalation, and preserves the record. No new key, payload mutation, silent clearing, unauthorized disclosure, weakened expected-version check or fabricated business fact is permitted. Unrelated operations may proceed only after their independence is established per operation and ownership contract. A reconciliation action must be attributable, auditable, transactionally fenced against delayed submissions and commits, and cannot depend on absence of a receipt alone.

## Recovery transitions

Existing records: Pending/RecoveryNeeded → Resolved only after an authorized, validated original result. A known definitive non-execution may become resolved only where the applicable existing contract proves it. Unknown evidence remains pending with an escalation path. Any additional prepared, submitted, fenced, rejected or reconciled states and their transitions are proposals requiring an approved protocol, not business lifecycle states. Existing records lack a trustworthy pre-submission marker and full request, so they cannot be retroactively classified as unsubmitted.

## Acceptance and verification

Test committed-result recovery after later resource changes; interruption before submission; lost response, rollback, missing receipt, malformed response, mismatched fingerprint, Actor and Company; stale browser records, multiple tabs, reload, restart and database replacement; concurrent and delayed execution, fencing races, same-key replay and different-content conflicts. Verify no duplicate facts, false certainty or cross-scope access and exercise Customer Order through Delivery. Use isolated SQL fixtures; do not mutate the demo database during regression tests. Passing tests and review are required before any cleanup preview or reset.

## Components and implementation plan

Registry and all owning UI workspaces; checkpoint endpoints, owner-specific command and recovery adapters, receipt stores, authorization and SQL transaction boundaries; startup environment identity and observability; unit, HTTP, SQL and browser tests. Inventory each operation's transaction and receipt boundary before introducing a shared protocol. First improve truthful UX without changing state transitions; then implement only owner-approved protocol and migration with contention tests; verify all affected workflows and only then prepare a reviewed demo reset.

## Original decision proposal (historical; see subsequent owner-decision.md)

Approve or amend a bounded reconciliation contract: durable Company/operation/identity-scoped intent and versioned request binding; actor-authorized recovery and attributed administrative reconciliation; transactionally enforced fencing shared by all submission paths, including late and concurrent requests; original outcome retention and failure categories; safe migration and treatment of pre-existing records lacking durable intent; environment-generation identity and restore/clone handling; and operation-by-operation scope and permission. Define whether and under what proof a fenced intent may be retried with the original identity and exact request, or closed as non-executed. Explicitly resolve C-R versus C-M scope and specify retention, audited authority and disclosure boundaries. A fence must be established at the actual authoritative execution boundary, serialize with every existing command path, and cannot retroactively prove that an untracked in-flight request has stopped. Existing unknown records require a separately approved quiescence and evidence procedure; no elapsed timeout or absent receipt suffices.

Alternatives: (A) approved durable intent plus fence, staged per owner, provides future safe resolution but requires migrations, complete endpoint coverage and careful restore handling; (B) manual investigation only preserves safety but cannot guarantee closure or unblock; (C) clear on missing receipt is unsafe and rejected. Recommend A with explicit legacy reconciliation procedure, subject to owner review and independently verified SQL race tests. This document is a proposal, not approval.
