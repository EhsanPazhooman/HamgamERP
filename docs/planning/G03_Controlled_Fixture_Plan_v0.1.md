# G03 — Controlled Test Fixture Plan v0.1

**Status: APPROVED TECHNICAL APPROACH — IMPLEMENTATION PENDING.** Approval date: 2026-10-20. Authority: Hamgam ERP Project Owner. Provenance: explicit approval in the project conversation; no external signature is claimed. Approved approach: an isolated disposable SQL Server test database plus strictly module-owned test fixture adapters, coordinated by a test orchestrator. Approval is limited to isolated test/demo environments. It does not approve actual fixture implementation, schemas, setup mechanisms, SQL connection, migration, test environment/license, production bootstrap, or any production capability. OD-08 and OD-09 remain OPEN for operational Party and opening-stock bootstrap. OD-04, OD-06 and OD-07, and environment authorization/readiness dependencies, remain open and must be addressed before affected implementation. No code, database operation, migration, test, or production capability is authorized by this approval.

## 1. Purpose and boundary

Provide repeatable, isolated starting data for tests and demonstrations of the approved Good-only first path: one Company context; existing Party and Customer Relationship; Good Product and UoM; same-Company Warehouse; controlled on-hand quantity; CP-01 Optional; CP-02 default configuration; and optional valid Destination data.

Fixtures exist only in explicitly isolated test/demo environments. They are not business-facing setup features, production onboarding, production master-data import, opening-stock policy, or evidence that production data may be created the same way. They must not create synthetic historical business facts to make the scenario appear to have occurred. Fixture-provisioned starting conditions must be distinguishable from actual Customer Order, Acceptance, Commitment, Fulfillment, Departure, Delivery, or Document facts created by the scenario.

## 2. Required fixture records and variants

| Fixture datum | Required shape / rule | Owner |
|---|---|---|
| Company context | Exactly one effective Company for the isolated ERP instance/test. The actor or request does not select a different Company per operation. | Minimal Foundation |
| Party | Existing valid Party reference scoped consistently to the Company’s Customer Relationship. Not an onboarding workflow. | Party |
| Customer Relationship | Existing stable Party+Company relationship. Provide Active and Inactive variants using separate isolated scenario data or a controlled state transition; do not duplicate a Party+Company relationship. | Party |
| Good Product | Valid Product explicitly classified as Good, with a valid associated UoM suitable for positive test quantities and same-Company references. No Service or conversion semantics introduced. | Product |
| Warehouse | Valid Warehouse in the same Company, usable for the Good and Fulfillment scenario. | Foundation reference data / Fulfillment context; Product does not own Warehouse |
| On-hand quantity | Controlled starting quantity for the Good in that Warehouse, with sufficient and insufficient variants. It is fixture state only, attributed in fixture provenance; it is not a receipt, adjustment, or operational stock fact. | Inventory |
| CP-01 | Optional policy for the first-path scenario; policy state must be explicit and captured in fixture metadata. It does not permit departure beyond on-hand or quantity constraints. | Minimal Foundation / Configuration |
| CP-02 | Default configuration: no action approval required by default. Applicable configured preconditions still must be evaluated at action time. No fixture bypass or invented approval action. | Minimal Foundation / Configuration |
| Destination | Optional valid same-Company destination/address data. The fixture may support early assignment or tests that assign/change it before first Departure. Planning may have no Destination; complete destination/address snapshot is required before first Departure and immutable after it. | Fulfillment |

A normal successful scenario may start with an Active relationship, sufficient on-hand quantity, and optionally a valid Destination. Those are scenario inputs, not general restrictions on Open Customer Order capture or Fulfillment planning. Include an Inactive relationship, insufficient-stock state, missing/late Destination, and cross-Company reference scenarios for focused verification.

## 3. Ownership boundaries

Fixture setup must respect exclusive logical ownership under the Domain-aligned Modular Monolith:

- **Party** owns Party identity references and Customer Relationship identity/lifecycle/eligibility.
- **Product** owns Product kind and Good/UoM-related Product facts.
- **Inventory** owns controlled initial on-hand fixture state and stock reads. No other fixture component writes Inventory-owned state.
- **Fulfillment** owns Destination and its address snapshot for a Fulfillment. Fixture addresses are references/data only until the scenario records the appropriate owner action.
- **Minimal Foundation** supplies Company context, typed identity/reference primitives and CP-01/CP-02 configuration context. It must not become a shared owner of Party, Product, Inventory, or Fulfillment business state.

Each owner remains the only writer of its logical state. A test orchestrator may coordinate setup order, but may not issue cross-module SQL, share internal repositories, or implement domain invariants independently. Scenario commands still pass through published application contracts/use cases and enforce owner rules. Fixture preparation is not an excuse to bypass validation in the material actions under test.

## 4. Provenance, identifiers, repeatability, isolation and cleanup

Fixture provenance should record, outside the business history being tested: fixture-plan version, scenario/case name, isolated environment/database identity, creation/reset time, generated or reserved test identifiers, Company context, owner responsible for each datum, configured relationship variant, Good/UoM/Warehouse references, starting stock quantity, CP-01/CP-02 values, optional Destination selection, and teardown result. Do not represent fixture metadata as actor-attributed business events.

Identifiers must be deterministic enough to make failures reproducible and references unambiguous within an isolated run. Prefer a dedicated test namespace or stable scenario keys; collision behavior, identity generation and whether business numbers are assigned by normal application behavior remain design inputs. Never use fixture identifiers that can be mistaken for production records, and never reuse them across tenants/environments without explicit isolation.

The selected approach must support repeatable setup, independent test cases, safe parallel execution only when isolation is proven, cleanup, and reset to a known baseline. Teardown must delete/dispose only the isolated test dataset authorized for that run. If isolation cannot be verified, do not run destructive cleanup. Reset must not mutate a shared development or production dataset.

No synthetic historical facts: initial fixture stock is a declared starting condition with fixture provenance, not a fabricated Receipt or Stock Adjustment. Do not fabricate prior departures, deliveries, reservations, approvals, or documents. Any relationship state variant must be an initial fixture condition or a real Party-owned state transition under a separately designed test; it must not be represented by invented history.

## 5. Post-G04 provisioning approaches considered

The approaches below are design options, not approved implementations.

| Approach | Benefits | Risks / limitations | Disposition |
|---|---|---|---|
| In-memory objects or EF in-memory provider | Fast and easy to reset | Does not establish SQL relational behavior, persistence boundaries, isolation/locking, or transaction/concurrency claims; ADR-006 explicitly says EF InMemory is not relational evidence. | Useful only for narrowly scoped unit tests; insufficient for the persisted E2E fixture. |
| Shared SQL Server database with direct multi-module seed scripts | Relational persistence and simple setup | Encourages cross-module writes, weakens logical ownership, risks contaminating shared data, and can create unexplained stock state or false history. | Reject as the fixture default. No cross-module seed script. |
| Dedicated disposable SQL Server test database with owner-controlled test fixture adapters | Relational and isolation evidence; repeatable reset; each module prepares only its own data; scenario still exercises application contracts for material actions. | Requires approved SQL Server test environment, per-module fixture seams, cleanup safety and agreed owner-specific setup without turning test support into a public business API. Transaction mechanics and exact fixture write boundaries remain to be designed. | **Approved approach**, limited to isolated test/demo environments. Detailed design and implementation remain pending G04 readiness and applicable decision closure. |
| Application-use-case creation of every reference record | Exercises normal validation and avoids direct persistence seeding | Physical API and some operational bootstrap choices remain open; no authorized Party onboarding or opening-stock business operation may be invented to make setup convenient. | Use existing approved owner use cases where available and suitable; cannot alone provision on-hand stock absent an approved mechanism. |

**Approved approach:** use a dedicated, disposable SQL Server test database for an isolated suite/run, with narrowly scoped test fixture adapters owned by Party, Product, Inventory, Fulfillment and minimal Foundation respectively. A test orchestrator coordinates their setup order without owning business data or writing across module boundaries. Adapters would create only the minimum starting records in their owner boundary; orchestration would sequence them without cross-owner writes. Where an approved application use case can create a master reference, prefer it if it preserves isolation and does not imply a new operational capability. Treat Inventory opening on-hand as controlled fixture state, not a business transaction. All exact adapters, schemas, invocation boundaries and cleanup mechanics require design review and applicable decision closure before implementation.

This approval does not select a production database edition/hosting model, transaction strategy, schema, migration plan, test library/version beyond accepted ADRs, or permission model. SQL Server 2025 is the engineering compatibility target under ADR-002; actual isolated test setup and license/edition compatibility remain to be verified through the authorized G04 process.

## 6. Production API and security restrictions

Fixture provisioning must not be published as a production business API, public endpoint, integration contract, extension point, admin screen, or general-purpose seed/import facility. Test-only support must be excluded from production deployment artifacts or otherwise technically unreachable in production; exact enforcement is a design decision that must be reviewed before implementation. No route, feature flag, role, permission, or authentication provider is invented here.

Never add or imply:

- Stock Receipt or Stock Adjustment transactions;
- Party onboarding endpoints or unrestricted master-data seeding;
- production opening-balance workflows;
- a public fixture reset/delete operation;
- synthetic historical Departure, Reservation, Delivery, Approval, or Document facts;
- cross-module SQL/repository writes or shared persistence ownership shortcuts.

OD-04 security boundaries remain applicable: one server-established Company context, actor attribution where business actions occur, independent authorization, Company-consistent references, and no protected data leakage. Fixture credentials/test identity and deployment isolation are not production security. Protected operational APIs require their approved boundary; fixtures cannot be used to bypass it.

## 7. Proposed fixture test cases

These are planned cases only; no tests have been created or executed.

| Case | Fixture variation | Expected observation |
|---|---|---|
| Active relationship path | Existing valid Active relationship | Open capture, Acceptance and subsequent eligible actions can proceed subject to all other guards. |
| Inactive relationship: capture | Existing valid Inactive relationship | Open Customer Order capture is permitted; Open maintenance remains allowed. No Acceptance or Commitment is implied. |
| Inactive relationship: decision | Inactive relationship at action time | Acceptance is rejected; new Commitment is rejected while relationship remains inactive. No partial downstream material facts. |
| Sufficient stock | Good/Warehouse fixture quantity at least the valid planned departure amount | Departure may proceed when destination, CP-01, line cap, Company, authorization and other current invariants are satisfied. |
| Insufficient stock | On-hand below requested departure quantity | Current action is rejected; on-hand cannot become negative; no partial Departure fact. Planning itself remains allowed without sufficient stock. |
| Destination absent at planning | Valid committed source and same-Company Warehouse; no Destination | Fulfillment planning is permitted. First Departure is blocked until complete destination/address snapshot exists. |
| Destination set late | Set or change Destination traceably before first Departure | The complete snapshot is used at Departure and remains immutable afterward; later master address changes do not rewrite it. |
| Destination changed after first Departure | Existing Departure fact | Destination mutation is rejected; historical snapshot remains unchanged. |
| Company-scope mismatch | Use a forged/mismatched Company reference or an opaque reference originating from a separate isolated test environment; do not create a second Company in this ERP instance and do not access another real database. | Relevant action rejects the mismatched reference without multi-company behavior, cross-Company references, data leakage, or partial facts. |
| Repeatability/reset | Run the same isolated fixture setup twice, then teardown/reset | Same scenario inputs are reconstructed without contamination of another run or non-test environment. |

Where a case attempts a material action, test it through the approved logical operation/application contract and test actor boundary, not by directly mutating owner state. Tests must distinguish fixture setup facts from scenario-created business facts in assertions and trace output.

## 8. OD-08/OD-09 boundary and dependencies

- **OD-08 remains OPEN:** controlled initial Party data setup/import, provenance, validation and operational ownership are unresolved. This plan covers fixture use only in isolated test/demo environments and does not decide how production Party data is onboarded.
- **OD-09 remains OPEN:** controlled opening-stock setup, evidence and authorization are unresolved. This plan does not decide production on-hand initialization and does not approve Receipt, Adjustment, or another stock business operation.

The two decisions must be resolved in their owning specifications/governance before corresponding production operational use. Fixture approval must not be cited as closure of either OD. They remain recorded as OPEN in `docs/planning/Open_Decision_Register_v0.1.md`.

Additional dependencies:

- **ADR-002 / SQL Server:** SQL Server 2025 is the engineering compatibility target. G04 must establish an authorized isolated development/test target; edition/license and production topology remain unresolved as applicable.
- **ADR-003 / persistence:** module-owned contexts/namespaces and single-writer boundaries must be preserved. OD-06 (schema, snapshots, migrations) and OD-07 (cross-module transaction/coordinator) remain open; fixture preparation must not predetermine or bypass them.
- **ADR-005 / module structure:** ownership and directed contract boundaries govern test-support placement; no exact project tree is selected here.
- **ADR-006 / tests:** xUnit and layered verification are selected, including real SQL Server integration for relational/atomicity/concurrency evidence. Test environment, auxiliary tooling and actual executed evidence remain pending.
- **ADR-009 / security:** minimum Company/identity/authorization boundary is required before protected operational endpoints. OD-04 remains open for implementation details; test credentials do not resolve it.
- **G04 readiness:** approved toolchain and isolated SQL Server test target, test harness/build discovery, safe fixture isolation/reset design, module-boundary checks and review of fixture ownership are prerequisites. No database setup or build is performed by this plan.

## 9. Proposed acceptance criteria

The approved approach is ready for implementation only when:

1. Its scope is explicitly test/demo-only and its deployment/runtime exclusion from production is designed and verifiable.
2. Every fixture record has one declared owner and setup/cleanup cannot write another module’s logical state.
3. Company-consistent references, Active/Inactive relationship variants, Good/UoM, Warehouse, controlled stock quantity, CP-01 Optional, CP-02 default and optional Destination are reproducibly represented.
4. Fixture provenance, deterministic identification, per-run isolation, repeatability, parallel-safety assumptions, cleanup and reset behavior are specified.
5. Starting stock is clearly fixture state; no Receipt, Adjustment, synthetic Reservation, Departure, Delivery, Approval or Document is fabricated.
6. SQL Server test target and edition/use authorization are established; relational integration evidence will use SQL Server, not an in-memory substitute.
7. Approved module-owned persistence and security boundaries are preserved; OD-06/07 design dependencies and OD-04 boundary are addressed before dependent implementation.
8. Test cases cover active/inactive relationship eligibility, sufficient/insufficient stock, destination timing/immutability and Company-scope violations.
9. OD-08 and OD-09 remain separately tracked and open for production decisions; fixture acceptance does not close them.
10. Fixture implementation is separately reviewed and authorized after G04 and relevant API/security/persistence decisions; this document itself authorizes no code or database operation.

## 10. Unresolved decisions and review questions

- What isolation granularity (per suite, run, or case) and cleanup safeguards should detailed design adopt for the approved disposable-database approach?
- What exact owner-owned test support boundary can establish initial Inventory on-hand without being mistaken for an operational stock transaction or violating persistence ownership?
- How will deterministic test identifiers coexist with application-assigned business numbers without collision or production confusion?
- What test database edition/instance and license/use authorization are acceptable under ADR-002 for G04?
- What technical guard will prevent fixture support from being included or enabled in production artifacts, without inventing a production permission or configuration policy?
- How will test identity and Company context be established for integration/E2E cases while OD-04 provider and authorization details remain open?
- What owner-approved mechanism will create Party and Customer Relationship references for isolated test scenarios while OD-08 production onboarding remains open?
- What evidence/provenance will satisfy OD-09 for real operational opening stock? This fixture proposal does not answer that question.
- What database/schema cleanup and failure-recovery procedure is safe if a test run is interrupted?

**Review disposition requested:** review the remaining detailed design questions and implementation-readiness conditions. The approach itself is approved for isolated test/demo environments; actual fixture code and physical database setup are not authorized by that approval. OD-08/OD-09, OD-04/06/07, physical API and environment authorization decisions remain open.


