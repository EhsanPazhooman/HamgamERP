# Tasks — DESIGN ONLY / AWAITING APPROVAL

## G05-PERSIST-01D

- [x] Configure Party design-time migration-history schema; retain old script and generate offline forward/idempotent candidates.
- [x] Document V1 key constraints, permission requirements and runtime configuration contract.
- [ ] Independently review constraints, fixture target validation, explicit authorization, restricted identities and cleanup failure handling before any SQL execution.

## G05-PERSIST-01C

- [x] Inspect migration, snapshot, factory and generate offline, unexecuted script; document migration history and malformed-key limitations.
- [x] Specify named-target approval, fixture isolation and restricted cleanup in sql-test-runbook.md.
- [ ] Resolve migration-history schema ownership, malformed-key/history protection and destructive rollback before application.
- [ ] Complete and review target-specific fixture, deterministic database concurrency, migration rebuild and cleanup-failure handling after separate authorization; execute no SQL until explicitly authorized.

## G05-PERSIST-01B

- [x] Record owner-selected EF 10.0.14 local tool and private Party Design package; inspect lock changes.
- [x] Generate and source-review candidate Party migration and snapshot without SQL.
- [x] Prepare disabled SQL test bodies, including migration, null/length, concurrency and failure injection.
- [ ] Review generated snapshot placement, schema constraints, destructive Down, fixture design and test assertions; establish separately approved disposable target before SQL testing.
- [ ] Complete independent dependency/security review, including design-time transitive graph and NuGet audit coverage.

## Slice A — authorized non-production work

- [x] A01 Inspect Git state, SDK, Host guard and existing artifacts.
- [x] A02 Analyze spec/plan/tasks against Slice A and record the equality/size blocker in plan.md.
- [x] A03 Record Owner-selected bounded identifier and lossless binary key design; SQL verification remains pending.
- [ ] A04 Implement Party-owned state, concurrency and immutable attributed history with atomic writes; avoid application idempotency and production reference providers.
- [ ] A05 Author and compile isolated mapping and SQL integration tests; SQL execution remains blocked until a named disposable target is separately authorized.
- [ ] A06 Run non-SQL checks and document actual results, migration-tool availability, traceability and all remaining gaps.

## Hardening follow-up

- [x] Add binary structural snapshots and tracked-state safeguards; add provider-free tests.
- [x] Prepare seven explicitly disabled SQL test bodies with an inert fixture.
- [ ] Complete database null/length, migration compatibility, deterministic race and failure-injection test bodies; establish reviewed schema fixture and separately authorized target before execution.
- [ ] Independently review and approve EF Core 10-compatible tooling and design-time context before generating a migration candidate.

The historical heading below applies to the original readiness phase; the Owner separately authorized Slice A within its stated bounds.

- [x] Review current G04/G05 evidence, source precedence, Party ownership and guard.
- [x] Map FND-01 and PTY-01..05 semantics and define candidate design and decisions.
- [x] Specify test scenarios and identify SQL integration dependencies.
- [ ] Obtain decisions for OD-04/05/06/08 and applicable OD-07; document ownership and decision scope.
- [ ] Obtain separate implementation authorization and applicable governance gate decisions; select and authorize isolated SQL test target before SQL operations.
- [ ] Design and implement approved Party persistence and application contracts with scoped trusted context, reference validation, uniqueness, concurrency, history and replay; no endpoint by implication.
- [ ] Execute approved unit, application, architecture and SQL integration tests, including failure injection and parallel races; record commands, counts, environment and results.
- [ ] Conduct independent security/dependency and reference-host review; complete applicable G04 prerequisites before seeking formal acceptance or G05 entry.

Dependencies: decisions and authorization precede implementation; SQL test environment authorization precedes any database work. Current design completion is not implementation or test completion.

## G05-APP-04 follow-up

- [x] Replace separate state/history queries with one joined statement and test offline translation; statement-consistent SQL isolation still requires explicit selection and execution evidence.
- [x] Stage lifecycle state/fact without saving for a future transaction; keep durable command adapter disconnected.
- [x] Document detailed idempotency candidate and unknown-outcome recovery alternatives.
- [ ] Approve OD-05/06/07 choices and implement durable outcome/reservation/fencing transaction and schema; SQL integration and recovery tests remain pending.

## G05-APP-05 tasks

- [x] Encode full scoped identity and canonical request; snapshot original outcome and prepare Party-owned EF storage candidate.
- [x] Generate migration and offline SQL; provider-free mapping and pagination tests.
- [ ] Implement same-scope exclusion, observable in-progress and crash/unknown-outcome recovery, atomic lifecycle transaction adapter and database-level enforcement without hash-only equality.
- [ ] Verify migration, isolation, transaction rollback, key collisions, locking and retries on separately authorized SQL target.

## G05-APP-06

- [x] Add guarded provider-free Party contexts and tests that block sync/async connection opening.
- [x] Implement transaction-owned hashed bucket lock and EF lifecycle transaction candidate with full identity comparison and unknown-commit recovery lookup.
- [x] Run provider-free fake collision/recovery and existing application tests; no SQL execution.
- [ ] Add provider-free tests exercising the concrete EF orchestration through an injectable transactional backend; current fake tests model semantics independently.
- [ ] On separately authorized SQL target verify app-lock permissions, isolation, same-key contention, collisions, concurrency, rollback, replay, outcome recovery and runtime strategy.
