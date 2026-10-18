# G02 Technology Decision Review

**Review date:** 2026-10-18
**Purpose:** Record the approved bounded technology package, its ADR coverage, retained open boundaries and readiness conditions. This review records selections; it does not claim implementation, testing, licensing verification or production readiness.

## 1. Approval and authority

The Hamgam ERP Project Owner explicitly approved the G02-R2 Technology Stack package on 2026-10-18, including its stated risks, validation conditions and unresolved decisions. The nine ADRs below transcribe only the approved bounded decisions. Approval provenance is the project conversation as stated by the Owner; no cryptographic signature, external issue approval or technical validation is claimed.

Apply AGENTS.md, the Constitution and GOV-001: the controlled baseline source precedence remains intact; technology decisions do not change business semantics, module ownership, deferred scope, or the distinction between approval of a decision and implementation evidence. The nine G02 decisions supplement the approved, technology-neutral Technical Architecture only within their stated bounds.

## 2. TDP-to-ADR coverage

| Technology proposal | Recorded decision | Status | Approved boundary / retained open items |
|---|---|---|---|
| TDP-001 | ADR-001 Backend Runtime | ACCEPTED | ASP.NET Core 10 / .NET 10 LTS / C# 14. SDK servicing patch, supported host/CI, Rider compatibility remain verification items. |
| TDP-002 | ADR-002 Database Platform | ACCEPTED WITH VALIDATION CONDITIONS | SQL Server 2025 engineering compatibility target. Production edition/licensing/hosting and local Enterprise compatibility remain open. |
| TDP-003 | ADR-003 Persistence Technology | ACCEPTED WITH VALIDATION CONDITIONS | EF Core 10 and Microsoft's SQL Server provider default. Module ownership/migrations preserved; cross-module atomic mechanism waits for design spike. |
| TDP-004 | ADR-004 API Framework | ACCEPTED WITH VALIDATION CONDITIONS | ASP.NET Core Controllers and OpenAPI delivery accepted. No routes, verbs, wire schemas, error mappings, tokens or replay bindings selected. |
| TDP-005 | ADR-005 Modular Solution Structure | ACCEPTED | Single deployable Domain-aligned Modular Monolith; specified module ownership and minimal Foundation/application orchestration. |
| TDP-006 | ADR-006 Testing Strategy | ACCEPTED | xUnit plus layered tests, including real SQL Server integration. Auxiliary libraries and CI provider remain open. |
| TDP-007 | ADR-007 Frontend Framework | ACCEPTED WITH VALIDATION CONDITIONS | React + TypeScript, subject to Persian RTL/accessibility prototype; UI library/design/tooling remain open. |
| TDP-008 | ADR-008 Build and Dependency Policy | ACCEPTED WITH VALIDATION CONDITIONS | Controlled versions/reproducible builds/reviewed migrations/no production startup migration. Exact SDK, CI, migration orchestration and deployment remain open. |
| TDP-009 | ADR-009 Security Boundary | ACCEPTED WITH VALIDATION CONDITIONS | Explicit identity, server-resolved Company and authorization boundary before protected endpoints. Provider, permission catalog, detailed RBAC and production configuration remain open. |

This is a one-to-one mapping of TDP-001…TDP-009 to ADR-001…ADR-009. It does not imply that every TDP recommendation was accepted: the exact boundaries above control.

## 3. Consistency review

| Constraint | Review result |
|---|---|
| Domain-aligned Modular Monolith | Consistent. One deployable application; Party, Product, Sales, Fulfillment (including Shipment/Delivery) and Inventory retain exclusive logical state ownership. Foundation stays minimal; application coordination invokes owner contracts and owns no separate business state. Constitution II; Technical Architecture §§8–18; GOV-001. |
| Strong consistency and history | Consistent as a constraint on any implementation: EF/SQL choices do not weaken atomic material results, immutable historical facts, attribution or purpose-specific snapshots. No full Event Sourcing is selected. Cross-module transaction mechanism remains open pending ADR-003's spike. Constitution IV–V; Architecture §§16–18. |
| Action-time validation | Preserved: owning modules revalidate current authoritative state, quantities, configuration, Company context and other applicable preconditions before commit. Readiness/projections cannot authorize an action. Constitution IV; Architecture §§16, 18; API §5.2. |
| Company/security | Preserved: one Company per ERP instance; server-established context; reject cross-Company references. Authentication, authorization, workflow approval and business eligibility remain distinct. ADR-009 approves a boundary, not detailed roles/provider. Constitution VI; Architecture §§25–26; API §§2, 5, 12. |
| API semantic vs physical contract | Preserved: API v0.1 remains logical/transport agnostic. Controllers/OpenAPI are the accepted delivery approach only; routes, methods, schemas, errors, version/idempotency binding are not approved. API §§1, 4–6, 14–18; UI G-01/G-02. |
| Persian RTL and locale-independent core | Preserved: React is conditional on a prototype for RTL/accessibility; domain quantities, money, identifiers, address and time meaning remain locale independent. UI components, locale binding and accessibility criteria remain open. Constitution VIII; UI §§3, 8–9, 18, 24–26. |
| GOV-001 / deferred scope | Consistent: G02 approval promotes only the specifically named engineering choices. It does not approve deferred features, Proposed/Deferred baseline content, service fulfillment, mixed Good/Service completion, detailed RBAC, routes, hosting or other excluded details. GOV-001 §§1–2; Constitution I, VI. |

No baseline or governance text was changed. Technology approval does not create evidence that software exists or that any tests passed.

## 4. Environment risks and validation state

| Risk/condition | Observed state from Development Environment Assessment v0.1 | Required follow-up |
|---|---|---|
| Windows support | Windows 10 Enterprise 22H2, build 19045; normal support ended 2025-10-14. ESU/LTSC status not verified. | Verify coverage or move build/development duties to a currently supported host before credentials or production data. |
| .NET servicing | .NET SDK 10.0.100 and .NET runtime 10.0.0 present; assessment noted 10.0.402 as current on its date. | Update only through separately authorized environment maintenance; verify exact approved servicing level and clean build. |
| SQL Server edition/license/support | Local registry identifies SQL Server 2025 17.0.1000.7 Enterprise; service running. No database connection occurred. Local edition/use license and compatibility with production target remain open. | Confirm license/use policy and edition parity; use only an authorized isolated test database. |
| Docker | Docker CLI 29.8.0 found; engine pipe unavailable; configuration was not read. | Decide whether to use an approved host/CI SQL service or later verify a container runtime. Docker is not a current prerequisite for the approved decisions. |
| Rider | Rider 2024.2.7 launcher found; .NET 10 support not verified. | Verify IDE compatibility; SDK CLI is available. |
| Test/CI environment | Git and Node/npm present; CI provider/build host not assessed. | Select and verify supported CI OS, toolchain and SQL Server integration service before claiming automated evidence. |

## 5. Decision and open-boundary review

The following remain open and are not approved by this review:

- Exact SDK servicing patch, host/CI OS support state, Rider compatibility, auxiliary test libraries and CI provider (OD-01; ADR-001/006/008).
- Production SQL edition, licensing, hosting/topology and NFR/availability target; local Enterprise compatibility (OD-11/12; ADR-002).
- Per-module schema/context and migration orchestration, snapshot persistence, plus a demonstrated atomic cross-module transaction mechanism (OD-06/07; ADR-003/008).
- Physical API route/method/schema/error binding; concrete version token, idempotency key, retention and uncertain-outcome recovery (OD-03/05; UI G-01/G-02; ADR-004).
- Identity provider, operation authorization policy, permission catalog/detail and production security configuration (OD-04; UI G-03; ADR-009).
- React component library, design system, frontend build/routing/state tooling and RTL/accessibility prototype results (OD-02/14/15; UI G-05/G-06; ADR-007).
- Controlled initial Party and Stock setup (OD-08/09); CP-02 action allowlist (OD-10); durable event publication/recovery (OD-13); partial reservation representation (OD-17).
- UI companion decision provenance and unresolved source-trace review items (OD-18/19/21). G-07 status-label governance was resolved by GOV-001; original source headers remain unchanged.
- Mixed Good/Service completion remains a deferred business behavior (OD-16/G-08) and is unavailable absent an explicit business decision.

None of these open items is silently resolved by accepting the technology package. Schedule each at its blocking feature or release gate.

## 6. Roadmap-aligned readiness criteria

The Development Execution Roadmap v0.2 is an execution-planning artifact. It defines the current gate meanings and sequence; it does not amend baseline business requirements, approve deferred behavior, or select unapproved technical details. The following reconciles this review with that roadmap while preserving per-feature decision gates.

### G03 — First Vertical Slice Planning & Readiness

G03 is planning and readiness, not solution implementation or broad foundation verification. Its planning outputs should include:

- A human-reviewed slice charter and source trace for the first vertical slice, with explicit scope and excluded/deferred behavior.
- A controlled Party/Stock bootstrap decision for the slice; test fixtures must not be represented as production onboarding or opening-stock capability.
- Minimum Company and identity requirements and a plan for the physical API contract, including which routes, schemas, errors, version/idempotency bindings and authorization details must be decided before the affected operation is implemented.
- Dependency/readiness planning: supported host and SDK servicing choice, Rider compatibility, CI/test OS, SQL development/test target and local Enterprise license/use uncertainty, auxiliary test tooling, module dependency graph, persistence/migration ownership, and verification evidence.
- Identification of any cross-module material actions and the transaction design evidence needed before those particular actions are implemented. Do not imply that this planning resolves the mechanism.

### G04 — Engineering Foundation

G04 is executable foundation work: solution scaffolding, controlled build/test setup and verification, module-boundary checks, approved SQL development/test setup and CI foundation. Relevant evidence should include clean restore/build, test harness execution, architectural boundary smoke checks, and verification of the authorized SQL test setup and initial migration conventions. G04 does not implement actual material business features merely because their infrastructure exists. It does not automatically finalize physical feature API bindings, detailed authorization, cross-module transaction design, concurrency/idempotency recovery, or feature-level business validation.

### Later feature gates — prerequisites before affected implementation

Before a feature implements a protected operation or material persisted action, approve and verify only the decisions that operation needs: physical API routes/wire contract and error/version/idempotency binding; identity, Company resolution and authorization enforcement; owner-module action-time validation; transaction/rollback and concurrency approach; historical snapshot behavior; and the feature's integration/contract tests. Complete the ADR-003 design spike before any persisted cross-module material action whose atomicity depends on it. Complete the ADR-007 Persian RTL/accessibility prototype before broad UI development. These are per-feature or UI-development prerequisites, not blanket G04 exit criteria.

Technology selection alone is not implementation readiness. No code, build, test, database, IDE compatibility, licensing or production-readiness validation was performed by G02-R3. Gate execution and closure still require the roadmap's evidence and human review. The roadmap remains execution planning only and supplies no new business requirements.

## 7. Verification record

- ADRs required: 9.
- ADRs created: ADR-001 through ADR-009.
- TDP coverage: 9/9, one-to-one.
- Implementation artifacts or tests created: none.
- Technical validation executed: none.
- Baseline/constitution/AGENTS/GOV-001/G01/G02 assessment files modified: none.
- Roadmap reconciliation: ADR gate references now separate G03 planning, G04 executable foundation verification, and later per-feature prerequisites.
- Scope review: ADR-001–ADR-009 retain the bounded G02-R2 technology choices and exclusions; no business behavior, module ownership, route, permission model, production topology, or deferred feature was promoted. Roadmap v0.2 is used only to interpret execution gates, not as a source of new business requirements.
- Evidence limitation: repository/document review only; no code, tests, build, database, IDE, licensing, or production validation was performed by this reconciliation.

## References

- Approval and authority: GOV-001; AGENTS.md; Constitution §§I–VIII.
- Approved architecture constraints: Technical Architecture §§8–18, 25–26, 29, 31–34.
- Approved semantic API and physical-binding limits: API Specification §§1–6, 12–18, especially §§5 and 16–18.
- UI and validation limits: UI Specification §§3–9, 18–26, especially §§24–26 and G-01–G-08.
- Proposals and open boundaries: Technology_Decision_Proposal_v0.1.md; Development_Environment_Assessment_v0.1.md; Open_Decision_Register_v0.1.md; Specification_Index_v0.1.md; Implementation_Plan_v0.1.md.
- Execution gate sequence (planning only): Hamgam_ERP_Development_Execution_Roadmap_v0.2.md, §§A–C and E.

