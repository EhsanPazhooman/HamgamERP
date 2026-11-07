# Evidence: G05-PREP-01

## 2026-11-06 diagnostic update

The historical blocked execution below describes the earlier 10.0.402 attempt. Owner-selected SDK 10.0.403 now resolves. On Windows 10 (non-reference), initial and locked standalone restores passed, solution locked restore passed, solution build passed, architecture tests passed 6/6 and preparation tests passed 11/11. T05 now checks that rejected transitions leave history unchanged. T03 and T09 verify test fakes only; T08 passes as an immutable relationship snapshot observation and does not verify actual existing commitment execution. Atomic uniqueness, trusted context, real execution and persistence remain unverified. See `docs/planning/G04_SDK_10_0_403_Change_Evidence.md` for command results and outstanding gates.

## Preflight

HEAD `9ae1039373cad69605a389f4f80e0e9798be1f22`, branch `master`, clean status. Nine solution projects; Party references Foundation, Application references Foundation and modules. Central versions include xunit.v3.mtp-off 4.0.2, xunit.runner.visualstudio 4.0.1 and Microsoft.NET.Test.Sdk 18.11.0. Host Program.cs has the 503 deny-all guard; no Host files changed. No SQL, API, identity provider or production integration is introduced. Git read-only commands used a per-command safe.directory override because of repository ownership; no configuration was changed.

## Traceability and test status

MAPPED means a source is related to the listed preparation; IMPLEMENTED means code was written, not proven correct; VERIFIED requires successful execution. None of G05-T01..T11 is VERIFIED.

| Source | Preparation implementation | Intended tests (all NOT RUN) |
| --- | --- | --- |
| Domain Model shared values; API-D005/007 | Foundation Values, PartyReference | T01, T10 |
| FSPEC-SHARED-001/002, BREQ-SHARED-001/003, BR-SHARED-001, FND-01 | IEffectiveContext, IPartyReferenceReader | T09 (fake contract assumption only) |
| FSPEC-PARTY-001, BREQ-PARTY-001/002, BR-PARTY-001/004/005, PTY-01/02 | CustomerRelationship identity/participants; reference store test | T02-T04 (T03 fake only) |
| FSPEC-PARTY-002, BREQ-PARTY-002, BR-PARTY-004/005, PTY-03/04 | immutable transitions and attributed history | T04-T06 |
| FSPEC-PARTY-003/004, BREQ-PARTY-003/004, BR-PARTY-002/003/006, BR-SHARED-002/009, PTY-05, API-D008 | current eligibility and immutable lifecycle history | T06-T08 (T08 snapshot observation only; no commitment model) |
| API-D006 | business number remains distinct and unimplemented | mapped only |
| Technical Architecture ownership and project boundaries | Party domain and separate test project | T11, existing architecture suite |

These are partial mappings, not implementation of full source operations, historical queries, authorization, physical API, concurrency or persistence.

## Execution

All four commands below returned exit 1 before execution: global.json requires SDK 10.0.402 with roll-forward disabled; installed SDKs are 6.0.428, 7.0.403, 8.0.203, 9.0.200 and 10.0.100. Restore, solution build, all eleven tests and architecture regression are BLOCKED, with zero pass/fail results. The new project has no lock file yet; when prerequisites are available, its initial restore must generate its own lock file without changing existing lock files; subsequent restores can use locked mode.

```
dotnet restore tests/Hamgam.G05Preparation.Tests/Hamgam.G05Preparation.Tests.csproj --locked-mode
dotnet build HamgamERP.sln --no-restore
dotnet test tests/Hamgam.G05Preparation.Tests/Hamgam.G05Preparation.Tests.csproj --no-restore
dotnet test tests/Hamgam.ArchitectureTests/Hamgam.ArchitectureTests.csproj --no-restore
```

`git diff --check` succeeded for tracked changes; there are none. The new files are untracked and therefore excluded from that Git check and `git diff --stat`. No files were staged.

## Inventory and gaps

New work item: spec.md, plan.md, tasks.md, evidence.md. New source: Foundation Values.cs; Application Security/IEffectiveContext.cs; Party Domain/PartyReference.cs and CustomerRelationship.cs; Party Contracts/IPartyReferenceReader.cs. New standalone project and PreparationTests.cs under tests/Hamgam.G05Preparation.Tests. No tracked files changed.

Future approved integration must establish trusted context, authorization, current reference and Company access, atomic uniqueness, concurrency/idempotency, persistence and historical queries. T03 and T09 use test-only fakes; T08 does not test real commitments or execution. Production onboarding, API and identity decisions remain unresolved. Independent dependency/security review, SQL/CI verification, Windows 11 reference-host validation and Step 70 remain outstanding. G04 remains UNACCEPTED; formal G05 entry and production operation are unauthorized.
