# Hamgam ERP — API Specifications v0.1

**Version:** v0.1  
**Document status:** **APPROVED — Authoritative Semantic API Specification v0.1**  
**Approval:** Explicit user sign-off, 2026-10-09  
**Decision authority:** Hamgam ERP — API Specification Decision Baseline v0.1, **approved by the user on 2026-10-09**  
**Scope:** Iran-first, internationalizable **single-Company ERP instance**; MVP Customer Order → Delivery  
**Contract level:** Normative, **transport-agnostic** published API semantics (not OpenAPI/Swagger or a framework implementation)  
**Source hierarchy:** Product Vision → Domain Glossary → Domain Model → Business Rules → Business Requirements → Functional Specifications → Technical Architecture → Approved API Decisions

> **How to read this document:** `MUST`, `MUST NOT` and `SHOULD` describe requirements at the semantic API contract level. Operation IDs, canonical conceptual fields, and result structures below are binding *conceptually*, not irreversible JSON names, URL routes, HTTP methods or serialization. A concrete transport-specific contract must faithfully bind them without inventing business capabilities. An operation's presence here does not mean a separate HTTP endpoint is mandatory; some operations may be served by a documented Application Query Contract. All business behavior comes from the upstream documents and approved API-D001…API-D036. Any illustrative samples are marked non-binding.

## 1. Purpose, audience, precedence and acceptance

This specification establishes a testable **external semantic contract** for client UI, supported integrations and allowlisted extensions over approved Application Use Cases. Its scope is **business capability exposure**, not internal Module interfaces, persistence, deployment, authorization implementation, framework or physical API binding.

1. **Precedence:** if a passage here conflicts with an upstream Business Rule, FSPEC or approved TAD, the upstream source takes precedence and the passage is a defect requiring review — not an implicit change to Business Semantics.
2. **API baseline and document approval:** 36 decisions `API-D001`…`API-D036` are approved, the consolidated decision baseline was separately approved, and this *API Specifications v0.1* semantic contract was explicitly reviewed and approved by the user on 2026-10-09.
3. **Traceability:** 58 source FSPECs must have an explicit published API read/write capability, authoritative guard or non-exposure justification. All 40 Architecture Decisions are mapped to interface implications.
4. **Completion criterion:** a transport binding may claim conformance only when the relevant operation contracts, error categories, concurrency/replay rules, Company Scope, tests and traceability in this document are satisfied.
5. **Non-goal:** this specification does not assert an implementation exists; no live service, schema compiler or executable API contract tests have been run.

**Known upstream document-governance note:** `Domain_Model.md` retains a Candidate/Proposed-for-Approval label and some intermediary documents carry Draft labels although downstream decisions treat their semantic baselines as accepted. This is a documentation approval-status reconciliation item; no meaning is silently changed in this specification.

## 2. Product, domain and architectural boundaries

- **Instance and scope:** one ERP Company per instance in v0.1; Company Context is resolved and enforced by system, never chosen per transaction. All target and referenced objects must belong to the current Company.
- **Business ownership:** Party owns Customer Relationship; Product owns Product data; Sales owns Customer Order and Sales Order/Commitment; Fulfillment owns Fulfillment, Shipment capability and Delivery capability; Inventory owns Stock, Reservation and physical Stock Departure. Delivery Document meaning is owned by Fulfillment/Delivery, while Document Foundation provides common contracts only.
- **Internal isolation:** Application Layer coordinates; only owner Module enforces its invariants/writes its persistence. API and extensions MUST NOT expose repositories, tables, internal Module state or direct cross-module persistence writes.
- **Commands:** resources for ordinary capture/maintenance/queries, **named business actions** for final/material decisions. An action that changes a business fact cannot be simulated by patching `lifecycleState` or a generic `status` field.
- **Facts:** Customer Order Acceptance is not Commitment; Draft is not Committed; Reservation is not Departure; Departure is not Shipment; Shipment is not Delivery; Delivery is not Delivery Document; Termination is not Fulfillment; resolved is not fully fulfilled; Approval is not a Business Action. Skipped optional stages produce no synthetic placeholder.
- **Data integrity:** authoritative validation at action time; atomic business outcome; historical business facts, material snapshots, actor/time and real provenance protected from ordinary overwrite. Technical error does not create a business lifecycle state.
- **Read architecture:** authoritative Operational Queries, derived Operational Visibility and potentially eventual Management Projections must be visibly distinguishable. No projection or prior readiness result alone can authorize a command.
- **Configuration:** only `CP-01 Stock Reservation Requirement` and `CP-02 Workflow / Approval Preconditions` are mutable policies. No arbitrary scripting or global rule catalog.
- **Internationalization:** semantic Money, Currency, Quantity/UoM, Address, ID, date/time independent from Iran-specific display convention. No UoM conversion or multi-currency Sales Order is inferred.

**Approved decision groups:** API-D001–004 boundary; D005–008 identity; D009–012 actions; D013–016 concurrency; D017–020 queries; D021–024 failures; D025–028 Workflow/Config/Documents; D029–032 integration/evolution; D033–036 security/extension/operability.

## 3. Consumer and publication model

| Consumer | Contract access | Mandatory constraints |
|---|---|---|
| First-party UI | Application-facing published contracts | Same use cases and Business Rules as other entry points; actor authorization and Company Scope |
| Supported external integration | Explicitly published Public API and allowed Integration Events | No internal Module/persistence access; backward-compatible contract evolution |
| Supported extension | **Allowlisted subset** of published contracts (API-D034) | Explicit enablement/permission and Company Scope; no automatic access to every published contract |
| Internal Application coordination | Internal Module/Application contracts **not** automatically public | No external compatibility promise; owner invariants and dependency direction preserved |

**No guarantee from publication alone:** generic permission introspection, arbitrary reporting query language, public access to every domain fact, plugin runtime, SDK implementation, event subscriber administration, or transport protocols are not part of v0.1 unless separately specified.

## 4. Semantic contract types and field rules

The following is a **canonical conceptual vocabulary**, not a final wire-format schema. Required means the contract must preserve the information, possibly using transport-specific fields or headers.

| Concept / shape | Mandatory semantics | Notes and exclusions |
|---|---|---|
| `ResourceRef` | `{resourceType, id}` where `id` is stable, opaque, nonempty; `businessNumber` when operationally relevant | Identifier ≠ Business Number; a URI alone is not the canonical reference. Typed refs disambiguate equal numbers across types. |
| `CompanyContext` | System-established effective Company, used for all reads/actions and event attribution | Never supplied as a per-transaction company selector; mismatched target/reference is rejected. |
| `ResourceView` | Stable `ResourceRef`, relevant Domain state, conceptual `version` on versioned resources | `lifecycle`, optional `workflow`, `derivedIndicators` are separate; snapshots separate from current master data. |
| `BusinessNumber` | Human-facing stable non-reusable number, unique in Company + Business Object Type | Required from initial creation for Customer Order, Sales Order, Fulfillment and Delivery Document; format/algorithm deferred. |
| `MaterialContextSnapshot` | Relevant historical Party/Customer/Product/Quantity/UoM/Money/Address/receiver facts at material event | Only snapshot fields relevant to the fact; no global serialization of every master record. |
| `ActionRequest` | Target `ResourceRef`, action-specific inputs, actor/security context, expected target version where applicable, Idempotency Key on material commands | No full arbitrary draft overwrite as a substitute for a business decision. |
| `ActionResult` | Typed action, target, **committed outcome**, resulting state/effects, refs to newly created actual facts, correlation reference | Authoritative post-commit result; no optional stage or success fact invented. |
| `ReadinessResult` | Action + target + currently eligible or list of all evaluable current material blockers | Side-effect free; not a reservation, approval, guarantee or status transition. |
| `Blocker` | Stable domain reason identifier, readable explanation, related resource/line/stage context when relevant | Preserve independent simultaneously known material blockers; exact reason code catalog deferred. |
| `ErrorEnvelope` | Stable category and code, safe message, details; issue list/blockers if applicable; correlation reference | Authentication, Authorization, Invalid Input, Business Precondition, Rule Violation, Stale Conflict, Not Found, Technical are distinct. |
| `ValidationIssue` | Machine-readable issue and precise field/path when applicable | Report all identifiable input issues at the validation phase; do not execute invalid request. |
| `QueryResult` | Authority class and derived/projection freshness semantics; records or aggregate; provenance as applicable | `authoritative`, `derived`, `projection` are **conceptual classification names**, not fixed wire enum strings. |
| `Page` | Ordered data subset, opaque continuation cursor and explicit end-of-list indication | Stable deterministic order; cursor is not necessarily a globally consistent snapshot. |
| `ApprovalDecision` | Target object + action + material context + decision + actor/time; immutable history | Current applicability is derived separately; approval is not execution. |
| `PolicyChange` | Typed policy, previous/new value, actor/time, current effective value and traceable history | Only CP-01/CP-02. No retroactive business effect. |
| `IntegrationEvent` | Published type, event identity, actual committed business fact, Company Scope, typed source refs, occurrence/record context as relevant and contract version | Only explicitly approved event catalog members published; at-least-once, no general ordering guarantee. |
| `CorrelationReference` | Request/response linkage and correlation across related outcomes/events where available | Diagnostic reference ≠ immutable Business Fact ID or Domain History. |

**Presence rules:** `optional` is semantically different from `null`, missing, not applicable and deferred; the final transport binding must specify these representations. Dates/times distinguish event occurrence time from recording time when the domain supports both. Numeric quantities must never rely on string formatting to establish positive/negative semantics. `Money` must preserve amount and currency without silently converting currency; quantity must preserve UoM.

**Inclusion policy:** default relations are typed references; explicit, bounded inclusion may expose specifically documented related objects. Unlimited graph expansion, recursive embedding and arbitrary cross-domain projection are not required.

## 5. Cross-cutting interaction contracts

### 5.1 Resource and business action discipline

- Resource creation and ordinary mutable Draft/Open maintenance MAY be resource-style operations only where allowed by FSPEC. They do not silently trigger irreversible actions.
- All material decisions (including Accept/Reject, Commit, Departure, Delivery, Cancellation, Termination, Closure, Approval Decisions, configured Policy Changes where material) use an explicit named operation and must preserve action attribution.
- An operation with a natural target is **resource-scoped logically**. Cross-domain coordination is performed inside Application Layer; no global `ERPProcess` object/state exists merely to locate the action.
- Commands are synchronous from the client perspective for committed outcomes; downstream projections and Integration Events propagate asynchronously only after commit. A command is not successful simply because publication was requested.

### 5.2 Authoritative checks, consistency and failure

1. Resolve authenticated actor, Company Context and target/resource refs; enforce authorization separately from Workflow/Approval and Business eligibility.
2. Validate input and expected primary target version when applicable. For absent or stale required version, return a deterministic contract failure rather than executing a stale material decision.
3. Query/revalidate **current authoritative facts** of every relevant owner Module: quantities per line, inventory/warehouse, relationship eligibility, historical provenance, current CP-01/CP-02 and approval applicability.
4. If any current material blocker applies, reject without partial downstream material facts. A readiness query is advisory and must not weaken this step.
5. Commit all required state and historical fact effects as one consistent Business Result; post-commit durable publication/recovery remains separate. No technical failure may be mapped into a fake Business Status.

**Versioning contract (API-D013/014):** for existing target resources and actions in the scope of optimistic stale-state protection, client sends `expectedTargetVersion`; the server enforces it and still revalidates dependencies. **Create** operations with no pre-existing target cannot have a target version and use other appropriate duplicate/invariant guards; this is a normalization of the approved semantics, not an exception allowing stale updates. Token format and HTTP precondition encoding remain deferred.

### 5.3 Idempotency and uncertainty

- Material business commands require an `idempotencyKey`, scoped sufficiently to prevent conflating distinct business actions. **Same scoped key + same canonical request** returns original recorded outcome; different request is a conflict. In-progress handling must be distinguished from completed replay.
- Retries after timeout MUST reuse the same key rather than generate a new Business Action. Recorded outcome retrieval cannot execute again, and replayed responses cannot show a current Resource projection in place of original outcome.
- Idempotency controls request replay only; it does not erase the domain's intrinsic protections (e.g. no second Shipment/Delivery for a Fulfillment; no second derived Sales Order for a source Customer Order).
- Key scope, canonicalization, retention duration, timeout recovery binding and persistence mechanism remain follow-up detailed contract/implementation refinements. **Until specified, a concrete deployment must not assert unbounded retention or indefinite replay recovery.**

### 5.4 Readiness query and blocker behavior

- Named action readiness is available as a distinct query where a materially consequential action has eligibility prerequisites. The output states current eligibility and material business blockers; it does not execute, reserve, approve, lock or guarantee future execution.
- `FSPEC-VIS-003` requires **all material/current blockers identifiable** to the extent evaluable, not only the first. Unauthorized consumers must not use readiness to bypass access controls or reveal unrelated sensitive details.
- Business rejection result and readiness query should share the semantic Blocker Catalog. Validation issues, stale concurrency conflict, authorization failure and technical error remain separate categories.

### 5.5 Queries, freshness, collections and lifecycle

- Operational authoritative queries read source facts via owner Module query contracts. Operational derived queries must retain provenance. Cross-domain management read models may be eventually consistent and are *not* business authority.
- Queries disclose authority/derivation status and, for projection-based reads, suitable freshness reference (e.g. last projection update/coverage marker once specified). Do not invent exact freshness SLA or guarantee read-your-writes for projections.
- Collections use opaque cursor pagination with deterministic order and **domain-allowlisted** filters/sorts. Unsupported fields/operators are rejected; generic query scripting is absent. A cursor alone does not promise snapshot consistency.
- Lifecycle state, Workflow state and derived operational indicators have separate typed representation; derived `Accepted-but-Uncommitted`, `Departed-but-Undelivered`, `Closure-Eligible` etc. are not manually writable statuses.
- Company-level aggregate metrics and bottlenecks must drill down to underlying objects/facts; Committed, Delivered, Terminated and Remaining quantities are distinct.

### 5.6 Error category contract

| Category | Meaning | Observable contract |
|---|---|---|
| `InvalidInput` | Invalid required field, quantity, type, schema or Company request context | Multiple identifiable field-level issues; no business execution |
| `Unauthenticated` | Actor identity not established | No business execution; no privilege disclosure |
| `Unauthorized` | Actor may not request operation | Independent of Approval and Rule eligibility |
| `NotFound` | Target/reference not available in authorized scope | No leakage across Company/security boundary |
| `BusinessPrecondition` | Missing prerequisite or action-ineligible current state | Structured material blockers, no partial facts |
| `BusinessRuleViolation` | Ownership, quantity, immutable history or other invariant violated | Stable machine-readable reason and relevant context |
| `StaleConflict` | Expected version mismatch or concurrency/stale-state collision | Re-read/re-evaluate; idempotency guarantees still apply |
| `IdempotencyConflict` | Reused key with different canonical request | Does not re-execute or merge commands |
| `TechnicalFailure` | Infrastructure/runtime/publishing-related failure | Known/unknown outcome semantics and safe recovery guidance when response possible; no synthetic business state |

Actual category tokens, concrete reason codes and HTTP status mappings remain unbound; the **semantic distinctions and minimum content above are normative**. Pre-commit failure preserves no partial material result; post-commit event publication/recovery never silently reverses the committed Business Fact.

## 6. Operation catalogue — normative logical surface

**Legend:** `C-R` = resource-style create/edit; `C-M` = material command/action (**Idempotency Key required**, target expected version when it exists and is versioned); `Q-A` = authoritative source read; `Q-D` = derived read with provenance; `Q-P` = potentially eventual projection; compound types need per-operation classification. Listed operation names are **logical IDs**, not URLs/HTTP verb commitments.

Cross-cutting requirements in §§4–5 apply to *every* operation and are not repeated in every row. The `Guard` column is a condensed selection of critical invariants; the full linked FSPEC and Business Rules remain normative.

### 6.1 Shared and Foundation

| Operation ID | Logical contract | Kind | Conceptual input | Authoritative / query outcome | Essential guard or rule | Source FSPEC |
|---|---|---|---|---|---|---|
| `FND-01` | Find/reference Party for relationship | Q-A | Party lookup criteria / stable ID | Typed Party reference, scope-valid data | Avoid treating Party as Customer Relationship; Company scope | `FSPEC-SHARED-002`, `FSPEC-PARTY-001` |
| `FND-02` | Create minimum Product record | C-R | Approved minimum Product attributes including positive IRR SalesUnitPrice and catalog UoM for Goods | Product reference, current master representation | Same Company; no unapproved Product lifecycle or variants | `FSPEC-SHARED-002` |
| `FND-03` | Read/list/maintain Product master data | Q-A/C-R | Product ref or allowlisted fields, version on mutation | Current Product representation including nullable legacy UoM | Versioned compatible UoM maintenance; preserve historical Product and quantity facts; no composition/UoM conversion | `FSPEC-SHARED-002`, `FSPEC-SHARED-005` |

Editable Product details (Product Owner authorized, 2026-12-31): `POST /candidate/products` requires `displayName` and `code`. `POST /candidate/products/{id}/details` accepts `{displayName, code, expectedVersion}` and updates both fields atomically using the existing Product maintenance grant. The existing code-only operation remains available at `POST /candidate/products/{id}/code` with `{code, expectedVersion}`. Duplicate codes return HTTP 409 with `DuplicateCode`. Stale versions return HTTP 409 with `StaleConflict`. Product list and detail return the current `displayName` and `code` alongside the stable `reference.id`. The list's optional `q` matches partial display name or code case-insensitively within the effective Company.
| `FND-04` | Create minimum Warehouse record | C-R | Approved minimum Warehouse attributes | Warehouse reference | Company valid; no invented Warehouse lifecycle | `FSPEC-SHARED-002` |
| `FND-05` | Read/list/maintain Warehouse data | Q-A/C-R | Warehouse ref, allowlisted edits and expected version on mutation | Current Warehouse representation | No destructive history break; immutable Fulfillment warehouse after departure | `FSPEC-SHARED-002`, `FSPEC-FUL-005` |

ADR-012 (Confirmed): `/candidate/product-bundles` supports paged `GET` with optional `q` and `cursor`, detail `GET /{id}`, `POST` create, `PUT /{id}` edit and `POST /{id}/deactivate`. Writes accept code, name, optional description and `components[{productId,quantity}]` as applicable. Edit and deactivation require `expectedVersion`. Detail includes current Product UoM and nullable calculated IRR value. The Customer Order create grant allows `GET /candidate/reference/product-bundles` and `GET /candidate/reference/product-bundles/{id}` for active bundles and component lookup.

ADR-013 (Confirmed): `/candidate/formula-sets` supports paged `GET` with `q` and `cursor`, detail `GET /{id}`, `POST` create, `PUT /{id}` edit and `POST /{id}/deactivate`. Create and edit accept `code`, `name`, optional `description` and `program`. The program contains ordered `variables[{identifier,label,unitLabel,defaultValue}]` and `formulas[{identifier,label,expression,binding}]`. Binding is null or `{kind:"Product"|"Bundle",id}`. Edit and deactivation require `expectedVersion`. Existing Product master grants apply. `GET /candidate/product-bundles?activeOnly=true` filters the existing master list for binding selection.

`POST /candidate/formula-sets/preview` uses the Product master read grant and accepts `{program,inputs:[{identifier,value}]}`. Defaults, input values and calculated amounts use invariant decimal strings. Success returns `{results,items}`. Invalid previews return HTTP 400 with `{code,identifier,position}` when available, without results or items.

ADR-013 Phase 2 (Confirmed): the Customer Order create grant allows `GET /candidate/reference/formula-sets` with `q` and `cursor`, and `GET /{id}` for the active set's version and variable definitions. `POST /{id}/preview` accepts `{expectedVersion,inputs:[{identifier,value}]}` and returns `{companyId,actorId,previewId,items}`. `POST /{id}/confirm` also requires `previewId` and returns validated Product lines and exact scaled bundle components. Stale versions or changed output material return HTTP 409. Both calls are read-only with respect to master data and orders. SAL-01 uses its existing line and grouping format.

### 6.2 Party and Customer Relationship

| Operation ID | Logical contract | Kind | Conceptual input | Authoritative / query outcome | Essential guard or rule | Source FSPEC |
|---|---|---|---|---|---|---|
| `PTY-01` | Create Customer Relationship | C-R | Existing Party reference and effective Company Context | Relationship reference; Active initially | Max one relationship per Party + Company; inactive duplicate creation rejected | `FSPEC-PARTY-001` |
| `PTY-02` | Read/list Customer Relationships | Q-A | Relationship ref, allowlisted filters | Relationship details; typed Party ref and state | Company Scope; Party != Relationship | `FSPEC-PARTY-001`, `FSPEC-PARTY-003` |
| `PTY-03` | Inactivate Customer Relationship | C-M | Relationship ref; expected version; idempotency key | Inactive state and historical decision fact | Active only; past commitments intact, even with open Draft/Orders | `FSPEC-PARTY-002` |
| `PTY-04` | Reactivate Customer Relationship | C-M | Relationship ref; expected version; idempotency key | Same Relationship ID, Active | Inactive only; no new Relationship | `FSPEC-PARTY-002` |
| `PTY-05` | Query commercial eligibility and history | Q-D | Relationship ref | Current eligibility for Acceptance/new Commitment + linked actual transactions/history | Inactive blocks new Accept/Commit but not Open requests or execution of existing commitments | `FSPEC-PARTY-003`, `FSPEC-PARTY-004` |

**Customer master implementation contract (Product Owner authorized, 2026-12-24)**

- `GET /candidate/customers?q=&page=` returns an active, Company-scoped page of 25 (name, code, type, phone, relationship reference, version and total).
- `GET /candidate/customers/{id}` returns the same fields plus optional multiline address and national identifier. `POST /candidate/customers` creates a typed Party and active relationship. `PUT /candidate/customers/{id}` maintains the current fields with `expectedVersion`; Party type is immutable. Duplicate codes and stale versions produce conflict responses, and invalid input produces a bad request.
- Read, create and maintain require explicit Party operation authorization, with read permission required for full master forms. Delete invokes the existing PTY-03 lifecycle command with expected version and idempotency key. Reference lookup returns active names and customer codes using partial case-insensitive matching, with no contact or national identifier fields.

### 6.3 Sales — request, commitment, resolution

| Operation ID | Logical contract | Kind | Conceptual input | Authoritative / query outcome | Essential guard or rule | Source FSPEC |
|---|---|---|---|---|---|---|
| `SAL-01` | Create Customer Order (Open) | C-R | Customer Relationship; initial lines with Product and positive quantity; Good UoM resolved by Product (ADR-011), optional expected unit for correlation; optional nullable Unicode `notes` included in original request and recovery evidence | Open Customer Order ID + assigned Business Number | Open may be empty; repeated Product lines valid with independent line IDs; no commitment | `FSPEC-SALES-001`, `FSPEC-SHARED-003` |
| `SAL-02` | Read/list Customer Orders | Q-A | ID/Business Number or allowlisted query | Open/Accepted/Rejected status, line refs, optional original notes, actual decision history | Typed Business Number lookup Company+Object Type; no fake commitment | `FSPEC-SALES-001`, `FSPEC-SALES-010` |
| `SAL-03` | Maintain Open Customer Order | C-R | Order ref, expected version, add/edit/delete lines, relationship/data edits | Updated Open Order and line identities | Only Open; positive quantity; new/replaced Good lines resolve Product UoM; same-Good quantity edits preserve captured UoM; delete last line allowed | `FSPEC-SALES-002` |
| `SAL-04` | Accept Customer Order | C-M | Open Order ref, expected version, idempotency key | Immutable Accepted decision, actor/time; state Accepted | >=1 valid line; active Relationship; applicable CP-02; no automatic SO/commitment | `FSPEC-SALES-003`, `FSPEC-WF-001` |
| `SAL-05` | Reject Customer Order | C-M | Open Order ref, optional rejection reason, version, idempotency | Immutable Rejected decision; optional reason; actor/time | Any Open order incl empty/inactive relationship may reject; no repeated final decision | `FSPEC-SALES-004` |
| `SAL-06` | Create direct Sales Order Draft | C-R | Customer Relationship, optional lines; server-captured Product prices | Draft SO ID, immediate Business Number, direct source classification | No synthetic CO; empty Draft permitted; reject missing Product price on new lines | `FSPEC-SALES-005`, `FSPEC-SHARED-003` |
| `SAL-07` | Maintain direct/derived Sales Order Draft | C-R | Draft SO ref, expected version, allowed line/material edits | Updated Draft representation | Derived source relationship/lines/provenance immutable constraints; direct relationship editable only prior to Commit; no price override; capture on Product replacement, preserve price on quantity-only edit | `FSPEC-SALES-005`, `FSPEC-SALES-006` |
| `SAL-08` | Derive Sales Order Draft from Accepted Customer Order | C-M | Accepted CO ref, expected source version, idempotency key | New Draft SO ID, Business Number, full source line mapping | Exactly one derived SO per CO lifetime; all accepted lines with acceptance-captured Product prices and discount, or prior current-price capture for legacy Accepted records without pricing evidence; reject atomically if required price missing; no extra products; no automatic Commit | `FSPEC-SALES-006`, `FSPEC-SALES-009` |
| `SAL-09` | Read/list Sales Orders | Q-A | SO ID/Business Number, typed filters | SO Draft/Committed/Closed/Cancelled and linked snapshots/provenance as applicable | Direct vs derived explicit; committed snapshots protected | `FSPEC-SALES-008`, `FSPEC-SALES-009` |
| `SAL-10` | Commit Sales Order | C-M | Draft SO ref, expected version, idempotency key | Effective Commitment and immutable material snapshots; state Committed | All lines valid and complete, single currency, active Relationship, configured prerequisites; no subset commit | `FSPEC-SALES-007`, `FSPEC-SALES-008` |
| `SAL-11` | Query CO→SO provenance and commitment progress | Q-D | CO/SO ref | CO↔SO linked objects and source line refs; Accepted/no SO, Draft, or Effective Commitment derived situation | Max-one mapping persists even after derived SO cancellation | `FSPEC-SALES-009`, `FSPEC-SALES-010` |
| `SAL-12` | Query Sales Commitment lines and progress | Q-D | SO / SO line ref | Committed, delivered, terminated, remaining, allocated, unallocated, fulfillment stage refs | Remaining=Committed-Delivered-Terminated; termination not delivered | `FSPEC-SALES-011`, `FSPEC-SALES-015` |
| `SAL-13` | Terminate executable remaining Good commitment | C-M | Committed SO line ref, positive qty + UoM, mandatory reason, target version, idempotency | Immutable Termination fact, updated derived remaining | qty <= remaining minus open allocations; no release/stock movement/auto-close; CP-02 when applicable | `FSPEC-SALES-012` |
| `SAL-14` | Cancel committed Sales Order | C-M | Committed SO ref, mandatory reason, expected version, idempotency | Cancelled final; termination facts for remaining Good commitment, remaining Good=0 | No successful delivery, no open Planned/In Progress Fulfillment; Draft cancellation not assumed | `FSPEC-SALES-013` |
| `SAL-15` | Close resolved Sales Order | C-M | Committed SO ref, version, idempotency | Closed final with attribution; original facts remain | No remaining executable Good qty/open fulfillment; unresolved Service blocks; explicit Close always | `FSPEC-SALES-014` |
| `SAL-16` | Query finalization readiness | Q-D | SO ref; action=Cancel/Close | Eligible vs blockers plus actual state/progress | No readiness guarantee; Closed != Cancelled; Full Delivery does not auto-close | `FSPEC-SALES-015`, `FSPEC-VIS-003` |

### 6.4 Fulfillment, Inventory, Shipment and Delivery

| Operation ID | Logical contract | Kind | Conceptual input | Authoritative / query outcome | Essential guard or rule | Source FSPEC |
|---|---|---|---|---|---|---|
| `FUL-01` | Create planned Fulfillment | C-R | Committed SO and selected Good lines+positive quantities, required Warehouse, optional destination | Planned Fulfillment ID + immediate Business Number + line allocation | One SO only; >=1 line; one FulfillmentLine per SO line in a Fulfillment; stock shortage does not block planning | `FSPEC-FUL-001`, `FSPEC-FUL-003` |
| `FUL-02` | Read/list Fulfillments | Q-A | Fulfillment ref/Business Number and filters | State, warehouse, destination, allocated line refs and actual execution refs | Company/SO provenance; same Business Number across types disambiguated | `FSPEC-FUL-001`, `FSPEC-FUL-004` |
| `FUL-03` | Maintain pre-departure Fulfillment allocation | C-R | Planned Fulfillment ref, expected version, add/edit/delete line quantities | Updated allocations/capacity view | Before first Departure only; line-level remaining minus open allocations; no invalid empty scope | `FSPEC-FUL-002`, `FSPEC-FUL-003` |
| `FUL-04` | Cancel planned Fulfillment | C-M | Planned Fulfillment ref, expected version, idempotency | Cancelled final planning; unused active reservation remainder released | No Stock Departure; does not terminate Sales Commitment | `FSPEC-FUL-002`, `FSPEC-INV-001` |
| `FUL-05` | Assign/change Fulfillment Warehouse | C-R | Fulfillment ref, valid same-Company Warehouse and expected version | New Warehouse in current planned context, trace of change | Warehouse required at creation, pre-first-departure change; incompatible reservations must explicitly release first | `FSPEC-FUL-005` |
| `FUL-06` | Set/change Fulfillment destination snapshot | C-R | Fulfillment ref, destination details/address snapshot, version | Updated current destination + historical change trace | Optional while Planned, required before first Departure, immutable after departure | `FSPEC-FUL-006` |
| `FUL-07` | Query line allocations and fulfillment progress | Q-D | Fulfillment/SO ref | Allocated, departed, remaining undeparted, delivery/completion and capacity by line | Planning != Delivery; full departure != Completed; no Service execution inferred | `FSPEC-FUL-003`, `FSPEC-FUL-004` |
| `INV-01` | Create Stock Reservation | C-M | Fulfillment line/Good, Warehouse, positive qty, idempotency, version when target exists | Reservation ref and reserved quantities, active remainder | Good/same warehouse; on-hand and not-yet-departed bounds; does not reduce on-hand/start execution | `FSPEC-INV-001` |
| `INV-02` | Release active reservation remainder | C-M | Reservation ref, positive release qty (or entire active remainder), version, idempotency | Immutable release fact; active remainder reduced | Release <= active remainder; consumed historical part cannot be released | `FSPEC-INV-001` |
| `INV-03` | Query on-hand / reservation coverage | Q-A/Q-D | Good, Warehouse, Fulfillment/line ref | On-hand, active reserved, consumed, released, policy and departable coverage | No Available Stock formula invented; Required/Optional semantics explicit | `FSPEC-INV-002` |
| `INV-04` | Record actual physical Stock Departure | C-M | Fulfillment+line/Good, qty, warehouse, optional reservation-consumption mapping, occurrence time, version/idempotency | Atomic Departure Fact, on-hand deduction, reservation consumption, Fulfillment In Progress on first departure | Destination ready; stock sufficient; per-line cap; CP-01; preserve exact mapping; no Shipment/Delivery | `FSPEC-INV-003`, `FSPEC-XDOM-002` |
| `INV-05` | Query physical departure progress/history | Q-A/Q-D | Fulfillment/line ref | Individual immutable departure facts, cumulative departed and undeparted, reservation mapping | Partial departure allowed; no automatic delivery/completion | `FSPEC-INV-004` |
| `FUL-08` | Record optional actual Shipment | C-M | Fully departed Fulfillment, actual movement context, optional carrier/tracking/route, version/idempotency | One immutable Shipment fact, actor/time; Fulfillment still In Progress | All lines fully departed; no previous Shipment; Shipment not Delivery | `FSPEC-SHIP-001` |
| `FUL-09` | Query Shipment status | Q-A | Fulfillment/Shipment ref | Actual Shipment ref/context if present; otherwise absence | No synthetic Shipment; no delivery prerequisite | `FSPEC-SHIP-001`, `FSPEC-SHIP-002` |
| `FUL-10` | Record Successful Delivery | C-M | In Progress Fulfillment ref, actual nonempty receiver, occurrence context, required document data, version/idempotency | Atomic Delivery fact + exactly one Delivery Document ID/Business Number + Fulfillment Completed + delivered quantities | All lines fully departed; no prior Delivery; no separate client-delivered qty; no Shipment prerequisite | `FSPEC-DEL-001`, `FSPEC-DOC-002` |
| `FUL-11` | Query delivery outcome and fulfilled quantities | Q-A/Q-D | Fulfillment/Delivery ref | Delivery and receiver/occurrence context, resolved line quantities, document typed reference | Delivered from actual Successful Delivery, not departed/shipped/planned | `FSPEC-DEL-002`, `FSPEC-SHIP-002` |
| `DOC-01` | Read Delivery Document linked to Delivery | Q-A | Delivery ref or Document ID; Business Number lookup in document type | Read-only Document snapshot and bidirectional Delivery ref | Created only with Successful Delivery; no create/void/issue lifecycle API | `FSPEC-DOC-001`, `FSPEC-DOC-002`, `FSPEC-DOC-003` |

### 6.5 Workflow and Configuration

| Operation ID | Logical contract | Kind | Conceptual input | Authoritative / query outcome | Essential guard or rule | Source FSPEC |
|---|---|---|---|---|---|---|
| `WF-01` | Record Approval Decision | C-M | Target typed ref, action, immutable material context, decision, actor/time, idempotency | Immutable Approval Decision ID + recorded outcome | Only relevant configured prerequisites; authorization; approval does not invoke business action | `FSPEC-WF-001`, `FSPEC-WF-002` |
| `WF-02` | Revoke applicable Approval Decision | C-M | Approval Decision ref, authorized actor, version/idempotency if applicable | Revocation fact and changed current applicability | No rollback of previously executed business facts; old decision history preserved | `FSPEC-WF-002`, `FSPEC-WF-003` |
| `WF-03` | Read Approval applicability | Q-D | Target ref, business action, material context | Current applicable approval/prerequisite state, including rejected/revoked/stale reasons | Context-specific; does not prove all other Business Preconditions | `FSPEC-WF-001`, `FSPEC-WF-002` |
| `WF-04` | Read Approval decision history | Q-A | Target/action or Approval ID | Immutable previous decisions, actors/time, context refs, revocation facts | History never rewritten by workflow change | `FSPEC-WF-002`, `FSPEC-WF-003` |
| `CFG-01` | Read CP-01 policy and history | Q-A | Current Company | Optional(default)/Required-before-Departure current value + changes | Applies to future departure at action time; history intact | `FSPEC-CFG-001`, `FSPEC-CFG-003` |
| `CFG-02` | Change CP-01 policy | C-M | Typed Optional/Required value, version, idempotency | Previous/new value, actor/time; policy change fact | No revalidation of past deliveries; no auto release reservations; no extra values | `FSPEC-CFG-001`, `FSPEC-CFG-003` |
| `CFG-03` | Read CP-02 selected action prerequisites/history | Q-A | Current Company + selected supported action | Current configured workflow/approval prerequisites + history | Default no approval required; no generic flow editor | `FSPEC-CFG-002`, `FSPEC-CFG-003` |
| `CFG-04` | Change CP-02 prerequisites for selected action | C-M | Supported selected Business Action, typed prerequisites, version/idempotency | Changed prerequisite config + actor/time/history | Applies to future action-time checks; no retroactive invalidation or deletion of old approvals | `FSPEC-CFG-002`, `FSPEC-CFG-003` |

### 6.6 History and Operational/Management Visibility

| Operation ID | Logical contract | Kind | Conceptual input | Authoritative / query outcome | Essential guard or rule | Source FSPEC |
|---|---|---|---|---|---|---|
| `HIS-01` | Query historical committed/fulfillment/delivery context | Q-A | Typed transaction/Business Fact reference | Actual immutable snapshots and temporal/provenance chain, actor/time | Distinguish historical vs current master; do not require general audit every Draft edit | `FSPEC-HIST-001`, `FSPEC-HIST-002` |
| `HIS-02` | Trace related business facts and source lines | Q-A | Typed business object/fact/line ref | True CO→SO→Fulfillment→Departure→optional Shipment→Delivery→Document links | No fake CO for Direct SO; original refs do not silently reassociate | `FSPEC-HIST-003`, `FSPEC-SHARED-004` |
| `VIS-01` | Query operational attention situations | Q-D/P | Role-relevant filters, cursor | Derived undecided/uncommitted/unplanned/partial/unresolved situations with source refs | Derived indicator != lifecycle; provenance mandatory; projection freshness declared | `FSPEC-VIS-001`, `FSPEC-VIS-002` |
| `VIS-02` | Query actor-relevant work context | Q-D/P | Authorized actor and supported domain filters | Role-relevant Sales/Operations/Warehouse/Delivery facts and progress | Not full-domain visibility mandate; no generic permission introspection | `FSPEC-VIS-002` |
| `VIS-03` | Query named action readiness | Q-A/D | Target typed ref + action + current evaluated context | Currently eligible or all evaluable structured current blockers | No side effect, no guarantee, same rules rechecked at command time | `FSPEC-VIS-003`, `FSPEC-XDOM-001` |
| `VIS-04` | Query management aggregates with drill-through | Q-P | Company Scope, supported filter/cursor | Committed/Delivered/Terminated/Remaining separate metrics and source object refs | No manually maintained management totals, no org-unit aggregate implied | `FSPEC-VIS-004` |
| `VIS-05` | Query management bottleneck stages | Q-P | Company Scope and supported stage filters | Counts/sets for source-derived bottlenecks with refs and freshness | Cancelled != Closed; Closed with Termination != Fully Fulfilled | `FSPEC-VIS-005` |

### 6.7 Logical ownership clarification for cross-domain operations

- `SAL-08` is **Sales-owned** even though source is a Customer Order and outcome is another Sales resource; derived SO creation does not automatically Commit.
- `INV-04` records **Inventory-owned Stock Departure** directed at an existing Fulfillment/Line; related Fulfillment `Planned → In Progress` follows via application-level coordinated atomic outcome. Inventory authority is not transferred to Fulfillment.
- `FUL-08`, `FUL-10` and `DOC-01` follow **Fulfillment's Shipment/Delivery capability ownership**; separate Shipment or Delivery modules are not implied. `FUL-10` creates the Delivery Document as part of the same Business Result.
- `WF-01/02` are independent **Workflow** decisions, not mutation endpoints for Sales or Fulfillment lifecycles. `CFG-*` are **explicit typed policy** operations.
- A request to update committed snapshots directly, to create a Delivery Document independently, to force workflow state into business status, or to start service fulfillment is **unsupported**. These cross-domain semantic prohibitions are a normative guard (**FSPEC-XDOM-003**), not a standalone public command.
- **FSPEC-SHARED-001** (Company Scope) is enforced on every resource and action; it does not require a public "choose/get Company" transaction endpoint.

**Material command classification boundary:** Creation/maintenance of Open/Draft operational records can be resource-style while material decisions use C-M. If a future transport makes resource creation retryable it must still protect against duplicates; this catalogue does not grant a blanket exemption from business uniqueness checks.

## 7. State, quantity and lifecycle contracts

### 7.1 Customer Relationship / Customer Order / Sales Order

| Business Object | Confirmed state/action semantics | API restrictions |
|---|---|---|
| Customer Relationship | `Active` initially; `Active ↔ Inactive` through explicit actions | Inactivation can coexist with historical commitments and Open/Draft; Acceptance/new Commitment require currently Active relationship. |
| Customer Order | Created `Open`; explicit final `Accepted` or `Rejected` | Open can be empty; Accept requires valid nonempty request/Active relationship; Reject can be empty/inactive and optional reason immutable. |
| Direct Sales Order | `Draft → Committed → Closed/Cancelled` as applicable | Draft can be incomplete; no source Customer Order synthesized. |
| Derived Sales Order | Atomic Draft derived from one Accepted Customer Order | All source lines mapped; <=1 derived SO per source CO ever, even if derived SO subsequently Cancelled. |
| Commitment | Effective only upon explicit `Commit` | Commit complete draft/all lines/single currency/snapshots; no partial line commitment. |
| Resolution | Good line delivered, explicitly terminated, or still remaining | Termination does not deliver, cancel/close require independent actor action and eligibility. |

### 7.2 Fulfillment / execution

- Fulfillment starts **Planned**; first actual Stock Departure moves it **In Progress**; Successful Delivery after *complete* departure moves it **Completed**. Before any departure Planned Fulfillment may be Cancelled, releasing unused active reservations. No successful Delivery before full departure.
- Planning is allowed without sufficient Stock and without Destination initially; Warehouse required at creation. Before first Departure, Warehouse and Destination may be changed subject to rules; after first departure both material execution contexts are protected. Incompatible active reservations block warehouse switch until explicit release.
- A Fulfillment holds at least one Good-line allocation from only one Sales Order. Multiple Fulfillments may allocate parts of the same Good SO line. Within one Fulfillment, an SO line appears at most once. v0.1 **does not** allow partial Delivery of one Fulfillment: whole final Fulfillment scope delivered once.
- Stock Reservation does not decrease On-hand and does not start execution. Active reservation may be partially consumed by actual Departure and remaining active quantity explicitly released; consumed portion remains historical. CP-01 `Optional` by default; `Required` enforces reservation coverage **at actual Departure** only. Optional mode may mix reserved and unreserved departed quantities if other guards hold.
- An actual Shipment is optional and may be recorded only after **full departure** of a Fulfillment; at most one Shipment, never a Delivery prerequisite or a lifecycle completion. Successful Delivery has at most one instance per Fulfillment, requires receiver context and produces exactly one corresponding Delivery Document.

### 7.3 Good quantity constraints (per Sales Order Line / Fulfillment Line / Good / UoM)

```text
RemainingExecutableGood = CommittedGood − SuccessfullyDeliveredGood − ExplicitlyTerminatedGood
CurrentlyUnallocatedPlanningCapacity = RemainingExecutableGood − OpenFulfillmentAllocations
CurrentlyTerminableGood = RemainingExecutableGood − OpenFulfillmentAllocations
0 ≤ SuccessfullyDeliveredGood + ExplicitlyTerminatedGood ≤ CommittedGood
0 ≤ OpenFulfillmentAllocations ≤ RemainingExecutableGood
0 ≤ CumulativeDepartedPerFulfillmentLine ≤ AllocatedFulfillmentLineQty
0 ≤ ActiveReservationCoverage ≤ UndepartedFulfillmentQuantity
OnHandAfterDeparture ≥ 0
```

Rules also require compatible UoM, current warehouse/stock constraints and application of CP-01. **No line surplus may compensate another line violation.** Fulfillment allocation consumes *planning capacity*, not Remaining Executable Commitment. Good line fulfillment indicator uses delivered quantity only: Not Fulfilled / Partially Fulfilled / Fulfilled; fully terminated is **not** Fulfilled. Cancellation produces explicit Termination Facts for remaining Good commitment, but is not a delivery. For Service lines the relevant fulfillment/completion and mixed-order closure semantics remain deferred, and the API must not infer them.

### 7.4 Historical facts and time

Preserve actual party/product material context at Commit, Warehouse/Destination snapshots, quantities and reservation/departure mappings, Shipment context if present, Delivery receiver and document, explicit termination/finalization facts, and actor/timestamps as required. Occurrence time and recording time are distinct where supported. Historical views prefer snapshots over current masters; if current master data is also shown, label it separately. No new audit obligation for every ordinary Draft/Open edit is created.

## 8. Reference, business-number lookup, collection and representation contracts

1. Canonical lookup/reference uses stable opaque `ResourceRef`. Business Number is an additional operational lookup in the **owner resource's** supported query surface, scoped to Company + Business Object Type; there is no mandated universal resolver/global ERP process number.
2. A cross-domain linked view MUST communicate source and destination resource types. For derived SO lines, keep the actual Customer Order Line provenance; Direct SO has **no** fabricated Customer Order reference.
3. Required Business Number assignment from initial creation: Customer Order, Sales Order, Fulfillment, Delivery Document. After Cancel/Close, Business Number continues to identify the historical object and is never reused within its uniqueness scope.
4. Collection page order must be deterministic, with an opaque cursor. Filtering/sorting and Search are explicitly allowlisted **per collection**; concrete filters, cursor encoding, page-size limits and actual transport syntax are deferred to binding.
5. Resource detail defaults to references for related objects, with bounded specifically supported inclusion, not unlimited depth. Current and historical material snapshots are not blended.
6. Access-control sensitive fields may be omitted only under explicit published field permissions; a consumer's absence of data does not authorize changing semantic calculations.

### 8.1 Minimum conceptual view examples (illustrative, not final JSON field names)

```text
SalesOrderView:
  self: ResourceRef(SalesOrder)
  businessNumber
  source: Direct | Derived(CustomerOrderRef)        # actual source only
  lifecycleState: Draft | Committed | Closed | Cancelled
  lines: [SO line identity, product typed ref, quantity, UoM, relevant money/currency]
  committedMaterialSnapshots: present only if effective commitment exists
  derivedProgress: separate committed / delivered / terminated / remaining / open allocations
  workflowReadiness: separate, when requested
  authoritativeVersion: when versioned

FulfillmentView:
  self: ResourceRef(Fulfillment); businessNumber
  salesOrder: ResourceRef(SalesOrder)
  lifecycleState: Planned | InProgress | Completed | Cancelled
  lines: typed SO line ref, planned qty/UoM, departure progress
  warehouse: typed Warehouse ref and historical execution context
  destination: current/historical snapshot as applicable
  shipment: optional actual Shipment ref (never placeholder)
  delivery: optional actual successful Delivery ref
  derivedProgress: separated planning, departure, delivery

SuccessfulDeliveryView:
  self: typed Delivery fact ref
  fulfillment: typed Fulfillment ref
  actualReceiverContext; occurrence/record attribution
  line quantities: derived from final Fulfillment line quantities
  document: typed DeliveryDocument ref with assigned businessNumber
```

These are **shape examples**: the final transport binding must specify canonical field names, wire enum literals, date/time and Money serialization and reference nullability. Nothing here grants direct status mutation endpoints.

## 9. Named business actions — contract examples and negative cases

### 9.1 Customer Order acceptance

- **Request:** `SAL-04 AcceptCustomerOrder` on an existing Open Customer Order, expected target version and Idempotency Key, plus reviewed `pricing` containing `{lines:[{lineId,unitPrice}],discount}` (exact IRR decimal strings). `GET /candidate/checkpoint/customer-orders/{id}/pricing` returns the scoped review quote with line amounts and gross total. Acceptance rejects stale price evidence and invalid discounts; recovery/retry/closure binds the same original pricing request alongside version and key. Legacy receipts retain their original encoding. No replacement of Order lines is supported.
- **Preconditions:** currently Open, active Customer Relationship, >=1 valid positive Product/UoM line, company consistency, applicable configured Approval satisfied.
- **Success:** immutable Acceptance Decision (actor/time), Customer Order `Accepted`, **no** Sales Order or Commitment created.
- **Failure examples:** empty lines + inactive relationship may yield both business blockers; stale version is a distinct conflict. Already Accepted/Rejected cannot decide again.

### 9.2 Draft conversion and Commitment

- `SAL-08` derives a **Draft** from an Accepted CO as an indivisible mapping of *all* its accepted lines, only once over the lifetime of the source. A cancelled derived SO does not free the source for derive again.
- `SAL-10` validates all lines, current relationship and CP-02 at Commit time, commits all Draft lines and immutable customer/product/quantity/price/currency snapshots; no partial Commit and no direct Product master overwrite.
- The Typed Action Result may include SO and material Commitment refs/outcome; it must not suggest Fulfillment was created by Commitment.

### 9.3 Departure, optional Shipment, Successful Delivery

- `INV-04` is atomic with stock decrement, reserved-quantity consumption mapping and Fulfillment transition on first departure; no Delivery Document and no Shipment are created by Departure. A second partial departure is allowed only within line capacity and current stock/policy limits.
- `FUL-08` records actual Shipment only after fully departing all Fulfillment lines; an absent Shipment does not block `FUL-10`.
- `FUL-10` validates full departure + receiver + valid documentary outcome; its success atomically creates Successful Delivery, related Delivery Document, delivered quantities and Completed Fulfillment. Client does **not** supply a partial delivery quantity within this Fulfillment.
- Retry `FUL-10` with same key and request returns original Delivery/Document outcome, not a duplicate; a different key attempting a second Delivery still violates the Business Rule.

The checkpoint workspace adds scoped selection, a FUL-11 workspace read, advisory FUL-10 preview, and explicit unused-key closure. Closure shares the writer's command lock and establishes `NotApplied` only after a durable Fulfillment-owned record. A committed result always takes precedence. [Endpoint and migration details](../decisions/FUL-10-Successful-Delivery-Workspace.md)

UI-019 binds DOC-01 to the authenticated Fulfillment-owned `GET /candidate/delivery-documents` (literal ordinal prefix `q`, `cursor`, `limit` 1–25) and `GET /candidate/delivery-documents/by-number?number=...` (trimmed ordinal equality with full stored-value confirmation). Both use the existing document-read grant and effective Company. The exact lookup returns the same historical result as `GET /candidate/delivery-documents/{id}`. Selection returns bounded typed document references and stored business numbers. [Approved UI-019 binding](../decisions/UI-019-Delivery-Document-Workspace.md) and [checkpoint OpenAPI](../../prototypes/g12-rtl/contract/checkpoint-delivery.openapi.yaml).

### 9.4 Termination, Cancellation and Closure

- `SAL-13` can terminate only currently **terminable** Good quantity not bound to open Fulfillments; reason required. Does not release Stock, deliver or auto-close.
- `SAL-14` applies to Committed SO with no Successful Delivery, no open execution and mandatory reason; remaining Good commitment becomes explicit Termination Facts; final `Cancelled`, not `Closed`.
- `SAL-15` applies only with no remaining executable Good commitment, no open Fulfillment and no unresolved applicable Service obligations; explicit Action even if full Delivery already occurred. `Closed` with Termination is not synonymous with Fully Fulfilled.

### 9.5 Approval and typed policies

- `WF-01` records an independent immutable Decision for object/action/context; `WF-02` revocation changes future applicability, not historical business facts; all configured Approval prerequisites must be rechecked at actual Business Action time.
- `CFG-02` supports CP-01 values **Optional** and **Required before physical Departure** only, default Optional. Changing the policy affects future departures, including of already planned Fulfillments, without rewriting past history or auto-releasing reservations.
- `CFG-04` affects selected supported actions under CP-02 only. No action needs approval by default; changes do not retroactively invalidate committed facts.

## 10. Approval, Configuration, Documents and History — interface invariants

| Surface | Required public semantics | Explicit prohibition |
|---|---|---|
| Workflow/Approval | Dedicated typed action/decision contracts and current applicability query; immutable decision history; context-staleness/revocation visible | Approval does not mutate Sales/Delivery lifecycle; no full Workflow Engine or detailed transition graph inferred |
| CP-01 | Per-Company current reservation policy and traceable changes | Cannot override on-hand, actual stock, Warehouse, reservations or history invariants |
| CP-02 | Per-selected-action Workflow/Approval prerequisites, default none, changes recorded | Cannot implement arbitrary approval scripts or automatically execute an action |
| Delivery Document | Read-only linked to an actual Successful Delivery, unique Business Number, bidirectional trace | No orphan or independently created document; no generic Draft/Issued/Void lifecycle or document-driven reversal |
| Business History | Historical snapshots, material fact actor/time and genuine source links | No silent rewriting or reinterpretation after Master/Approval/Config changes |
| Security & technical observability | Authorized API operations, request correlation and trace linkage when available | Logs are not Business History; security audit is not Domain History; all DB edits are not events |

## 11. Integration Events and published contract evolution

### 11.1 Publication and semantic guarantee

- Event publication occurs only for a **real committed Business Fact** and only where an event type has been **explicitly approved and published** in an external Event Catalog. Internal Domain Events do not automatically become Integration Events.
- Durable after-commit publication is required; pre-commit events are not publicly visible as successful facts. Post-commit transport failure triggers retry/recovery/reconciliation **without reversing the committed fact**.
- Delivery contract is **at-least-once**. Consumer MUST tolerate duplicate and out-of-order events and cannot assume Exactly-once or any global/per-resource arrival ordering.
- Event Envelope minimally identifies unique event occurrence, event type and version, Company Context, source business fact/ResourceRef, relevant actor/occurrence context and correlation where available. Payload must be stable and minimal but sufficient to identify the actual fact.
- Additional business details may be queried via authorized **published** Query APIs, recognizing possible projection freshness limitations. Extension subscribers only see allowlisted published events.

### 11.2 Publication catalog status

**Crucial distinction:** the approved API-D029 specifies **catalog policy**, not an approved inventory of exact public Event Types. Candidate fact families that could later be explicitly published include Customer Order Decision, Effective Commitment, Fulfillment Cancellation, Stock Departure, Shipment, Successful Delivery, Termination and Sales Order Finalization. **These names are candidate examples only — none is implicitly published merely by appearing in this document.** An actual event entry must declare purpose, source fact, version, required payload, duplicate/ordering semantics and supported consumers before release.

### 11.3 Compatibility-first governance

- Additive, backward-compatible changes to existing published API/event contracts are allowed with compatibility testing. Breaking changes require an independent contract version and explicit documented deprecation/migration process.
- Public and Extension published contracts are distinct from private internal Module contracts; internal refactoring is not itself an externally versioned change.
- Actual version notation, deprecation support window, URI/header scheme, schema tooling, messaging broker/protocol and SDK implementation remain deferred. Consumers must not infer a support lifetime or stable URL format not specified by a transport binding.
- Published contract conformance requires executable contract tests for success and negative business cases, stale state, authorization, replay/retry, Company Scope, historical integrity, event publication and compatible evolution.

## 12. Security, Company Scope, extensions and observability

**Order of concerns:** Authentication → Authorization → current Workflow/Approval Prerequisites → current Business Preconditions → Business Action. This is a conceptual security/business validation separation, not a prescribed middleware call sequence; implementations must avoid leaking information before authorization.

- **Authorization:** checked on each applicable Query/Command independently. No v0.1 public generalized Role/Permission Introspection API (API-D033). Actual RBAC matrix, identity provider, token format and permission catalog are deferred.
- **Company:** Company is assigned by trusted system context; actor cannot select an arbitrary Company in a transaction. All references (Party Relationship, Product, Warehouse, SO, Fulfillment, Delivery etc.) are checked for the effective Company. Queries may only return authorized Company data. Public Event envelopes attribute the effective Company; subscriptions cannot use that field to cross a boundary.
- **Extensions:** explicit allowlist of supported published API/event contracts only; no direct data/repository or unpublished internal Module API access; security and business rules identical to first-party entry points.
- **Correlation:** a request correlation reference is exposed so clients can report/reconcile outcomes where possible and associate related published event processing; it must not overwrite business fact identity, author attribution or timestamps.
- **Logs/Audit/History:** Business History is a Domain trace of actual facts. Logs/traces/metrics are operational telemetry; Security Audit covers security/admin concerns. They must not be conflated with fake Business Transactions or blanket domain events.
- **Operational limits:** specific rate limits, payload quotas, latency SLOs, retention periods, error throttling and security technology are not fixed by the v0.1 sources. A future transport binding/deployment policy may add them with clear publication and compatibility rules.

## 13. Acceptance scenarios — logical conformance matrix

These are minimal **scenario classes**, not evidence of tests already run. Concrete implementation test cases must be derived from the linked FSPEC acceptance criteria.

| Scenario | Expected result | FSPEC / API Decision |
|---|---|---|
| Cross-company Product/Relationship/Warehouse reference in transaction | Rejected; no foreign-resource data leakage or partial fact | SHARED-001; API-D033 |
| Open empty Customer Order rejected? | **Accept** rejects; **Reject** succeeds for Open empty order | SALES-003/004; API-D009/022 |
| Customer Relationship inactive while prior commitment exists | New Accept/Commit blocked; execution of existing commitment preserved | PARTY-002/003; API-D010/011 |
| Derive SO twice from same Accepted CO (including after cancellation) | Second derive rejected; original provenance maintained | SALES-006/009; API-D015 |
| Commit multi-line draft with incomplete line | Entire Commit rejected, no partial effective commitment | SALES-007; API-D012/022 |
| Plan Fulfillment with insufficient Stock | Planning may succeed, later Departure validates stock | FUL-001; API-D011/014 |
| Attempt Warehouse change with incompatible active reservation | Block until explicit release; no implicit release | FUL-005; API-D022 |
| Departure with missing destination + insufficient required reservation | Both evaluable blockers identified; no departure fact | INV-003, VIS-003; API-D011/022 |
| Optional policy Reservation30 and Departure50, other facts valid | Consume valid 30 and depart remaining 20 unreserved; on-hand never negative | INV-001/002/003; API-D010/014 |
| Departure cumulatively exceeds one Fulfillment line even if order total permits | Reject line over-departure | XDOM-002; API-D022 |
| Full departure but no Shipment then Successful Delivery | Delivery may succeed; no Shipment placeholder | SHIP-002, DEL-001; API-D012 |
| Partially departed Fulfillment requests Shipment or Delivery | Reject until complete departure | SHIP-001, DEL-001; API-D022 |
| Successful Delivery recorded | Exactly one Delivery + Delivery Document; Fulfillment completed | DEL-001, DOC-002; API-D012/028 |
| Replay Delivery with same Idempotency Key/request | Same original outcome, no second Delivery or Document | DEL-001; API-D015/016 |
| Reuse Idempotency Key with different request | Idempotency Conflict; no business execution | API-D016/021 |
| Client acts on old resource version | Stale Conflict; no partial material action | XDOM-001; API-D013/014 |
| Terminable 40, request terminate 50 | Reject; planning allocation remains protected | SALES-012; API-D022 |
| Partial Delivered + Terminated, no remaining/open execution | Explicit Close may succeed, but result not 'Fully Fulfilled' unless all committed qty delivered | SALES-011/014; API-D020 |
| Delivery exists then Sales Order Cancel requested | Reject Cancellation | SALES-013; API-D022 |
| Approval revoked after already committed Delivery | Original Delivery unchanged, future applicability recalculated | WF-002/003; API-D025/026 |
| CP-01 changed Optional→Required after Fulfillment planned | Future Departure requires reservations; past facts unchanged | CFG-001; API-D027 |
| Current Product/Party address changed after historical fact | Historical transaction retains original snapshot | HIST-001; API-D008 |
| Management delivered aggregate includes terminated qty | Reject/flag invalid aggregation; terminate != deliver | VIS-004/005; API-D017/020 |
| Async publication fails after successful commit | Business fact remains committed; durable retry/recovery, no synthetic reversal | TAD-D019/020; API-D031 |
| Duplicate/out-of-order Integration Events | Consumer can identify/reconcile, no ordering assumption | API-D030/031 |
| Published additive vs breaking contract change | Additive compatibility verified; breaking requires version + deprecation process | API-D032/036 |

`SHARED-*`/`SALES-*` labels in this scenario table abbreviate the corresponding `FSPEC-` identifiers; full identifier traceability appears in §15.

## 14. Explicit deferrals, boundaries and open binding refinements

**Business features NOT included by this document:** Partial Customer Order Acceptance; Sales Order Amendment/Revision; service fulfillment/completion; Product Variant/Composition; available-stock formula; location-level reservation; detailed stock-movement taxonomy, Stock Transfer/Correction/Reversal; delivery attempts; returns or Delivery reversal; receiver authorization rules; UoM conversion; multi-currency SO; procurement, manufacturing, finance/accounting effects; multi-company instances; detailed Workflow graph; generic CRUD for every domain aggregate; a global ERP process identifier; general Audit on every Draft/Open edit; document void/issue lifecycle.

**Technical/binding choices NOT selected:** REST/HTTP/gRPC/GraphQL; endpoint path and verb; representation field casing; concrete serialized enums; OpenAPI schemas; framework/controller, language, DBMS/ORM, transaction isolation/lock; ID generator, Business Number format; authentication/token technology, permission matrix; broker/outbox protocol; webhook/subscription syntax; SDK; deployment/cloud choice; monetary precision conventions, timestamp encoding and localized display; security rate limits and SLOs. These require later decisions and published transport binding, **not** source changes masquerading as implementation details.

**Documented, nonblocking refinements before physical contract publication:**

1. For `INV-01/02`, quantify partial Reservation consumption representation (`original`, `consumed`, `released`, `activeRemaining`) without changing semantic fact rules.
2. Specify field-level concrete schemas for every op, including Money/Price, UoM and receipt/Delivery Document data, against source facts; do not invent business-required fields.
3. Define stable error/reason catalogs, field path representation and transport status mapping.
4. Set version-token, Idempotency Key scope/canonicalization/retention/replay-in-progress, and recovery binding, preserving the approved semantics.
5. Set event publication allowlist and event-type schemas with explicit approval, transport-specific recovery, freshness metadata, cursor/sort/page-size and bounded include rules.
6. Clarify scope of mixed Good+Service SO finalization as an upstream deferred Business refinement; do not silently allow Service completion.
7. Reconcile upstream file approval-label inconsistencies in document governance.

All seven items are **refinement or follow-on design gates**, not permission to change a previously approved business rule.

## 15. Approved API Decision Register — normative appendix


### Round 01 — API Style & Boundary

#### API-D001 — Primary Interaction Model

- **Status:** Approved (user-selected).
- **Context:** Resources و material actionها نیازمند semantics مجزا هستند.
- **Options Considered:** A — Hybrid Resource + Explicit Business Actions; B — Command-centric + Query Resources.
- **Decision:** A — Hybrid Resource + Explicit Business Actions.
- **Rationale:** Business Action با CRUD/status patch جایگزین نمی‌شود.
- **Consequences:** Resource queries/maintenance از named Business Actions مجزا هستند.
- **Affected API Areas:** Resources; Commands; Lifecycle Actions.
- **Related TAD:** TAD-D026, TAD-D016, TAD-D018.
- **Related FSPEC:** FSPEC-SHARED-002, FSPEC-SALES-003, FSPEC-SALES-004, FSPEC-SALES-007.
- **Deferred Implications:** HTTP methods; operation paths.

#### API-D002 — Published External vs Internal Contracts

- **Status:** Approved (user-selected).
- **Context:** API خارجی نباید Module internals را وابستگی قراردادی کند.
- **Options Considered:** A — Hard Contract Boundary; B — Unified Contract Catalog.
- **Decision:** A — Hard Contract Boundary.
- **Rationale:** کنترل سازگاری Published APIs و استقلال Modules.
- **Consequences:** فقط explicitly published contracts عمومی و supported هستند.
- **Affected API Areas:** Public API; Internal Contracts; Integration.
- **Related TAD:** TAD-D002, TAD-D026, TAD-D028, TAD-D039.
- **Related FSPEC:** FSPEC-SHARED-004, FSPEC-XDOM-003.
- **Deferred Implications:** contract publication tooling.

#### API-D003 — Cross-domain Operation Placement

- **Status:** Approved (user-selected).
- **Context:** برخی use caseها چند Module را هماهنگ می‌کنند.
- **Options Considered:** C — Owner-aligned Default + Explicit Cross-domain Exception; A — Strict Owner-aligned; B — Dedicated Cross-domain Surface.
- **Decision:** C — Owner-aligned Default + Explicit Cross-domain Exception.
- **Rationale:** حفظ Business Ownership بدون global pseudo-owner.
- **Consequences:** owner-aligned default؛ exception فقط بدون owner طبیعی؛ coordination مالک business state نمی‌شود.
- **Affected API Areas:** Cross-domain Commands; Domain Boundaries.
- **Related TAD:** TAD-D006, TAD-D009, TAD-D016, TAD-D017.
- **Related FSPEC:** FSPEC-XDOM-001, FSPEC-XDOM-002, FSPEC-DEL-001.
- **Deferred Implications:** operation-by-operation exception list.

#### API-D004 — Command / Query Separation

- **Status:** Approved (user-selected).
- **Context:** Authoritative commands و potentially eventual reads یکسان نیستند.
- **Options Considered:** A — Semantic Separation; B — Physical Separation.
- **Decision:** A — Semantic Separation.
- **Rationale:** جلوگیری از تحمیل physical CQRS.
- **Consequences:** Query فاقد business side effect؛ command از current authoritative validation استفاده می‌کند.
- **Affected API Areas:** Commands; Queries; Projections.
- **Related TAD:** TAD-D010, TAD-D026, TAD-D029, TAD-D030.
- **Related FSPEC:** FSPEC-VIS-001, FSPEC-XDOM-001.
- **Deferred Implications:** physical read/write topology.


### Round 02 — Identity & Resource Representation

#### API-D005 — Canonical Resource Identity

- **Status:** Approved (user-selected).
- **Context:** Identity فنی و human-facing number جدا هستند.
- **Options Considered:** A — Stable Opaque API Identifier; B — Business Number identity; C — Dual canonical identity.
- **Decision:** A — Stable Opaque API Identifier.
- **Rationale:** پایداری URL/reference مستقل از numbering.
- **Consequences:** شناسه API opaque و stable؛ الزام به DB PK نیست.
- **Affected API Areas:** Resource IDs; References.
- **Related TAD:** TAD-D013, TAD-D025, TAD-D026.
- **Related FSPEC:** FSPEC-SHARED-003, FSPEC-HIST-003.
- **Deferred Implications:** ID format/generator.

#### API-D006 — Business Number Lookup

- **Status:** Approved (user-selected).
- **Context:** Business Number در Company+Type یکتا است.
- **Options Considered:** A — Domain-specific Lookup; B — Central Typed Lookup; C — Both.
- **Decision:** A — Domain-specific Lookup.
- **Rationale:** مالکیت Domain و سادگی MVP.
- **Consequences:** lookup در Resource Type؛ universal resolver الزامی نیست.
- **Affected API Areas:** Resource Search; Lookup.
- **Related TAD:** TAD-D025, TAD-D026, TAD-D032.
- **Related FSPEC:** FSPEC-SHARED-003, FSPEC-DOC-001.
- **Deferred Implications:** query syntax.

#### API-D007 — Cross-domain Reference Representation

- **Status:** Approved (user-selected).
- **Context:** Refs میان Business Objectهای مختلف باید type-safe باشند.
- **Options Considered:** A — Structured Typed References; B — Resource URIs; C — Bare Identifiers.
- **Decision:** A — Structured Typed References.
- **Rationale:** Traceability بدون وابستگی به URL.
- **Consequences:** Type و Stable Identifier صریح؛ human number در صورت نیاز.
- **Affected API Areas:** Cross-domain Responses; Provenance.
- **Related TAD:** TAD-D010, TAD-D013, TAD-D026.
- **Related FSPEC:** FSPEC-SHARED-004, FSPEC-HIST-003.
- **Deferred Implications:** reference field names.

#### API-D008 — Resource Representation Depth

- **Status:** Approved (user-selected).
- **Context:** Embedding گسترده coupling را بالا می‌برد.
- **Options Considered:** A — Reference-first + Bounded Inclusion; B — Full Embedded Graph; C — Generic Dynamic Expansion.
- **Decision:** A — Reference-first + Bounded Inclusion.
- **Rationale:** کنترل scope و ثبات Responses.
- **Consequences:** روابط پیش‌فرض Reference؛ inclusion محدود؛ snapshots تاریخی مستقل.
- **Affected API Areas:** Query Responses; Historical Views.
- **Related TAD:** TAD-D010, TAD-D011, TAD-D012, TAD-D029.
- **Related FSPEC:** FSPEC-SHARED-005, FSPEC-HIST-001, FSPEC-HIST-002.
- **Deferred Implications:** include syntax/depth limits.


### Round 03 — Business Action API Semantics

#### API-D009 — Business Action Addressing

- **Status:** Approved (user-selected).
- **Context:** Business Action باید Target روشن داشته باشد.
- **Options Considered:** A — Resource-scoped Named Actions; B — Domain-level Typed Commands.
- **Decision:** A — Resource-scoped Named Actions.
- **Rationale:** تطابق با مدل Hybrid.
- **Consequences:** Actionهای Targetدار روی Business Resource؛ exceptions مطابق D003.
- **Affected API Areas:** Action Surface; Routing.
- **Related TAD:** TAD-D009, TAD-D026.
- **Related FSPEC:** FSPEC-SALES-003, FSPEC-SALES-007, FSPEC-DEL-001.
- **Deferred Implications:** HTTP/URL naming.

#### API-D010 — Business Action Input Contract

- **Status:** Approved (user-selected).
- **Context:** Payload Action نباید duplicate Draft باشد.
- **Options Considered:** A — Action-specific Minimal Input; B — Full Material Context Assertion.
- **Decision:** A — Action-specific Minimal Input.
- **Rationale:** server-owned current fact validation.
- **Consequences:** فقط inputs خاص Action؛ نه replace کردن state؛ اطلاعات لازم واقعی همچنان دریافت می‌شود.
- **Affected API Areas:** Command Payloads.
- **Related TAD:** TAD-D016, TAD-D018, TAD-D026.
- **Related FSPEC:** FSPEC-SALES-007, FSPEC-XDOM-001.
- **Deferred Implications:** field schema.

#### API-D011 — Pre-action Readiness Contract

- **Status:** Approved (user-selected).
- **Context:** Client باید blockers را قبل از action بداند.
- **Options Considered:** A — Explicit Action Readiness Query; B — Embedded in Resource Query.
- **Decision:** A — Explicit Action Readiness Query.
- **Rationale:** Readiness مستقل، قابل استفاده UI/Integration.
- **Consequences:** readiness بدون side effect؛ نتیجه آن guarantee اجرای بعد نیست.
- **Affected API Areas:** Readiness Queries; Blockers.
- **Related TAD:** TAD-D010, TAD-D018, TAD-D029.
- **Related FSPEC:** FSPEC-VIS-003, FSPEC-XDOM-001.
- **Deferred Implications:** readiness schema.

#### API-D012 — Successful Action Result Contract

- **Status:** Approved (user-selected).
- **Context:** Outcome action باید authoritative باشد.
- **Options Considered:** A — Typed Authoritative Action Result; B — Updated Resource; C — Minimal Ack.
- **Decision:** A — Typed Authoritative Action Result.
- **Rationale:** جداشدن result از potentially stale projection.
- **Consequences:** outcome و references و effects فقط برای facts committed.
- **Affected API Areas:** Command Results.
- **Related TAD:** TAD-D016, TAD-D020, TAD-D026.
- **Related FSPEC:** FSPEC-SALES-007, FSPEC-DEL-001, FSPEC-XDOM-001.
- **Deferred Implications:** result schema.


### Round 04 — Concurrency & Idempotency

#### API-D013 — Stale-state Precondition

- **Status:** Approved (user-selected).
- **Context:** Stale material updates باید تشخیص داده شوند.
- **Options Considered:** A — Required Expected Version; B — Optional; C — Server-only.
- **Decision:** A — Required Expected Version.
- **Rationale:** کاهش lost update/stale decisions.
- **Consequences:** برای operations مشمول precondition روی موجودیت هدف موجود؛ mismatch conflict؛ revalidate هم لازم.
- **Affected API Areas:** Material Commands; Versioning.
- **Related TAD:** TAD-D016, TAD-D018, TAD-D020, TAD-D038.
- **Related FSPEC:** FSPEC-SALES-003, FSPEC-SALES-007, FSPEC-XDOM-001.
- **Deferred Implications:** version token/HTTP syntax.

#### API-D014 — Concurrency Precondition Scope

- **Status:** Approved (user-selected).
- **Context:** Material action ممکن است dependencyهای متعدد داشته باشد.
- **Options Considered:** A — Primary Target Version + Server Revalidation; B — All Dependencies; C — Semantic Preconditions.
- **Decision:** A — Primary Target Version + Server Revalidation.
- **Rationale:** عدم تحمیل dependency graph به Client.
- **Consequences:** Client target version؛ Server تمام cross-domain facts و policyها را current validate می‌کند.
- **Affected API Areas:** Cross-domain Commands.
- **Related TAD:** TAD-D009, TAD-D016, TAD-D017, TAD-D018.
- **Related FSPEC:** FSPEC-XDOM-001, FSPEC-XDOM-002.
- **Deferred Implications:** transaction/locking.

#### API-D015 — Idempotency Requirement

- **Status:** Approved (user-selected).
- **Context:** Retry می‌تواند fact تکراری بسازد.
- **Options Considered:** A — Required for Material Business Commands; B — Creation Only; C — Optional.
- **Decision:** A — Required for Material Business Commands.
- **Rationale:** کاهش duplication در retries.
- **Consequences:** Key برای Material Commands؛ Query مستثنا.
- **Affected API Areas:** Commands; Retries.
- **Related TAD:** TAD-D016, TAD-D020, TAD-D026.
- **Related FSPEC:** FSPEC-SALES-003, FSPEC-SALES-007, FSPEC-INV-003, FSPEC-DEL-001.
- **Deferred Implications:** key scope/retention.

#### API-D016 — Idempotency Replay Semantics

- **Status:** Approved (user-selected).
- **Context:** نتیجه network timeout ممکن است ناشناخته بماند.
- **Options Considered:** A — Original Outcome Replay; B — Duplicate Conflict; C — Current Resource.
- **Decision:** A — Original Outcome Replay.
- **Rationale:** recovery outcome همان اجرای اصلی.
- **Consequences:** same key+same request replays original outcome؛ same key+different request conflict؛ in-progress identifiable.
- **Customer Order creation binding:** Scope preconditions are checked against the authenticated Actor and Company. The checkpoint authentication gate returns `401 AuthenticationRequiredBeforeExecution` before invoking the command. An absent receipt remains uncertain until an authorized closure commits a key fence. See [BUG-004](../decisions/BUG-004-Authentication-Expiry-and-Recovery.md).
- **ADR-012 (Confirmed):** SAL-01 accepts optional `bundle: {groupId, code, name}` on each line. Lines in the same group have the same code and name. The canonical request includes this metadata and the final customized quantities. SAL-02 and creation-key recovery return captured line grouping. Legacy independent lines omit grouping or return null.
- **Affected API Areas:** Command Replay; Results.
- **Related TAD:** TAD-D016, TAD-D020, TAD-D038.
- **Related FSPEC:** FSPEC-XDOM-001, FSPEC-DEL-001.
- **Deferred Implications:** record retention/in-progress result.


### Round 05 — Query & Read Architecture

#### API-D017 — Query Authority & Freshness

- **Status:** Approved (user-selected).
- **Context:** Read Model لزوماً authoritative/current نیست.
- **Options Considered:** A — Explicit Response Semantics; B — Contract-only Classification.
- **Decision:** A — Explicit Response Semantics.
- **Rationale:** قابلیت تشخیص stale/derived.
- **Consequences:** response semantics و freshness اطلاعات لازم را نشان می‌دهد؛ action بر projection commit نمی‌شود.
- **Affected API Areas:** Queries; Dashboards.
- **Related TAD:** TAD-D010, TAD-D029, TAD-D030.
- **Related FSPEC:** FSPEC-VIS-001, FSPEC-VIS-004, FSPEC-VIS-005.
- **Deferred Implications:** metadata freshness schema.

#### API-D018 — Collection Pagination

- **Status:** Approved (user-selected).
- **Context:** Collectionهای عملیاتی تغییرپذیرند.
- **Options Considered:** A — Cursor-based Pagination; B — Offset/Page; C — Both.
- **Decision:** A — Cursor-based Pagination.
- **Rationale:** pagination قابل استفاده با ترتیب deterministic.
- **Consequences:** cursor + stable ordering؛ snapshot guarantee implicitly داده نمی‌شود.
- **Affected API Areas:** Collection Queries.
- **Related TAD:** TAD-D010, TAD-D026, TAD-D029.
- **Related FSPEC:** FSPEC-SALES-010, FSPEC-FUL-004, FSPEC-VIS-002.
- **Deferred Implications:** cursor syntax/page limits.

#### API-D019 — Filtering & Sorting

- **Status:** Approved (user-selected).
- **Context:** پرس‌وجو باید Domain-aware بماند.
- **Options Considered:** A — Domain-specific Allowlisted Filters; B — Generic Query Language; C — Presets Only.
- **Decision:** A — Domain-specific Allowlisted Filters.
- **Rationale:** کاهش generic complexity.
- **Consequences:** filters/sorts explicitly allowlisted؛ invalid unsupported filters rejected.
- **Affected API Areas:** Collections; Lookup.
- **Related TAD:** TAD-D010, TAD-D026.
- **Related FSPEC:** FSPEC-SHARED-003, FSPEC-SALES-010, FSPEC-VIS-004.
- **Deferred Implications:** filter operators/syntax.

#### API-D020 — Lifecycle & Derived Status

- **Status:** Approved (user-selected).
- **Context:** Workflow، Lifecycle، Derived status یک چیز نیستند.
- **Options Considered:** A — Separate Typed Fields; B — Typed Status Collection.
- **Decision:** A — Separate Typed Fields.
- **Rationale:** جلوگیری از semantic blending.
- **Consequences:** fields مجزا؛ derived status هرگز manually writable state نیست.
- **Affected API Areas:** Resource Views.
- **Related TAD:** TAD-D010, TAD-D021, TAD-D029.
- **Related FSPEC:** FSPEC-SALES-015, FSPEC-WF-001, FSPEC-VIS-001, FSPEC-VIS-005.
- **Deferred Implications:** field vocabulary.


### Round 06 — Error & Result Model

#### API-D021 — Standard Error Contract

- **Status:** Approved (user-selected).
- **Context:** Client به خطای قابل پردازش نیاز دارد.
- **Options Considered:** A — Unified Typed Error Envelope; B — Domain-specific Error Schemas.
- **Decision:** A — Unified Typed Error Envelope.
- **Rationale:** consistency cross-domain.
- **Consequences:** type/category/code/message/details مشترک با business meaning مستقل.
- **Affected API Areas:** Errors; SDKs.
- **Related TAD:** TAD-D026, TAD-D038, TAD-D039.
- **Related FSPEC:** FSPEC-VIS-003, FSPEC-XDOM-001.
- **Deferred Implications:** status mapping/error code catalog.

#### API-D022 — Business Blockers

- **Status:** Approved (user-selected).
- **Context:** تمام blockers قابل تشخیص نیازمند نمایش هستند.
- **Options Considered:** A — Structured Typed Blocker List; B — Hierarchical Groups.
- **Decision:** A — Structured Typed Blocker List.
- **Rationale:** درک دقیق و ماشینی علل رد.
- **Consequences:** stable reason + description + scoped context؛ تا حد قابل ارزیابی همه blockers material.
- **Affected API Areas:** Readiness; Business Rejection.
- **Related TAD:** TAD-D018, TAD-D026, TAD-D038.
- **Related FSPEC:** FSPEC-VIS-003, FSPEC-XDOM-001.
- **Deferred Implications:** reason catalog.

#### API-D023 — Input Validation Detail

- **Status:** Approved (user-selected).
- **Context:** ورودی ممکن است چند مشکل مستقل داشته باشد.
- **Options Considered:** A — Multi-issue Validation Result; B — Fail-fast.
- **Decision:** A — Multi-issue Validation Result.
- **Rationale:** کاهش request retries client.
- **Consequences:** همه issues قابل تشخیص همان مرحله شامل path/reason؛ no execution on invalid.
- **Affected API Areas:** Request Validation.
- **Related TAD:** TAD-D026, TAD-D038.
- **Related FSPEC:** FSPEC-SALES-007, FSPEC-XDOM-001.
- **Deferred Implications:** field path format.

#### API-D024 — Retry & Uncertain Outcome

**SAL-04 checkpoint binding (BUG-003).** `POST /candidate/checkpoint/customer-orders/{id}/accept`, `/recover-acceptance`, and `/close-acceptance-key` use the original `{expectedVersion,idempotencyKey}` request under current acceptance authorization and trusted Company/Actor scope. Exact retry may perform acceptance. Lookup only retrieves evidence. Explicit closure is transactionally fenced with acceptance execution and replays committed results first. A committed closure returns `409 NotApplied`; `409 InProgress` and `IdempotencyConflict` are non-terminal, `503 UnknownOutcome` denotes inconclusive evidence, and `503 RecoveryUnavailable` denotes technical recovery failure. See [BUG-003](../decisions/BUG-003-Command-Recovery-and-Scoped-Blocking.md).

**FUL-01 checkpoint binding (BUG-002-B).** Both `POST /candidate/checkpoint/sales-orders/{id}/recover-fulfillment-key` and `POST /candidate/checkpoint/sales-orders/{id}/close-unused-fulfillment-key` take `{"idempotencyKey":"..."}`. The latter requires explicit confirmation, an owned Sales Order and planning authorization. Neither endpoint can create a Fulfillment.

| HTTP | Result |
|---|---|
| 200 | `{plan, originalRequest, replayed:true}` for original success, or `{code:"NotApplied"}` for a committed closure |
| 409 | `InProgress` during active execution or reconciliation, or `CorrelationConflict` for an incompatible identity |
| 503 | `UnknownOutcome` when evidence is unavailable or inconclusive, or `RecoveryUnavailable` for a technical dependency failure |

Authorization and input failures retain their separate HTTP categories. Submission with a closed key returns `409 NotApplied`. A same-key retry uses the original payload and requires explicit user confirmation. A closed key requires a new review and a new command identity. All checkpoint command responses include `X-Correlation-ID` when the request reaches the authenticated command wrapper. [Decision](../decisions/BUG-002-B-Fulfillment-Command-Recovery.md)

**FUL-06 checkpoint binding.** `GET /candidate/checkpoint/destination-fulfillments?q=…&cursor=…&limit=…` returns company-scoped planned Fulfillment references and numbers, with maximum page size 25. `GET /candidate/checkpoint/fulfillments/{id}/destination-workspace` returns the current snapshot, Fulfillment version, allocations, stage and action grants. The existing `destination-correlated` and `recover-destination-key` endpoints retain the immutable outcome and include the immutable Fulfillment business number. Recovery returns `409 InProgress` on a busy key, `503 RecoveryUnavailable` on a technical dependency failure, or `503 UnknownOutcome` when the original result cannot be established. [Workspace and recovery decision](../decisions/FUL-06-Destination-Workspace.md)

**INV-04/05 checkpoint binding.** The `departure-fulfillments` and `fulfillments/{id}/departure-workspace` queries return scoped business references and current execution facts. The `departure-readiness` preview shares these owner facts and always revalidates during the material command. Occurrence includes an explicit UTC offset. Key lookup and closure replay a committed receipt first. An unused key can produce a terminal `NotApplied` only after a durable Inventory-owned closure. A late submission with that key is rejected. [Workspace endpoints, status codes and rollout](../decisions/INV-04-Physical-Departure-Workspace.md)

- **Status:** Approved (user-selected).
- **Context:** pre/post commit و network uncertainty متفاوتند.
- **Options Considered:** A — Explicit Recovery Semantics; B — Documentation-only Recovery.
- **Decision:** A — Explicit Recovery Semantics.
- **Rationale:** reliable consumer behavior.
- **Consequences:** retryability/known-unknown indication when response exists؛ timeout via idempotency key.
- **Affected API Areas:** Errors; Recovery.
- **Related TAD:** TAD-D019, TAD-D020, TAD-D038.
- **Related FSPEC:** FSPEC-XDOM-001, FSPEC-DEL-001.
- **Deferred Implications:** recovery hints and policies.


### Round 07 — Workflow / Configuration / Documents

#### API-D025 — Approval API Ownership

- **Status:** Approved (user-selected).
- **Context:** Approval domain مستقل Business Action است.
- **Options Considered:** A — Dedicated Approval API; B — Business Resource-scoped Approval.
- **Decision:** A — Dedicated Approval API.
- **Rationale:** عدم duplication در Domain APIs.
- **Consequences:** approval decisions در Workflow API، typed references؛ action اجرا نمی‌شود.
- **Affected API Areas:** Workflow Commands/Queries.
- **Related TAD:** TAD-D021, TAD-D022, TAD-D026.
- **Related FSPEC:** FSPEC-WF-001, FSPEC-WF-002.
- **Deferred Implications:** URLs/permissions.

#### API-D026 — Approval Applicability & History

- **Status:** Approved (user-selected).
- **Context:** current applicability از historical decision جداست.
- **Options Considered:** A — Current Applicability + Immutable History; B — Immutable History + Readiness.
- **Decision:** A — Current Applicability + Immutable History.
- **Rationale:** staleness/revocation قابل مشاهده.
- **Consequences:** current applicability evaluated؛ historical records never overwritten؛ business readiness revalidates.
- **Affected API Areas:** Approval Queries; History.
- **Related TAD:** TAD-D011, TAD-D014, TAD-D021, TAD-D022.
- **Related FSPEC:** FSPEC-WF-001, FSPEC-WF-002, FSPEC-WF-003.
- **Deferred Implications:** context matcher/schema.

#### API-D027 — Configuration API Shape

- **Status:** Approved (user-selected).
- **Context:** فقط CP-01/CP-02 پیکربندی‌پذیرند.
- **Options Considered:** A — Explicit Typed Policy APIs; B — Closed Typed Registry.
- **Decision:** A — Explicit Typed Policy APIs.
- **Rationale:** حفظ semantic policyها.
- **Consequences:** two explicit APIs؛ value constraints/history؛ no generic policy scripting.
- **Affected API Areas:** Configuration Commands.
- **Related TAD:** TAD-D023, TAD-D032, TAD-D026.
- **Related FSPEC:** FSPEC-CFG-001, FSPEC-CFG-002, FSPEC-CFG-003.
- **Deferred Implications:** schemas/auth.

#### API-D028 — Delivery Document Read Surface

- **Status:** Approved (user-selected).
- **Context:** Delivery Doc همراه Successful Delivery ایجاد می‌شود.
- **Options Considered:** A — Delivery-linked Read-only Document Resource; B — Shared Document Catalog.
- **Decision:** A — Delivery-linked Read-only Document Resource.
- **Rationale:** حفظ domain ownership.
- **Consequences:** read-only doc discoverable from Delivery؛ independent create/void lifecycle absent.
- **Affected API Areas:** Delivery; Documents.
- **Related TAD:** TAD-D013, TAD-D024, TAD-D025, TAD-D026.
- **Related FSPEC:** FSPEC-DOC-001, FSPEC-DOC-002, FSPEC-DOC-003.
- **Deferred Implications:** rendering/download.


### Round 08 — Integration Events & Contract Evolution

#### API-D029 — Published Integration Event Model

- **Status:** Approved (user-selected).
- **Context:** Domain Events internal هستند.
- **Options Considered:** A — Explicit Business Fact Event Catalog; B — Generic Resource Change Events.
- **Decision:** A — Explicit Business Fact Event Catalog.
- **Rationale:** external semantic stability.
- **Consequences:** only explicitly published business facts; after successful commit.
- **Affected API Areas:** Integration Events.
- **Related TAD:** TAD-D019, TAD-D027, TAD-D028, TAD-D030.
- **Related FSPEC:** FSPEC-SALES-007, FSPEC-INV-003, FSPEC-DEL-001, FSPEC-XDOM-003.
- **Deferred Implications:** event catalog/types.

#### API-D030 — Integration Event Payload

- **Status:** Approved (user-selected).
- **Context:** event payload نباید internal state serialize کند.
- **Options Considered:** A — Minimal Stable Fact + Typed References; B — Expanded Material Snapshot.
- **Decision:** A — Minimal Stable Fact + Typed References.
- **Rationale:** stable low-coupling published contract.
- **Consequences:** event identity + company context + minimal fact + typed refs; query for more data.
- **Affected API Areas:** Event Schemas.
- **Related TAD:** TAD-D013, TAD-D027, TAD-D028, TAD-D039.
- **Related FSPEC:** FSPEC-SHARED-003, FSPEC-HIST-003, FSPEC-XDOM-003.
- **Deferred Implications:** event field schema.

#### API-D031 — Event Delivery & Ordering

- **Status:** Approved (user-selected).
- **Context:** post-commit event delivery قابل retry است.
- **Options Considered:** A — At-least-once, No Ordering Guarantee; B — At-least-once + Per-resource Ordering.
- **Decision:** A — At-least-once, No Ordering Guarantee.
- **Rationale:** کمینه ضمانت صریح بدون exactly-once/order.
- **Consequences:** duplication/out-of-order possible؛ consumer deduplicates and reconciles.
- **Affected API Areas:** Event Consumption.
- **Related TAD:** TAD-D019, TAD-D020, TAD-D027, TAD-D030.
- **Related FSPEC:** FSPEC-XDOM-001, FSPEC-HIST-002.
- **Deferred Implications:** transport/retention/ack.

#### API-D032 — Contract Versioning & Deprecation

- **Status:** Approved (user-selected).
- **Context:** Published Contracts نیازمند controlled evolution هستند.
- **Options Considered:** A — Compatibility-first Evolution; B — Version Every Published Change.
- **Decision:** A — Compatibility-first Evolution.
- **Rationale:** عدم شکستن بی‌دلیل consumerها.
- **Consequences:** compatible additions allowed؛ breaking change new version + deprecation/migration.
- **Affected API Areas:** Public API; Event Contracts.
- **Related TAD:** TAD-D026, TAD-D028, TAD-D039.
- **Related FSPEC:** FSPEC-SHARED-004, FSPEC-XDOM-003.
- **Deferred Implications:** version notation/deprecation periods.


### Round 09 — Security / Extension / Operational Concerns

#### API-D033 — Authorization Discovery Surface

- **Status:** Approved (user-selected).
- **Context:** Auth boundary مستقل است و RBAC تفصیلی deferred.
- **Options Considered:** A — Per-operation Authorization Only; B — Read-only Capability Query.
- **Decision:** A — Per-operation Authorization Only.
- **Rationale:** MVP without permission introspection engine.
- **Consequences:** enforce per operation؛ no public permission listing; separate Approval/Readiness.
- **Affected API Areas:** Security; Commands; Queries.
- **Related TAD:** TAD-D026, TAD-D031, TAD-D032.
- **Related FSPEC:** FSPEC-SHARED-001, FSPEC-VIS-002, FSPEC-WF-002.
- **Deferred Implications:** auth technology/RBAC.

#### API-D034 — Extension Contract Exposure

- **Status:** Approved (user-selected).
- **Context:** Extension مستقل از Module internals است.
- **Options Considered:** A — Explicit Extension Contract Allowlist; B — Shared Published Surface.
- **Decision:** A — Explicit Extension Contract Allowlist.
- **Rationale:** contract/permissions control.
- **Consequences:** explicit allowed published API/events only؛ no internal module/persistence access.
- **Affected API Areas:** Extension APIs.
- **Related TAD:** TAD-D002, TAD-D026, TAD-D028, TAD-D031.
- **Related FSPEC:** FSPEC-SHARED-001, FSPEC-XDOM-003.
- **Deferred Implications:** SDK/runtime packaging.

#### API-D035 — Operational Correlation Contract

- **Status:** Approved (user-selected).
- **Context:** خروجی‌ها و Eventها برای incident tracing نیازمند correlation هستند.
- **Options Considered:** A — Standard Correlation Reference; B — Request-level Only.
- **Decision:** A — Standard Correlation Reference.
- **Rationale:** support/debug without internal trace leakage.
- **Consequences:** correlation reference across related request/action/event where possible؛ ≠ business fact identity.
- **Affected API Areas:** Requests; Events; Observability.
- **Related TAD:** TAD-D019, TAD-D020, TAD-D033.
- **Related FSPEC:** FSPEC-HIST-002, FSPEC-XDOM-001.
- **Deferred Implications:** headers/trace mechanism.

#### API-D036 — Published Contract Conformance

- **Status:** Approved (user-selected).
- **Context:** published contract changes باید testable باشد.
- **Options Considered:** A — Executable Contract & Compatibility Tests; B — Provider Tests + Review.
- **Decision:** A — Executable Contract & Compatibility Tests.
- **Rationale:** جلوگیری از regressions و breaking changes.
- **Consequences:** executable API/event contract/compatibility and negative paths as release gates.
- **Affected API Areas:** API Testing; Release Governance.
- **Related TAD:** TAD-D036, TAD-D037, TAD-D038, TAD-D039.
- **Related FSPEC:** FSPEC-SHARED-001, FSPEC-XDOM-001.
- **Deferred Implications:** tooling/CI implementation.

## 16. Functional Specifications → API traceability

**Interpretation:** A row maps to a Public API semantic capability or internal enforced guard reachable through published operations. One FSPEC does not imply one endpoint. `Dxxx` in the last column means `API-Dxxx`. Endpoint-level mapping comes only in final API Specifications.

| FSPEC | Required API capability / enforceable behavior | API decisions |
|---|---|---|
| `FSPEC-SHARED-001` | Company-scoped request guard and reference validation | API-D002, API-D033 |
| `FSPEC-SHARED-002` | Foundation Product/Warehouse maintenance and views | API-D001, API-D005, API-D019 |
| `FSPEC-SHARED-003` | Business Number issuance during create; domain lookup | API-D005, API-D006, API-D007 |
| `FSPEC-SHARED-004` | Object provenance/history links and protected historical facts | API-D007, API-D008, API-D028 |
| `FSPEC-SHARED-005` | Historical context query with snapshot/current distinction | API-D008, API-D017 |
| `FSPEC-PARTY-001` | Customer Relationship create/query | API-D001, API-D005, API-D007 |
| `FSPEC-PARTY-002` | Customer Relationship inactivate/reactivate business actions | API-D009, API-D010, API-D012, API-D013 |
| `FSPEC-PARTY-003` | Customer Relationship commercial eligibility query; action guard | API-D011, API-D017 |
| `FSPEC-PARTY-004` | Customer Relationship business history query | API-D008, API-D017 |
| `FSPEC-SALES-001` | Customer Order create/query | API-D001, API-D005, API-D006 |
| `FSPEC-SALES-002` | Open Customer Order edit/maintain; lifecycle guard | API-D001, API-D013, API-D021 |
| `FSPEC-SALES-003` | Customer Order Accept business action | API-D009, API-D010, API-D011, API-D012, API-D013, API-D015 |
| `FSPEC-SALES-004` | Customer Order Reject business action | API-D009, API-D010, API-D012, API-D015 |
| `FSPEC-SALES-005` | Direct Sales Order Draft create/maintain | API-D001, API-D005, API-D013 |
| `FSPEC-SALES-006` | Derived Sales Order Draft creation with lineage | API-D007, API-D009, API-D010, API-D015 |
| `FSPEC-SALES-007` | Sales Order Commit explicit action | API-D009, API-D010, API-D011, API-D012, API-D013, API-D015 |
| `FSPEC-SALES-008` | Committed snapshot context and post-commit immutable protection | API-D008, API-D012, API-D017 |
| `FSPEC-SALES-009` | Customer Order–Sales Order typed provenance query | API-D007, API-D008 |
| `FSPEC-SALES-010` | Accepted Order commitment progress/derived visibility | API-D017, API-D018, API-D020 |
| `FSPEC-FUL-001` | Fulfillment create/plan from executable Sales Commitment | API-D003, API-D007, API-D009, API-D013, API-D015 |
| `FSPEC-FUL-002` | Planned Fulfillment maintenance/cancel commands | API-D009, API-D010, API-D013, API-D015 |
| `FSPEC-FUL-003` | Line allocation quantities and consistency in commands | API-D010, API-D014, API-D022 |
| `FSPEC-FUL-004` | Fulfillment capacity/progress queries | API-D017, API-D018, API-D020 |
| `FSPEC-FUL-005` | Fulfillment Warehouse assignment and cross-company guard | API-D007, API-D010, API-D013, API-D033 |
| `FSPEC-FUL-006` | Fulfillment destination create/maintain and historical snapshot | API-D007, API-D008, API-D013 |
| `FSPEC-INV-001` | Stock Reservation create/consume/release commands | API-D009, API-D010, API-D013, API-D015 |
| `FSPEC-INV-002` | Reservation and stock situation/policy query | API-D017, API-D019, API-D027 |
| `FSPEC-INV-003` | Physical Stock Departure business action | API-D009, API-D010, API-D011, API-D013, API-D014, API-D015 |
| `FSPEC-INV-004` | Departure progress and historical facts query | API-D008, API-D017, API-D020 |
| `FSPEC-SHIP-001` | Optional actual Shipment recording | API-D009, API-D010, API-D015 |
| `FSPEC-SHIP-002` | Delivery readiness without Shipment prerequisite | API-D011, API-D022, API-D028 |
| `FSPEC-DEL-001` | Successful Delivery material action; linked document result | API-D009, API-D010, API-D012, API-D013, API-D015, API-D028 |
| `FSPEC-DEL-002` | Successful Delivery outcome/fulfilled quantities query | API-D007, API-D017, API-D020 |
| `FSPEC-SALES-011` | Remaining commitments and Good line fulfillment derived query | API-D017, API-D020 |
| `FSPEC-SALES-012` | Explicit Remaining Commitment termination action | API-D009, API-D010, API-D012, API-D013, API-D015 |
| `FSPEC-SALES-013` | Committed Sales Order cancellation action | API-D009, API-D011, API-D012, API-D013, API-D015 |
| `FSPEC-SALES-014` | Resolved Sales Order close action | API-D009, API-D011, API-D012, API-D013, API-D015 |
| `FSPEC-SALES-015` | Sales Order progress and finalization readiness queries | API-D011, API-D017, API-D020 |
| `FSPEC-DOC-001` | Business Number/type-safe document lookup and references | API-D006, API-D007, API-D028 |
| `FSPEC-DOC-002` | Read-only Delivery Document query; created atomically by Delivery | API-D012, API-D028 |
| `FSPEC-DOC-003` | Document read-only historical integrity; no generic doc lifecycle | API-D008, API-D020, API-D028 |
| `FSPEC-WF-001` | Workflow prerequisites as action-time guard/readiness | API-D011, API-D020, API-D025, API-D026 |
| `FSPEC-WF-002` | Approval Decisions command, applicability/history queries | API-D009, API-D015, API-D025, API-D026 |
| `FSPEC-WF-003` | Historical approval/business fact separation guard | API-D008, API-D020, API-D026 |
| `FSPEC-HIST-001` | Historical transaction snapshot views | API-D008, API-D017 |
| `FSPEC-HIST-002` | Material business fact attribution and time query | API-D008, API-D017, API-D035 |
| `FSPEC-HIST-003` | Identifier continuity and typed historical provenance | API-D005, API-D006, API-D007 |
| `FSPEC-VIS-001` | Derived operational attention query | API-D017, API-D020 |
| `FSPEC-VIS-002` | Role-relevant operational read queries | API-D017, API-D019, API-D033 |
| `FSPEC-VIS-003` | Action-readiness blockers and structured error reasons | API-D011, API-D021, API-D022 |
| `FSPEC-VIS-004` | Management aggregate/drill-through query | API-D017, API-D018, API-D019 |
| `FSPEC-VIS-005` | Management bottleneck/derived stage query | API-D017, API-D020 |
| `FSPEC-XDOM-001` | Cross-domain action-time validation guard; readiness query | API-D003, API-D011, API-D014, API-D021, API-D022 |
| `FSPEC-XDOM-002` | Cross-domain line-level quantity invariant guard | API-D003, API-D010, API-D014 |
| `FSPEC-XDOM-003` | Semantic separation in commands, results, read models | API-D003, API-D012, API-D020, API-D029 |
| `FSPEC-CFG-001` | CP-01 typed policy command/query/history | API-D027, API-D013, API-D017 |
| `FSPEC-CFG-002` | CP-02 typed policy command/query/history | API-D027, API-D013, API-D017 |
| `FSPEC-CFG-003` | Policy invariant validation and historical change guard | API-D027, API-D021, API-D022 |

**FSPEC semantic path coverage: 58/58, 0 unmapped.** This is an analytical traceability assertion, not a record of executed integration or endpoint tests.

## 17. Technical Architecture → API traceability

| Technical Architecture decision | Related API decision(s) | Preservation / relevance |
|---|---|---|
| `TAD-D001` | API-D001, API-D002 | Modular Monolith is implementation boundary, not exposed architecture |
| `TAD-D002` | API-D002, API-D034 | Module ownership never bypassed by external API |
| `TAD-D003` | API-D010, API-D012, API-D014 | Strong consistency on material actions |
| `TAD-D004` | API-D004, API-D029, API-D031 | Sync commands / durable post-commit events |
| `TAD-D005` | API-D007 | Only minimal shared references/identity |
| `TAD-D006` | API-D003, API-D009, API-D025, API-D027 | Domain ownership of published capabilities |
| `TAD-D007` | API-D002, API-D025, API-D027 | Foundation capabilities stay separate |
| `TAD-D008` | API-D003, API-D034 | No public API path permits cyclic/module-direct dependency |
| `TAD-D009` | API-D003, API-D014 | Application orchestration via Module contracts |
| `TAD-D010` | API-D004, API-D017, API-D018, API-D019 | Query contracts with non-authoritative projections |
| `TAD-D011` | API-D008, API-D026, API-D028 | Separate historical facts from current operational state |
| `TAD-D012` | API-D008, API-D017 | Purpose-specific material context snapshots |
| `TAD-D013` | API-D005, API-D007 | Stable typed reference IDs |
| `TAD-D014` | API-D026, API-D035 | Business history separate from diagnostics/audit |
| `TAD-D015` | API-D002, API-D034 | Module-owned persistence not exposed |
| `TAD-D016` | API-D010, API-D012, API-D013 | Atomic material action |
| `TAD-D017` | API-D003, API-D014 | Owners enforce their own invariants |
| `TAD-D018` | API-D011, API-D014, API-D022 | Action-time current revalidation |
| `TAD-D019` | API-D029, API-D031, API-D035 | Durable after-commit publication |
| `TAD-D020` | API-D016, API-D024, API-D031 | Pre/post-commit failure and retry semantics |
| `TAD-D021` | API-D020, API-D025, API-D026 | Approval and workflow distinct from lifecycle |
| `TAD-D022` | API-D025, API-D026 | Approval context and immutable decision |
| `TAD-D023` | API-D027 | Only CP-01/CP-02; no generic config |
| `TAD-D024` | API-D028 | Document semantics held with Fulfillment/Delivery |
| `TAD-D025` | API-D005, API-D006, API-D007, API-D028 | Business number separate from identifier |
| `TAD-D026` | API-D001, API-D002, API-D009 | API invokes application use cases |
| `TAD-D027` | API-D029, API-D030 | Domain Event != Published Integration Event |
| `TAD-D028` | API-D002, API-D034 | Allowed published contracts only for extension |
| `TAD-D029` | API-D004, API-D017, API-D020 | Read projections not Business Authority |
| `TAD-D030` | API-D004, API-D029, API-D031 | Sync commands and query; async fact propagation |
| `TAD-D031` | API-D021, API-D025, API-D033 | Security and business/approval validation separate |
| `TAD-D032` | API-D006, API-D030, API-D033 | System-enforced Company Scope |
| `TAD-D033` | API-D026, API-D035 | History ≠ operational observability ≠ security audit |
| `TAD-D034` | API-D005, API-D007, API-D017 | Semantic data should be locale-independent; encoding deferred |
| `TAD-D035` | API-D002, API-D032 | No deployment model imposed by Public API |
| `TAD-D036` | API-D036 | Layered architecture and contract testing |
| `TAD-D037` | API-D034, API-D036 | Architectural boundaries enforceable |
| `TAD-D038` | API-D021, API-D022, API-D023, API-D024 | Explicit error categories and recovery |
| `TAD-D039` | API-D032, API-D036 | Controlled contract evolution and tests |
| `TAD-D040` | API-D001, API-D032, API-D036 | Technical detail not silently selected |

**TAD architectural linkage coverage: 40/40.** Some TAD are inherited constraints rather than independent Public API features.

## 18. Final document acceptance and publication gates

| Requirement / gate | State of this authored specification |
|---|---|
| Approved upstream API Decision Baseline (`API-D001`…`API-D036`) reflected | **PASS** — normative decision appendix and contractual consequences included |
| 58 Functional Specifications have logical API capability or authoritative guard mapping | **PASS** — §16 and operation catalogue; no separate endpoint forced for every invariant |
| 40 Architecture Decisions traced to API implications | **PASS** — §17 |
| Company Scope, source business rules and historical protection preserved | **PASS by document-level review**; stakeholder sign-off recorded |
| Transport-neutral semantics, typed results/errors/idempotency/concurrency/visibility/events specified | **PASS at semantic contract level** |
| Concrete public endpoints + transport-specific JSON/HTTP/OpenAPI published | **NOT IN THIS VERSION** — explicitly deferred detailed binding; no implementation choices invented |
| Executable provider/consumer contract tests | **NOT RUN** — required for implementing and publishing actual contracts |
| Approval of this *API Specifications v0.1* document | **APPROVED — explicit user sign-off, 2026-10-09** |

**Disposition:** `Hamgam ERP — API Specifications v0.1` is **APPROVED as the authoritative semantic API specification** derived from the approved API Decision Baseline, per explicit user sign-off on 2026-10-09. Approval does not certify an implementation or deployed API. Physical transports, endpoint binding, detailed wire request/response shapes, executable contract verification, and deployment/tooling remain compatible follow-on detailed design and implementation work.

