# G08 / WP-04 kickoff and readiness gaps

**Status: PROPOSED PARALLEL PREPARATION — NOT READY FOR GATE ACCEPTANCE.** The Owner directed G08 preparation while G07 is administratively closed for now. The [G07 handoff](../G07-CLOSURE-G08-TRANSITION-01/handoff.md) retains G07 as In Progress / Blocked and lists its unresolved obligations. No implementation, G07 acceptance, SQL or production use is authorized by this record.

The roadmap section C gives G08 priority to derived Draft, pricing/material data, explicit Commit, snapshots and provenance, with no automatic Commit or duplicate derivation; its G15 separately identifies the direct Sales Order secondary path. The Implementation Plan WP-04 includes the direct Draft contract; approved FSPEC-SALES-005 and SAL-06/07 remain valid, without advancing that secondary execution path by this kickoff. Roadmap planning does not create business rules.

| Source | Required scope and readiness |
|---|---|
| FSPEC-SALES-005; SAL-06/07; BR-SALES-024 | Direct Draft may be incomplete and is not Commitment; its contract remains in scope, while the roadmap sequences the secondary path later. |
| FSPEC-SALES-006/009; SAL-08/11; BR-SALES-003/010/015/026/027 | Derivation requires an Accepted source, complete source-line provenance and at most one derived order per Customer Order lifetime, including after cancellation. It creates Draft only. |
| FSPEC-SALES-007/008; SAL-10; BR-SALES-002/007/011/016 | Explicit Commit requires all lines complete, active relationship, single currency and applicable prerequisites; committed context and attribution are immutable. |
| FSPEC-SALES-010; SAL-09/11; BR-SALES-001/007 | Query actual typed provenance and derive commitment progress from real facts; do not invent a Customer Order state or treat Acceptance/Draft as Commitment. |

## Dependency matrix

| Classification | Work | Evidence/condition |
|---|---|---|
| **INDEPENDENT** | After a separately authorized implementation task and required Ready Gate, develop Sales-owned Draft domain/provenance invariants and provider-free tests from controlled Accepted-order fixtures. | No SQL or production wiring; fixtures are test-only, not proof of source existence, concurrency or durable uniqueness. |
| **INDEPENDENT** | Prepare traceability for FSPEC-SALES-005..010 and SAL-06..11. | Use the existing Spec Kit sequence: source-scoped specification, plan, tasks, implementation and evidence. This kickoff is not a generated feature specification or a Ready Gate approval. |
| **DEPENDENT** | Real derivation and typed provenance/read paths. | Require authoritative durable Accepted Customer Order, scoped number ownership, source/line identity and atomic one-per-source enforcement. |
| **DEPENDENT** | Real explicit Commit and immutable snapshots. | Require durable versioning, decision/outcome atomicity, security, Party/Product and applicable CP-02 coordination through commit. |
| **BLOCKED** | G08 number issuance/lookup, C-M replay and physical persistence activation. | RG-01..05 are nonbinding; historical collision status UNKNOWN; RG-06 SQL authorization/evidence absent. G07 EF and Host guards stay active. |
| **BLOCKED** | G08 Gate verification or downstream E2E based on assumed G07 closure. | G07 acceptance and mandatory cross-cutting evidence remain unresolved; no waiver or transfer has been approved. |

## Proposed first implementation slice — separate authorization required

**G08-DRAFT-PROVENANCE-01:** implement only Sales-owned provider-free Derived Sales Order Draft and source-line provenance invariants under FSPEC-SALES-006/009, SAL-08/11 and BR-SALES-003/010/015/026/027. Candidate components: `src/Modules/Sales/Hamgam.Sales/Domain/` for Sales Order Draft and typed source/line values, plus a G08 test project under `tests/` following the approved Spec Kit feature workflow. Reuse existing Customer Order identity/line types or published Sales contracts as appropriate; do not change baseline or activate a production store.

Tests should use clearly labeled Accepted Customer Order fixtures and cover full source-line mapping including repeated Products with distinct line IDs, preserved source relationship and quantities, rejection of non-Accepted sources or added out-of-scope Products, immutable provenance, Draft without automatic Commitment, and Company isolation where the existing owner contract establishes it. The lifetime max-one invariant requires a durable owner-side uniqueness/transaction contract: a domain test or fixture cannot prove it across orders or cancellation.

**Stop conditions:** a missing approved semantic or Ready Gate; unavailable source ownership contract; any need to assume a real Accepted Customer Order, production issuer, unique-index design, idempotency binding, cross-module consistency or SQL. No production fixture or fake Accepted order may be registered. Explicit Commit, durable derivation, historical max-one enforcement and G08 gate acceptance remain subsequent work with their own decisions and evidence.
