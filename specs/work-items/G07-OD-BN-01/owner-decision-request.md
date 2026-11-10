# G07-OD-BN-01 — Business Number owner decision request

**Purpose:** Request separate owner decisions; this document makes none. All seven decisions below are pending. The proposed SQL experiment requires its own explicit authorization. Preparation of this request authorizes no implementation, database access, migration, or release.

**Owner-endorsed policy candidate:** The owner endorsed the P0.1-R1 policy direction and selected P-08 Option A — Versioned Policy with Runtime Conformance Verification — for continued design only. [P0.2-RC2](policy-appendix-p02-rc2.md) is the current review candidate; [P0.2-RC1](policy-appendix-p02-rc1.md) remains the unchanged prior draft. See the [version and history readiness assessment](version-and-history-readiness.md). Binding OD-BN-01 Governance Approval remains PENDING; Unicode and policy version pinning and historical compatibility and collision handling require explicit final review. Historical collision status is UNKNOWN. OD-BN-02 through OD-BN-07 remain pending. Neither SQL experimentation nor production persistence is authorized; physical Option B has not been selected for production.

## Basis and current evidence

- **Binding scope:** GOV-001 governs authority; confirmed or explicitly approved content applies only within its approved scope. Domain Glossary §12.2 and Domain Model §21 distinguish a human-facing Business Number from technical identity. BR-SHARED-005/011 and FSPEC-SHARED-003 require a number on initial creation and uniqueness within Company + Business Object Type; BR-SHARED-003 prohibits reuse after closure or cancellation, BR-SHARED-004 prohibits silently changing a referenced number, and BR-SHARED-013 preserves valid historical references. FSPEC-SALES-001 requires a number for a newly created Customer Order. API-D005/006/007 and SAL-01/02 separate stable technical identity from owner-specific, typed number lookup.
- **Current implementation, not a business decision:** `CustomerOrderBusinessNumber` rejects null or whitespace-only strings and currently uses .NET string equality; it has no explicit business length limit. The Sales row encodes UTF-16 code units as bytes and maps the number to `varbinary(max)`. The candidate has no complete scoped uniqueness guarantee: EF Customer Order writes and Business Number lookup are blocked. This encoding and equality are implementation observations, not an approved equality policy.
- **Candidate evidence:** G07-SPIKE-01/02 compare physical approaches and test a model, not SQL Server. ADR-002 selects SQL Server 2025 as an engineering compatibility target; ADR-003 selects EF Core with the Microsoft SQL Server provider as the default while leaving physical schema, isolation and locking open. Existing G07 checkpoint evidence records partial implementation and pending formal acceptance.
- **Finite capacity:** SQL Server and application resources are finite even without a business-visible limit. A capacity failure must be explicit; silent truncation, normalization or reformatting is not a substitute for a decision.

## OD-BN-01 — Business Number equality

**Source authority:** Domain Model §21; BR-SHARED-011; FSPEC-SHARED-003; API-D006/007. These define scope and lookup, not a complete equality policy.

**Question:** Which values represent the same Business Number, and which inputs are valid for users and integrations?

**Options and consequences:** (1) Exact ordinal UTF-16 code-unit equality preserves case, whitespace, distinct Unicode normalization forms and, where allowed, unpaired surrogates; visually similar values can be distinct and some tools cannot safely display or interchange invalid code units. (2) An explicitly specified normalization or business-oriented policy can improve human matching but must define case, leading/trailing/internal whitespace, Unicode normalization, invalid code units, display, stored original values, versioning and collision handling; distinct inputs could become equivalent. Rejecting unsupported input is a separate explicit policy choice.

**Recommendation and tradeoff:** Review the owner-endorsed P0.2-RC2 candidate for equality and allowed inputs before choosing physical keys; compare human usability and interoperability against exact preservation. Endorsement of this direction is not a binding decision.

**Required verification:** Owner-reviewed examples for case, spaces, embedded nulls, composed/decomposed Unicode, supplementary characters and unpaired surrogates; interoperability and exact comparison tests for the selected policy.

**Status:** OWNER DECISION PENDING

**Owner decision:** ____________________

**Approval date:** ____________________

## OD-BN-02 — Length and capacity

**Owner-selected design directions:** Option A — Explicit Business-Visible Length Bound — is selected for continued design only. For a valid candidate, `BusinessLength = CountUnicodeScalars(NFC(DisplayValue))`: count Unicode scalar values in an internal NFC copy of the accepted Display Value, not the Match Key; do not silently rewrite the original. Scalars differ from UTF-16 code units and grapheme clusters; U+200C counts as one scalar where permitted by the candidate policy. Malformed-input validation remains separate; no new validation stage or implementation is selected. P0.2-RC2 equality remains NON-BINDING.

A shared default Business Number length bound is the selected design direction. An individual Business Object Type may have an exception only when separately reviewed and explicitly approved. No numeric default or type-specific exception is approved, and no automatic override is authorized. Exception criteria, approval process and lifecycle remain unresolved. The approved Company + Business Object Type uniqueness scope is unchanged. See the [capacity decision brief](od-bn-02-capacity-decision-brief.md).

**MVP capacity-design assumption, owner-selected for continued design only:** For Customer Order, Sales Order, Fulfillment and Delivery Document, consider internal Hamgam use and already-approved domain-specific API lookup. No NEW external integration, import, printing or partner-numbering commitment is introduced. This does not prohibit all external-facing behavior or weaken approved API, document, reference or history semantics. Numeric maximum and enforcement point remain PENDING; binding OD-BN-02 approval remains PENDING.

Shared and exception numeric maxima, exact lifecycle enforcement point, physical capacity and index feasibility, historical compatibility treatment, and binding approval remain unresolved; historical compatibility status is UNKNOWN. The owner decision and date fields below are reserved for binding sign-off. This direction does not approve a SQL unique index, SQL experimentation or production persistence.

**Source authority:** BR-SHARED-005/011; FSPEC-SHARED-003; Domain Model §21. No business-visible maximum is established by this request.

**Question:** Should a business-visible maximum or input restriction be specified, and how should unavoidable physical capacity failures be reported?

**Options and consequences:** (1) An explicitly approved business bound may make an exact index practical, but rejects otherwise usable inputs and needs a measured unit and interoperability policy. (2) No new business bound preserves the current broad input space, but finite database, index, memory and transport capacity can still reject values. In either case, values that cannot be represented must fail explicitly; never silently truncate.

**Recommendation and tradeoff:** Decide business constraints separately from physical limits; measure actual end-to-end capacity before assigning any number. No maximum is proposed.

**Required verification:** Boundary and oversized input tests through domain, encoding, database, lookup and interfaces, including explicit failure and absence of truncation.

**Status:** OWNER DECISION PENDING

**Owner decision:** ____________________

**Approval date:** ____________________

## OD-BN-03 — Physical uniqueness design

**Source authority:** BR-SHARED-003/011/013; ADR-002/003; FSPEC-SHARED-003. Spikes 01/02 are non-binding technical evidence.

**Question:** Subject to equality, capacity and writer controls, which owner-store design should enforce scoped uniqueness and support exact lookup?

**Options and consequences:** **A:** An owner-approved bounded value and exact scoped unique index can provide database enforcement, subject to index key capacity, representation and equality verification; it requires an acceptable bound. **B:** Store full values, serialize cooperating scoped writers transactionally, then compare exact complete values; this avoids requiring an index-sized business bound but depends on fresh reads, isolation, all-writer controls and may cause contention. **C:** Use a hash to narrow candidates, then compare complete values exactly and atomically handle collisions; it may reduce search cost but adds collision-bucket synchronization and hash-version complexity. A hash is never equality. All designs retain finite physical limits and require historical ownership controls.

**Recommendation and tradeoff:** If separately authorized, investigate B first in a disposable experiment; coarse scope locking is easier to reason about but may reduce throughput. This is not a production selection or approval; A or C may be preferable after decisions and measurements.

**Required verification:** SQL equality and capacity, concurrent duplicate attempts, rollback, history, bypass, lookup and isolation; for C, deliberate hash collisions and hash-version changes.

**Status:** OWNER DECISION PENDING

**Owner decision:** ____________________

**Approval date:** ____________________

## OD-BN-04 — All-writer enforcement

**Source authority:** ADR-003 module ownership; BR-SHARED-003/004/011/013. A cooperative application lock alone is not a database uniqueness constraint.

**Question:** Which entry points and permissions may create, change, delete, import, repair or migrate number ownership, and how are bypasses prevented, detected and handled?

**Options and consequences:** (1) Restrict writes to approved owner-controlled entry points with least-privilege database permissions and governed repair/migration paths; operational access becomes more constrained. (2) Permit specified direct SQL or bulk paths only if they enforce the same chosen invariants and are separately controlled and verified; each additional writer increases bypass risk. Determine whether violations block writes, raise an integrity incident or trigger another explicitly authorized response.

**Recommendation and tradeoff:** Define and review every writer and exceptional procedure before a cooperative design can be considered for production. Restrictive access reduces bypass risk but requires workable recovery and operations procedures.

**Required verification:** Permission and bypass tests for application, direct SQL, bulk, administrative, repair and migration paths; lock-acquisition failure and protocol-violation behavior.

**Status:** OWNER DECISION PENDING

**Owner decision:** ____________________

**Approval date:** ____________________

## OD-BN-05 — Historical number ownership

**Source authority:** BR-SHARED-003/004/013; FSPEC-SHARED-003. Non-reuse after closure or cancellation and valid historical references are already required.

**Question:** What durable ownership and deletion controls preserve those requirements through archival, correction, repair and any permitted deletion?

**Options and consequences:** (1) Retain durable ownership evidence independently of the current object, potentially including a tombstone; this adds retention and consistency obligations. (2) Protect and retain the authoritative object and its number through controlled lifecycle and deletion rules; this reduces separate ownership data but makes deletion/archival controls critical. Neither option specifies an approved schema or overrides other retention obligations.

**Recommendation and tradeoff:** Choose enforceable retention and repair controls with the physical design; preserve ownership and valid historical references regardless of the mechanism.

**Required verification:** Closure, cancellation, archival, attempted deletion, repair and rollback tests demonstrating no reuse and preserved references under the chosen policy.

**Status:** OWNER DECISION PENDING

**Owner decision:** ____________________

**Approval date:** ____________________

## OD-BN-06 — Issuance and unknown outcomes

**Owner-selected OD-BN-06 Option A:** Owner selected Hamgam-generated Business Numbers for continued MVP design only, for Customer Order, Sales Order, Fulfillment and Delivery Document. No Actor-supplied Business Number is proposed in this MVP candidate direction; no future override policy is selected. No NEW third-party numbering integration requirement follows. This is not binding OD-BN-06 approval and does not approve a central cross-module issuer service.

Approved creation-time numbering remains unchanged; uniqueness remains Company + Business Object Type and stable technical IDs remain independent. Successful Create requires an assigned, durable, referenceable Business Number. Issuer authority and domain ownership, interfaces, generation format and algorithm, sequence/reset/gap behavior, durable ownership, atomic persistence and transaction boundaries remain unresolved. Known non-commit and unknown commit outcomes require separate handling; reconciliation, retries and idempotency remain undecided. No automatic safe retry, replay, number reuse or gapless sequence is implied. SAL-01 is C-R and is not automatically subject to the complete C-M replay protocol.

**Source authority:** FSPEC-SHARED-003; FSPEC-SALES-001; SAL-01 (C-R); API action semantics. The number must exist on successful initial creation; SAL-01 is not automatically subject to the complete C-M replay protocol.

**Question:** Who issues numbers, when is ownership durable, and how are failed or uncertain creation outcomes reconciled?

**Options and consequences:** (1) A separately specified issuer and durable ownership/reconciliation mechanism can support controlled recovery but requires operational and transactional design. (2) A more limited issuer and explicit manual reconciliation could defer automation but requires procedures for uncertain results and possible unused numbers. (3) Defer issuance and production creation until these contracts are resolved. None defines a sequence, format, reset rule, gap guarantee or automatic retry.

**Recommendation and tradeoff:** Decide issuance authority and an explicit recovery contract together, preserving the distinctions between issuance, known persistence success, known non-commit and unknown commit outcome. Durable idempotency, retention and recovery need separate authorization and evidence; a lost response is not proof of failure or permission to retry safely.

**Required verification:** Issuer failure, collision, rollback, commit acknowledgment loss, reconciliation and any separately approved recovery behavior; successful creation only after known persistence.

**Status:** OWNER DECISION PENDING

**Owner decision:** ____________________

**Approval date:** ____________________

## OD-BN-07 — Isolated SQL verification

**Source authority:** ADR-002/003; G07-SPIKE-01/02 external-verification backlog. Provider-free model tests establish no SQL concurrency property.

**Question:** Will the owner separately authorize a bounded disposable SQL Server experiment, and under what target, access, cleanup and reporting conditions?

**Options and consequences:** (1) Authorize a separately reviewed disposable-only experiment with defined scope and safeguards; it can produce runtime evidence but cannot approve a production design. (2) Defer experimentation; production persistence remains blocked and SQL behavior remains unverified.

**Recommendation and tradeoff:** Seek explicit authorization for an isolated experiment after equality examples and a candidate protocol are reviewable. No harness is created or run by this request.

**Required verification and proposed boundary:** A verified disposable SQL Server database only; no production connection or credentials, no application migration, controlled least-privilege permissions, explicit target validation and cleanup. Test exact value/capacity behavior, concurrent writers, locks and transaction failures, isolation and stale snapshots, bypass writers, historical ownership and rollback, uncertain commit simulation, and contention. Report test configuration and failures; never infer production readiness from the experiment alone.

**Status:** OWNER DECISION PENDING

**Owner decision:** ____________________

**Approval date:** ____________________

## Release stop/go boundaries

| Action | Current status | Necessary prerequisites before a separate go decision |
| --- | --- | --- |
| Disposable SQL experimentation | BLOCKED | Explicit authorization of target, isolation, permissions, scope, cleanup and no-production boundary. |
| Select production physical design | BLOCKED | Owner decisions on equality, capacity, enforcement, history and recovery; reviewed design and relevant external evidence. |
| Enable EF Create | BLOCKED | Approved issuance, physical uniqueness, writer controls, atomicity and outcome contracts; implementation review and applicable SQL evidence. |
| Enable Business Number lookup | BLOCKED | Approved equality and owner-scoped exact lookup design; capacity and SQL comparison evidence. |
| Apply production migrations | BLOCKED | Approved physical design, independently reviewed migration and rollback/operations plan, environment-specific authorization and verification. |
| Formal G07 gate acceptance | BLOCKED | All applicable gate criteria, decisions, implementation and verification completed and formally reviewed by the responsible authority. |

These are necessary prerequisites, not automatic authorization. Complete SAL-01/SAL-02 behavior, production security and durable recovery remain outside this decision request.
