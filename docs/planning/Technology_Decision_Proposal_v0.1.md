# Technology Decision Proposal v0.1

**Assessment date:** 2026-10-18
**Status:** PROPOSAL ONLY — none of these recommendations is APPROVED or authorizes implementation.
**Scope:** Engineering technology candidates for Hamgam ERP MVP. Business semantics, approved module ownership, API/UI meaning, and explicit deferred boundaries remain controlled by the nine baseline sources and GOV-001.

## Executive recommendation

Use .NET 10 LTS / C# 14 with SQL Server 2025 as the proposed compatibility target, EF Core 10 with Microsoft's SQL Server provider as the default persistence approach, and a Domain-aligned Modular Monolith organized around owner modules and application-level orchestration. Prefer React + TypeScript for the Persian RTL operational UI, subject to a focused RTL/accessibility prototype. Use ASP.NET Core's built-in OpenAPI document generation only to document a separately approved physical binding; it does not define that binding.

These remain proposals. The host has older .NET 10 servicing bits and Windows 10 22H2, whose ordinary support ended. Local SQL is SQL Server 2025 Enterprise, not a production decision. Docker is not currently usable. Production hosting, SQL edition/licensing, authentication/authorization, persistence/transaction details, API wire contract and deployment remain open.

**Authority:** GOV-001 and Constitution §§I–VIII control semantics and source classification. Technical Architecture is approved but technology-neutral (Technical Architecture §§1, 8, 10–18, 25, 29, 32–34). API v0.1 is approved only as a transport-agnostic semantic contract (API §§1, 4–5, 14–18); UI v0.1 is issued from approved decisions but is not an implemented UI (UI header, §§1, 8–9, 24–26). The Implementation Plan is proposed, not authority for new business rules. No recommendation promotes Proposed/Deferred material.

## Compatibility facts checked for this proposal

- .NET 10 is LTS through 2028-11-15; EF Core 10 is LTS through 2028-11-10 and requires .NET 10. The official .NET downloads page lists SDK 10.0.402 released 2026-10-13; this machine reports 10.0.100. [.NET lifecycle](https://learn.microsoft.com/en-us/lifecycle/products/microsoft-net-and-net-core), [EF Core 10](https://learn.microsoft.com/en-us/ef/core/what-is-new/ef-core-10.0/whatsnew), [.NET downloads](https://dotnet.microsoft.com/en-us/download).
- Microsoft's EF SQL Server provider is listed for EF Core 10 and SQL Server 2012 onwards; provider majors typically do not work across EF major versions. [Provider compatibility](https://learn.microsoft.com/en-us/ef/core/providers/), [SQL Server provider](https://learn.microsoft.com/en-us/ef/core/providers/sql-server/).
- SQL Server 2025 (17.x) support began 2025-11-18; mainstream support ends 2031-01-07 and extended support 2036-01-07. Windows 10 is in the SQL compatibility matrix, but this host's Windows 10 22H2 ordinary support ended 2025-10-14. [SQL Server lifecycle](https://learn.microsoft.com/en-us/lifecycle/products/sql-server-2025), [SQL/Windows compatibility](https://learn.microsoft.com/en-us/troubleshoot/sql/database-engine/install/windows/use-sql-server-in-windows), [Windows 10 end of support](https://learn.microsoft.com/en-us/lifecycle/announcements/windows-10-22h2-end-of-support-update).
- SQL Server 2025 offers Enterprise Developer and Standard Developer editions for dev/test; Developer is not licensed for production. Express has edition limits (2025 Express max relational database 50 GB and lower compute/memory limits). [Editions and limits](https://learn.microsoft.com/en-us/sql/sql-server/editions-and-components-of-sql-server-latest), [licensing guidance](https://www.microsoft.com/licensing/guidance/SQL).
- ASP.NET Core .NET 10 provides OpenAPI 3.1 document generation at runtime/build time. The built-in package does not include an interactive visualizer. [OpenAPI overview](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/openapi/overview?view=aspnetcore-10.0), [generation](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/minimal-apis/openapi?view=aspnetcore-10.0).
- React documents TypeScript support; Node.js 24 is listed as LTS for this assessment date. Blazor offers .NET localization/globalization support, but client-side culture, RTL, keyboard and accessibility behavior still require validation against Hamgam's requirements. [React TypeScript](https://react.dev/learn/typescript), [Node releases](https://nodejs.org/en/about/previous-releases), [Blazor localization](https://learn.microsoft.com/en-us/aspnet/core/blazor/globalization-localization?view=aspnetcore-10.0).

## Proposed decisions

### TDP-001 — Runtime, framework and language

- **Status:** PROPOSED, not APPROVED.
- **Context/source:** Constitution Technology prefers ASP.NET Core/C# but does not select them. Technical Architecture §§1, 8, 32–33 leaves language/framework open. Need a supported and locally buildable foundation.
- **Options:** .NET 10 LTS/C# 14; .NET 11 preview/RC; another supported platform. A preview is unsuitable for MVP foundation; older lines have shorter remaining support.
- **Recommendation:** .NET 10 LTS, ASP.NET Core 10, C# 14; pin an agreed SDK servicing band and use current .NET 10 patches. Installed SDK is 10.0.100; current official download entry is 10.0.402.
- **Advantages:** Long support runway, EF Core 10 alignment, local SDK/runtime exists, coherent backend toolchain.
- **Disadvantages:** Servicing updates remain necessary; support horizon is shorter than SQL Server 2025's; current host OS support is a risk.
- **Consequences/risks:** Stay within .NET 10 servicing and revisit before 2028 support end. This preference is not an approval.
- **Verification:** Verify current SDK, Rider compatibility, clean restore/build in CI on a supported OS, and Windows host support.
- **Related open decisions:** OD-01, OD-11.

### TDP-002 — SQL Server version and edition strategy

- **Status:** PROPOSED, not APPROVED.
- **Context/source:** SQL Server is a preference. Architecture §§15–18 requires module-owned persistence and atomic material actions, but does not choose DBMS/version/edition; §§29, 33 leave deployment/database details open.
- **Options:** SQL Server 2025; SQL Server 2022; Express/LocalDB for smoke tests; later engine after maturity evidence. 2022 has a longer established ecosystem but shorter support horizon; Express/LocalDB has capacity and feature constraints.
- **Recommendation:** SQL Server 2025 (17.x) as proposed compatibility target. Prefer SQL Server 2025 Standard Developer for local automated tests when production is expected to use Standard; Enterprise Developer only when an approved Enterprise feature needs testing. Use SQL Server Standard as provisional production compatibility baseline, not an edition/license approval. Reassess production edition, hosting and NFR before release.
- **Advantages:** Support through 2036; current local engine is 17.x; Standard Developer permits testing Standard feature behavior without production licensing.
- **Disadvantages:** Recent major release; local engine is Enterprise and can hide Standard limits; production licensing/HA needs remain open.
- **Consequences/risks:** CI must test against the selected production-compatible version and edition limits. Avoid 2025-only features until explicitly accepted. Never use Developer in production.
- **Verification:** Confirm local installation license/use policy; provision isolated test DB only after authorization; verify Standard Developer availability in CI; decide production edition/hosting from approved NFR/licensing.
- **Related open decisions:** OD-01, OD-06, OD-07, OD-11, OD-12.

### TDP-003 — Persistence provider and data access

- **Status:** PROPOSED, not APPROVED.
- **Context/source:** Architecture §§14–18, 32 requires exclusive logical ownership, module-owned namespaces/migrations, immutable facts/snapshots, action-time revalidation and atomic material outcomes. ORM/schema/transaction implementation remain deferred (Architecture §§32–33; Plan IR-01/02).
- **Options:** EF Core 10 Microsoft SQL Server provider; direct ADO.NET; Dapper for SQL-first queries; mixed approach. EF provider supports SQL Server and EF 10; provider majors should align. Direct SQL can help bounded performance-sensitive reads but raises mapping/ownership burden.
- **Recommendation:** EF Core 10 plus Microsoft.EntityFrameworkCore.SqlServer 10.0.x as default persistence approach; separate owner-module persistence contexts/namespaces, with no shared repositories. Raw SQL/Dapper only as a documented, measured exception for bounded queries—not a second write path.
- **Advantages:** Typed mapping, explicit query/update code, migrations and ecosystem alignment.
- **Disadvantages:** ORM/migrations can obscure query behavior; multiple contexts complicate one application unit of work; project boundaries alone do not enforce ownership.
- **Consequences/risks:** A design spike must prove one atomic cross-module outcome via owner contracts on a shared physical SQL Server database without cross-module SQL/repository access. Do not collapse into a shared domain model/DbContext. Avoid EF InMemory for relational/transaction claims.
- **Verification:** Prototype rollback/failure, optimistic concurrency, module schema/migration ownership, snapshot preservation, SQL compatibility and boundary tests after approval.
- **Related open decisions:** OD-01, OD-06, OD-07, OD-17.

### TDP-004 — ASP.NET Core API style and OpenAPI

- **Status:** PROPOSED, not APPROVED.
- **Context/source:** API §§1–6, 14–18 defines transport-agnostic logical operations, named material commands, typed outcomes/errors, Company scope, expected versions, idempotency and contract evolution. It explicitly leaves routes, HTTP methods, JSON fields, status codes and token format open. UI G-01/G-02 depend on later binding.
- **Options:** ASP.NET Core controllers; Minimal APIs; hybrid composition; contract-first OpenAPI authoring. Controllers provide explicit endpoint metadata; Minimal APIs are concise and supported by built-in generation. Either must preserve semantics.
- **Recommendation:** ASP.NET Core 10 HTTP API with controller-based resource/action endpoints as the proposed default. Generate OpenAPI 3.1 using Microsoft.AspNetCore.OpenApi after a separate wire binding is approved. Do not require one endpoint per logical operation or publish route/schema as approved here. Add a separate visualizer/client generator only if workflow needs justify it.
- **Advantages:** First-party OpenAPI generation, typed endpoint/result patterns, adapter separation, contract diffing for API-D032 compatibility.
- **Disadvantages:** Generated schemas are not automatically the approved contract; source names can leak into schema; controllers add ceremony.
- **Consequences/risks:** All endpoints invoke application use cases only. Same-key replay, different-request conflict, unknown outcome, error categories, Company references and expected-version semantics must be encoded in the later binding—not invented in endpoints.
- **Verification:** Approve resource/command/query paths, schemas, null/optional semantics, errors, version notation and token placement before relevant operation; run consumer/provider and compatibility tests.
- **Related open decisions:** OD-03, OD-04, OD-05, OD-13; UI G-01/G-02/G-03.

### TDP-005 — Modular Monolith solution/project boundaries

- **Status:** PROPOSED, not APPROVED.
- **Context/source:** Constitution Principle II; Architecture §§8–15, 18; module ownership is detailed in Architecture §11. Shipment and Delivery are capabilities within Fulfillment.
- **Options:** One project with namespaces; project boundaries per modules/layers; service/deployment per module; broad shared kernel. Namespace-only boundaries are easy to violate; microservices add distributed complexity and are not approved; broad shared kernel risks a god module.
- **Recommendation:** One deployable host and one solution with compile-time projects/contracts organized around Party, Product, Sales, Fulfillment (including Shipment/Delivery), Inventory, minimal Foundation capabilities, application coordination, API host and separate test projects. Keep module internals private and expose explicit contracts. Add finer layer projects only where needed to enforce dependencies.
- **Advantages:** Ownership and acyclic dependency rules can be tested without network/service boundaries; one deployable unit; extraction remains possible without being selected.
- **Disadvantages:** More solution/build configuration; cross-module atomic actions require disciplined coordinator/persistence integration.
- **Consequences/risks:** No cross-module SQL, repository references or downstream writes. No generic ERPProcess, workflow designer, task, document CRUD or deferred feature. One Company per instance remains.
- **Verification:** Architecture dependency graph tests, module contract review, no persistence leakage, and explicit confirmation Fulfillment owns Shipment/Delivery/linked-document semantics.
- **Related open decisions:** OD-01, OD-06, OD-07, OD-08, OD-09, OD-10.

### TDP-006 — Testing and evidence strategy

- **Status:** PROPOSED, not APPROVED.
- **Context/source:** Constitution Principle VII; Architecture §31; API §§1, 5, 16–18; Plan §9 require evidence for invariants, contracts, atomicity, concurrency, idempotency, recovery, Company scope and semantic separation.
- **Options:** Unit-only; layered tests with real SQL Server integration; mock-heavy modules; Docker-only integration; SQL Server Testcontainers; browser-only end-to-end.
- **Recommendation:** Layer tests: (1) domain unit tests for owner invariants/lifecycles/quantities/snapshots; (2) module/application tests for contracts and action-time validation; (3) architecture tests for acyclic dependencies, ownership and forbidden persistence references; (4) SQL Server integration tests for atomic commit, rollback/fault injection, concurrency, idempotency and migrations; (5) API contract tests against approved OpenAPI including errors/version/replay/Company boundaries; (6) focused browser E2E/accessibility tests for high-risk flows. Use a relational provider for relational claims, not EF InMemory.
- **Advantages:** Risk evidence from domain through real database/browser boundaries; failures can be localized.
- **Disadvantages:** SQL/browser tests are slower and need managed resources; fault-injection and parallel tests require isolation; Docker is unavailable currently.
- **Consequences/risks:** Current SQL Server is Enterprise 2025 and cannot establish Standard compatibility. Use approved local SQL or CI SQL service; Testcontainers only after Docker works. Tests remain unrun until actually executed.
- **Verification:** Select test framework/tool versions; authorized disposable DB; verify isolation/parallel safety; run negative/failure cases; decide browser/accessibility automation.
- **Related open decisions:** OD-01, OD-05, OD-06, OD-07, OD-11, OD-13.

### TDP-007 — Frontend framework

- **Status:** PROPOSED, not APPROVED.
- **Context/source:** Constitution Principle VIII; UI §§3–9, 18–23, 24–26 requires Persian RTL, 27 conceptual screen families, complex operational actions, honest errors/unknown outcomes, keyboard support and non-color-only critical feedback. Screen IDs are view families, not a one-screen-per-route mandate. Framework/component/routing/styling remain open (UI §24; G-05/G-06).
- **Options:** React + TypeScript; Blazor Web App; server-rendered Razor/MVC; hybrid. React+TS separates client/API contracts and has a broad browser ecosystem (judgment); Blazor shares the .NET component toolchain and has .NET localization support. Both need RTL/accessibility validation.
- **Recommendation:** React + TypeScript as a separately built UI client consuming approved API contracts; do not select Next.js or a component library yet. Implement reusable domain/actor view families for the conceptual UI-SCRs, not 27 independent pages. This is an engineering recommendation, not an approved UI decision. [React TypeScript guide](https://react.dev/learn/typescript).
- **Advantages:** Clear UI/API boundary; eventual typed client generation; component composition suits shared actions and history views.
- **Disadvantages:** Separate TypeScript/dependency supply chain; no automatic shared C# types; RTL quality varies by component and needs a prototype.
- **Consequences/risks:** UI only invokes published application use cases via API. Prototype a complex form/action, validation blockers, keyboard focus, unknown outcome recovery and historical snapshot context. Domain values remain locale-independent. No deferred workflow/service/RBAC behavior is approved.
- **Verification:** Compare React+TS and Blazor on representative screens for Persian shaping/direction, mixed LTR IDs/numbers, dates/numbers, accessible labels, keyboard, validation summaries and supported viewports; evaluate with actual team.
- **Related open decisions:** OD-02, OD-03, OD-04, OD-14, OD-15; UI G-01, G-03–G-06, G-08.

### TDP-008 — Build, dependencies, migrations and local database

- **Status:** PROPOSED, not APPROVED.
- **Context/source:** Plan §4 WP-01 and §9 propose repo/build/CI; Architecture §§15–16, 32–33 require module-owned persistence but do not select migration policy. Reproducible builds and safe schema evolution are required.
- **Options:** Unpinned latest tools; pinned SDK/dependencies and CI checks; automatic production startup migrations; reviewed migration artifacts applied as a release step.
- **Recommendation:** Pin an agreed .NET 10 SDK version/band; enforce format/analyzer and deterministic restore checks. If React is accepted, pin supported Node LTS and commit npm lockfile/use npm ci. Centralize .NET package versions and enable dependency auditing. Keep CI vendor open. Assign EF migration ownership by module/schema, review generated SQL, apply explicitly as release step; never auto-apply production migrations at app startup. Local DBs are disposable dev/test data only.
- **Advantages:** Repeatable build, controlled package updates, migration review and fewer accidental schema changes.
- **Disadvantages:** Tool updates need maintenance; per-module migration orchestration can complicate ordering; CI provider remains open.
- **Consequences/risks:** No secrets in source, committed .env files, logs or fixtures. CI and secret-store choices remain open. Do not let seed data imply Party/Stock operational bootstrap policy.
- **Verification:** Supported CI OS/toolchain; clean restore/format/test; dependency audit/license policy; migration ordering and rollback/recovery; empty/upgrade database tests; align SQL edition with production target.
- **Related open decisions:** OD-01, OD-06, OD-07, OD-08, OD-09, OD-11, OD-12.

### TDP-009 — Security and environment baseline

- **Status:** PROPOSED, not APPROVED.
- **Context/source:** Architecture §§25–26, 32–34 and API §§2–5, 12, 14 distinguish Authentication, Authorization, Approval and business eligibility; require server-established single-Company scope, owner validation and separate business/security/operational history. Detailed RBAC/deployment are open.
- **Options:** Defer security; local-only identity; define an identity boundary and per-operation authorization before exposure; add generic permission engine. A generic engine is not approved.
- **Recommendation:** Set a narrow identity boundary and explicit authorization enforcement before protected endpoints. Keep Authentication, Authorization, Approval and Business Action distinct. Resolve actor and Company server-side; never accept caller-selected Company scope. OIDC-compatible provider may be evaluated after requirements/hosting review; no provider, role matrix or detailed RBAC selected. Use managed secret storage, least privilege, TLS, separate security audit from Business History, and redact credentials/PII from logs.
- **Advantages:** Protects Company isolation and material actions from the first slice; preserves replaceable identity integration.
- **Disadvantages:** Real authorization needs a later approved identity/permission matrix; a local stub can be mistaken for production security.
- **Consequences/risks:** No production secrets or real customer data on this host until Windows support state, SQL use/license and credential controls are resolved. Do not invent permission catalogs or APIs.
- **Verification:** Approve actor identity/Company resolution, threat model, operation authorization matrix, secret store, audit/log policy, transport security, dependency scans and production OS; test cross-Company refs and unauthorized requests.
- **Related open decisions:** OD-04, OD-11, OD-12; UI G-03.

## Gate timing — proposal

The provided source set does not define formal gates named G03 or G04. This mapping is provisional and requires owner confirmation; it does not revise Implementation Plan Checkpoint A/B.

| Needed by | Resolve | Why |
|---|---|---|
| Before G03 foundation baseline / solution skeleton | TDP-001 runtime; TDP-002 SQL version and nonproduction edition policy; TDP-003 persistence direction/ownership; TDP-005 module boundaries; TDP-006 test layers/tool candidates; TDP-008 build/dependency baseline; TDP-007 if UI scaffold is included. | Reversal is costly; Plan WP-01 proposes repo/build/CI/module skeleton/architecture tests. All remain proposals until accepted. |
| Before G04 first implementable API/UI slice | Bind physical routes/fields/errors/version/idempotency for that slice; settle TDP-004 wire/OpenAPI process; actor/Company authorization boundary in TDP-009; prove TDP-003 atomic persistence path and TDP-007 RTL/accessibility if UI included. | Semantic API/UI sources do not define physical binding. Material actions require testable action-time checks and atomic outcomes. |
| Defer to dependent feature/release gate | Production edition/hosting/HA and NFR; detailed EF mapping/migrations by module; identity provider/detailed RBAC before real users; event publication provider/recovery before selected external events; locale/date/device/a11y thresholds before support claims; Party/stock bootstrap before operational setup; partial reservation before that feature; CP-02 allowlist before use; mixed Good/Service behavior remains unavailable pending business decision. | These are dependency-specific; unrelated work need not be blocked. Deferral never authorizes unspecified behavior. |

**Gate caution:** G03/G04 are not defined in the cited documents. The proposal provisionally interprets them as foundation/spec readiness and first implementable slice readiness. Confirm actual gate definitions before treating this as process policy.

## Consistency and safety review

| Constraint | Assessment |
|---|---|
| Domain-aligned Modular Monolith and module ownership | Preserved: one deployable application; Party, Product, Sales, Fulfillment and Inventory own logical state; Shipment/Delivery stay in Fulfillment; application coordination uses published module contracts. No microservices, cross-module SQL or repository access proposed. |
| Strong consistency and history | Preserved: material action effects form one atomic business result; owner invariants remain with owner; immutable facts and purpose-specific snapshots persist; no Full Event Sourcing. |
| Action-time validation | Preserved: revalidate current authoritative facts, configuration, approval preconditions, quantities, Company scope and owner invariants before commit. Readiness/projections stay advisory. |
| Company/security | Preserved: one Company per instance; context server-resolved; cross-Company refs rejected; auth differs from workflow approval/business validation. Identity/RBAC remain open. |
| Idempotency/concurrency/versioning | Semantic safeguards preserved; tokens, transport, replay retention and unknown-outcome recovery remain open before affected actions. |
| API contract | No route, HTTP method, JSON schema, status code, token format or one-operation-one-endpoint binding is approved here. OpenAPI documents a later approved wire contract only. |
| Persian RTL / locale-independent core | Preserved as a requirement; React remains a proposal. Validate RTL, keyboard, non-color feedback and mixed-direction fields. Domain quantity/currency/time semantics remain locale independent. |
| GOV-001 / deferred boundaries | All recommendations remain PROPOSED; no Draft/Proposed/Deferred content promoted. Service fulfillment, mixed Good/Service completion, generic workflow/RBAC, returns/reversals and deferred scope stay unavailable absent explicit approval. |

## Unresolved issues before approval

1. Project Owner must accept, revise or reject each TDP; no selection is made by this proposal.
2. Confirm Windows 10 ESU/LTSC status or use a supported host before secrets or production data.
3. Confirm SQL Server 2025 Enterprise use/license policy. Choose production edition/hosting/NFR and a compatible test target.
4. Update .NET SDK/runtime servicing and verify Rider 2024.2.7 with .NET 10.
5. Docker engine unavailable; decide approved host SQL or verified container/CI SQL service.
6. G03/G04 definitions are absent from reviewed sources; validate the provisional mapping.
7. Resolve OD-03/04/05 before physical APIs/protected material actions; OD-06/07 before persisted cross-module actions; OD-08/09 before operational data setup.
8. Keep other Open Decision Register items as future gates; this is not evidence of implementation or passing tests.

## Sources

Project: AGENTS.md; Constitution §§I–VIII and Baseline Boundaries; GOV-001 §§1–3; Technical Architecture §§1, 8–18, 25, 29, 32–34; API §§1–6, 12–18; UI header and §§3–9, 18–26; Specification Index; Open Decision Register; Implementation Plan §§3–5, 8–10, 13–14.

External compatibility sources: [.NET lifecycle](https://learn.microsoft.com/en-us/lifecycle/products/microsoft-net-and-net-core), [EF Core 10](https://learn.microsoft.com/en-us/ef/core/what-is-new/ef-core-10.0/whatsnew), [EF provider compatibility](https://learn.microsoft.com/en-us/ef/core/providers/), [SQL Server provider](https://learn.microsoft.com/en-us/ef/core/providers/sql-server/), [SQL Server 2025 lifecycle](https://learn.microsoft.com/en-us/lifecycle/products/sql-server-2025), [SQL Server editions](https://learn.microsoft.com/en-us/sql/sql-server/editions-and-components-of-sql-server-latest), [SQL licensing](https://www.microsoft.com/licensing/guidance/SQL), [ASP.NET Core OpenAPI](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/openapi/overview?view=aspnetcore-10.0), [React TypeScript](https://react.dev/learn/typescript), [Node release schedule](https://nodejs.org/en/about/previous-releases), [Windows 10 support](https://learn.microsoft.com/en-us/lifecycle/announcements/windows-10-22h2-end-of-support-update).

