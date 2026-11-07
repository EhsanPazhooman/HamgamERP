# Consolidated local execution evidence

Repository implementation: PARTIAL: read/create and lifecycle persistence primitives exist, but durable lifecycle transaction and consistent multi-query history reads are not integrated. Repository verification: PARTIAL: all non-SQL checks pass, but SQL, external host/CI and dependency audit remain unverified. Formal G05 acceptance NOT GRANTED. G04 UNACCEPTED; formal G05 entry unauthorized.

| Command/check | Actual result |
|---|---|
| `dotnet --version` / `dotnet tool list --local` | 10.0.403 / dotnet-ef 10.0.14 |
| `dotnet sln HamgamERP.sln list` | nine projects |
| `dotnet restore HamgamERP.sln --locked-mode` | exit 0; NU1900 |
| `dotnet build HamgamERP.sln --no-restore` | exit 0; NU1900; no errors |
| `dotnet test tests/Hamgam.ArchitectureTests/Hamgam.ArchitectureTests.csproj --no-restore` | exit 0; 6 passed |
| `dotnet restore tests/Hamgam.G05Preparation.Tests/Hamgam.G05Preparation.Tests.csproj --locked-mode` | exit 0 |
| `dotnet test tests/Hamgam.G05Preparation.Tests/Hamgam.G05Preparation.Tests.csproj --no-restore` | final exit 0; 50 passed, 11 skipped, 0 failed |
| `dotnet test ... --list-tests` | discovery performed; final test additions separately executed; see test-matrix |
| `dotnet ef migrations list --project src/Modules/Party/Hamgam.Party/Hamgam.Party.csproj --no-build --no-connect` | exit 0; initial Party migration discovered; applied state unknown |
| `dotnet ef migrations has-pending-model-changes --project src/Modules/Party/Hamgam.Party/Hamgam.Party.csproj --no-build` | exit 0; no pending model changes |
| `git diff --check` | exit 0, tracked diff; line-ending warnings only; untracked files not covered by Git diff |
| Compiler/xUnit analyzers | no source/test analyzer warnings in final test build; NU1900 is incomplete vulnerability audit evidence |

Initial test assertion failures and fixes are recorded in test-matrix. New source: EfCustomerRelationshipStore, PartyRowMapper, EfLifecyclePrimitive; modified CustomerRelationship.Restore. Tests: EfPartyAdapterTests and additional missing-context cases in PartyApplicationTests. Query translation inspects SQL without a database connection. Existing migration source, snapshot and offline scripts were reviewed; no migration generated or applied. RelationshipRow V1 binary fields have defensive copies; EF structural comparers, FK, checks, all-state unique index and rowversion mapping remain in the model. Tracked-only safeguards do not enforce direct SQL behavior. See requirements-matrix and deferred-validation for full coverage and limitations.

## Complete tracked and untracked inventory at close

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
?? specs/work-items/G05-REPO-COMPLETE/deferred-validation.md
?? specs/work-items/G05-REPO-COMPLETE/evidence.md
?? specs/work-items/G05-REPO-COMPLETE/requirements-matrix.md
?? specs/work-items/G05-REPO-COMPLETE/scope.md
?? specs/work-items/G05-REPO-COMPLETE/test-matrix.md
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
?? src/Modules/Party/Hamgam.Party/Persistence/EfCustomerRelationshipStore.cs
?? src/Modules/Party/Hamgam.Party/Persistence/EfLifecyclePrimitive.cs
?? src/Modules/Party/Hamgam.Party/Persistence/Migrations/20261106130955_InitialPartyRelationship.Designer.cs
?? src/Modules/Party/Hamgam.Party/Persistence/Migrations/20261106130955_InitialPartyRelationship.cs
?? src/Modules/Party/Hamgam.Party/Persistence/PartyDesignTimeFactory.cs
?? src/Modules/Party/Hamgam.Party/Persistence/PartyRowMapper.cs
?? src/Modules/Party/Hamgam.Party/Persistence/RelationshipRow.cs
?? tests/Hamgam.G05Preparation.Tests/EfPartyAdapterTests.cs
?? tests/Hamgam.G05Preparation.Tests/Hamgam.G05Preparation.Tests.csproj
?? tests/Hamgam.G05Preparation.Tests/IdentityKeyTests.cs
?? tests/Hamgam.G05Preparation.Tests/LifecycleTests.cs
?? tests/Hamgam.G05Preparation.Tests/PartyApplicationTests.cs
?? tests/Hamgam.G05Preparation.Tests/PersistenceMappingTests.cs
?? tests/Hamgam.G05Preparation.Tests/PreparationTests.cs
?? tests/Hamgam.G05Preparation.Tests/SqlPersistencePreparedTests.cs
?? tests/Hamgam.G05Preparation.Tests/packages.lock.json
```

## G05-APP-04 verification

Locked restores exit 0; solution build exit 0; architecture 6 passed; G05 55 passed and 11 skipped; discovery 66; migration `20261106130955_InitialPartyRelationship` listed with `--no-connect`, applied state unknown; no pending model changes; tracked `git diff --check` exit 0 with line-ending warnings. Test build reported no source/xUnit analyzer warnings. NU1900 remains incomplete vulnerability audit evidence. No SQL connection or database execution. No migration, production endpoint, trusted provider or durable idempotency adapter introduced. Nine-project architecture and Host 503 retained. G04 unaccepted; formal G05 acceptance not granted. Read strategy/isolation limits and test-fixture failure are in deferred-validation and test-matrix.

Current full tracked and untracked inventory:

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
?? specs/work-items/G05-REPO-COMPLETE/deferred-validation.md
?? specs/work-items/G05-REPO-COMPLETE/evidence.md
?? specs/work-items/G05-REPO-COMPLETE/requirements-matrix.md
?? specs/work-items/G05-REPO-COMPLETE/scope.md
?? specs/work-items/G05-REPO-COMPLETE/test-matrix.md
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
?? src/Modules/Party/Hamgam.Party/Persistence/EfCustomerRelationshipStore.cs
?? src/Modules/Party/Hamgam.Party/Persistence/EfLifecyclePrimitive.cs
?? src/Modules/Party/Hamgam.Party/Persistence/Migrations/20261106130955_InitialPartyRelationship.Designer.cs
?? src/Modules/Party/Hamgam.Party/Persistence/Migrations/20261106130955_InitialPartyRelationship.cs
?? src/Modules/Party/Hamgam.Party/Persistence/PartyDesignTimeFactory.cs
?? src/Modules/Party/Hamgam.Party/Persistence/PartyRowMapper.cs
?? src/Modules/Party/Hamgam.Party/Persistence/RelationshipRow.cs
?? tests/Hamgam.G05Preparation.Tests/EfPartyAdapterTests.cs
?? tests/Hamgam.G05Preparation.Tests/Hamgam.G05Preparation.Tests.csproj
?? tests/Hamgam.G05Preparation.Tests/IdentityKeyTests.cs
?? tests/Hamgam.G05Preparation.Tests/LifecycleTests.cs
?? tests/Hamgam.G05Preparation.Tests/PartyApplicationTests.cs
?? tests/Hamgam.G05Preparation.Tests/PersistenceMappingTests.cs
?? tests/Hamgam.G05Preparation.Tests/PreparationTests.cs
?? tests/Hamgam.G05Preparation.Tests/SqlPersistencePreparedTests.cs
?? tests/Hamgam.G05Preparation.Tests/packages.lock.json
```

## G05-APP-05 evidence

REPOSITORY IMPLEMENTATION PARTIAL. SDK 10.0.403, local EF 10.0.14, nine-project solution and Host 503 confirmed. Locked restores and build pass with NU1900, architecture 6 passed; G05 60 passed and 11 skipped; discovery 71. Two migrations discovered offline; no pending model changes. Offline candidate SQL reviewed, no migration applied. Git diff --check passed on tracked files. An early test accidentally attempted a placeholder SQL connection; connection failed and no SQL executed. Test fixed; final results above. Full test details and limitation in G05-PERSIST-01 evidence and test-matrix. G04 remains unaccepted; formal G05 entry/acceptance unauthorized.

Complete status inventory after this batch:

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
?? specs/work-items/G05-PERSIST-01/migration-lifecycle-outcome-candidate.sql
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
?? specs/work-items/G05-REPO-COMPLETE/deferred-validation.md
?? specs/work-items/G05-REPO-COMPLETE/evidence.md
?? specs/work-items/G05-REPO-COMPLETE/requirements-matrix.md
?? specs/work-items/G05-REPO-COMPLETE/scope.md
?? specs/work-items/G05-REPO-COMPLETE/test-matrix.md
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
?? src/Modules/Party/Hamgam.Party/Persistence/EfCustomerRelationshipStore.cs
?? src/Modules/Party/Hamgam.Party/Persistence/EfLifecyclePrimitive.cs
?? src/Modules/Party/Hamgam.Party/Persistence/LifecycleIdentityCodec.cs
?? src/Modules/Party/Hamgam.Party/Persistence/LifecycleOutcomeCodec.cs
?? src/Modules/Party/Hamgam.Party/Persistence/LifecycleOutcomeRow.cs
?? src/Modules/Party/Hamgam.Party/Persistence/Migrations/20261106130955_InitialPartyRelationship.Designer.cs
?? src/Modules/Party/Hamgam.Party/Persistence/Migrations/20261106130955_InitialPartyRelationship.cs
?? src/Modules/Party/Hamgam.Party/Persistence/Migrations/20261107090457_LifecycleOutcomeCandidate.Designer.cs
?? src/Modules/Party/Hamgam.Party/Persistence/Migrations/20261107090457_LifecycleOutcomeCandidate.cs
?? src/Modules/Party/Hamgam.Party/Persistence/PartyDesignTimeFactory.cs
?? src/Modules/Party/Hamgam.Party/Persistence/PartyRowMapper.cs
?? src/Modules/Party/Hamgam.Party/Persistence/RelationshipRow.cs
?? tests/Hamgam.G05Preparation.Tests/EfPartyAdapterTests.cs
?? tests/Hamgam.G05Preparation.Tests/Hamgam.G05Preparation.Tests.csproj
?? tests/Hamgam.G05Preparation.Tests/IdentityKeyTests.cs
?? tests/Hamgam.G05Preparation.Tests/LifecycleOutcomeCandidateTests.cs
?? tests/Hamgam.G05Preparation.Tests/LifecycleTests.cs
?? tests/Hamgam.G05Preparation.Tests/PartyApplicationTests.cs
?? tests/Hamgam.G05Preparation.Tests/PersistenceMappingTests.cs
?? tests/Hamgam.G05Preparation.Tests/PreparationTests.cs
?? tests/Hamgam.G05Preparation.Tests/SqlPersistencePreparedTests.cs
?? tests/Hamgam.G05Preparation.Tests/packages.lock.json
```

## G05-APP-06 evidence

Non-production Party EF transaction and lock candidates implemented; SQL verification deferred. SDK 10.0.403, EF 10.0.14, nine projects and Host 503 confirmed. Locked restores/build passed; architecture 6 passed; G05 68 passed, 11 skipped; discovery 79. Existing two migrations discovered offline, no pending model changes, no new migration. git diff --check passed for tracked changes. NU1900 means audit evidence incomplete. Guarded provider-free fixtures prevented opening connections; no SQL connection or execution in this batch. Fake tests do not exercise the concrete EF transaction orchestration or prove SQL guarantees; see test-matrix and deferred-validation.

Full tracked/untracked inventory:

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
?? specs/work-items/G05-PERSIST-01/migration-lifecycle-outcome-candidate.sql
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
?? specs/work-items/G05-REPO-COMPLETE/deferred-validation.md
?? specs/work-items/G05-REPO-COMPLETE/evidence.md
?? specs/work-items/G05-REPO-COMPLETE/requirements-matrix.md
?? specs/work-items/G05-REPO-COMPLETE/scope.md
?? specs/work-items/G05-REPO-COMPLETE/test-matrix.md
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
?? src/Modules/Party/Hamgam.Party/Persistence/EfCustomerRelationshipStore.cs
?? src/Modules/Party/Hamgam.Party/Persistence/EfLifecyclePrimitive.cs
?? src/Modules/Party/Hamgam.Party/Persistence/EfPartyLifecycleTransaction.cs
?? src/Modules/Party/Hamgam.Party/Persistence/LifecycleBucketLock.cs
?? src/Modules/Party/Hamgam.Party/Persistence/LifecycleIdentityCodec.cs
?? src/Modules/Party/Hamgam.Party/Persistence/LifecycleOutcomeCodec.cs
?? src/Modules/Party/Hamgam.Party/Persistence/LifecycleOutcomeRow.cs
?? src/Modules/Party/Hamgam.Party/Persistence/Migrations/20261106130955_InitialPartyRelationship.Designer.cs
?? src/Modules/Party/Hamgam.Party/Persistence/Migrations/20261106130955_InitialPartyRelationship.cs
?? src/Modules/Party/Hamgam.Party/Persistence/Migrations/20261107090457_LifecycleOutcomeCandidate.Designer.cs
?? src/Modules/Party/Hamgam.Party/Persistence/Migrations/20261107090457_LifecycleOutcomeCandidate.cs
?? src/Modules/Party/Hamgam.Party/Persistence/PartyDesignTimeFactory.cs
?? src/Modules/Party/Hamgam.Party/Persistence/PartyRowMapper.cs
?? src/Modules/Party/Hamgam.Party/Persistence/RelationshipRow.cs
?? tests/Hamgam.G05Preparation.Tests/EfPartyAdapterTests.cs
?? tests/Hamgam.G05Preparation.Tests/Hamgam.G05Preparation.Tests.csproj
?? tests/Hamgam.G05Preparation.Tests/IdentityKeyTests.cs
?? tests/Hamgam.G05Preparation.Tests/LifecycleBucketTests.cs
?? tests/Hamgam.G05Preparation.Tests/LifecycleOutcomeCandidateTests.cs
?? tests/Hamgam.G05Preparation.Tests/LifecycleTests.cs
?? tests/Hamgam.G05Preparation.Tests/OfflineConnectionGuardTests.cs
?? tests/Hamgam.G05Preparation.Tests/OfflinePartyContext.cs
?? tests/Hamgam.G05Preparation.Tests/PartyApplicationTests.cs
?? tests/Hamgam.G05Preparation.Tests/PersistenceMappingTests.cs
?? tests/Hamgam.G05Preparation.Tests/PreparationTests.cs
?? tests/Hamgam.G05Preparation.Tests/SqlPersistencePreparedTests.cs
?? tests/Hamgam.G05Preparation.Tests/packages.lock.json
```

## G05-APP-07 implementation and evidence

G05 REPOSITORY ENGINEERING COMPLETE WITH DEFERRED INTEGRATIONS AND VERIFICATION for authorized internal scope; no G04 acceptance or formal G05 entry/acceptance. New `LifecycleOrchestrator.cs`, `LifecycleOrchestratorTests.cs`, `OrdinalWindowTests.cs`; modified EF transaction adapter, EF list query, semantic contention enums and SQL-translation tests. `Contention` does not assert exact-command InProgress. Shared bucket digest collisions are resolved using complete scope bytes after lock. Existing InProgress remains available when independently established.

Locked restores and build pass; architecture 6 passed; G05 74 passed, 11 SQL skipped; discovery 85. NU1900 leaves vulnerability audit incomplete. Existing migrations discovered offline, no pending model changes; existing offline SQL reviewed, no new migration and none applied. git diff --check exit 0 on tracked files, line-ending warnings. Provider-free context construction audited, no-connect interceptor tested sync/async; SQL fixtures remain unconditionally disabled. No SQL connection or execution. See requirement and test matrices for evidence limitations.

Full tracked/untracked inventory:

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
?? specs/work-items/G05-PERSIST-01/migration-lifecycle-outcome-candidate.sql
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
?? specs/work-items/G05-REPO-COMPLETE/deferred-validation.md
?? specs/work-items/G05-REPO-COMPLETE/evidence.md
?? specs/work-items/G05-REPO-COMPLETE/requirements-matrix.md
?? specs/work-items/G05-REPO-COMPLETE/scope.md
?? specs/work-items/G05-REPO-COMPLETE/test-matrix.md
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
?? src/Modules/Party/Hamgam.Party/Persistence/EfCustomerRelationshipStore.cs
?? src/Modules/Party/Hamgam.Party/Persistence/EfLifecyclePrimitive.cs
?? src/Modules/Party/Hamgam.Party/Persistence/EfPartyLifecycleTransaction.cs
?? src/Modules/Party/Hamgam.Party/Persistence/LifecycleBucketLock.cs
?? src/Modules/Party/Hamgam.Party/Persistence/LifecycleIdentityCodec.cs
?? src/Modules/Party/Hamgam.Party/Persistence/LifecycleOrchestrator.cs
?? src/Modules/Party/Hamgam.Party/Persistence/LifecycleOutcomeCodec.cs
?? src/Modules/Party/Hamgam.Party/Persistence/LifecycleOutcomeRow.cs
?? src/Modules/Party/Hamgam.Party/Persistence/Migrations/20261106130955_InitialPartyRelationship.Designer.cs
?? src/Modules/Party/Hamgam.Party/Persistence/Migrations/20261106130955_InitialPartyRelationship.cs
?? src/Modules/Party/Hamgam.Party/Persistence/Migrations/20261107090457_LifecycleOutcomeCandidate.Designer.cs
?? src/Modules/Party/Hamgam.Party/Persistence/Migrations/20261107090457_LifecycleOutcomeCandidate.cs
?? src/Modules/Party/Hamgam.Party/Persistence/PartyDesignTimeFactory.cs
?? src/Modules/Party/Hamgam.Party/Persistence/PartyRowMapper.cs
?? src/Modules/Party/Hamgam.Party/Persistence/RelationshipRow.cs
?? tests/Hamgam.G05Preparation.Tests/EfPartyAdapterTests.cs
?? tests/Hamgam.G05Preparation.Tests/Hamgam.G05Preparation.Tests.csproj
?? tests/Hamgam.G05Preparation.Tests/IdentityKeyTests.cs
?? tests/Hamgam.G05Preparation.Tests/LifecycleBucketTests.cs
?? tests/Hamgam.G05Preparation.Tests/LifecycleOrchestratorTests.cs
?? tests/Hamgam.G05Preparation.Tests/LifecycleOutcomeCandidateTests.cs
?? tests/Hamgam.G05Preparation.Tests/LifecycleTests.cs
?? tests/Hamgam.G05Preparation.Tests/OfflineConnectionGuardTests.cs
?? tests/Hamgam.G05Preparation.Tests/OfflinePartyContext.cs
?? tests/Hamgam.G05Preparation.Tests/OrdinalWindowTests.cs
?? tests/Hamgam.G05Preparation.Tests/PartyApplicationTests.cs
?? tests/Hamgam.G05Preparation.Tests/PersistenceMappingTests.cs
?? tests/Hamgam.G05Preparation.Tests/PreparationTests.cs
?? tests/Hamgam.G05Preparation.Tests/SqlPersistencePreparedTests.cs
?? tests/Hamgam.G05Preparation.Tests/packages.lock.json
```
