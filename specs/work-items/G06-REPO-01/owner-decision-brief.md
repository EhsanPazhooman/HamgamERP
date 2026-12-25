# G06-DEC-01 — Owner decision brief

**Status: PROPOSED FOR REVIEW; NO DECISION APPROVED.** Recommendations are choices to discuss, not instructions to change approved semantics. Owner roles below identify requested approvers; Project Owner ratification and domain/technical authority follow project governance. No decision here authorizes a SQL connection, production endpoint, or G07 implementation.

## Authority and Warehouse clarification

GOV-001 controls classification and precedence. Domain Model §8 defines Company-scoped Product and exactly one Good/Service kind; §13 groups Warehouse with Inventory, defines exactly one Company, optional Locations, no mandatory Organization and quantitative Stock. Technical Architecture §§10–11 assigns Product to Product, Stock to Inventory and the warehouse assignment of a Fulfillment to Fulfillment; it does not expressly list Warehouse master ownership in the §11.5 bullets. G03 fixture plan §2's “Foundation reference data / Fulfillment context” is lower-authority and ambiguous: it does not establish Product or Foundation ownership of Warehouse. The explicitly authorized G06 interpretation and existing module boundary place the Warehouse master in Inventory, while Foundation supplies context/identifiers and Fulfillment owns its assignment. This is not overridden by the G03 wording. **Proposed documentation clarification, not an amendment:** replace that table cell in a separately reviewed plan revision with “Inventory (Warehouse master); Foundation supplies shared context/identification; Fulfillment owns assignment context.” Domain Owner + Architecture Lead should confirm wording; the plan's approval status and provenance must be preserved. No controlled baseline edit is proposed. This wording discrepancy alone does not block Inventory-owned code.

## Choices for approval

### D1 — Product minimum and editable fields

2026-12-23: ADR-010 resolves the price attribute and its versioned maintenance for Goods. The historical alternatives below retain their original decision provenance. D5 (Product/UoM reference authority) remains unresolved.

- **Sources:** Domain Model §8; BR-PROD-001/002, BR-SHARED-007/009; BREQ-SHARED-003; FSPEC-SHARED-002/005; FND-02/03; UI-SCR-010 as consumer.
- **Established:** Product has Company and exactly one Good/Service kind; references and historical meaning must survive master changes. Creation/read/maintenance capability is required, but the specific attribute set is not selected by these clauses.
- **Not established:** whether Code/SKU, Name, Price or Product UoM exist or are required; validation, normalization, Company uniqueness, editability and historical snapshot treatment. Price is not assumed to be Product master data.
- **Alternatives:** (A) maintain only the known identity/Company/kind and defer all other fields until a focused decision; (B) approve an explicit minimal field list, including for each field business need, requiredness, length/format, validation, normalization, uniqueness scope, editability and historical effects. A/B must still resolve what approved maintenance means for FND-03.
- **Recommend A as interim; B before claiming the maintenance facet complete.** A avoids inventing semantics but leaves operational usability/maintenance unresolved; B improves reference identification but requires history and compatibility analysis.
- **Approval:** Product Owner and Project Owner, with Sales Owner for downstream snapshot effects. **After approval:** owner domain contracts/mapping/migration candidates, maintenance/version tests, historical snapshot tests and traceability; no implementation if no writable field is approved.

### D2 — Warehouse minimum and editable fields

- **Sources:** Domain Model §13; BR-INV-009, BR-SHARED-009; FSPEC-SHARED-002, FSPEC-FUL-005; FND-04/05; UI-SCR-011.
- **Established:** stable same-Company Warehouse; Location and Organization are not mandatory; references must not be destructively broken; Fulfillment warehouse change rules remain Fulfillment-owned.
- **Not established:** Code, Name, Address or other field existence, validation, uniqueness, editability or their historical consequences.
- **Alternatives:** (A) retain known minimum and defer additional fields; (B) approve a precise minimum and allowed edits with validation, Company uniqueness, normalization, retention and effects on historical Fulfillment references/snapshots.
- **Recommend A as interim and B before claiming FND-05 maintenance complete.** A keeps current candidate narrow; B improves usable identification but needs downstream historical review.
- **Approval:** Inventory/Warehouse Owner and Project Owner, with Fulfillment Owner for historical effects. **After approval:** Inventory-owned edits, expected-version enforcement, migrations and tests for history and forbidden changes.

### D3 — Product kind changes

- **Sources:** Domain Model §8; BR-PROD-002, BR-SHARED-007/009; FSPEC-SHARED-005; FND-03.
- **Established:** exactly one Good or Service; only Good follows physical Fulfillment rules; historical commitments retain meaning. No general kind-change policy is stated.
- **Alternatives:** (A) approve kind as immutable for a Product identity and use a separately created Product when classification must differ; (B) approve a change under explicitly defined conditions, including referenced open orders, commitments, Stock and snapshots, version checks and downstream effects.
- **Recommend A for evaluation** because it protects historical interpretation and is simpler to reason about. Creating a replacement Product, and its business handling, would itself need explicitly approved semantics; until then no kind-change or replacement workflow is implied.
- **Approval:** Product Owner + Sales and Inventory Owners + Project Owner. **After approval:** tests and contracts for chosen permitted behavior, all affected reference/history constraints and versioning; A does not require an invented update.

### D4 — Expected version for approved edits

- **Sources:** API §5.2 and §6.1 FND-03/05; Constitution IV; BR-SHARED-007/009/010; ADR-003/008.
- **Established:** existing version-protected targets require expected target version where applicable; FND-03/05 indicate version on mutation. Creates have no existing target version. Revalidation and historical integrity remain required.
- **Alternatives:** (A) apply a server-issued opaque version to every approved Product/Warehouse edit; (B) scope version protection by an explicit approved mutation matrix, while meeting API-required versioning for applicable edits. Token wire encoding remains a separate binding choice.
- **Recommend A for evaluation**, provided an edit is actually approved: predictable stale-write rejection and no artificial mutation. No new business lifecycle follows from a technical version.
- **Approval:** API Contract Owner + Product/Inventory Owners + Architecture Lead; Project Owner as required. **After approval:** version storage, expected-version input/result, stale/missing-version negative tests, and separately authorized SQL concurrency tests; no claim until SQL verified.

### D5 — Authoritative Good/UoM association

- **Sources:** FSPEC-SALES-001/002; BR-SHARED-006/010; Domain Model §§8, 14; G03 fixture §§2–4; FND-02/03.
- **Established:** existing Customer Order lines require valid Product, positive Quantity and UoM; quantities compared in an execution chain use identical UoM while conversion is unspecified; historical UoM retains meaning. The G03 Good fixture needs a suitable valid UoM.
- **Not established:** authoritative UoM catalog, validity lifecycle, Product-to-UoM relationship, requiredness on Product, permitted alternatives or changes. G03's scenario-local pairing does not decide Product master semantics.
- **Alternatives:** (A) explicitly approve an authoritative UoM reference source and a documented association maintained by Product; decide cardinality and history; (B) approve an authoritative unit source with a separately owned compatibility/reference contract for relevant order lines and stock context, without a mandatory Product field. Either must specify matching, change effects and ownership; neither implies conversion.
- **Recommend B as a design direction for evaluation** if a Product field is not independently justified; choose the actual owner and validity/compatibility contract explicitly. A may be simpler but can add a Product invariant and migration.
- **Approval:** Product + Sales + Inventory Owners and Project Owner; Architecture Lead for contract ownership. **After approval:** authoritative validation/query seam, appropriate owner model, no-conversion and same-chain checks, historical UoM tests, fixture integration and separately scoped migrations if needed.

### D6 — C-R creation after an unknown outcome

- **Sources:** API §§5.2–5.3, 6.1 FND-02/04; ADR-003/009; BR-SHARED-009.
- **Established:** FND-02/04 are C-R; creation has no existing target version. C-M replay protocol is not automatically imposed. Identity uniqueness protects collisions; it does not prevent retries with new IDs creating duplicates.
- **Alternatives:** (A) approve a stable client/request identity with scoped duplicate/conflict and safe outcome lookup; define trust, canonicalization and authorization; (B) approve a scoped creation request token with durable request/outcome recording and explicitly defined retention/recovery; (C) retain current candidate without safe automatic retry and require a reconciliation/lookup contract before retry. All alternatives require explicit semantics, and A/B are not claims of unlimited exactly-once guarantees.
- **Recommend B for evaluation when reliable automatic retry is required**, with scope, canonicalization, retention, concurrent requests, unknown outcomes and access approved. C is less infrastructure but leaves users with uncertain reconciliation; A requires a carefully governed identity boundary.
- **Approval:** API Contract Owner + Product/Inventory Owners + Architecture/Security Leads. **After approval:** contract, outcome/lookup and failure/recovery tests; real SQL atomicity/race tests; no physical API binding inferred.

### D7 — Physical test-only on-hand fixture writer

- **Sources:** Domain Model §14; BR-INV-002/009; G03 fixture §§2–6; ADR-003/005/006; OD-06/07/09.
- **Established:** Stock is quantitative, not an independent invented business entity; Inventory owns Stock; fixture starting state is not a receipt/adjustment/history fact. The approved future approach uses isolated disposable SQL and owner-controlled adapters.
- **Alternatives:** (A) Inventory-owned test adapter writes a reviewed test-only representation through an Inventory-owned boundary in the disposable database; (B) Inventory supplies an isolated test-only store/provider adapter to an orchestrator which never performs cross-module writes. Both require a physical representation, ownership, validation, provenance and transaction review; neither authorizes an operational opening-stock API.
- **Recommend A for detailed design** if a safe isolated writer can be demonstrated and technically excluded from production. B may reduce schema assumptions but cannot substitute memory for relational evidence.
- **Approval:** Inventory Owner + Architecture and Test Leads, with Project Owner for fixture scope. **After approval:** owner-specific test adapter, provenance checks, no-fabricated-facts and cross-module-boundary tests; SQL target authorization remains separate.

### D8 — Disposable database isolation and cleanup

- **Sources:** G03 fixture §§4–6, 8–10; ADR-002/003/006/008; OD-06/07/09.
- **Established:** dedicated disposable SQL test database, isolated test/demo only; cleanup must never touch shared/production data; target/license/use and transaction/cleanup details are not approved.
- **Alternatives:** (A) one newly provisioned disposable database per test run, with verified target identity, explicit ownership marker, allowlist and guarded teardown; (B) one per case with the same guards. A reviewed transaction rollback within one marked run may be an additional test technique, not proof of complete cleanup or a replacement for target guards.
- **Recommend A initially** for repeatability/cost balance, with independent case isolation and no parallelism until proven; B offers stronger isolation at higher setup cost. Failed marker/target validation must stop cleanup.
- **Approval:** Test/Operations and Architecture Leads + Project Owner; separately authorize target, edition/license and actual connections. **After approval:** target-verification, marker-mismatch, failure-recovery and cleanup tests, then authorized SQL tests only.

### D9 — Deployment exclusion of fixture mechanisms

- **Sources:** G03 fixture §6; ADR-005/009; Constitution II/VI; OD-04/09.
- **Established:** fixtures cannot be production APIs, startup workflows or security bypasses. Current memory fixture is in a standalone test assembly and production projects do not reference it; this is source-level evidence, not a deployment review.
- **Alternatives:** (A) keep all fixture writers in test-only assemblies absent from production dependency and publish graphs, with automated graph/artifact checks; (B) deploy a separately built isolated test harness with owner-specific adapters and hard target allowlisting, excluded from production packages and credentials. A production feature flag alone is insufficient evidence of isolation.
- **Recommend A where feasible**, and B only for the approved disposable SQL test environment. Both need artifact inspection and target controls; neither supplies production authorization.
- **Approval:** Architecture + Security + Test/Release Leads. **After approval:** dependency and publish-artifact tests, no-route/no-DI tests, guarded target verification and deployment review.

## Separation of remaining work

| Class | Items |
|---|---|
| A — independently implementable defect | No currently confirmed unresolved defect identified by this decision-preparation review. The REPO-03 two fixes have provider-free tests; SQL uncertainty is not itself a missing provider-free feature. |
| B — owner business decision | D1–D3, D5; production opening-stock policy OD-09 and Party bootstrap OD-08 remain open. |
| C — architecture/design decision | D4, D6–D9; migration history/runtime options, fixture schema/owner adapter, connection/transaction and recovery design; production security provider. |
| D — external verification deferred | Real SQL Server equality/order, uniqueness races, transaction and migration behavior, isolation/cleanup and provider security; independent dependency security and deployment review. |
| E — later-gate dependency | G07 Customer Order; G08 commitment snapshots; G09 destination/Fulfillment; G10 Stock Departure; none authorized by this brief. |
| F — documentation discrepancy | G03 Warehouse wording and historical first-window/C-M descriptions superseded by recorded 01B/03 corrections. No new Warehouse ownership decision is inferred from the lower-authority wording. |

## Readiness matrix

| Scope | Current status | Boundaries |
|---|---|---|
| Product domain/application | Implemented; Verified Provider-free | Minimum type, kind and scoped internal create/read/page candidate; extra fields/kind mutation Decision Blocked. |
| Warehouse domain/application | Implemented; Verified Provider-free | Minimum type and scoped internal create/read/page candidate; edits Decision Blocked. |
| FND-02 | Implemented candidate; Verified Provider-free; External Deferred | C-R create; SQL and unknown-outcome/retry remain open. |
| FND-03 | Partly Implemented; Verified Provider-free; Decision Blocked | Read/page candidate; maintenance/version not complete. |
| FND-04 | Implemented candidate; Verified Provider-free; External Deferred | C-R create; SQL and unknown-outcome/retry remain open. |
| FND-05 | Partly Implemented; Verified Provider-free; Decision Blocked | Read/page candidate; maintenance/version not complete. |
| EF mappings/migrations | Implemented candidate; Verified Provider-free; External Deferred | Offline discovery, no-change scaffolding and SQL text only; Down is destructive. |
| Provider-free tests | Verified Provider-free | REPO-03 last executed: G06 45 passed; G05 74 passed/11 skipped; architecture 6 passed; no tests rerun in this documentation batch. |
| G03 test-only fixtures | Partly Implemented; Verified Provider-free | Isolated memory Good/Warehouse/on-hand and provenance; CP declarations metadata only; see g03-coverage.md. |
| SQL integration/persistent fixture | Decision Blocked; External Deferred | No target, physical fixture design or SQL evidence. |
| Production security composition | Decision Blocked; External Deferred | Trusted context/provider and authorization deployment not selected; Host remains deny-all. |
| Formal acceptance | Later-gate Dependent; not accepted | G04/G05 status unchanged; no G06 acceptance inferred. |

## G07 dependency matrix — planning only

All G07 implementation requires its own explicit authorization and preserves Sales ownership; “can prepare” is not authorization to expose protected operations or bypass formal gates.

| Logical operation | Independently preparable repository work | Dependencies before a complete, persisted/exposed operation |
|---|---|---|
| SAL-01 create Open, FSPEC-SALES-001 | Sales-owned domain/contract and provider-free tests for empty Open order, existing Company-scoped Relationship reference, no commitment, and identity/business-number seams. Inactive Relationship is allowed for capture. | Approved business-number generation and owner reference integration, trusted security, persistence. Optional **initial lines** additionally require same-Company Product, positive quantity and valid UoM; authoritative UoM validity/compatibility contract is unresolved. Do not claim line create complete. |
| SAL-02 read/list, FSPEC-SALES-001/010 | Scoped read contract and provider-free nondisclosure tests over known orders. | Real authoritative store, approved number lookup, authorization and SQL verification; history reflects only actual decision facts. No prerequisite Product snapshot is inferred for an empty Order read. |
| SAL-03 Open maintenance, FSPEC-SALES-002 | Open-only aggregate/version contract and tests for reference/line identity behavior, including removing final line, using controlled stubs. | Expected-version enforcement and real persistence; Relationship edits require current scoped reference. Add/edit line needs valid same-Company Product, positive quantity and UoM; UoM authority/compatibility and any required Product data must be decided. Do not block independently supported empty/order-only operations merely on UoM. |
| SAL-04 Accept, FSPEC-SALES-003 | Provider-free decision/invariant tests with explicit controlled references: Open, at least one valid line, Active Relationship, CP-02 when applicable, actor/time, finality, expected version and C-M idempotency. | Full action requires authoritative Product/Relationship/UoM revalidation, configured CP-02 integration, atomic decision fact and version/idempotency recovery. Exact material request preservation must be designed; the later G08 commitment Product snapshot is not automatically a precondition for G07 acceptance. Cross-module consistency and SQL evidence remain open. |
| SAL-05 Reject, FSPEC-SALES-004 | Provider-free independent decision tests for Open orders, including empty order and inactive Relationship, optional reason and actor/time; no acceptance eligibility gate. | Expected version, C-M idempotency, immutable decision fact, authorization and durable atomicity; do not block rejection of an empty order on a Product/UoM association. |
| G08 SAL-08/10 | Later gate, not G07 work. | Derivation and commitment require their own authorization, provenance and approved historical Party/Product/quantity/price/currency snapshot designs; BR-SHARED-007/010. Product business attributes affect what must be captured but are not silently made G07 prerequisites. |

## Minimal next repository batch after decision

1. Approve a scoped D5 reference/compatibility contract and D7–D9 test-fixture design, or explicitly select a narrower decision set; record named authority and exact wording.
2. Implement only the approved owner contracts and provider-free invariants/tests, retaining current fixture and Host exclusion. If D1/D2 approve editable fields, separately add D4 versioned maintenance and historical tests; otherwise leave FND-03/05 maintenance blocked.
3. Prepare reviewed SQL candidates and guarded test plans without connecting. SQL target/license/use and execution require separate authorization. This batch does not close external verification or formal G06 acceptance.
