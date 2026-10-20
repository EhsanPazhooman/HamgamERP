# G03-R1 — First Vertical Slice Charter v0.1

## A. Status and authority

**Status: APPROVED FOR PLANNING. Not implemented.** The Hamgam ERP Project Owner approved the SLICE-E2E-001 scope on 2026-10-20 by explicit approval in the project conversation. This approval covers the Good-only first path, CP-01 Optional, no fabricated Reservation or Shipment, and controlled test/demo fixture assumptions. It does not approve fixture technical implementation or change baseline semantics. All open implementation, production Party/stock bootstrap, physical API, authorization and transaction decisions remain open. This approval alone does NOT authorize implementation. This charter extracts the proposed path and Checkpoint A from Implementation Plan v0.1 §7, reconciled with the controlled baseline, GOV-001, the Constitution, accepted ADRs, the source index/matrix, roadmap G03–G20, and the Open Decision Register; the plan and roadmap remain sequencing guidance, not authority for business semantics. No endpoint, schema, authentication provider, fixture provisioning mechanism, transaction mechanism, or test result is approved here.

## B. Business goal and boundary

**Goal.** Demonstrate one traceable, persisted Good-only customer transaction from an Open Customer Order with a valid existing Customer Relationship, through its explicit Acceptance and effective commitment, physical fulfillment and successful delivery to its one linked Delivery Document, under one Company context.

**Start boundary.** A controlled, test/demo-only environment already provides the Company context, valid Party and Customer Relationship, Good Product, Warehouse, CP-01 = Optional, and controlled opening on-hand stock. The happy-path fixture begins with an Active relationship and may set a valid destination early; these are scenario choices. Open-order capture itself permits an inactive existing relationship. Destination and sufficient stock are not prerequisites to planning; the destination snapshot and sufficient stock are required at Departure. This slice does not claim to establish production bootstrap or opening-stock operations.

**End boundary.** One read-only retrieval of the exactly-one Delivery Document and historical process trace reconstructs Customer Order → Acceptance → derived Sales Order Draft/source-lineage → Commitment snapshots → Fulfillment/destination snapshot → physical Departure → Successful Delivery → linked Delivery Document. No Shipment is created or implied.

**Checkpoint A observable outcome.** An operator can execute and an automated end-to-end verification can observe the complete committed path and read-only trace, with persisted facts, actor/time attribution, source references and immutable purpose-specific snapshots; key positive and negative behavior is demonstrated against the approved physical bindings and real SQL Server test environment. This is a proposed product/technical validation checkpoint, not MVP acceptance, production readiness, or release approval. Mapping, implementation, and executed test evidence remain separate claims.

## C. Scope

### Included

- One Company instance/context; a valid existing Party/Customer Relationship (active status is not required for Open capture); Good-only valid Customer Order lines.
- Explicit Customer Order Acceptance as an immutable decision. Acceptance does not automatically create a Sales Order or Commitment.
- Exactly one derived Sales Order in Draft from the accepted source, preserving source-order and source-line identities; explicit separate effective Commitment.
- Valid immutable material snapshots at Commitment; Fulfillment planned from a Committed Sales Order with a valid same-Company Warehouse at creation. Planning may occur without a destination and without current stock sufficiency; Destination may be set or changed traceably before first Departure.
- CP-01 Optional; before first physical Stock Departure a complete Destination/address snapshot must exist and sufficient current on-hand/remaining quantity must be revalidated. No fabricated Reservation.
- Successful Delivery only after the Fulfillment is fully departed; one linked Delivery Document created with that successful outcome; read-only document retrieval and historical trace.
- Company/actor/authorization boundary and cross-cutting stale-version, idempotency, action-time revalidation, atomicity and history safeguards from each first affected material action.

### Explicit exclusions

No Service or mixed Good/Service completion; Customer Order Rejection in this happy-path demonstration (though roadmap G07 schedules it); partial Customer Order Acceptance; direct Sales Order path; Reservation creation/release or Required CP-01 path; Shipment; partial/multi-stage departure or fulfillment; cancellation, rejection, termination, close, amendment/revision, returns/reversals, general receipt processing, stock correction/transfer, broad dashboards, CP-02 policy administration or an approval action (applicable configured preconditions are still evaluated at action time), production onboarding/stock bootstrap, external event publication, or production release. These exclusions scope this first path only and do not remove later MVP capabilities. Reject is a roadmap G07 capability, excluded from this happy-path demonstration. Later MVP coverage remains governed by the approved baseline and its own decisions; roadmap sequencing is proposed and non-semantic.

## D. Ownership and coordination

| Capability | Logical owner | Slice responsibility |
|---|---|---|
| Customer Party reference / Customer Relationship | Party | Relationship identity, active eligibility and history |
| Good Product | Product | Product kind and current authoritative product facts |
| Customer Order, Sales Order, Acceptance, Commitment | Sales | Request, explicit decision, single derived Draft, commitment and commercial snapshots |
| Fulfillment planning, Delivery, Delivery Document capability | Fulfillment | Fulfillment context, destination, successful Delivery and linked document |
| Stock, Reservation semantics, physical Departure | Inventory | Authoritative on-hand and departure facts; no reservation is fabricated |
| Company context, identity boundary, identifiers, shared values/documents contracts | Minimal Foundation | Shared contracts only; no business ownership or shared god module |

Cross-domain commands coordinate published owner contracts in application use cases. No cross-module persistence writes, shared internal repositories, duplicated owner rules or downstream mutation of upstream state. Delivery Document business meaning remains with Fulfillment/Delivery; Foundation Documents capability is common infrastructure only. These are architecture constraints, not a proposed project tree.

## E. Traceability identifiers by stage

This table separates first-path behavior from supporting read/foundation behavior and behavior not demonstrated by the happy path. Each row lists identifiers exactly as recorded for that FSPEC in `Traceability_Matrix_v0.1.csv`; its BREQ/BR/API/UI/TAD columns are row mappings, not assertions that every reference applies to every individual action. The FSPEC metadata in Functional Specifications §6 is the source for its own Related BREQ, Related Business Rules and Related Decisions. `MAPPED` means documentary mapping only. Logical operation IDs are semantic contracts, not routes or verbs. UI screen families are conceptual. Roadmap gate labels are sequencing proposals only.

| Slice classification / capability | FSPEC | Exact row-level BREQ | Exact row-level BR | Logical API operations | UI screen IDs | Architecture references |
|---|---|---|---|---|---|---|
| Supporting foundation: Company scope | FSPEC-SHARED-001 | BREQ-SHARED-001 | BR-SHARED-001, BR-PROD-001, BR-INV-009 | FND-01, PTY-02, SAL-09, VIS-02; all-contract Company guard | UI-SCR-001 | TAD-D032, TAD-D015, TAD-D016 |
| Supporting foundation: base references | FSPEC-SHARED-002 | BREQ-SHARED-003 | BR-PROD-001, BR-SHARED-009 | FND-01, FND-02, FND-03, FND-04, FND-05 | UI-SCR-010, UI-SCR-011, UI-SCR-027 | TAD-D006, TAD-D007, TAD-D015 |
| Supporting identifiers | FSPEC-SHARED-003 | BREQ-SHARED-004, BREQ-DOC-001, BREQ-DOC-002 | BR-SHARED-003, BR-SHARED-004, BR-SHARED-005, BR-SHARED-011, BR-SHARED-012, BR-SHARED-013 | SAL-01, SAL-02, SAL-06, SAL-09, FUL-01, FUL-02, DOC-01 | UI-SCR-002, UI-SCR-027 | TAD-D013, TAD-D025 |
| Supporting Party/Relationship identity | FSPEC-PARTY-001 | BREQ-PARTY-001, BREQ-PARTY-002 | BR-PARTY-001, BR-PARTY-004, BR-PARTY-005 | FND-01, PTY-01, PTY-02 | UI-SCR-009, UI-SCR-027 | Party, TAD-D013, TAD-D015, TAD-D025 |
| Supporting relationship lifecycle/read | FSPEC-PARTY-002 | BREQ-PARTY-002 | BR-PARTY-003, BR-PARTY-004, BR-PARTY-006 | PTY-03, PTY-04, PTY-02 | UI-SCR-009 | Party, TAD-D016, TAD-D018, TAD-D020 |
| In-scope Open Customer Order capture | FSPEC-SALES-001 | BREQ-SALES-001, BREQ-SALES-003 | BR-SALES-001, BR-PROD-001, BR-SHARED-014 | SAL-01, SAL-02 | UI-SCR-012 | Sales, TAD-D015, TAD-D016, TAD-D025 |
| In-scope Open order maintenance | FSPEC-SALES-002 | BREQ-SALES-003, BREQ-SALES-005 | BR-SALES-014, BR-PROD-001, BR-SHARED-014 | SAL-03 | UI-SCR-012 | Sales, TAD-D014, TAD-D020 |
| In-scope explicit Acceptance | FSPEC-SALES-003 | BREQ-SALES-004, BREQ-SALES-005, BREQ-SALES-007, BREQ-SALES-008 | BR-SALES-012, BR-SALES-013, BR-SALES-014, BR-SALES-036, BR-SALES-007 | SAL-04, VIS-03 | UI-SCR-012 | TAD-D011, TAD-D016, TAD-D018, TAD-D021, TAD-D022 |
| Roadmap capability not demonstrated: Reject | FSPEC-SALES-004 | BREQ-SALES-004, BREQ-SALES-005, BREQ-SALES-008 | BR-SALES-013, BR-SALES-014 | SAL-05, VIS-03 | UI-SCR-012 | TAD-D011, TAD-D016, TAD-D018, TAD-D021, TAD-D022 |
| In-scope derived Draft and source provenance | FSPEC-SALES-006 | BREQ-SALES-006, BREQ-SALES-009, BREQ-SALES-010, BREQ-SALES-015, BREQ-SALES-016 | BR-SALES-003, BR-SALES-010, BR-SALES-015, BR-SALES-026, BR-SALES-027 | SAL-08, SAL-07, SAL-11 | UI-SCR-013 | TAD-D009, TAD-D013, TAD-D016, TAD-D020 |
| In-scope effective Commitment | FSPEC-SALES-007 | BREQ-SALES-002, BREQ-SALES-012, BREQ-SALES-013, BREQ-SALES-014 | BR-SALES-002, BR-SALES-004, BR-SALES-007, BR-SALES-011, BR-SALES-016, BR-SALES-022, BR-SALES-036, BR-PARTY-002 | SAL-10, VIS-03 | UI-SCR-013 | TAD-D011, TAD-D012, TAD-D016, TAD-D017, TAD-D018, TAD-D021 |
| In-scope planning from commitment | FSPEC-FUL-001 | BREQ-FUL-001, BREQ-FUL-002, BREQ-FUL-003, BREQ-FUL-004 | BR-FUL-001, BR-FUL-018, BR-FUL-012, BR-FUL-016, BR-FUL-002, BR-FUL-017, BR-FUL-004, BR-PROD-002 | FUL-01, FUL-02, SAL-12 | UI-SCR-014, UI-SCR-027 | Fulfillment, TAD-D009, TAD-D016, TAD-D017, TAD-D018 |
| In-scope Warehouse reference (creation prerequisite) | FSPEC-FUL-005 | BREQ-FUL-005, BREQ-FUL-006 | BR-FUL-005, BR-INV-009, BR-INV-012 | FUL-05, FND-05, INV-03 | UI-SCR-011, UI-SCR-014 | Fulfillment, TAD-D017, TAD-D032 |
| In-scope Destination set/change and pre-departure snapshot | FSPEC-FUL-006 | BREQ-FUL-005, BREQ-FUL-006 | BR-FUL-011, BR-FUL-006, BR-FUL-013 | FUL-06, HIS-01 | UI-SCR-014 | TAD-D011, TAD-D012, TAD-D016 |
| Supporting stock situation / policy read | FSPEC-INV-002 | BREQ-INV-001, BREQ-INV-002, BREQ-INV-004 | BR-INV-001, BR-INV-002, BR-INV-003, BR-INV-004 | INV-03, CFG-01, VIS-02 | UI-SCR-006, UI-SCR-015 | TAD-D010, TAD-D018, TAD-D023, TAD-D029 |
| In-scope physical Departure | FSPEC-INV-003 | BREQ-INV-006, BREQ-INV-007, BREQ-INV-008, BREQ-INV-009 | BR-INV-001, BR-INV-002, BR-INV-006, BR-INV-008, BR-DEL-003, BR-DEL-004 | INV-04, VIS-03 | UI-SCR-016 | TAD-D011, TAD-D012, TAD-D016, TAD-D017, TAD-D018, TAD-D023 |
| Supporting Departure history | FSPEC-INV-004 | BREQ-INV-005, BREQ-INV-008, BREQ-INV-009 | BR-INV-006, BR-INV-008, BR-SHARED-002 | INV-05, HIS-01 | UI-SCR-006, UI-SCR-016 | TAD-D011, TAD-D029, TAD-D033 |
| In-scope Successful Delivery | FSPEC-DEL-001 | BREQ-DEL-001, BREQ-DEL-002, BREQ-DEL-003, BREQ-DEL-004, BREQ-DEL-005 | BR-DEL-001, BR-DEL-002, BR-DEL-003, BR-DEL-004, BR-DEL-005, BR-DEL-006, BR-DEL-007, BR-DEL-009, BR-DEL-010 | FUL-10, VIS-03 | UI-SCR-007, UI-SCR-018 | Fulfillment/Delivery, TAD-D011, TAD-D012, TAD-D016, TAD-D017, TAD-D018, TAD-D019, TAD-D020, TAD-D024 |
| In-scope exactly-one linked Delivery Document | FSPEC-DOC-002 | BREQ-DOC-001, BREQ-DOC-004 | BR-DEL-005, BR-DEL-007, BR-SHARED-012 | FUL-10, DOC-01, HIS-02 | UI-SCR-018, UI-SCR-019 | TAD-D011, TAD-D012, TAD-D016, TAD-D024, TAD-D025 |
| In-scope read-only document semantics | FSPEC-DOC-003 | BREQ-DOC-003, BREQ-DOC-004 | BR-DEL-008, BR-SHARED-002 | DOC-01, HIS-01 | UI-SCR-019 | TAD-D011, TAD-D014, TAD-D021, TAD-D024 |
| Supporting historical process trace | FSPEC-HIST-001 | BREQ-HIST-001, BREQ-HIST-002 | BR-SHARED-002, BR-SHARED-007, BR-SHARED-008, BR-SHARED-009, BR-SHARED-010 | HIS-01 | UI-SCR-024 | TAD-D011, TAD-D012, TAD-D013, TAD-D014, TAD-D033 |
| Supporting actor/time attribution | FSPEC-HIST-002 | BREQ-HIST-003 | BR-SHARED-002 | HIS-01 | UI-SCR-024 | TAD-D011, TAD-D014, TAD-D033 |
| Supporting provenance and identifier continuity | FSPEC-HIST-003 | BREQ-HIST-004, BREQ-HIST-005 | BR-SHARED-003, BR-SHARED-004, BR-SHARED-009, BR-SHARED-013 | HIS-02 | UI-SCR-003, UI-SCR-024, UI-SCR-026 | TAD-D011, TAD-D013, TAD-D014, TAD-D025 |

The matrix records `FSPEC-XDOM-001` and `FSPEC-XDOM-002` as Checkpoint B proposed mappings with invariants applying from the first relevant action; they are not deferred until that checkpoint. Their matrix rows name respectively BREQ-XDOM-001/-005 with BR-WF-001, BR-INV-001, BR-DEL-003/-004 and logical guard `VIS-03`; and BREQ-XDOM-002/-003 with BR-SHARED-006, BR-SALES-032, BR-FUL-017, BR-INV-006, BR-DEL-010 and guard references `FUL-01,FUL-03,INV-04,SAL-13`. These are cross-cutting guard mappings, not new operations. `FSPEC-XDOM-003` is also mapped Checkpoint B and describes cross-contract semantic separation (BREQ-XDOM-001/-003/-004; BR-SALES-019, BR-SHIP-003, BR-DEL-008, BR-WF-002; HIS-02 guard); cite only where a corresponding semantic guard is actually in the work item.

No trace link is inferred beyond the matrix and each FSPEC's original metadata. In particular, OD-19 records the unresolved BR-FUL-010 mapping gap and OD-21 records incomplete direct TAD decision-ID trace coverage. OD-18 records the UI companion decision artifact provenance question. No gaps are silently filled. API-D013..D016 and other applicable semantic API decisions inform version/idempotency planning, but API operation presence is not a physical wire contract.

## F. Stage contract: preconditions, actions and outcomes

Every material command is a named action with resolved actor and Company scope, authorization distinct from business eligibility and any workflow approval, current authoritative owner-state revalidation, required expected version for an existing versioned target, scoped idempotency key, and one atomic business result. Exact transport fields/tokens/errors remain open. Failed pre-commit actions leave no partial downstream business facts. Attribute decisions and execution facts to actor and time. Readiness views are advisory.

| Stage / owner | Preconditions and named action | Material facts and postconditions | Historical protection / distinctions |
|---|---|---|---|
| Controlled context / Party, Product, Foundation | Test fixture supplies one Company context; Party and existing Customer Relationship (Active for this happy-path scenario); Good Product, same-Company Warehouse, CP-01 Optional and controlled on-hand. A destination may be available/set early in this scenario but is not a universal planning prerequisite. | References resolve within Company. No fixture route or setup API is implied. | Fixture provenance recorded outside business semantics; test/demo-only until bootstrap policy approved. |
| Request / Sales | `Create Customer Order (Open)` (`SAL-01`), then maintain valid lines (`SAL-03`). Requires an existing valid Party/Customer Relationship in Company scope, but does not require that relationship to be Active. Validate Good Product/positive quantity/UoM for supplied lines. | Open Customer Order with stable number and independently identified lines; no acceptance, Sales Order or commitment side effect. | Request remains distinct from decision and commitment; preserve line identities. |
| Acceptance / Sales | `Accept Customer Order` (`SAL-04`) only on valid nonempty Open order; recheck current Active relationship and all line/product facts. Applicable CP-02 preconditions are evaluated at action time; this scenario uses the approved default of no approval required and does not bypass applicable configured preconditions. | Immutable Accepted decision with actor/time; accepted source lines become eligible for derivation. | Acceptance is not Sales Order creation or Commitment. No automatic downstream facts. |
| Derivation / Sales | `Derive Sales Order Draft` (`SAL-08`) from Accepted source. | Exactly one derived Draft; all accepted lines mapped with source order and source-line lineage. | Intrinsic one-per-source guard applies even with idempotent replay; no commit side effect. |
| Commitment / Sales | `Commit Sales Order` (`SAL-10`) on valid Draft. Revalidate current Active relationship, authoritative current facts and applicable CP-02 preconditions at action time; this scenario uses the approved default of no approval required. | Effective Commitment, immutable material commercial/product/party snapshots and attributed decision. | Draft is not Committed; future master-data edits do not rewrite snapshot or provenance. |
| Plan / Fulfillment | `Plan Physical Fulfillment` (`FUL-01`); committed source, valid allocation and valid same-Company Warehouse at creation. Current stock sufficiency and Destination are not planning prerequisites. Set/change Destination via `FUL-06` with traceable business change before first Departure; capture complete destination/address snapshot. | Planned Fulfillment with line allocation and required Warehouse context; Destination may remain unset at this stage. Once set or changed before first Departure, its complete destination/address snapshot is preserved; after first Departure it is immutable. | Planning does not reserve/depart stock. No inferred shipment. |
| Destination / Fulfillment | Set/change Destination (`FUL-06`) traceably before first Departure; capture complete destination and address snapshot. | Destination may be absent during planning; it must be complete before first Departure and is immutable after that first Departure. | Preserve snapshot independently of later Party/customer address changes. |
| Departure / Inventory | `Record Physical Stock Departure` (`INV-04`); CP-01 Optional; before first Departure, complete destination/address snapshot must be present and immutable thereafter; current on-hand in selected Warehouse and remaining per-line/fulfillment cap must be valid. | Attributed physical Departure; on-hand decreases consistently; no Reservation is created or implied. | Departure is not Shipment or Delivery. Enforce cap under concurrency and preserve source refs. |
| Successful Delivery / Fulfillment | `Record Successful Delivery` (`FUL-10`) only when Fulfillment is fully departed; required receiver/delivery evidence valid per semantic contract. | Successful Delivery and exactly one linked Delivery Document in one atomic outcome. | Delivery is not document; no mandatory Shipment. Preserve immutable delivery facts and source references. |
| Read trace / Foundation + owners | Read-only document and process trace query using typed references. | Exactly one linked document retrievable; chain reconstructs from authoritative facts and snapshots. | Snapshot is distinguishable from current master data; query cannot mutate state. |

The names above are source logical operation names where published; they do not authorize different operations or physical endpoints. Physical semantic prerequisites and required data must be checked against the cited API/FSPEC before the future feature contract is approved.

## G. Proposed verification scenarios

These are acceptance scenarios to turn into tests after the design and physical contract are approved. They are not evidence that tests exist or ran.

**Positive:** complete path yields Open → Accepted → exactly one derived Draft → effective Commitment → Planned Fulfillment (with same-Company Warehouse, and with Destination optionally set early for this scenario) → full Departure → Successful Delivery plus exactly one linked Document; planning itself does not depend on destination or available stock. Source and line lineage is traversable; required immutable snapshots and actor/time facts survive later master-data edits; read-only retrieval returns historical context and does not mutate it; same-key/same-canonical-request replay returns recorded original result.

**Critical negative and resilience:**

- Inactive existing Customer Relationship does not by itself block Open Customer Order capture (`SAL-01`) or Open maintenance (`SAL-03`). It blocks Acceptance (`SAL-04`) and new Commitment (`SAL-10`) when current Active status is required; rejected actions create no downstream partial facts.
- Empty, invalid, non-Good, nonpositive or invalid-UoM lines cannot be accepted/derived/committed as applicable; Acceptance does not auto-derive or commit.
- Repeated derivation or competing requests cannot create a second Sales Order for one source; distinct idempotency key does not bypass intrinsic uniqueness.
- Insufficient current on-hand blocks Departure; stock never becomes negative. CP-01 Optional does not imply Reservation.
- Missing/invalid destination blocks Fulfillment physical Departure if the complete destination/address snapshot is absent; planning may proceed without a destination, and destination may be set/changed traceably before first Departure; do not synthesize destination.
- Departure exceeding remaining per-line/fulfillment cap is rejected atomically, including concurrent attempts.
- Delivery before full Departure is rejected; no Delivery or Document partial fact. No Shipment is required or fabricated.
- Stale expected version is rejected; dependencies are still revalidated after a valid version check. Applicable CP-02 preconditions are evaluated at action time; the happy path uses the approved default of no approval required and no approval action is invented.
- Same idempotency key/same canonical request replays original outcome; same key/different request conflicts without execution; uncertain timeout reconciliation reuses same key and does not duplicate facts.
- Unauthorized or unresolved Company context is denied independently of business eligibility; cross-Company references are rejected; no data leakage. Specific identity provider, roles or permission names are not inferred.
- Injected transaction/persistence failure leaves no partial cross-module business result; retry/reconciliation is safe under approved mechanism.
- Later changes to Party/Product/address/Warehouse/document metadata cannot rewrite committed snapshots, source lineage, prior departure/delivery quantities, actor/time or document-to-delivery link; read-only trace distinguishes snapshot from current values.

## H. Controlled fixture assumptions and production bootstrap

**Test/demo-only fixture assumption:** a separately controlled test setup provides pre-existing Party/Company reference data, a Customer Relationship that is Active for the chosen happy-path scenario, Good Product, Warehouse and controlled opening on-hand balance, with provenance, isolation, reset/disposal and Company scope documented by the test environment. The active fixture choice does not impose an Active requirement on Open Customer Order capture. CP-01 is explicitly set to Optional for the scenario where that is the current approved policy. CP-02 uses its approved default of no approval required; any applicable configured preconditions are still checked at action time, with no bypass or invented approval action. This is fixture data, not an operational user capability and not evidence of receipt processing.

**Unresolved production decision:** OD-08 governs controlled Party data setup/import and operational ownership; OD-09 governs controlled opening-stock setup/evidence/authorization. Both must be resolved in their owning specifications/governance before the relevant operational use (OD-08 at G05 Party/Relationship readiness; OD-09 at G06 test-fixture stock provenance readiness and before G10 operational stock use, per proposed roadmap). Do not invent Party onboarding, receipt, stock adjustment or bootstrap APIs. Fixture provenance and the actual origin of production opening balances remain separate.

## I. Minimum Company / Actor / Authorization design inputs

Before protected operational actions are exposed, the design must show: one server-established Company context per ERP instance; every command, reference and read constrained to that Company; caller cannot select or override Company; a resolved actor identity is attributed to material actions; authentication/identity resolution is explicit; authorization is evaluated separately from Workflow/Approval and business eligibility; owner-module invariants remain enforced; denied/cross-Company requests do not disclose protected data. These are minimum boundary requirements from Constitution/ADR-009 and semantic API, not a permission catalog. Provider/protocol, role matrix, permission identifiers, field-level visibility and production security configuration remain undecided under OD-04 and OD-11.

## J. Physical API contract planning checklist

Planning checklist only; no endpoint definitions are approved here. Before implementing/publishing each affected material operation, its contract owner must approve:

- Logical operation mapping to route/method or documented application query contract; request/response fields and schemas; typed references, enumerations, quantities/UoM, actor/Company binding and validation paths.
- Typed success/failure categories and physical error envelope/status mapping; validation, authorization, missing resource, stale conflict, idempotency conflict, in-progress/unknown outcome, transaction failure and no-partial-result representation.
- Target version representation and placement; mandatory enforcement where an existing versioned target applies; dependency revalidation; creation duplicate/intrinsic invariants.
- Idempotency-key scope, canonical request definition, replay response, conflicting request behavior, retention, in-progress recovery and uncertain timeout reconciliation. Retries reuse the same key.
- Company context resolution and authorization integration without caller-selected Company; actor attribution and denied/cross-Company behavior.
- Contract version and compatibility policy, OpenAPI verification and provider/consumer contract checks against semantic operations and source trace.

OD-03 (physical routes, schemas and errors), OD-04 (identity/authorization/Company), OD-05 (version/idempotency/recovery), and OD-18 (UI provenance) are unresolved. ADR-004 selects ASP.NET Core Controllers/OpenAPI approach conditionally but approves no routes or wire schema. ADR-009 approves the security boundary, not its provider or permission model.

## K. Persistence, transaction, SQL Server and build readiness

Before a persisted feature action, design spikes must define module-owned schema/mapping and migration boundaries (OD-06), immutable fact/snapshot representation (OD-06), and a coordinator/transaction mechanism proving an atomic business result across affected owners, rollback/no partial facts, concurrency and historical integrity (OD-07). Identify per-action owner writes, invariant checks, version scope, unique derived-order guard, stock quantity serialization, delivery/document atomicity, failure injection and recovery evidence. No cross-module SQL/repository access or owner-rule duplication. ADR-003’s conditional default does not close these details. Validate material transaction claims against real SQL Server 2025, not an in-memory substitute.

General non-SQL G04 scaffolding (WP1/WP2) requires the applicable approved tool/version inputs (OD-01), reproducible controlled build inputs, module boundary checks, and build/test discovery readiness; it does not require an authorized SQL target. SQL-dependent WP4 work requires a separately authorized, isolated SQL Server integration target and applicable migration/fixture approvals, including OD-06 at its blocking stage. ADR-006 requires real SQL Server integration evidence for relational behavior, so an authorized target and executed relational verification are required for the work packages and applicable G04 exit claims that depend on SQL; they are not a global prerequisite for independent WP1/WP2 scaffolding. ADR-008 requires controlled versions and reviewed migrations, while CI provider, exact package versions, supported OS and migration orchestration remain open. OD-07 remains open until a persisted cross-module material action requires its coordination decision. No SQL operation, G04 implementation or protected API is authorized here, and no build/test is claimed.

## L. Proposed executable work items and earliest safe implementation

Roadmap gate mapping is proposed sequencing only. Cross-cutting invariants must be implemented alongside their first affected material action, not deferred to a later hardening gate.

| Work item | Proposed gate(s) | Dependency / earliest safe implementation |
|---|---|---|
| Charter review, source mapping and blocker closure plan | G03 | Current gate; no code. Resolve slice boundary and assign owners. |
| Engineering foundation, module boundaries, reproducible build and SQL test readiness | G04 | After G03 review and OD-01 sufficiently resolved for scaffolding. No protected operations until Company/actor/security boundary inputs are approved. |
| Company/identity boundary, IDs/shared values, reference/Party/Customer Relationship foundation | G05 | After G04; address OD-04 before protected operations and OD-08 before operational Party bootstrap. Keep Open capture eligibility distinct from active eligibility. |
| Good Product, Warehouse, controlled test fixtures and stock provenance readiness | G06 | After G05; test/demo fixture only. Resolve OD-09 before operational opening-stock use. No invented receipt/bootstrap operation. |
| Customer Order Open capture/maintenance and explicit Accept | G07 | After G05/G06 and feature-specific logical-to-physical contract, authorization, persistence and transaction readiness. Roadmap also schedules Reject, but Reject is outside this happy-path demonstration. Apply version/idempotency, actor/time, action-time eligibility, atomicity and history safeguards with each first affected material action. |
| Derived Sales Order Draft, provenance, explicit Commitment and snapshots | G08 | After G07; close OD-03/05/06/07 for affected commands before implementation. Enforce exactly one derivation per source, lineage, snapshots and safe replay from first implementation. |
| Fulfillment planning/allocations and destination | G09 | After G08 and applicable contract/design decisions. Same-Company Warehouse required at creation; planning does not require destination or current stock sufficiency. Capture/change destination traceably before first Departure and snapshot it then. |
| Actual physical Stock Departure and on-hand/quantity/concurrency safeguards | G10 | After G09; resolve OD-09 before operational stock use and OD-05/06/07 before persisted material action. Enforce Company, authorization, complete destination/address snapshot, stock sufficiency, per-line cap, idempotency and no fabricated Reservation at first implementation. |
| Successful Delivery, exactly one linked Delivery Document and historical trace | G11 | After G10; approve bindings and prove atomic Delivery+Document, full-departure gate, snapshots and history before implementation/claim. |
| Minimal Persian RTL UI, end-to-end demonstration and Checkpoint A verification | G12 | After G11; first-slice demonstration/checkpoint only, not full MVP verification or release. |
| Remaining MVP capabilities and full verification/release readiness | G13–G20 | Follow remaining roadmap gates; full MVP verification, coverage reconciliation and release gate are at G20. Preserve deferred boundaries and resolve per-feature decisions; no automatic expansion from this charter. |

**Earliest safe implementation point:** after human review of this charter and G04 foundation readiness; each feature still requires its own Ready criteria below and prior closure of relevant physical API, authorization, persistence and transaction blockers. The charter itself grants no implementation authorization.

## M. Definition of Ready and Checkpoint A acceptance

**Definition of Ready for every future work item:** (1) applicable baseline sections and exact source identifiers reviewed, with source-status classification and no semantic conflict; (2) approved scope, owner module and published contract boundaries explicit; (3) unresolved decisions affecting that action closed in the owning record or explicitly excluded; (4) physical API/UI contract inputs approved for affected operations; (5) Company, actor and authorization inputs established before protected exposure; (6) owner invariants, action-time validations, state distinctions, snapshots and failure atomicity specified; (7) module-owned persistence/migration and transaction design spike complete where persisted/cross-owner facts apply; (8) positive, critical negative, concurrency, replay, recovery and historical tests specified; (9) controlled fixture provenance and environment available; (10) traceability row updated without representing mapping as implementation/test evidence. A work item is not Ready merely because a roadmap gate is reached.

**Checkpoint A acceptance criteria (proposed):**

1. One Company-scoped, authorized, actor-attributed execution completes the exact included path using Good lines, CP-01 Optional, sufficient on-hand and no Shipment or Reservation fact.
2. Acceptance is explicit and does not cause derivation or commitment. One source produces exactly one derived Draft with all source line identities retained. Commitment is a separate effective action with immutable material snapshots.
3. Fulfillment has valid committed source and same-Company Warehouse at creation; planning succeeds without requiring destination or stock sufficiency. A valid complete destination/address snapshot is set before first Departure and immutable thereafter. Departure uses current stock, respects the remaining per-line cap, and leaves stock consistent. Delivery is impossible until fully departed.
4. Successful Delivery and exactly one linked Delivery Document are one consistent business result; document retrieval is read-only and historical trace reaches all source facts and snapshots.
5. Relevant version, idempotency replay/conflict, action-time revalidation (including inactive relationship allowed for Open capture but Active required for Acceptance/new Commitment), Company/auth denial, applicable CP-02 default/precondition behavior, atomic failure/no partial facts, duplicate derivation, stock/destination/quantity guards and historical integrity scenarios pass on approved physical contracts and real SQL Server test environment.
6. Persian RTL minimum UI can execute required named actions and present blockers, stale/conflict and unknown-outcome recovery according to approved UI bindings; this is not a claim of broad accessibility or production readiness.
7. Source trace is reviewed; implementation evidence and executed test evidence are reported separately with actual results. No unexecuted test is claimed passed.

## N. Blocking decisions and review questions

| Decision / question | Required disposition and gate |
|---|---|
| OD-01 exact SDK/framework/provider/database/test tooling and repository/build conventions | Close sufficiently before G04 scaffolding; ADR-001/002/003/006/008 conditions also apply. |
| OD-03 routes/methods, schemas, validation and physical error mapping | Close before each affected client/server integration and material API implementation; plan now at G03, bind no guessed wire details. |
| OD-04 actor authentication, server Company resolution, authorization boundary and permission model | Minimum boundary before protected operations; detailed provider/RBAC/production controls before release. No permission catalog is inferred. |
| OD-05 expected-version token, idempotency scope/canonicalization/retention/in-progress and timeout recovery | Close for each material command before its API implementation; same-key replay/conflict must be testable. |
| OD-06 owner persistence schemas, snapshots, migration and read-model boundaries | Close before persisted feature implementation; preserve single-writer module ownership. |
| OD-07 atomic coordinator/transaction, rollback, concurrency and failure recovery | Design spike before first persisted cross-module material action; must prove no partial facts on SQL Server. |
| OD-08 controlled Party bootstrap/import/provenance and operational owner | Define before G05 operational Party/Relationship bootstrap; fixture-only setup is not production policy. |
| OD-09 opening-stock setup/evidence/authorization | Define test/demo provenance for G06 fixture readiness and before G10 operational stock use; do not create receipt semantics/API by inference. |
| OD-11 measurable NFR, accessibility, security and operational readiness thresholds | Close before release claims at G20; only relevant UI thresholds before conformance claims. |
| OD-12 deployment/environment/secrets/monitoring/operations | Close before deployment or production environment provisioning (G20/release stage). |
| OD-13 durable post-commit publication and recovery | Not needed to fabricate events for this slice; close before enabling external/asynchronous publication. |
| OD-14 action confirmations, loading/unknown-outcome and history UI details | Refine before implementing each affected UI action; G12 UI sequence is proposed only. |
| OD-15 locale/date/device/accessibility criteria and tools | Resolve before detailed UI conformance/release claims; preserve Persian RTL and locale-independent core. |
| OD-18 companion UI decision artifact provenance | Confirm source location/provenance before detailed UI decision claims or implementation trace reliance. |
| OD-19 BR-FUL-010 trace link gap | Resolve with specification owner before claiming complete BR-to-FSPEC trace coverage; do not attach by inference. |
| OD-21 TAD direct trace coverage gap | Confirm architecture trace links before asserting complete FSPEC-to-TAD decision coverage. |
| Slice-boundary approval | RESOLVED — Hamgam ERP Project Owner approved the Good-only first-path boundary and Checkpoint A planning scope on 2026-10-20 by explicit project conversation approval. |
| Controlled-fixture-assumption approval | RESOLVED — approved on 2026-10-20 by the Project Owner for controlled test/demo fixture assumptions only. The separately approved G03-R2 fixture approach is recorded in `docs/planning/G03_Controlled_Fixture_Plan_v0.1.md`; fixture code, schemas, SQL connection and physical database setup are not authorized by that approval. |
| Implementation and detailed decisions | REMAIN OPEN — implementation is not authorized by charter approval alone. Physical API, security/authorization, persistence/transaction, operational Party/Stock bootstrap and release decisions remain subject to their owning gates and ODs. |
| Fixture implementation | REMAINS PENDING — G03-R2 approves the approach for isolated test/demo environments only, not fixture code or database setup. |

**Approval record:** scope approved for planning by the Hamgam ERP Project Owner on 2026-10-20 through explicit project conversation approval. This record claims no external signature. The Good-only scope, CP-01 Optional, no fabricated Reservation or Shipment, and test/demo fixture boundary remain as approved. Open implementation, API, authorization, transaction, operational bootstrap and release decisions are retained. No implementation is authorized by this approval alone.

**Review disposition:** the approved planning scope and fixture assumptions are recorded above. Implementation authorization and remaining open decisions stay with their owning gates; human review is requested for this approval record.
