# Open Decision Register v0.1

This register records unresolved engineering, operational-readiness, UI-refinement, and traceability questions. Entries are proposals for accountable owners, not approvals or decisions. Sources are classified under GOV-001; Implementation Plan references are planning evidence only. Severity is relative to safe MVP design/release, and “blocking stage” identifies the earliest stage at which resolution is required.

| ID | Source | Problem | Affected gate | Severity | Blocking stage | Proposed owner | Current status |
|---|---|---|---|---|---|---|---|
| OD-01 | Constitution Technology; Plan §5 IR-01 | Select exact .NET/ASP.NET Core and C# versions, EF Core/provider, SQL Server version, test tooling, and repository/build conventions. Preferences are not selections. | WP-01 / engineering foundation | High | Before solution/project scaffolding and persistence design | Technical Lead + Project Owner | OPEN |
| OD-02 | UI Specification §§24–25; Plan §5 IR-09 | Select frontend framework and detailed UI architecture; define design system and implementation constraints without changing UI semantics. | UI delivery / relevant WP gates | High | Before frontend scaffolding | UI/Product Design Owner + Technical Lead | OPEN |
| OD-03 | API Specification §§1, 14, 18; UI G-01; Plan §5 IR-03 | Bind logical operations to physical routes/methods, request/response schemas, fields, enums, errors, validation paths, lookup/filter/paging and query allowlists. No physical API binding is approved. | API contract gate; UI G-01 | High | Before client/server integration | API Contract Owner + Domain Owners | OPEN |
| OD-04 | API Specification §§12, 14; TAD-D033; UI G-03; Plan §5 IR-04 | Define authentication identity, authorization enforcement, role/permission model, Company context and field/action visibility. Detailed RBAC is not approved by implication. | Security/access gate; UI G-03 | Critical | Before protected operational use or release | Security Owner + Project Owner | OPEN |
| OD-05 | Constitution Principle IV; API Specification §§5, 14; UI G-02; Plan §5 IR-03 | Bind expected-version tokens, idempotency key scope/canonicalization/retention, replay behavior, in-progress/timeout recovery and conflicting-key response. Logical safeguards exist; concrete transport and recovery remain open. | API contract and material-action gates; UI G-02 | Critical | Before implementing/publishing material command APIs | API Contract Owner + Architecture Lead | OPEN |
| OD-06 | Technical Architecture §§15–18; Plan §5 IR-02 | Define persistence schema/mappings, per-module namespaces, migration ownership, immutable fact/snapshot representation and read-model storage while preserving exclusive module write ownership. | Persistence gate | Critical | Before persisted feature implementation | Architecture Lead + Module Owners | OPEN |
| OD-07 | Constitution Principle IV; Technical Architecture §§16, 18; API §14; Plan §5 IR-02 | Select concrete transaction/coordinator mechanism for strongly consistent multi-module actions and rollback/failure behavior; preserve atomic business results without cross-module writes. | Cross-module transaction gate | Critical | Before the first persisted cross-module material action | Architecture Lead + Technical Lead | OPEN |
| OD-08 | Plan §5 IR-05; Functional Specifications Foundation/Party scope | Define controlled initial Party data setup/import, provenance, validation and operational owner. Do not assume unrestricted master-data seeding. | WP-02 readiness | High | Before operational Party/Sales workflows | Party Owner + Operations Owner | OPEN |
| OD-09 | Plan §5 IR-06; Business Rules inventory semantics; Functional Specifications inventory scope | Define controlled opening stock setup and its evidence/authorization. This does not approve deferred receipt processing or alter stock semantics. | WP-06 readiness | High | Before live inventory/reservation use | Inventory Owner + Operations Owner | OPEN |
| OD-10 | UI Specification §25 G-04; Plan §5 IR-07; Business Rules §29 | Publish the exact supported action/prerequisite allowlist for CP-02. Preserve that only approved configuration policies are available; CP-01 Optional itself is not reopened here. | Workflow/configuration gate; UI G-04 | High | Before configuring or exposing CP-02-dependent actions | Business Rules Owner + Workflow Owner | OPEN |
| OD-11 | Plan §5 IR-08; UI Specification §§18, 24 | Establish measurable NFRs and operational criteria: performance, availability, backup/restore, retention, security, accessibility and support expectations. No thresholds are selected here. | Release/readiness gate; UI G-06 | High | Before release criteria and production claims | Project Owner + Operations/Security Owners | OPEN |
| OD-12 | Technical Architecture §§29, 33; API §14; Plan §5 IR-08 | Decide deployment topology, environments, configuration/secrets handling, monitoring and operational responsibility. No deployment model is approved. | Deployment gate | High | Before environment provisioning or deployment | Operations Owner + Technical Lead | OPEN |
| OD-13 | Constitution Principle V; Technical Architecture §23; API §14; Plan §5 IR-10 | Select durable post-commit event/read-model/integration publication and recovery mechanism, retry/dead-letter/consumer deduplication semantics, without making domain events imply external publication. | Integration/publication gate | High | Before enabling external or asynchronous publication | Architecture Lead + Integration Owner | OPEN |
| OD-14 | UI Specification §25 G-05; UI §§18, 22–23; Plan §5 IR-09 | Refine action confirmation matrix, user-facing text, loading/unknown-outcome/failure variants, history layouts and per-operation presentation. Must preserve distinctions among requested, accepted, committed, executed, delivered and documented facts. | UI refinement gate; G-05 | Medium | Before implementing each affected screen/action | UI/Product Design Owner + Domain Owners | OPEN |
| OD-15 | UI Specification §25 G-06; Constitution Principle VIII; Plan §5 IR-09 | Bind locale/time/date/device and accessibility support criteria and technologies; preserve locale-independent domain values and Persian RTL requirement. | UI refinement/release gate; G-06 | Medium | Before UI conformance claims | UI/Product Design Owner + Project Owner | OPEN |
| OD-16 | UI Specification §25 G-08; Business Rules §25; Business Requirements §§27–28; Plan §5 IR-11 | Resolve mixed Good/Service Sales Order finalization and completion semantics. Service fulfillment is deferred; do not infer a completion event or permit finalization based on unspecified service behavior. | Sales/fulfillment gate; G-08 | Critical for mixed-item finalization | Before mixed Good/Service finalization is specified or implemented | Sales Owner + Product Owner | OPEN — keep affected behavior unavailable pending decision |
| OD-17 | API Specification §14; Plan §5 IR-13 | Bind partial reservation representation and state/accounting for original, consumed, released and active remaining quantities while preserving Inventory ownership and source semantics. | Inventory reservation gate | High | Before partial reservation/departure implementation | Inventory Owner + API Contract Owner | OPEN |
| OD-18 | UI Specification header, §§2, 21–23; GOV-001 source classification | The issued UI spec references a companion UI Decision Baseline/traceability artifact that is not among the nine controlled baseline documents available for this audit. Confirm its location and approval provenance before relying on detailed companion-only evidence. | UI decision-provenance review | Medium | Before detailed UI decision audit / implementation trace claims | UI Specification Owner + Project Owner | OPEN — provenance packaging, not a semantic approval |
| OD-19 | Business Rules §16 BR-FUL-010; Functional Specifications §6 and §11 | BR-FUL-010 (“Completion”) has no explicit FSPEC §6 Related Business Rules link, despite 102 other distinct BR IDs being referenced. Determine whether the source mapping is omitted or intentionally absent; do not attach it to an FSPEC by inference. | Specification traceability review | Medium | Before declaring complete BR-to-FSPEC trace coverage | Functional Specification Owner + Fulfillment/Delivery Owners | NEEDS_REVIEW |
| OD-20 | UI Specification §25 G-07; GOV-001 §1 | G-07’s ambiguity about Draft/Candidate headers versus decision approval is reconciled by GOV-001. Keep original baseline headers intact; no content-level promotion follows from the resolution. | Governance gate | — | Resolved; retain as a source-classification rule | Project Owner / governance | RESOLVED by GOV-001 (2026-10-18) |
| OD-21 | Technical Architecture §§35–36; GOV-001 source classification | The FSPEC architecture trace includes component references for all 58 FSPECs but explicitly names only 26 of the 40 declared TAD decision IDs. Confirm whether TAD-D001, TAD-D002, TAD-D004, TAD-D008, TAD-D026–TAD-D028, TAD-D030, and TAD-D034–TAD-D037, TAD-D039–TAD-D040 are intentionally foundational or need explicit FSPEC trace links; do not add links by inference. | Architecture traceability review | Medium | Before asserting complete FSPEC-to-TAD decision coverage | Architecture Owner + Functional Specification Owner | NEEDS_REVIEW |

## Gate discipline

- “OPEN” and “NEEDS_REVIEW” are not approved decisions. Resolve them in their owning governance/specification records before the blocking stage.
- The proposed work packages in Implementation Plan v0.1 are scheduling guidance, not approval authority.
- Do not implement deferred business behavior, including service fulfillment, merely to close a gap.
- Keep source traceability, implementation evidence and executed test evidence as separate states.

## G04 Dependency Selections — Project Owner Decisions (2026-10-28)

The Project Owner explicitly approved the following dependency selections during the guided G04 conversation on 2026-10-28. These are owner-reported approvals, not independent technical compatibility test results. The selections remain subject to later compatibility verification.

### A. Persistence package versions

- `Microsoft.EntityFrameworkCore.SqlServer`: **10.0.14**.
- `Microsoft.EntityFrameworkCore.Design`: **10.0.14**.

### B. Testing platform

- Test framework: **xUnit v3**.
- Initial G04 WP2 test runner: **VSTest**.
- Microsoft Testing Platform (MTP) is **not** the selected initial runner.

### C. Testing package versions

- `xunit.v3.mtp-off`: **4.0.2**.
- `xunit.runner.visualstudio`: **4.0.1**.
- `Microsoft.NET.Test.Sdk`: **18.11.0**.

These package selections are subject to later compatibility verification.

### D. Remaining OPEN decisions and constraints

- OD-01 remains **OPEN overall**.
- Other package versions, package graph compatibility, architecture-testing libraries, CI provider and runner, and build/test execution evidence remain unresolved.
- `dotnet-ef` and other unlisted packages are not approved.
- Central Package Management and Locked Restore policies are approved, but implementation and validation of package-policy files remain pending.
- Official Windows 11 Enterprise 25H2 x64 reference-host evidence remains outstanding.
- Windows 10 is authorized for controlled non-reference experiments only, without production data or credentials.
- SQL authorization, migrations, and relational integration testing remain separately gated.
- All other OD entries retain their existing statuses.

### E. Authorization boundary

These approvals do not authorize package installation, repository build-policy implementation, restore, build, test execution, SQL activity, solution scaffolding, CI creation, Git staging, or Git commits.
