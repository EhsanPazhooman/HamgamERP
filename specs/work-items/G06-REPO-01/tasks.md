# Historical REPO-01 tasks (status at that point; current status follows)

- [x] Record checkpoint and source boundaries.
- [x] Implement minimum Product and Inventory Warehouse types and internal contracts.
- [x] Add trusted-context, authorization and Company-scoped internal services.
- [x] Execute provider-free tests and existing regression suites.
- [ ] Implement and verify owner persistence adapters and atomic identity uniqueness (deferred; no database access in this batch).
- [ ] Decide approved maintenance fields and kind mutation; implement versioning only after decision.
- [ ] Design continuation pagination if required, and controlled fixture provenance/owner writers for G06-REPO-02.
- [ ] Verify material creation idempotency and attribution with approved contract and persistence; not provided by these candidate services.
- [ ] Perform authorized SQL Server, physical security, contract and integration verification before operational use.

Analysis: source mapping and unit outcomes do not establish durable, idempotent business creation or full FND-02..05 completion. Current services have no production composition, stores or transport. They must not be exposed as production operations.

## 01B convergence (supersedes stale status above)

- [x] Add owner EF adapter candidates, bounded ordinal cursor contract, design-time migrations and offline scripts.
- [x] Add guarded provider-free model, query, pagination, failure and ownership tests.
- [ ] Verify SQL key equality, ordering (including prefixes and zero bytes), uniqueness races, failures, transaction and migration application on a separately authorized target.
- [ ] Decide approved maintenance fields, Product kind mutability, validation, uniqueness, historical effects and expected-version rules.
- [ ] Resolve C-R unknown-outcome/retry behavior and future security/runtime composition. Full C-M replay protocol is not automatically required for C-R.
- [ ] G06-REPO-02: resolve Warehouse wording and Good/UoM association, design isolated fixture provenance and Inventory-owned on-hand fixture writer; do not fabricate operational stock events.

## G06-REPO-02 convergence

- [x] Implement provider-free, test-assembly-only Good/Warehouse readers, Inventory starting-quantity adapter and isolated coordinator.
- [x] Validate scenario-local UoM, ownership, kind and nonnegative quantity; record scenario/run provenance and repeatable reset.
- [ ] Resolve authoritative Good/UoM association and reconcile Warehouse wording; in-memory fixture declaration is not a domain decision.
- [ ] Design and authorize isolated SQL fixture adapters, physical schema, target, transactions and safe reset; obtain relational evidence separately.
- [ ] G06-REPO-03 readiness depends on its approved scope and the unresolved integration/security/fixture dependencies; no operational stock action is provided.

## G06-REPO-03 convergence

- [x] Review contracts, candidate persistence, migrations, test fixture and G03 coverage.
- [x] Correct invalid-kind result and reject unordered store windows; exercise concurrent memory-fixture setup/reset and G05 relationship semantics.
- [x] Repeat provider-free, regression and no-connect EF checks; scaffold empty probe migrations in an isolated temporary copy.
- [ ] Close decisions and external SQL/security verification identified in convergence-03.md; no gate acceptance inferred.
