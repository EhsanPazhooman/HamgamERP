# G08 Binding and Owner Decision Pack

**STATUS: DRAFT — NOT APPROVED**  
**PRODUCTION BINDING: NOT AUTHORIZED**  
**SQL VERIFICATION: NOT AUTHORIZED**  
**G07 ACCEPTANCE: BLOCKED**  
**G08 ACCEPTANCE: NOT GRANTED**

Prepared from the live repository at `4780367dfff154b54a9826591a744a6770060c30`. This is a request for decisions, not an approval, implementation instruction, exception, or authorization to connect to a database. Every approval field below is **PENDING**. Suggested roles identify participants, not a claim that the roles or delegations have been appointed. Project Owner identifies the responsible authorities and records separate approval for each selection, conditions and effective scope.

## Authority and existing position

[GOV-001](../../../docs/decisions/GOV-001-SDD-Foundation-Ratification.md), [AGENTS.md](../../../AGENTS.md), [Constitution](../../../.specify/memory/constitution.md), and controlled [baseline](../../../docs/baseline/) govern. Domain Model §9 and Technical Architecture module/consistency boundaries keep Sales the only writer of Sales state; Party and Product own their facts. ADR-002 selects SQL Server 2025 as engineering compatibility target subject to validation, not a connection or production deployment; ADR-003 selects EF Core 10/Microsoft provider by default, not schema, isolation, locking or transaction design. ADR-009 selects security boundary principles, not a production authentication provider or permission catalog. Proposed roadmap sequencing is not authority to change business rules.

[G07 handoff](../G07-CLOSURE-G08-TRANSITION-01/handoff.md) records G07 In Progress / Blocked and RG-01..06; [G08 kickoff](../G08-WP04-KICKOFF-01/kickoff.md) is proposed readiness material, not Gate approval. The Owner separately authorized the provider-free G08 implementation; [G08 evidence](../G08-WP04-CORE-01/evidence.md) records its partial scope. Its fakes and transaction seams are not production authorization, SQL evidence, or durable guarantees. Historical collision inventory is **UNKNOWN**. Existing EF/Host guards remain active. Direct Sales Order is sequenced at G15; cancellation/closure at G16 and CP-02 workflow implementation at G17 do not waive existing prerequisite checks.

## RG-01 — Business Number equality and historical compatibility

- **Decision owner:** Project Owner, with Sales/domain authority, architecture/data and operations reviewers. **Approval: PENDING.**
- **Sources and fixed requirements:** BR-SHARED-003/004/005/011/013; FSPEC-SHARED-003; API BusinessNumber/ResourceRef and SAL-02/09; Constitution V/VI. Numbers remain typed, Company + Business Object Type scoped, historically referencable and non-reusable; identifiers are distinct from numbers. Historical facts cannot be silently rewritten.
- **Open decision:** equality, Unicode normalization and versioning; capacity; compatibility with existing issued references; collision inventory and disposition. Existing candidate vectors/policy are not binding.
- **Options:** A: versioned canonical matching with an explicit compatibility map and collision quarantine; + coherent future comparisons, − migration/mapping and collision investigation are required. B: preserve legacy matching for existing references, with a separately versioned policy for new issuance and explicit cross-version lookup; + preserves historical behavior, − multiple comparison paths and ambiguity handling are more complex. Neither permits reassigning a historical number.
- **Recommendation:** choose only after an authorized inventory and cross-platform/provider evidence; provisionally evaluate A and B against the same collision and capacity vectors. No normalization form or collision winner is selected here.
- **Compatibility/dependencies/risk:** both must preserve typed Sales seams and legacy references, with RG-02 issuance and RG-03 storage following the chosen version. Inconsistent comparisons can make distinct records collide or historical lookup resolve incorrectly.
- **Acceptance and evidence:** documented matching/version/capacity rules, inventory scope and collision treatment; no silent reassignment; reviewed compatibility and rollback plan; representative Unicode, length and cross-version vectors, approved provider/platform tests and collision results. **Unblock:** responsible authorities approve the precise policy and historical assessment is completed or an explicit approved treatment is recorded.

## RG-02 — Issuance and lifetime ownership

- **Decision owner:** Project Owner and Sales/domain authority, with architecture/data and owners of every numbered object. **Approval: PENDING.**
- **Sources and fixed requirements:** BR-SHARED-003/004/005/011/013; FSPEC-SHARED-003; FSPEC-SALES-006/009; API SAL-08/09. Required business numbers are stable, typed, Company/object-type unique and non-reusable; one derived SO consumes the source for its lifetime, even after later cancellation.
- **Open decision:** responsible issuer, issuance timing and failure handling, representation of historical ownership, and enforcement covering every writer and import.
- **Options:** A: each owning module issues and enforces its scoped numbers within its owner transaction; + ownership boundaries are explicit, − coordination and consistent policies across modules are needed. B: an explicitly approved shared issuance service with published owner contracts while each module retains its state and authoritative invariants; + common issuance policy, − service failure and atomic coordination must be resolved. Neither authorizes cross-module writes or a particular index.
- **Recommendation:** evaluate A first for Sales; choose B only with an approved atomic ownership and failure contract across all writers. No issuer algorithm is selected.
- **Compatibility/dependencies/risk:** requires RG-01 matching, RG-03 atomic version/outcome model and RG-04 retries. G08 `IDerivedOrderTransaction` accepts an allocation but supplies no production issuer; provider-free duplicate tests prove only their fake. Missing a writer or releasing ownership permits duplicate references and broken provenance.
- **Acceptance and evidence:** approved writer inventory, scoped ownership and failure/retry behavior, historical and final-state retention, no duplicate outcomes; authorized integration tests for simultaneous issuance, rollback, duplicate derivation including retained ownership, all writers and historical lookup. **Unblock:** owners approve issuer/all-writer mechanism and evidence satisfies the applicable Gate; no SQL is authorized by this pack.

## RG-03 — Durable Sales state, version and atomic facts

- **Decision owner:** Sales Owner and Project Owner, with Architecture and persistence authority. **Approval: PENDING.**
- **Sources and fixed requirements:** Constitution II/IV/V; API-D013/014; FSPEC-SALES-003/006/007/008/009; SAL-04/08/10/11; Domain Model §9. Sales owns Customer and Sales Orders; source Accepted scope is complete and immutable; version protection and current dependency revalidation do not replace one another; material action and historical facts have one atomic business outcome.
- **Open decision:** durable owner records, opaque version source, source-read consistency, rehydration validation, historical snapshot representation, transaction and isolation strategy.
- **Options:** A: one approved Sales owner transaction coordinating version check, source ownership, state/fact and outcome; + direct atomic boundary, − must demonstrate cross-owner current facts through commit. B: an explicitly approved shared transaction coordinator over published owner contracts while each module writes only its state; + can coordinate Party/Product prerequisites, − stronger coupling and enlistment/consistency evidence. Both must meet strong consistency; an eventual projection alone is not acceptable.
- **Recommendation:** choose the smallest transaction boundary that demonstrably meets all owner and snapshot invariants; no schema, isolation level, locking or persistence algorithm is approved here.
- **Compatibility/dependencies/risk:** existing `ICustomerOrderReader`, `IDerivedOrderTransaction`, `ICommitSalesOrderTransaction`, versioned Sales readers and domain facts are seams only. RG-01/02 constrain number/source ownership, RG-04 outcome atomicity and RG-05 authoritative facts must fit the same business boundary. Without it, accepted source, stale versions, partial snapshots or non-rehydratable history may be misrepresented.
- **Acceptance and evidence:** source, full lines, relationship, version, state, decision, actor/time, snapshots and provenance round-trip without semantic change; stale and invalid rehydration rejected; no partial known-failure state; owner-issued result version corresponds to recorded outcome. Authorized integration tests must cover rollback, stale races, rehydration and owner boundaries. **Unblock:** approved transaction/version design and required evidence, without weakening current guards.

## RG-04 — Material command idempotency and recovery

- **Decision owner:** Project Owner and Sales Owner, with Architecture/Security and operations reviewers. **Approval: PENDING.**
- **Sources and fixed requirements:** API-D015/016/024; Constitution IV; SAL-08/10. Material commands require a scoped key; same scoped key and same canonical request replay the original recorded outcome, different request conflicts without execution; in-progress and uncertain outcome are distinguishable. Retry after uncertainty reuses the key.
- **Open decision:** concrete scope, canonicalization and version, retention, in-progress response/recovery and uncertain-outcome reconciliation. Scope used in tests is non-normative.
- **Options:** A: transaction-owned durable request/outcome ledger atomic with Sales state and facts; + supports original-result replay, − lifecycle, recovery and retention must be governed. B: an approved common idempotency component enlisted in the same owner transaction via published contract; + consistency across commands, − shared boundary and recovery coupling require proof. A non-atomic cache alone cannot satisfy the approved outcome obligation.
- **Recommendation:** compare A and B against atomicity and recoverability before selecting; do not choose a key partition or retention period here.
- **Compatibility/dependencies/risk:** `IDerivedOrderTransaction` and `ICommitSalesOrderTransaction` require replay/conflict and original version but provide no durable binding; depends on RG-03 and trusted scope context RG-05. Without atomic outcome recovery, retry can duplicate an action or report a false result.
- **Acceptance and evidence:** approved request identity and key scope, atomic original outcome including resulting version, conflict/no re-execution, in-progress and unknown recovery, explicit retention and post-retention behavior consistent with approved semantics; authorized crash/restart, rollback and retry tests. **Unblock:** responsible authorities approve the complete policy and Sales demonstrates its atomic durable behavior.

## RG-05 — Trusted context and current owner prerequisites

- **Decision owner:** Project Owner and Security authority, with Party, Product, Sales and CP-02/workflow authorities. **Approval: PENDING.**
- **Sources and fixed requirements:** ADR-009; Constitution II/IV/VI; BR-PARTY-002, BR-PROD-001; FSPEC-SALES-003/007; API-D013/014 and SAL-08/10. Effective Company and Actor are trusted boundary facts; authorization, business eligibility and approval are separate; current relationship/Product and applicable CP-02 must be revalidated at action time and remain consistent through Commit.
- **Open decision:** production identity/context and operation authorization binding, authoritative Party/Product/UoM/CP-02 contracts, and the consistency mechanism that keeps facts valid through the transaction.
- **Options:** A: approved owner reads/enlistment in a shared local transaction under published contracts; + straightforward consistency target, − each owner must support coordinated access. B: an explicitly approved versioned owner-fact validation protocol with a commit-time guard that proves the same invariant; + potentially less transaction coupling, − correctness and race handling require strong evidence. A readiness query or unverified precheck is insufficient for either.
- **Recommendation:** compare the two against actual owner capabilities and RG-03 consistency; keep unbound providers fail-closed. No role matrix, permissions, CP-02 applicability or external protocol is chosen.
- **Compatibility/dependencies/risk:** existing `IEffectiveContextAccessor`, authorizers, Party/Product contracts and `ISalesCommitPrerequisites` are seams; no production security or CP-02 binding is supplied. Depends on RG-03 transaction semantics and RG-04 scope decisions. Without it, unauthorized or stale/inactive cross-Company facts could produce an invalid commitment.
- **Acceptance and evidence:** named trust boundary, identity/Company establishment, operation authorization, owner fact and prerequisite contracts with failure and consistency behavior; authorized tests for denied/missing context, cross-Company leakage, revoked/inactive or changed facts at commit, CP-02 and atomic rejection. **Unblock:** each relevant owner approves contracts and the integration evidence passes.

## SAL-09 collection decisions — separately pending

API-D018 already requires cursor-based pagination and deterministic stable ordering and does not imply a snapshot. API-D019 already requires domain-allowlisted filters/sorts and rejection of unsupported requests; SAL-09 is Company-scoped and authoritative. These established requirements are not choices for this pack. The existing unfiltered `ISalesOrderCollectionReader` seam delegates ordering, page bounds and cursor to the owner; fake behavior is not an approved policy.

| Choice | Classification | Decision needed / condition |
| --- | --- | --- |
| Filter fields and semantics | Required before binding a filtered surface | Sales/domain and API authorities approve explicit allowlist; no arbitrary fields inferred. |
| Operators and syntax | Can be refined later for an unfiltered binding; required before exposing filters | API and Sales authorities select only for approved fields. |
| Allowed sorts and deterministic tie-break | Required before collection binding | Select stable ordering and tie-break consistent with API-D018/019; no order chosen here. |
| Cursor encoding and validation | Required before cursor binding | Define opaque encoding, malformed/tampered handling and compatibility; no format chosen. |
| Cursor Company/query scope and lifetime | Required before cursor binding | Define scope, expiry/restart behavior and authorization without cross-Company leakage. |
| Page-size bounds | Required before production collection binding | Set owner-approved policy and behavior for unavailable policy; no numeric limit inferred. |
| Concurrent changes | Already determined: no implicit snapshot guarantee; exact behavior can be refined later | State freshness/consistency and duplicates/omissions tradeoffs honestly; any stronger guarantee needs approval and evidence. |

## Dependency order and future binding work — proposal only

RG-01 inventory/policy and preliminary RG-03 transaction analysis and RG-05 owner-contract discovery can proceed in parallel as read-only planning. RG-02 depends on RG-01 and an agreed atomic model; RG-03, RG-04 and RG-05 must be designed together before implementation because owner validation, uniqueness and recorded outcomes share consistency obligations. RG-06 is a separate subsequent authorization, not a consequence of any policy approval.

| Future task (not authorized here) | Approved prerequisites and owning module | Existing seam → missing binding; evidence and absence impact |
| --- | --- | --- |
| Number resolution/issuance | RG-01/02; Sales for Sales numbers, other owners for their objects | `ISalesOrderNumberReader` / allocation seam → approved matching, issuer and all-writer ownership. Verify historical lookup, collisions and simultaneous issuance; otherwise no reliable number lookup or allocation. |
| Accepted source and Sales state | RG-02/03; Sales | `ICustomerOrderReader`, `IDerivedOrderTransaction`, `ISalesOrderReader` → durable source/version, source ownership, state and rehydration. Verify rollback, full line provenance and stale checks; otherwise no authoritative derivation. |
| Commit and outcome recovery | RG-03/04/05; Sales coordinates published Party/Product/CP-02 contracts | `ICommitSalesOrderTransaction`, authorizer/prerequisite seams → atomic current validation, facts, owner-issued version and original outcome. Verify failure/retry/recovery and historical snapshots; otherwise no dependable commitment. |
| SAL-09 list | Approved SAL-09 page policy plus RG-01/03/05 as applicable; Sales | `ISalesOrderCollectionReader` → company-scoped authoritative versioned pages, approved cursor/ordering and bound. Verify ordering, scope, invalid cursor, empty/not-found and concurrency behavior; otherwise list stays unbound. |
| Security and owner facts | RG-03/05; Security, Party, Product and CP-02 owners | context/authorizer and owner contracts → trusted implementation with commit-time consistency. Verify denials, Company isolation and current facts; otherwise protected operations remain closed. |

## RG-06 — separate SQL verification request, NOT AUTHORIZED

Before any future execution, the responsible Owner must explicitly approve the exact environment, credentials/permissions, test scope, access, schedule, data disposition and cleanup. This checklist is preparation, not permission:

- [ ] Disposable approved environment and compatibility/edition; no production data or unapproved instance.
- [ ] Explicit scope and access approval, named accountable owners, safe abort and independently reviewed cleanup/rollback.
- [ ] Concurrent number issuance and all-writer scoped uniqueness; historical ownership retention.
- [ ] Concurrent duplicate derivation including lifetime source ownership.
- [ ] Expected-version stale conflict and atomic rollback/no partial facts.
- [ ] Idempotency original replay, conflict, in-progress, crash/unknown recovery and resulting version.
- [ ] Party/Product/CP-02 current facts at Commit and race/change scenarios.
- [ ] Historical snapshot and provenance rehydration after master changes.
- [ ] Security, denied requests, Company isolation and leakage checks.
- [ ] Captured commands, target identity, results, warnings and cleanup evidence reviewed by responsible authorities.

**RG-06 OWNER AUTHORIZATION: PENDING — NOT AUTHORIZED.** No SQL, migrations, DDL, production writes, deployment or Gate acceptance is authorized by this document.
