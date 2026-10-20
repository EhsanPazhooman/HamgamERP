# G03-R5 — G04 Entry Decision Package v0.1

**STATUS: RECONCILED TO PROJECT OWNER DECISIONS — G04 IMPLEMENTATION NOT AUTHORIZED.** Dispositions are recorded in [G03-R5-G04-Entry-Decisions.md](../decisions/G03-R5-G04-Entry-Decisions.md) from explicit Project Owner decisions dated 2026-10-20. This package remains planning evidence; no implementation is authorized. OD-01 is not edited or closed; applicable OD-03/04/05/06/07/08/09/12 statuses remain open.

## 1. Decision summary

G00–G02 are treated as closed per instruction. G03-R1, R2 and R3 are reviewed; G03-R4 is verified as planning evidence. G03 overall remains open. The roadmap sequences G04 engineering foundation before G05 Identity/Company scope and Party/Customer Relationship, followed by G06 Product/Warehouse and fixture, G07–G11 business path and G12 Checkpoint A. This package proposes only the bounded decisions needed to start safe G04 work. It does not make a build, test, SQL authorization or G04 exit claim.

### DE-01 — SDK servicing, version pinning and supported build host

**Current controlling disposition: D2 APPROVED THE CONCRETE DE-01 SELECTIONS (2026-10-20).** D1’s CONDITIONAL approval of the policy principle is the historical decision and remains unchanged. D2 selected SDK **10.0.402**, target framework **`net10.0`**, **C# 14**, exact SDK pin with `rollForward: disable` and `allowPrerelease: false`, Central Package Management, Locked Restore, and target host **Windows 11 Enterprise 25H2 x64**. Rider is optional; CLI is the reference build path. SDK/host provisioning and validation, exact NuGet package versions, and CI selections remain pending; OD-01 remains OPEN for residual items. See the historical D1 and dated D2 amendment in [G03-R5-G04-Entry-Decisions.md](../decisions/G03-R5-G04-Entry-Decisions.md).

**Approved constraints and sources:** ADR-001 accepts .NET 10 LTS, ASP.NET Core 10 and C# 14. ADR-008 requires controlled SDK/package versions and reproducible builds; D2 now selects the exact SDK pin, Central Package Management, Locked Restore and target host described above, while CI and residual package details remain open. ADR-006 selects xUnit/layered tests but leaves exact xUnit major/auxiliary libraries and environment open. OD-01 remains OPEN for residual work.

**Options and tradeoffs (historical proposal context):** D2 selected the exact pin and target host stated above. The target host is not verified as available; the dated Windows 10 host is not the official reference host. Rider compatibility is not required because CLI is the reference path. Provisioning/validation remains pending.

**Selected bounded option:** D2 approved the specific SDK, framework, language, pinning, package-management and target-host selections listed above, preserving ADR-001's accepted majors. This is a selection, not proof of installation, host availability, compatibility or implementation.

**Still not approved:** exact NuGet package versions; xUnit runner/auxiliary package versions; CI provider/runner; global.json creation; SDK install/update; use of Windows 10 as official build host; or any scaffold/build/test/CI execution. Dated 10.0.100 observation is not superseded as an environment fact; 10.0.402 is selected but not observed installed.

**Owner decision:** exact selection is approved by D2; provisioning and verification remain pending. **Evidence before affected implementation:** verify/install only under separately authorized maintenance, verify availability/support of Windows 11 Enterprise 25H2 x64, and approve remaining NuGet/test/CI details. Rider verification is optional because CLI is the reference path. Clean restore/build and `dotnet test` are G04 execution/exit evidence, not G03 entry evidence. **Related:** OD-01 remains OPEN for residual details. **Earliest blocker:** WP1/WP2 execution until target SDK/host is available and implementation is separately authorized.

### DE-02 — Minimum Modular Monolith solution structure

**Disposition: APPROVED WITH BOUNDED SCOPE.** The minimum Modular Monolith graph is accepted as specified below. Exact project tree, persistence schema and transaction mechanism remain unapproved. See the decision record.

**Approved constraints and sources:** ADR-005 accepts one deployable Domain-aligned Modular Monolith with Party, Product, Sales, Fulfillment (including Shipment/Delivery), Inventory and minimal Foundation. Technical Architecture §§10–13 and Constitution Principle II require directed, cycle-free module contracts, exclusive logical write ownership, application-level cross-domain coordination and no cross-module persistence access or duplicated owner rules. Exact project/assembly tree is not selected. ADR-003 leaves context/schema/migration detail open; OD-06/07 remain open.

**Options and tradeoffs:** (a) one project with namespaces: simple to start, weaker compile-time enforcement; (b) one deployable solution with distinct owner-module assemblies/contracts and application orchestration: more project/dependency overhead, stronger practical boundaries; (c) separate deployable services: rejected as beyond the approved modular-monolith decision and premature.

**Recommended bounded option:** use a single deployable solution with minimum distinct contracts/assemblies for Party, Product, Sales, Fulfillment, Inventory, minimal Foundation contracts, Application orchestration and API Host. Keep infrastructure persistence adapters module-owned and separate; add test projects for domain/application, architecture, API host and later authorized SQL integration. API Host calls Application; Application coordinates only published owner contracts. No shared business kernel. Treat names and precise project split as an implementation proposal for Architecture Lead review.

**Not approved:** exact filenames/project tree, database-per-module, microservices, shared DbContext/repositories, cross-module SQL, downstream writes, a common business-state owner, transaction/coordinator mechanism or feature behavior.

**Owner decision:** approved with bounded scope by DE-02; exact tree remains implementation design. **Evidence before implementation:** use the accepted graph and reference rules mapped to ADR-005/Technical Architecture. Executable architecture tests and build results are G04 exit evidence. **Related:** OD-01 remains open for residual details and validation; OD-06/07 remain open at applicable stages. **Earliest blocker:** WP1 after selected SDK/host target availability and remaining prerequisites, plus separate implementation authorization.

### DE-03 — Minimum trusted Actor/Company seam for non-exposed G04 scaffolding

**Disposition: APPROVED MINIMUM G04 SEAM; OD-04 PARTIALLY DECIDED BUT REMAINS OPEN.** The trusted Actor/Company seam and endpoint exclusion are accepted within the bounded scope below. No full identity/authorization design is approved. See the decision record.

**Approved constraints and sources:** ADR-009 accepts an explicit identity, server-established single-Company context and independent authorization boundary before protected operational endpoints. API baseline §§2–5/12 requires system-resolved Company and authenticated Actor, rejects caller-selected Company and separates authorization from Approval and Business Eligibility. Constitution requires one Company per instance and attribution of material actions. Provider, claims, roles, permissions, login and detailed RBAC are not approved. G03-R3 leaves OD-04 open.

**Options and tradeoffs:** (a) defer any seam until G05: simplest G04 but makes later host/application boundary changes more likely; (b) add non-exposed abstractions for trusted Actor and Company context with no identity implementation or business routes: small up-front structure, lets host/use-case boundaries be reviewed while avoiding false security; (c) add a permissive development identity/Company stub: convenient smoke testing, but risks accidental protected access and misrepresentation as security.

**Approved bounded option:** option (b) is accepted by DE-03. Define only interfaces/inputs for trusted authenticated Actor identity and server-resolved Company context; missing/untrusted context fails closed for any protected use case. Keep authorization independently enforceable at the application boundary. No per-request Company selector. G04 host contains no protected business endpoints or business data; verify route inventory. An inert test-only seam may be designed later under controlled test policy, not a production bypass.

**Not approved:** identity provider/protocol, token or claims schema, login flow, roles, permission catalog, policy decisions for business operations, production security configuration, generic permission discovery, or any permissive production stub.

**Owner decision:** minimum Actor/Company trust contract, fail-closed rule and no-protected-endpoint limit approved by the decision record; OD-04 remains partially decided and OPEN. **Evidence before seam implementation:** cite that record and retain its exclusions. Host route checks are G04 execution evidence; operation-specific denial/non-disclosure tests precede protected features in G05–G12. **Related:** OD-04 OPEN; OD-03 remains open if routes/contracts are introduced. **Earliest blocker:** WP3 still requires separate implementation authorization; non-security WP1/WP2 may proceed after their own prerequisites.

### DE-04 — SQL Server test-target authorization and independent sequencing

**Disposition: APPROVED FOR SEQUENCING ONLY; SQL AUTHORIZATION NOT GRANTED.** Independent sequencing is accepted. No SQL target or operation is authorized. See the decision record.

**Approved constraints and sources:** ADR-002 accepts SQL Server 2025 as engineering compatibility target only; production edition/hosting/license and local Enterprise compatibility are not approved. ADR-003 accepts EF Core 10/provider defaults while schema, migration ownership and transaction strategy remain open. ADR-006 requires real SQL Server integration evidence for relational claims. G03-R2 approves an isolated disposable SQL Server database and module-owned fixture adapters for test/demo only; implementation, actual target, connection and license remain pending. Docker is not selected or required. OD-06/07/08/09/12 remain applicable.

**Options and tradeoffs:** (a) authorize local Enterprise only after license/use, edition relevance, isolation and cleanup checks: low setup friction, but Enterprise may mask edition constraints; (b) choose another specifically authorized SQL Server 2025 test service/edition (local or CI): better isolation/parity may be possible, with provisioning cost; (c) postpone SQL-dependent work while starting independent non-SQL scaffolding: delays relational evidence but avoids unsafe connection assumptions. Docker may be considered only if an engine is separately verified; it is not a prerequisite.

**Approved sequencing option:** option (c) is accepted by DE-04 for sequencing only. Non-DB G04 work is not blocked by SQL authorization once its own prerequisites and separate implementation authorization are satisfied. SQL connectivity/database/migration work remains blocked until the Project Owner/Operations owner separately authorizes a named target after license/use, isolation, access and cleanup/recovery are documented. Do not infer authorization for the local Enterprise instance from registry/service observations.

**Not approved:** SQL Enterprise/Developer/Standard/Express edition, license/use rights, production parity, local instance authorization, Docker requirement, connection credentials, database creation/deletion, schema, migration application or fixture implementation.

**Owner decision:** sequencing approved only; no SQL authorization granted. **Evidence before SQL implementation:** separate explicit target authorization, identity, license/use assessment, isolation, cleanup allowlist and recovery plan, plus applicable OD-06 decision. Actual connectivity/migration/cleanup verification occurs only in authorized G04 SQL work. **Related:** OD-01/06/07/12 and OD-08/09 retain applicable open statuses. **Earliest blocker:** WP4 SQL setup; not WP1 non-database scaffold.

## 2. OD-01 reconciliation

OD-01 currently says exact .NET/ASP.NET Core/C#, EF/provider, SQL Server, test tooling and repository/build conventions must be selected before solution scaffolding. G02 ADRs already accepted bounded major decisions: ASP.NET Core 10/.NET 10/C# 14 (ADR-001); SQL Server 2025 engineering compatibility target (ADR-002); EF Core 10 and Microsoft provider default (ADR-003); xUnit layered strategy including real SQL Server integration (ADR-006); Controllers/OpenAPI approach (ADR-004); modular monolith structure (ADR-005); React + TypeScript conditionally for later UI (ADR-007); controlled versions/reproducible builds/reviewed migrations (ADR-008). These must not be reselected in this package.

G03-R5-D2 subsequently selected .NET SDK 10.0.402, `net10.0`, C# 14, exact pin (`rollForward: disable`, `allowPrerelease: false`), Central Package Management, Locked Restore and Windows 11 Enterprise 25H2 x64 as target build host; Rider is optional and CLI is reference. This supplements rather than reselects accepted ADR majors. Still open/pending: SDK installation and target-host availability/support verification; compatibility validation; exact NuGet and xUnit runner/auxiliary versions; CI provider/runner; creation of global.json/package-policy files; and remaining build/repository details. The 2026-10-18 assessment observed SDK 10.0.100 and did not establish SDK 10.0.402 installation. OD-01 remains OPEN for residual details; this package does not edit or close the register entry.

## 3. Engineering workstream separation

### A. Non-database solution/build/architecture/test scaffolding

After the D2-selected SDK/host target is available and its support/compatibility prerequisites are addressed, using the DE-02 approved graph, and obtaining separate implementation authorization, the minimum solution skeleton, module references, application seam, non-database xUnit harness and architecture boundary tests can start without SQL authorization. Build/restore/test and architecture test results are G04 execution/exit evidence, not G03 entry evidence. CI additionally needs provider/runner selection and can keep SQL jobs disabled/pending until authorized.

### B. SQL Server connectivity, database and migrations

Separate workstream. DE-04 approved sequencing only and granted no SQL authorization. Work remains blocked until explicit target/use/license/isolation/cleanup/recovery authorization, applicable OD-06 persistence/migration decisions and separate implementation authorization. Only then may authorized execution perform connectivity, create/use the disposable database, review/apply an initial migration, or implement fixtures. OD-07 remains open until a persisted cross-module material action requires its design; G04 foundation does not resolve transaction coordination.

### C. Later feature-level physical API and security

OD-03 bindings are decided per affected feature before integration/exposure; OD-05 version/idempotency/recovery bindings before affected material command APIs. OD-04 operation authorization and Company enforcement are completed before protected use. No G04 operational endpoints or feature-level API/security behavior. G05 starts identity/Company scope and Party/Customer Relationship; G06 Product/Warehouse/fixture; G07–G11 feature sequence and G12 Checkpoint A remain as roadmap-defined.

## 4. Minimum security seam

DE-03 approves only non-exposed abstractions carrying (a) a trusted authenticated Actor identity/context and (b) server-established Company context for one Company per instance. Missing/untrusted context fails closed before protected application use. The caller cannot select Company. Authorization remains a distinct application-boundary decision; business eligibility and CP-02 approval remain separate. No provider, roles, claims schema, tokens, login flow or permissive production stub is approved. No protected business endpoint may be exposed in G04. OD-04 is partially decided and remains open; G05 protected use requires completed feature-appropriate controls and verification.

## 5. Environment choices and verification

The only environment evidence used is the dated Development Environment Assessment (2026-10-18): Windows 10 Enterprise 22H2 build 19045; ordinary Windows 10 support ended 2025-10-14 and ESU/LTSC was not checked; SDK 10.0.100 and runtimes through .NET/ASP.NET Core 10.0.0; MSBuild 18.0.2; Rider 2024.2.7 launcher with .NET 10 compatibility unverified; local SQL Server 2025 17.0.1000.7 Enterprise registry setup and running service but no database connection; Docker CLI 29.8.0 but no engine pipe. These are observations, not current support/compatibility/license/connectivity proof. D2 selects SDK 10.0.402 and Windows 11 Enterprise 25H2 x64 as targets, but neither local installation nor host availability is verified.

Approved DE-01 selections are exact SDK 10.0.402, `net10.0`, C# 14, exact pin, `rollForward: disable`, `allowPrerelease: false`, Central Package Management, Locked Restore, target Windows 11 Enterprise 25H2 x64, Rider optional and CLI reference. Still not verified/authorized: SDK installation; target host availability and OS/support state; restore/build/test compatibility; exact NuGet package versions; CI provider/runner; creation of global.json/package-management files; and any scaffold/build/CI execution. Windows 10 remains only for non-reference local work pending support verification. SQL target authorization remains a separate pending owner decision. Verification must occur only in separately authorized G04 work; no current patch or package version beyond the D2 SDK selection is inferred.

## 6. Decision and approval matrix

These dispositions are recorded by the Project Owner on 2026-10-20 in [G03-R5-G04-Entry-Decisions.md](../decisions/G03-R5-G04-Entry-Decisions.md). The decision record, not this package, is the approval evidence. No disposition authorizes implementation.

1. **DE-01 — D2 selections approved; D1 policy approval remains historical and conditional:** SDK 10.0.402, `net10.0`, C# 14, exact pin, `rollForward: disable`, `allowPrerelease: false`, Central Package Management, Locked Restore, Windows 11 Enterprise 25H2 x64 target, Rider optional/CLI reference are SELECTED. Installation, host availability/support, compatibility, package versions, CI provider/runner and implementation remain pending. OD-01 OPEN for residual work.
2. **DE-02 — APPROVED WITH BOUNDED SCOPE:** minimum graph approved; no exact project tree, schema or transaction mechanism. OD-06/07 remain open at applicable stages.
3. **DE-03 — APPROVED MINIMUM G04 SEAM:** OD-04 partially decided but remains open; no protected endpoint in G04 and no provider/login/tokens/claims/RBAC/roles/permissions/stubs approved.
4. **DE-04 — APPROVED FOR SEQUENCING ONLY:** non-SQL work is independent after own prerequisites and separate implementation authorization; SQL authorization is not granted. OD-06/12 and OD-08/09 remain open as applicable.
5. **G04 exit evidence:** build, test discovery/execution, architecture checks, CI and authorized SQL results are execution evidence, not G03 entry evidence. No result is claimed.

OD-01 remains OPEN for residual package versions, host availability/support validation, compatibility, CI/provider and implementation details; the D2 SDK/pinning/target selections themselves are recorded. OD-03 and OD-05 stay OPEN for feature-level physical API/material command bindings. OD-04 remains OPEN for full identity/authorization implementation. OD-06/07 stay OPEN for feature persistence and cross-module transaction decisions. OD-08/09/12 retain applicable OPEN status. No OD is marked CLOSED here.

## 7. G03 closure and G04 entry

| Criterion | Evidence state | Remaining action |
|---|---|---|
| G03-R1 approved slice scope | EVIDENCED per supplied instruction and charter | Retain bounded scope; no implementation implied |
| G03-R2 fixture approach | EVIDENCED as bounded approach; implementation pending | Separate SQL authorization and execution |
| G03-R3 Company/API plan | EVIDENCED as reviewed planning per instruction | OD-03/04/05 remain open |
| G03-R4 engineering readiness plan | VERIFIED as planning evidence per instruction | Human review of this decision package; G03 still not closed |
| DE-01 concrete selection | SELECTED by D2; provisioning/validation pending | SDK 10.0.402, `net10.0`, C# 14, exact pin, `sdk.rollForward: disable`, `sdk.allowPrerelease: false`, Central Package Management, Locked Restore, Windows 11 Enterprise 25H2 x64 target; Rider optional/CLI reference. Installation, target availability/support, compatibility, exact package versions and CI provider/runner pending; OD-01 OPEN for residual work |
| DE-02 solution graph | APPROVED WITH BOUNDED SCOPE | Exact tree unapproved; scaffold requires separate implementation authorization |
| DE-03 minimum seam | APPROVED; OD-04 PARTIALLY DECIDED / OPEN | Non-exposed G04 seam only; separate implementation authorization; no protected endpoint |
| DE-04 sequencing | APPROVED FOR SEQUENCING ONLY | Non-SQL work may proceed after own prerequisites/authorization; SQL blocked pending explicit authorization |
| Build/test/CI/architecture results | G04 EXECUTION EVIDENCE NOT YET DUE | Run after implementation authorization; report actual results, including pending checks |
| Connectivity/migration/cleanup evidence | SQL G04 EXECUTION EVIDENCE NOT YET DUE and blocked | Run only after SQL authorization, OD-06 minimum and safe isolation plan |
| G03 overall closure | OPEN / NOT CLOSED | Independent review of all G03 artifacts and explicit gate disposition |

DE-01 selection is complete as recorded in D2, but SDK 10.0.402 installation, Windows 11 Enterprise 25H2 x64 availability/support checks and build compatibility remain pending. After these affected prerequisites, using the DE-02 approved graph, and obtaining separate implementation authorization, non-database WP1/WP2 may start. CI additionally waits for provider/runner selection. WP3 may implement only the DE-03 non-exposed seam after separate authorization; OD-04 remains open and no protected endpoint may be exposed. SQL WP4 remains independently blocked until explicit target/license/use/isolation/cleanup/recovery authorization and applicable OD-06 decisions. G04 exit requires executed evidence. G05 identity/Company scope and Party/Customer Relationship remains next; G06–G12 order is unchanged.

**Stop for independent human review.** DE-01's latest controlling disposition is the 2026-10-20 G03-R5-D2 amendment; D1's historical conditional approval is preserved. DE-02/03/04 remain as bounded in the original decision record. G03 remains OPEN, G04 implementation is NOT authorized, applicable ODs remain open, and SDK/host validation and SQL authorization are not claimed.
