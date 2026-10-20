# G03-R4 — Engineering Foundation Readiness and G04 Entry Plan v0.1

**STATUS: PROPOSED FOR REVIEW — NOT IMPLEMENTED.** This is planning evidence only. It records no technical validation, closes no open decision, and authorizes no code, build, test, SDK update, SQL connection/database, migration, endpoint, OpenAPI document, CI workflow, or production infrastructure.

## A. Authority, scope, evidence and assumptions

Sources reviewed: AGENTS.md; Constitution; GOV-001; ADR-001 through ADR-009; Development Environment Assessment; G02 Technology Decision Review; Technology Decision Proposal; Open Decision Register; G03-R1/R2/R3; roadmap v0.2; and relevant approved Technical Architecture/API sections. No tool or system was exercised for this report.

Evidence classes: **approved decision** means accepted only within its recorded scope/conditions; **proposal** means not binding until owner approval; **environment observation** means dated read-only evidence, not proof of current readiness; **unverified** means not established or exercised; **open decision** remains unresolved in its owning source. G00/G01/G02 are treated as closed per instruction. G03-R1/R2 are bounded owner-approved planning decisions, G03-R3 is independently reviewed/planning-complete per instruction, but G03 overall remains open. Roadmap ordering is sequencing guidance, not business authority.

Approved technology boundaries: ADR-001 accepts .NET 10 LTS, ASP.NET Core 10 and C# 14. ADR-002 accepts SQL Server 2025 as an engineering compatibility target, not production edition/license/hosting. ADR-003 accepts EF Core 10 and Microsoft SQL Server provider as defaults; persistence details and cross-module transaction remain open. ADR-004 accepts Controllers/OpenAPI as a later physical delivery/documentation approach, not physical operation bindings. ADR-005 accepts a domain-aligned modular monolith with Party, Product, Sales, Fulfillment and Inventory ownership. ADR-006 accepts xUnit/layered tests including real SQL Server integration. ADR-007 conditionally accepts React + TypeScript, subject to RTL/accessibility prototype before broad UI work; UI is out of G04. ADR-008 accepts controlled versions, reproducible builds, reviewed migrations and no automatic production startup migration; exact pins and CI provider remain open. ADR-009 accepts an explicit identity, server-resolved Company and authorization boundary before protected operations, without selecting implementation.

The roadmap places G04 foundation before G05 Identity/Company and Party/Customer Relationship, G06 Product/Warehouse and fixture setup, G07–G11 business flow, and G12 Checkpoint A. G04 is limited to engineering foundation; API remains logical/transport-neutral, and module ownership/no cross-module persistence access remain mandatory.

## B. G04 deliverables and explicit exclusions

Proposed G04 deliverables, only after entry decisions and separate implementation authorization:

1. Minimal solution skeleton compiling on an owner-approved .NET 10 toolchain and reflecting Section D boundaries.
2. Reproducible restore/build and xUnit discovery/execution harness, including boundary smoke-test project.
3. Minimal ASP.NET Core Controller host scaffolding, invoking no business operation and exposing no protected operational endpoint. Any development/health behavior requires review and must not expose protected business data.
4. Authorized SQL Server 2025 development/test target for a disposable database and reviewed, module-owned initial migration conventions. No connection or migration until target, use authorization, isolation, cleanup and recovery are approved.
5. Minimal CI foundation after provider/runner selection, verifying restore/build/tests/boundaries and, when authorized, isolated SQL setup. No production deployment.
6. Reviewable dependency graph, build/test evidence, migration review, SQL authorization/isolation evidence, and pending-item list.

Excludes business features; operational Party/opening-stock setup; protected commands/queries; physical feature API bindings; published OpenAPI for unapproved operations; identity provider/login/roles/permission catalog/detailed RBAC; cross-module transaction mechanism; production infrastructure; UI; and claims that feature-level tests or G03 closure passed. The G03-R2 fixture approach is approved only for isolated disposable test/demo use; implementation remains pending.

## C. Backend SDK and dependency readiness

### Dated observed inventory

Development Environment Assessment (2026-10-18) recorded SDKs 6.0.428, 7.0.403, 8.0.203, 9.0.200, 10.0.100; .NET/ASP.NET Core runtimes 6.0.36, 7.0.13, 8.0.3/8.0.13, 9.0.2, 10.0.0; Windows Desktop runtimes 6–10; MSBuild 18.0.2; and no .NET workloads. These are dated observations, not currentness/support/compatibility/build evidence. No build was run. Rider 2024.2.7 launcher was found; .NET 10 support was not verified. Windows 10 Enterprise 22H2 build 19045 was observed; ordinary support ended 2025-10-14 and ESU/LTSC coverage was unchecked.

### Proposed servicing and dependency policy (no exact patch selected)

Before scaffolding, the owner should check the current official .NET 10 servicing release, support policy, supported host/CI availability and Rider compatibility, then select and record an exact SDK patch/band. Do not assume the assessment's 10.0.402 listing remains current. Keep approved major versions (.NET/ASP.NET Core 10, C# 14) unless separately changed by the owner. Proposed `global.json` pins the selected SDK and uses a deliberate, documented roll-forward policy; exact patch and roll-forward remain OD-01/build-policy decisions.

Propose centralized .NET package versions and locked/reproducible restore; align EF Core 10, SQL Server provider and tooling on compatible 10.0.x servicing; pin xUnit/adapter and auxiliary libraries only after compatibility/security review. Avoid floating versions and unrecorded local state; enable dependency auditing/update review. Exact files, package versions, analyzers and auxiliary libraries remain proposals under OD-01/ADR-008.

Later evidence should compare clean restore/build on the selected developer host and supported CI OS, recording SDK/runtime, package graph, source inputs, commands and results. Verify xUnit runner/adapter with the selected .NET 10 SDK and EF Core/provider/migration-tool alignment. Relational claims require authorized SQL Server tests; EF InMemory cannot evidence relational transaction, locking, migration or atomicity behavior. No compatibility check was performed here.

Windows 10 support coverage must be confirmed or duties moved to a supported host before secrets/production data. Rider launcher presence does not prove .NET 10 project loading, test discovery or debugging; verify a minimal approved scaffold or use supported CLI/CI pending IDE resolution. Neither was tested.

## D. Modular Solution boundary plan

This proposed project/assembly graph is not an approved exact tree:

```text
API Host → Application Orchestration → published contracts of Party, Product,
Sales, Fulfillment and Inventory owner modules
Foundation contracts → minimal shared capabilities only
Module-owned infrastructure adapters → only their respective owner module
Test projects/orchestrator → test contracts; fixture adapters write only owner data
```

Illustrative assemblies: `Hamgam.Foundation.Contracts`; one owner assembly each for Party, Product, Sales, Fulfillment, Inventory; `Hamgam.Application`; `Hamgam.ApiHost`; separately owned persistence adapters; domain/application/architecture/API/integration test assemblies. Exact partition and names remain proposals. Avoid a generic shared domain project.

Allowed: API Host → Application entry contracts; Application → published module contracts; owner module → minimal Foundation contracts and its own abstractions; persistence adapter → its own module and approved technical abstractions; tests → only units/contracts under test. Application coordinates but owns no independent business data and duplicates no invariants. Fixture orchestrator sequences owner adapters without cross-owner writes.

Forbidden: module → API Host or another module's internals, context, repository, tables or migrations; direct cross-module SQL/read/write; downstream mutation; cyclic dependencies; UI/API/extensions bypassing application use cases; Foundation as business-state/rule owner; shared repository/DbContext erasing ownership; test adapter writing another owner's data. Shared physical database does not relax exclusive logical ownership. Cross-domain work uses published contracts. OD-07 transaction coordination remains open.

G04 evidence should include reviewed graph and architecture smoke checks for cycles, forbidden references and persistence ownership. The graph implements ADR-005 constraints but remains subject to human review.

## E. SQL Server development/test readiness

SQL Server 2025 (17.x) is the accepted engineering compatibility target. The dated assessment observed registry version 17.0.1000.7 Enterprise and a running MSSQLSERVER service. **No connection/query occurred.** This does not prove connectivity, database readiness, compatibility with Standard, license/use authorization, or isolation, and does not authorize the local Enterprise instance. No production edition/topology is selected.

G03-R2 approved an isolated disposable SQL Server test database with strictly module-owned fixture adapters coordinated by a test orchestrator, for test/demo only. Environment, license/edition, schema, adapters, setup, connection, migrations and cleanup remain pending. OD-08 operational Party onboarding and OD-09 operational opening stock remain open; fixture data does not decide them.

Before an authorized connection, document the permitted SQL target/edition and license/use terms, named disposable database, access controls, environment identity, isolation from ordinary/production/sensitive data, and safe allowlist/deletion boundary. No SQL Server Developer, Enterprise, Standard or Express edition is selected. Enterprise registry metadata is not authorization or edition-parity evidence.

Proposed later checks, only after authorization: (1) confirm target identity and use/license; (2) connect only to designated disposable target and record identity, not secrets; (3) review owner contexts/schema/migration ownership and generated SQL; (4) apply reviewed initial migration only to disposable database; (5) exercise owner fixture adapters and verify write boundaries; (6) verify allowlisted cleanup, repeatability, interrupted setup cleanup and recovery; (7) record each result separately. No production startup migration. Stop if target, license, isolation, cleanup or recovery is uncertain.

Docker is not required by approved decisions. Assessment found CLI 29.8.0 but no engine pipe; Docker operation was unverified/unavailable. Later options include an authorized local SQL service or approved CI SQL service; containers only after engine, license and isolation are verified. None is selected here.

## F. Build, test and CI readiness

ADR-006 selects xUnit/layered tests with real SQL Server integration but leaves exact xUnit version, auxiliary libraries, CI provider/service edition and execution environment open. ADR-008 requires controlled versions, reproducible builds, reviewed migrations and no automatic production startup migration. CI/provider/library choices remain proposals.

Proposed G04 commands after approval and implementation (not run):

```text
dotnet --info
dotnet restore <solution> --locked-mode
dotnet build <solution> --no-restore --configuration Release
dotnet test <solution> --no-build --configuration Release --logger "console;verbosity=normal"
```

Exact path/flags depend on repository policy. Capture clean checkout, approved SDK/packages, exit codes/logs, discovered and executed test counts, architecture results, warnings and failures. G04 verification should cover clean restore/build; test discovery/execution; boundary smoke checks; API host startup/route inventory proving no protected operational endpoint; migration artifact review; and isolated SQL connectivity/setup only when authorized. Compile/start success is not feature, API or security verification.

CI proposal: select supported provider/OS, run deterministic restore/build/tests/boundaries on clean workers, retain logs/artifacts, and gate SQL integration on a separately authorized disposable target. No deployment. If SQL is unavailable/unauthorized, relational checks are **pending**, not replaced by EF InMemory or reported as passed. No command, build, test or workflow was run/created for this report.

## G. Minimum security seam for G04

ADR-009 requires explicit identity, server-resolved Company and authorization before protected operations. It does not select provider/protocol, roles, permissions, claims, field-level policy, production configuration or discovery API. API semantics require authenticated Actor and system-established Company; authorization is distinct from approval and business eligibility.

Before implementing G04 seams, OD-04 must minimally state: trusted Actor context includes stable authenticated actor identity and sufficient trusted context for an authorization decision; Company is system-established, never per-operation selected; absent/untrusted Actor or Company context cannot enter protected use cases; authorization remains independently enforceable at use-case boundary; Company/reference checks remain mandatory; and protected operations stay unexposed until feature controls are separately approved and verified. Record decision authority/provenance.

G04 may create non-exposed Actor/Company abstractions after this minimum approval. No login/provider/token wiring, permission behavior, permissive stub, or operational controller. Host smoke check should prove protected operations absent/unreachable. G05 implements/tests identity/Company scope and Party/Customer Relationship under completed OD-04 detail. OD-04 remains OPEN until accepted in its owner source; this report is not approval.

## H. Open decision dependency matrix

Statuses remain those in the Open Decision Register; owners are its proposed owners, not new assignments. “Before G04” is a minimum entry input, not blanket closure.

| OD / proposed owner | Minimum before G04 | During G04 before affected execution | Safe deferral | Evidence; status |
|---|---|---|---|---|
| OD-01 — Technical Lead + Project Owner | Clarify exact SDK/host/package choices blocking scaffold | Approve SDK/package/test/CI compatibility before reproducibility claims | UI/Node details and later auxiliary libraries | Owner decision + clean build; OPEN |
| OD-03 — API Contract Owner + Domain Owners | None for non-exposed host; verify no unapproved operation | If tooling is added, keep generic/non-publishing | Per-operation wire contract before feature integration | Reviewed feature contract/conformance; OPEN |
| OD-04 — Security Owner + Project Owner | Minimum trusted Actor/Company seam, fail-closed/no protected endpoint | Any security behavior before exposure | Full identity/authorization before G05; detailed RBAC/provider before production as needed | Decision provenance + negative/non-disclosure evidence; OPEN |
| OD-05 — API Contract Owner + Architecture Lead | None for empty non-exposed scaffold | Stop if a material API command is proposed until binding approved | Per command before G07–G12 implementation/publication | Version/idempotency/recovery decision and tests; OPEN |
| OD-06 — Architecture Lead + Module Owners | Minimum ownership/migration convention before persistence scaffold | Context/schema/migration/fixture write limits before migrations or SQL fixtures | Feature snapshots/read models before feature persistence | Reviewed ownership plan + authorized SQL migration evidence; OPEN |
| OD-07 — Architecture Lead + Technical Lead | None for empty scaffold | No persisted cross-module action without mechanism | Design/prove before first such material action, relevant G08–G11 | SQL design spike, rollback/concurrency evidence; OPEN |
| OD-08 — Party Owner + Operations Owner | None for skeleton; keep fixture separate from onboarding | Before operational Party provisioning | Before operational Party/Sales workflow | Approved onboarding owner/provenance/validation; OPEN |
| OD-09 — Inventory Owner + Operations Owner | None for skeleton; no operational stock in migration | Before any non-fixture opening stock | Before live Inventory/reservation use | Approved opening-stock method/evidence/authorization; OPEN |
| OD-11 — Project Owner + Operations/Security Owners | No production NFR threshold for skeleton | Define only safe G04 CI/security checks | Performance, availability, backup, retention, accessibility/support before release claims | Approved NFR/operations record; OPEN |
| OD-12 — Operations Owner + Technical Lead | Identify authorized dev/test environment before provisioning | Environment/secrets/monitoring responsibility before provisioning targets | Production topology before deployment/release | Environment authorization and operating plan; OPEN |

**OD-01 register/ADR scope mismatch:** the register says OD-01 selects exact .NET/ASP.NET Core/C#, EF/provider, SQL Server, tooling and conventions before scaffold. Accepted ADRs already select bounded majors/defaults: .NET 10/ASP.NET Core 10/C# 14; SQL Server 2025 target; EF Core 10/Microsoft provider; xUnit/layered strategy; controlled/reproducible builds. Exact servicing patch, host/CI, auxiliaries, license/use, provider and repository details remain open. This is a register granularity mismatch, not grounds to override an ADR or mark OD-01 closed. Proposed owner action: clarify remaining exact choices and blocking point in the register, retaining OPEN until recorded. No source is changed here.

## I. G04 execution sequence proposal

All work packages are proposals, unexecuted, and require separate implementation authorization.

| Order / package | Prerequisites | Artifacts | Verification | Stop condition |
|---|---|---|---|---|
| WP0 Entry/environment | Human accepts scope; clarify OD-01; approve minimum OD-04; supported host and authorized SQL target/license/isolation plan | Decision records and authorization plan | Review provenance/target identity; no connection | Stop scaffold if SDK/host or security input absent; stop SQL work absent authorization/isolation |
| WP1 Skeleton/boundaries | WP0; reviewed ADR-005 graph | Solution/project files, minimal contracts, architecture test | Clean build, graph and boundary checks | Stop for cycles, cross-module persistence or shared business owner; return to architecture review |
| WP2 Build/test harness | OD-01 exact SDK/package policy | SDK/package policy, xUnit harness | Clean restore/build, test discovery/execution on supported host | Stop for incompatible tools, drift, unsupported host or non-reproducibility; no unauthorized install/update |
| WP3 Non-exposed host/seam | Minimum OD-04; ADR-004 | Controller host and trusted-context seams, no business route | Startup/route inventory and fail-closed review | Remove unsafe permissive seam/route; OD-03/04 before protected operation |
| WP4 Persistence/migrations | OD-06 minimum; SQL license/use and isolation authorization | Owner persistence boundaries/conventions and reviewed initial migration artifacts | Review SQL; apply only to authorized disposable DB after approval; verify ownership | Stop before connection/apply if target, license, review, cleanup uncertain; use only approved cleanup/recovery |
| WP5 CI foundation | Provider/runner decision, supported OS, applicable prior artifacts | CI config and evidence retention | Clean worker build/tests/boundaries; SQL only if authorized | Stop for secrets leakage, unsupported runner, shared/production SQL or skipped required checks; no deploy |
| WP6 Evidence review | Applicable packages/evidence | G04 evidence packet, pending list, deviations | Independent human/architecture/security review | Do not claim closure with unrun tests, failed checks, unauthorized environment or boundary gap |

Rollback means reviewed reversal of only the authorized new scaffold or disposal of the specifically designated disposable DB using its approved cleanup process. No broad destructive action is authorized.

## J. G03 exit review and G04 entry criteria

This checklist is not a claim G03 or G04 passed. “Satisfied per instruction” is not independent verification.

| Criterion | Current assessment | Evidence/condition |
|---|---|---|
| SLICE-E2E-001 scope (G03-R1) | SATISFIED PER GATE INSTRUCTION for planning | Charter and approval provenance; no implementation authority implied |
| Fixture approach (G03-R2) | SATISFIED PER GATE INSTRUCTION for approach only; setup pending | Plan plus later license/isolation/adapters/cleanup decisions |
| Company/API planning (G03-R3) | SATISFIED PER GATE INSTRUCTION as independently reviewed | Plan/review; OD-03/04/05 remain open |
| Technology baseline | PARTIAL: majors/defaults accepted, pins/conditions open | Clarify OD-01, approve SDK/host/package policy before scaffold/build claims |
| G04/G05 boundary | DEFINED by roadmap; no business features in G04 | Human confirms no protected endpoint or operational feature |
| Minimum security seam | NOT SATISFIED: OD-04 implementation inputs not yet recorded | Owner-approved Actor/Company/fail-closed/non-exposure decision before WP3 |
| Supported build plan | NOT SATISFIED: Windows support/Rider unverified; patch unselected | Supported host/CI OS, SDK version and compatibility evidence plan |
| SQL test authorization | NOT SATISFIED: Enterprise registry/service observation only; no connection/license/isolation approval | Authorized disposable target, use/license, access, isolation and cleanup plan before WP4 |
| Module boundary plan | PROPOSED, not accepted/implemented | Human architecture review and boundary tests |
| Build/test/CI | NOT SATISFIED: no scaffold/build/test/CI run; provider open | Decisions, implementation, actual clean build/test/discovery/CI evidence |
| Migration conventions | NOT SATISFIED: OD-06 detail open; no migration authorized/created | Ownership decision, SQL review and disposable-target evidence |
| No unapproved scope | PLANNED; must be checked | Diff/route review confirms no business feature, protected route or production scope |
| G03 overall closure | NOT CLAIMED / NOT SATISFIED by this report | Independent review and explicit human gate disposition |

G04 entry recommendation: first record minimum OD-01, OD-04 and environment authorization inputs, then obtain separate implementation authorization. Bounded non-DB/non-exposed scaffolding may be sequenced independently from SQL work; WP4 remains blocked until SQL authorization. G03 remains open pending its own review.

## K. Risks, blockers and owner decisions

| Risk/blocker | Practical mitigation options (proposals) | Earliest blocking step | Proposed owner/status |
|---|---|---|---|
| Windows 10 22H2 ordinary support ended; ESU/LTSC unknown | Verify coverage or move duties to supported host; supported CI OS | WP0 before secrets or relying on host for build | Technical Lead + Security/Operations; unverified, OD-01/11/12 implications open |
| SDK servicing: observed 10.0.100; assessment listed 10.0.402 on 2026-10-18 | Check current official servicing release; select/pin owner-approved patch and update cadence | WP0/WP1 | Technical Lead + Project Owner; OD-01 OPEN |
| Rider 2024.2.7 .NET 10 support unverified | Verify minimal scaffold; use approved CLI/CI meanwhile; IDE maintenance only with authorization | WP1 | Technical Lead; OD-01 OPEN |
| Docker client present, engine unavailable in assessment | Do not require Docker; choose authorized local/CI SQL service; revisit container only after verification | WP0 if target depends on container | Technical Lead + Operations; OD-01/12 OPEN |
| SQL Enterprise registry record is not connectivity/license/parity proof | Confirm use rights; select authorized disposable SQL 2025 target; isolate and review cleanup | WP0 authorization; before WP4 connection | Operations + Project Owner; OD-01/11/12 OPEN |
| Fixture reset may damage non-test data or bypass ownership | Allowlisted disposable DB, owner adapters, safe orchestrator, cleanup/recovery drills | WP4 before connection/setup | Architecture + Module Owners + Operations; OD-06 OPEN; approach bounded-approved |
| Module graph may cycle or bypass ownership | Review graph; executable cycle/reference/write-boundary checks | WP1 | Architecture + Module Owners; ADR-005 accepted, exact tree open |
| Local/CI or SQL test irreproducibility | Pin approved inputs; locked restore; clean supported worker; real relational SQL; mark unavailable evidence pending | WP2/WP5 before verification claims | Technical Lead; OD-01/tool choices open |
| OD-01 scope wording differs from accepted ADR selections | Clarify remaining exact decisions/blocking point; do not infer closure | WP0 | Technical Lead + Project Owner; OPEN |
| OD-04 minimum seam absent | Approve minimum Actor/Company/non-exposure decision; leave provider/RBAC/login open | WP3 before seam implementation | Security Owner + Project Owner; OPEN |
| OD-06/07 mistaken as settled by schema/harness | Limit initial convention to ownership; no cross-module material action before OD-07 spike | WP4; affected feature before action | Architecture/Technical Lead/Module Owners; OPEN |
| OD-08/09 fixtures conflated with operational setup | Label test-only data/provenance; no production onboarding/opening-stock path in G04 | Before operational setup at later gate | Party/Inventory + Operations; OPEN |

## Review disposition

**PROPOSED FOR HUMAN REVIEW.** This is not G03 closure, G04 authorization or technical validation. Earliest blockers are OD-01 servicing/host clarification, minimum OD-04 seam, and SQL target use/license/isolation authorization before dependent work. Non-DB/non-exposed scaffold remains subject to its own prerequisites and implementation authorization. All described technical checks are planned/pending, not passed.

No conflict was identified between accepted ADR architecture and the proposed graph; the graph is provisional and requires review. The OD-01 register/ADR scope mismatch is recorded in Section H and remains unresolved. Environment details are dated observations only. No OD was closed and no source status changed.
