# G03-R5 — G04 Entry Decisions

**Decision date:** 2026-10-20  
**Decision authority:** Hamgam ERP Project Owner  
**Approval provenance:** Explicit Project Owner decision in the project conversation dated 2026-10-20, recorded here as repository evidence. No external signature is claimed.  
**Status:** Owner decisions recorded; bounded scope and conditions below control. This record does not close G03 or authorize G04 implementation.

## Context and controlling sources

The Project Owner reviewed the G03-R5 G04 Entry Decision Package. This record captures the exact bounded dispositions. Interpret them under GOV-001, the Constitution and accepted ADRs. It does not amend the Open Decision Register, ADRs, roadmap, or controlled baseline. G03 overall remains OPEN pending final exit review. G04 implementation is NOT authorized by this record; separate implementation authorization is required.

## Decisions

### DE-01 — SDK servicing, version pinning and supported build host

**Disposition: CONDITIONAL.** Approve the controlled SDK pinning policy in principle only. The exact .NET 10 SDK servicing patch/band, roll-forward settings, package versions and supported build host are NOT selected or approved. No SDK install/update or scaffold is authorized.

This is consistent with ADR-001's accepted .NET 10 LTS, ASP.NET Core 10 and C# 14 baseline, and ADR-008's accepted controlled-version/reproducible-build policy. It does not reselect those majors. OD-01 remains OPEN pending concrete SDK/host and associated build-policy selections. Dated environment observations do not establish current SDK servicing or host support. Resolve the exact selections and record verification before affected G04 build/scaffold work.

### DE-02 — Minimum Modular Monolith solution structure

**Disposition: APPROVED WITH BOUNDED SCOPE.** Accept the bounded domain-aligned Modular Monolith graph: Party, Product, Sales, Fulfillment and Inventory; minimal Foundation; Application orchestration; API Host; module-owned infrastructure adapters; and testing boundaries.

This accepts the logical structure required by ADR-005 and Technical Architecture. It approves no exact project tree, assembly/file names, persistence schema, migration implementation, database topology or transaction mechanism. Exclusive logical write ownership and contract-only cross-domain coordination remain mandatory. OD-06 remains OPEN for detailed persistence/migration decisions; OD-07 remains OPEN for transaction/coordinator decisions before affected persisted cross-module material actions.

### DE-03 — Minimum trusted Actor/Company security seam

**Disposition: APPROVED MINIMUM G04 SEAM; OD-04 PARTIALLY DECIDED BUT REMAINS OPEN.** Accept minimum trusted Actor context, server-established single-Company context, fail-closed behavior, a use-case-level authorization seam, and NO protected business endpoints during G04.

This is a partial bounded OD-04 decision consistent with ADR-009. It does not close OD-04 or approve an identity provider, login flow, tokens, claims format, RBAC, roles, permissions, field-level policy, production security configuration or permissive stub. Protected use requires further approved controls before exposure. G04 implementation remains unauthorized by this record.

### DE-04 — SQL target authorization and sequencing

**Disposition: APPROVED FOR SEQUENCING ONLY; SQL AUTHORIZATION NOT GRANTED.** Non-SQL scaffolding can proceed independently of SQL Server authorization once its own prerequisites and separate implementation authorization are satisfied.

SQL connections, database creation, migrations and fixture implementation remain BLOCKED pending explicit authorization of a named target, license/use, isolation, cleanup/recovery, and applicable OD-06 decisions. No local SQL Server Enterprise instance is authorized by implication. This decision does not select an edition, hosting model, credentials or Docker requirement. OD-12 remains OPEN for applicable environment/operational decisions; OD-08/OD-09 remain OPEN for operational Party and opening-stock setup.

## Decision mapping and dependency gates

| Decision | Authority/related ADRs | Open decisions and next blocking point |
|---|---|---|
| DE-01 Conditional | ADR-001, ADR-008 | OD-01 OPEN until exact SDK/host/build-policy selections; before scaffold/build relying on those selections |
| DE-02 Approved with bounded scope | ADR-005; ADR-003 for persistence exclusions | OD-01 remains OPEN for toolchain; OD-06 before persistence/migrations; OD-07 before affected persisted cross-module material action |
| DE-03 Approved minimum seam only | ADR-009 | OD-04 remains OPEN for full identity/authorization; minimum seam accepted for non-exposed G04 scaffolding, but no protected endpoint in G04 |
| DE-04 Sequencing only | ADR-002, ADR-003, ADR-006, ADR-008 | OD-06 and explicit SQL target/license/use/isolation/cleanup/recovery approval before SQL connection/database/migration/fixture work; OD-12 as applicable |

G04 work package boundaries:

- **WP1/WP2 non-SQL solution, build, architecture and test scaffolding:** may be considered only after DE-01's remaining exact SDK/host prerequisites are resolved and separate implementation authorization is given. DE-02 graph is approved within scope. G04 build/test/architecture outcomes are execution/exit evidence, not prior G03 evidence.
- **WP3 non-exposed API/security seam:** minimum DE-03 boundary is accepted, but implementation still requires separate authorization and must expose no protected business endpoints. Full OD-04 remains open.
- **WP4 SQL connectivity, disposable database, migrations and fixtures:** blocked until a named target and use/license, isolation, cleanup/recovery and applicable OD-06 decisions are explicitly approved, plus separate implementation authorization. DE-04 grants sequencing only.

## Exclusions and retained open status

OD-01 remains OPEN pending SDK patch/band, roll-forward, package and supported-host decisions. OD-04 remains OPEN for full identity and authorization implementation. OD-03 and OD-05 remain OPEN for feature-specific physical API and material-command contracts. OD-06 and OD-07 remain OPEN for detailed persistence/migration and cross-module transaction decisions at their applicable stages. OD-08 and OD-09 remain OPEN for operational Party and opening-stock setup. OD-12 remains OPEN for environment/deployment operations as applicable. No OD is marked CLOSED by this record.

No protected business endpoint or API binding is approved. No SQL target or local Enterprise use is authorized; actual SQL operations remain pending. No code, project, build, test, SDK update, database operation, migration, endpoint or CI workflow is approved. G03 remains OPEN. G04 implementation is NOT authorized by this record.

**Review/next action:** retain this record as evidence of the bounded Project Owner decisions. Reconcile the planning package and, separately, the OD register only after its own review. The responsible human authority determines G03 closure and grants any subsequent implementation authorization.

## Amendment — G03-R5-D2: Concrete SDK and Build Host Selection

**Decision date:** 2026-10-20  
**Decision authority:** Hamgam ERP Project Owner  
**Approval provenance:** Explicit Project Owner approval of option A in the project conversation dated 2026-10-20, recorded here as repository evidence. No external signature is claimed.  
**Status:** Concrete DE-01 selection approved; provisioning, validation and implementation remain pending.

This amendment preserves the historical D1 conditional decision above. D1 approved the controlled pinning policy in principle while leaving the concrete choices unresolved. D2 is the later controlling disposition for those specific DE-01 selections; it does not retroactively alter D1 provenance or authorize implementation.

### Approved selections

- .NET SDK: **exactly 10.0.402**.
- Target Framework: **`net10.0`**.
- Language: **C# 14**.
- `global.json` SDK pin: exact SDK **10.0.402**; `sdk.rollForward`: **`disable`**; `sdk.allowPrerelease`: **`false`**.
- Package management: **Central Package Management** policy and **Locked Restore** policy.
- Official target build host: **Windows 11 Enterprise 25H2 x64**.
- Rider: **optional**; CLI is the **reference build path**.
- Existing Windows 10 host: may be used only for **non-reference local work pending support verification**; it is not the approved official build host.

### Limits and outstanding work

The selection is not evidence that SDK 10.0.402 is installed locally. The assessment dated 2026-10-18 observed SDK 10.0.100; no later installation check is represented here. Windows 11 Enterprise 25H2 x64 is the approved target, not a verified available host. OS/support checks, SDK provisioning, compatibility validation, global.json or package-policy file creation, restore/build/test, CI setup and project scaffolding remain pending and unauthorized by this record. Exact NuGet package versions, compatibility evidence and CI provider/runner remain open.

OD-01 remains OPEN for residual build/tooling/package/CI work and evidence; its status is not changed in the register by this amendment. DE-02, DE-03 and DE-04 remain unchanged. OD-04 remains OPEN for full identity/authorization implementation despite acceptance of the minimum G04 seam. No protected endpoint is approved. SQL target authorization and all SQL work remain separately blocked and unauthorized, including any use of the local Enterprise instance.

G03 remains OPEN pending final exit review. G04 implementation remains NOT AUTHORIZED. This amendment approves selections only; it does not authorize installation, file creation, scaffolding, build/test, CI configuration, database connection/creation, migrations or fixture implementation.
