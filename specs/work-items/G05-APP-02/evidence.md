# G05-APP-02 local evidence

2026-11-07; repository-only non-production. G04 remains UNACCEPTED; formal G05 entry unauthorized. Nine solution projects confirmed; Host `Program.cs` retains unconditional HTTP 503 deny-all. Existing changes preserved. No SQL connection, migration execution, CI or production endpoint.

Source: `src/Modules/Party/Hamgam.Party/Contracts/IPartyLifecycleTransaction.cs`, `src/Application/Hamgam.Application/Party/PartyLifecycleService.cs`, extended `PartyApplicationService.cs`; tests `tests/Hamgam.G05Preparation.Tests/LifecycleTests.cs`, amended `PartyApplicationTests.cs`. The domain's immutable `CustomerRelationship` provides attributed transitions. The injected clock makes attribution deterministic.

| Requirement / sources | Executed test method(s) |
| --- | --- |
| L01–04, L19, L23; BR-PARTY-004/005, FSPEC-PARTY-002 | `L01_L02_L03_L04_L19_L23_TransitionsPreserveIdentityParticipantsAndAttributedHistory` |
| L05–08, L10; API-D010/013/014/015 | `L05_L06_L07_L08_L10_StateVersionAndKeyGuards` |
| L09; API-D013/014 | `L09_CompetingTransitionsHaveOneWinner` |
| L11–14; API-D015/016 | `L11_L12_L13_L14_ReplayReturnsOriginalResultAndConflictsOnChangedRequest` |
| L15; API-D016 | `L15_InProgressIsDistinct` |
| L16–18; Company/security | `L16_L17_L18_AccessAndScopeDenyMutationAndReplay` |
| L20; atomicity | `L20_FailureBeforeCommitLeavesNoPartialFact` |
| L21–22, L24; BR-PARTY-002/003/006, FSPEC-PARTY-003/004 | `L21_L22_L24_EligibilityAndUnavailableOperationalHistory` |

All eight named methods passed. BR-PARTY-001 uniqueness remains covered by APP-01. No Sales records exist in the fake: preserving existing commitments and absence of open-order/draft restrictions also require future cross-module integration tests; no actual Sales execution is established here. Fake locking demonstrates only in-process compare-and-transition and atomic outcome recording, not SQL isolation, rollback, durability, recovery or rowversion semantics. `RelationshipVersion` is an internal opaque value, no external token format; rowversion remains a candidate. TechnicalFailure can represent an uncertain outcome; a real adapter must distinguish and recover unknown commits under the eventual approved contract.

APP-01 review: A01–A17 are explicitly asserted in the eight named existing tests by their grouped identifiers, except A16's broader cross-company read is asserted in A12–A15 as well as reference/create in A06/A11/A16; the test names describe grouped coverage rather than independent cases. Cancellation tokens and xUnit2031 corrected; no analyzer warnings on final G05 run.

| Command | Result |
| --- | --- |
| `dotnet restore HamgamERP.sln --locked-mode` | exit 0; NU1900 |
| `dotnet build HamgamERP.sln --no-restore` | exit 0; nine projects, NU1900 |
| `dotnet test tests/Hamgam.ArchitectureTests/Hamgam.ArchitectureTests.csproj --no-restore` | exit 0; 6 passed, NU1900 |
| `dotnet restore tests/Hamgam.G05Preparation.Tests/Hamgam.G05Preparation.Tests.csproj --locked-mode` | exit 0 |
| `dotnet test tests/Hamgam.G05Preparation.Tests/Hamgam.G05Preparation.Tests.csproj --no-restore` | exit 0; 39 passed (31 pre-existing, 8 new), 11 SQL skipped; final run no analyzer warnings |

NU1900 means package vulnerability audit evidence is incomplete, not a clean audit. OD-04 production authentication/authorization; OD-05 version binding and idempotency scope, canonical encoding, retention, recovery and durable outcome storage; OD-06 persistence details; OD-07 transaction and cross-owner consistency; OD-08 operational Party setup all remain open. A future SQL implementation must atomically compare version and state, append history, update state and durably store replay outcome, with rollback and competing/recovery tests on an authorized SQL target. Future Sales/Fulfillment integration must use owner contracts for actual history and preserve prior valid commitments; it must not block inactivation due to open orders or drafts.

## Full tracked and untracked working-tree inventory after this work

```text
 M global.json
 M src/Modules/Party/Hamgam.Party/Hamgam.Party.csproj
 M src/Modules/Party/Hamgam.Party/Persistence/PartyDbContext.cs
 M src/Modules/Party/Hamgam.Party/packages.lock.json
?? .config/dotnet-tools.json
?? docs/decisions/G04-SDK-Servicing-Selection-10.0.403.md
?? docs/planning/G04_SDK_10_0_403_Change_Evidence.md
?? specs/work-items/G05-APP-01/evidence.md
?? specs/work-items/G05-APP-01/spec.md
?? specs/work-items/G05-APP-01/tasks.md
?? specs/work-items/G05-APP-02/evidence.md
?? specs/work-items/G05-APP-02/spec.md
?? specs/work-items/G05-APP-02/tasks.md
?? specs/work-items/G05-PERSIST-01/decision-register.md
?? specs/work-items/G05-PERSIST-01/evidence.md
?? specs/work-items/G05-PERSIST-01/migration-candidate.sql
?? specs/work-items/G05-PERSIST-01/migration-party-history-idempotent.sql
?? specs/work-items/G05-PERSIST-01/migration-party-history.sql
?? specs/work-items/G05-PERSIST-01/plan.md
?? specs/work-items/G05-PERSIST-01/spec.md
?? specs/work-items/G05-PERSIST-01/sql-test-runbook.md
?? specs/work-items/G05-PERSIST-01/tasks.md
?? specs/work-items/G05-PERSIST-01/test-matrix.md
?? specs/work-items/G05-PREP-01/evidence.md
?? specs/work-items/G05-PREP-01/plan.md
?? specs/work-items/G05-PREP-01/spec.md
?? specs/work-items/G05-PREP-01/tasks.md
?? src/Application/Hamgam.Application/Party/PartyApplicationService.cs
?? src/Application/Hamgam.Application/Party/PartyLifecycleService.cs
?? src/Application/Hamgam.Application/Security/IEffectiveContext.cs
?? src/Foundation/Hamgam.Foundation.Contracts/InternalIdentityKeyV1.cs
?? src/Foundation/Hamgam.Foundation.Contracts/Values.cs
?? src/Modules/Party/Hamgam.Party/Contracts/ICustomerRelationshipStore.cs
?? src/Modules/Party/Hamgam.Party/Contracts/IPartyLifecycleTransaction.cs
?? src/Modules/Party/Hamgam.Party/Contracts/IPartyReferenceReader.cs
?? src/Modules/Party/Hamgam.Party/Domain/CustomerRelationship.cs
?? src/Modules/Party/Hamgam.Party/Domain/PartyReference.cs
?? src/Modules/Party/Hamgam.Party/Hamgam/Party/Persistence/Migrations/PartyDbContextModelSnapshot.cs
?? src/Modules/Party/Hamgam.Party/Persistence/Migrations/20261106130955_InitialPartyRelationship.Designer.cs
?? src/Modules/Party/Hamgam.Party/Persistence/Migrations/20261106130955_InitialPartyRelationship.cs
?? src/Modules/Party/Hamgam.Party/Persistence/PartyDesignTimeFactory.cs
?? src/Modules/Party/Hamgam.Party/Persistence/RelationshipRow.cs
?? tests/Hamgam.G05Preparation.Tests/Hamgam.G05Preparation.Tests.csproj
?? tests/Hamgam.G05Preparation.Tests/IdentityKeyTests.cs
?? tests/Hamgam.G05Preparation.Tests/LifecycleTests.cs
?? tests/Hamgam.G05Preparation.Tests/PartyApplicationTests.cs
?? tests/Hamgam.G05Preparation.Tests/PersistenceMappingTests.cs
?? tests/Hamgam.G05Preparation.Tests/PreparationTests.cs
?? tests/Hamgam.G05Preparation.Tests/SqlPersistencePreparedTests.cs
?? tests/Hamgam.G05Preparation.Tests/packages.lock.json
```
