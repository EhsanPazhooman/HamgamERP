# G05-APP-01 local evidence

2026-11-07. Repository-only execution; G04 UNACCEPTED and formal G05 entry unauthorized.

Created source: `src/Application/Hamgam.Application/Party/PartyApplicationService.cs`, `src/Modules/Party/Hamgam.Party/Contracts/ICustomerRelationshipStore.cs`; test: `tests/Hamgam.G05Preparation.Tests/PartyApplicationTests.cs`. No production adapter, Host registration, dependency or project graph change was made. Host retains 503 guard.

| Command | Exit and result |
| --- | --- |
| `dotnet restore HamgamERP.sln --locked-mode` | 0; NU1900, vulnerability audit incomplete |
| `dotnet build HamgamERP.sln --no-restore` | 0; nine projects, 0 errors, NU1900 |
| `dotnet test tests/Hamgam.ArchitectureTests/Hamgam.ArchitectureTests.csproj --no-restore` | 0; 6 passed; NU1900 |
| `dotnet restore tests/Hamgam.G05Preparation.Tests/Hamgam.G05Preparation.Tests.csproj --locked-mode` | 0 |
| `dotnet test tests/Hamgam.G05Preparation.Tests/Hamgam.G05Preparation.Tests.csproj --no-restore` | 0; 31 passed (23 existing, 8 new), 11 SQL skipped; xUnit cancellation/analyzer warnings |

New tests: A01_A02_MissingContextPreventsAccess, A03_DeniedOrMissingAuthorizerPreventsMutation, A04_A05_TypedReferenceLookup, A06_A11_A16_MissingAndWrongCompanyDoNotDiscloseOrMutate, A07_A08_A10_CreateAndDuplicatePreserveIdentity, A09_InactiveDuplicateIsRejected, A12_A13_A14_A15_ScopedOrderedBoundedQueries, A17_ConcurrentFakeStoreHasAtMostOneWinner. Each passed in the run above. Fake concurrency, reference and authorization tests do not prove database atomicity, authoritative data, or production security. Reference validation immediately precedes creation but cross-owner atomic revalidation remains unresolved. No SQL connection, migrations or external testing occurred.

See spec.md and the existing G05-PERSIST-01 decision register for traceability and OD-04/05/06/07/08. Full working-tree inventory follows; entries other than the six G05-APP-01 files predate this batch.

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
?? src/Application/Hamgam.Application/Security/IEffectiveContext.cs
?? src/Foundation/Hamgam.Foundation.Contracts/InternalIdentityKeyV1.cs
?? src/Foundation/Hamgam.Foundation.Contracts/Values.cs
?? src/Modules/Party/Hamgam.Party/Contracts/ICustomerRelationshipStore.cs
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
?? tests/Hamgam.G05Preparation.Tests/PartyApplicationTests.cs
?? tests/Hamgam.G05Preparation.Tests/PersistenceMappingTests.cs
?? tests/Hamgam.G05Preparation.Tests/PreparationTests.cs
?? tests/Hamgam.G05Preparation.Tests/SqlPersistencePreparedTests.cs
?? tests/Hamgam.G05Preparation.Tests/packages.lock.json
```
