# G05-PERSIST-01A hardening evidence

## G05-PERSIST-01D Party migration history

Owner selected Party-owned `party.__EFMigrationsHistory`. The design-time factory uses that setting; no runtime Host configuration was added. `migrations list --no-connect` exited 0 and discovered `20261106130955_InitialPartyRelationship` without applied-state inspection. `migrations has-pending-model-changes` exited 0 with no changes. Offline forward and idempotent scripts exited 0 and are `migration-party-history.sql` and `migration-party-history-idempotent.sql`; both create schema before Party history and were not executed. The prior `migration-candidate.sql` remains historical. Migration source and identifier are unchanged.

On Windows 10 non-reference: locked solution restore exit 0 with NU1900; solution build exit 0, 1 NU1900 warning, 0 errors; architecture tests exit 0, 6 passed; G05 locked restore exit 0; G05 tests exit 0, 23 passed, 11 skipped, 34 total; discovery exit 0. NU1900 means incomplete vulnerability-audit coverage; independent dependency/security review remains pending. `git diff --check` exit 0 for tracked changes; untracked files inspected via full status. No SQL connection or migration application occurred.

Gaps: database key validity checks, history update/delete permissions and destructive rollback review, runtime-history configuration, existing-history reconciliation, real target fixture/cleanup with explicit approval, actual SQL tests, target/license/reference-host validation and independent review remain open. No connection-string or environment-variable can activate the current fixture: both OpenFixture overloads unconditionally throw. G04 remains UNACCEPTED; formal G05 entry unauthorized.

## G05-PERSIST-01C migration and test readiness

HEAD 9ae1039373cad69605a389f4f80e0e9798be1f22; SDK 10.0.403, local EF 10.0.14, EF SQL Server 10.0.14, nine solution projects, Host 503 intact. Windows 10 is non-reference. Read-only service inspection found MSSQLSERVER stopped; no SQL connection was attempted and it is not an authorized target.

Offline `dotnet tool run dotnet-ef migrations has-pending-model-changes --project src/Modules/Party/Hamgam.Party/Hamgam.Party.csproj --startup-project src/Modules/Party/Hamgam.Party/Hamgam.Party.csproj --context PartyDbContext --no-build` exited 0, no model changes. `dotnet tool run dotnet-ef migrations script 0 20261106130955_InitialPartyRelationship --project src/Modules/Party/Hamgam.Party/Hamgam.Party.csproj --startup-project src/Modules/Party/Hamgam.Party/Hamgam.Party.csproj --context PartyDbContext --no-build --output specs/work-items/G05-PERSIST-01/migration-candidate.sql` exited 0; script is unexecuted. Default-schema EF migration history, malformed binary keys, direct-SQL history protection and destructive Down require decisions; see plan.md and runbook.

Locked solution restore exit 0 with NU1900; solution build exit 0, 1 NU1900 warning, 0 errors; architecture tests exit 0, 6 passed; G05 locked restore exit 0; G05 tests exit 0, 23 passed and 11 skipped (34 total); discovery exit 0, 34 listed. NU1900 means vulnerability audit incomplete. All SQL tests remain skipped and fixture methods throw before connection. Exact SQL errors, parallel overlap, injected failure, migration rebuild, cleanup and schema behavior remain unverified. `git diff --check` exit 0 for tracked changes; untracked artifacts reviewed separately.

This turn added `migration-candidate.sql` and `sql-test-runbook.md`, and updated plan.md, tasks.md, test-matrix.md, evidence.md and the existing SQL test source. All prior uncommitted work remains. No migration source, package or SDK version was changed. G04 remains UNACCEPTED and formal G05 entry unauthorized.

## G05-PERSIST-01B candidate evidence

Local `dotnet tool run dotnet-ef --version`: exit 0, 10.0.14. `dotnet tool run dotnet-ef migrations add InitialPartyRelationship --project src/Modules/Party/Hamgam.Party/Hamgam.Party.csproj --startup-project src/Modules/Party/Hamgam.Party/Hamgam.Party.csproj --context PartyDbContext --output-dir Persistence/Migrations --namespace Hamgam.Party.Persistence.Migrations`: exit 0; generated migration and snapshot, no database application. See plan.md for schema review and limitations.

Party restore added Design 10.0.14 and transitive design dependencies to its lock; the diff did not change pre-existing resolved versions. Direct EF SQL Server remains 10.0.14 and Pkcs 9.0.21. Independent provenance/security review remains pending. Initial sandbox tool and Party restores failed due NuGet access; authorized retries succeeded. No global tool changed.

Locked solution restore exit 0 with NU1900 for ArchitectureTests; solution build exit 0, 1 NU1900 warning, 0 errors; architecture tests exit 0, 6 passed; standalone test-project locked restore exit 0; G05 tests exit 0, 23 passed, 11 skipped, 34 total. NU1900 means incomplete vulnerability data, not security clearance. All results are Windows 10 non-reference diagnostic evidence. No SQL was executed.

`dotnet test tests/Hamgam.G05Preparation.Tests/Hamgam.G05Preparation.Tests.csproj --no-build --no-restore --list-tests` exited 0 and listed 34 tests. `git diff --check` exited 0 for tracked changes; untracked artifacts were inspected separately. The SQL test fixture deliberately throws, and migration/failure assertions remain unexecuted. Candidate classification: PARTIALLY READY pending review, fixture completion and SQL evidence.

HEAD `9ae1039373cad69605a389f4f80e0e9798be1f22`; SDK 10.0.403; nine-project solution and Host deny-all guard intact. Windows 10 results are non-reference.

| Command | Actual result |
| --- | --- |
| `dotnet restore HamgamERP.sln --locked-mode` | Exit 0; NU1900: NuGet vulnerability source unavailable; audit coverage incomplete. |
| `dotnet build HamgamERP.sln --no-restore` | Exit 0; 2 NU1900 warnings, 0 errors. |
| `dotnet test tests/Hamgam.ArchitectureTests/Hamgam.ArchitectureTests.csproj --no-restore` | Exit 0; 6 passed, 0 failed, 0 skipped; NU1900 warning. |
| `dotnet restore tests/Hamgam.G05Preparation.Tests/Hamgam.G05Preparation.Tests.csproj --locked-mode` | Exit 0; up-to-date restore, not a complete security audit. |
| `dotnet test tests/Hamgam.G05Preparation.Tests/Hamgam.G05Preparation.Tests.csproj --no-restore` | Exit 0; 23 passed, 0 failed, 7 intentionally skipped, 30 total. |

An initial test run found byte-array snapshots shared an instance, and history tests used temporary IDs. Structural comparers and test setup were corrected. See plan.md for scope and bypass limitations. OD-04/05/06/08, independent security review, SQL target and reference-host validation remain open. G04 remains UNACCEPTED; formal G05 entry unauthorized.

## G05-APP-05 evidence

Repository-only candidate: `LifecycleIdentityCodec.cs`, `LifecycleOutcomeCodec.cs`, `LifecycleOutcomeRow.cs`, model changes to `PartyDbContext.cs`; migration `20261107090457_LifecycleOutcomeCandidate` and `migration-lifecycle-outcome-candidate.sql` generated and inspected offline. The migration creates only the candidate outcomes table and Party migration-history insert; it was not applied. It has no full-scope uniqueness constraint or recovery protocol and is not a deployable complete transaction. Migration designer and snapshot generated; pending-model check reports none. Local EF 10.0.14 and SDK 10.0.403 confirmed.

All locked restores and solution build passed with NU1900. Architecture 6 passed. G05 final 60 passed, 11 SQL skipped. Discovery found 71. One first-run provider-free fixture unintentionally attempted and failed a connection to placeholder `Server=unused`; no SQL was executed, test fixed and rerun. See test-matrix for details. NU1900 leaves audit evidence incomplete. No migration applied, no CI, no new Host registration.

## G05-APP-06 verification

SDK 10.0.403, EF local 10.0.14, nine projects, Host 503 confirmed. Locked restores and build exit 0 with NU1900; architecture 6 passed; G05 68 passed, 11 SQL skipped; 79 discovered. Offline migration discovery lists both existing migrations; pending-model check reports no changes. No schema change or new migration; candidate SQL history remains unchanged. git diff --check exit 0 on tracked changes. Provider-free contexts now install a connection-opening interceptor before every PartyDbContext; guard tests exercised sync/async opening and mistaken Added state without a network open. SQL fixtures still unconditionally skipped and throw if enabled. No SQL connection or execution in this batch.

Eight new cases in OfflineConnectionGuardTests and LifecycleBucketTests cover sync/async blocking, tracked state, fake deliberately colliding bucket identity, fake replay/conflict, unknown recovery, precommit failure and contention; existing L tests cover scoped authorization/version/replay. These are not end-to-end tests of EfPartyLifecycleTransaction and cannot prove SQL behavior. App lock SQL was not executed. NU1900 is incomplete audit evidence. See G05-REPO-COMPLETE for complete working tree.

## G05-APP-07

Controlled tests now exercise the orchestrator used by the concrete EF adapter. 74 provider-free passed, 11 SQL skipped, six architecture passed; no SQL execution. Source correction changes bucket contention classification and SQL TOP ordering tie-break. Existing migrations discovered offline, no pending model change; SQL runtime evidence remains pending.
