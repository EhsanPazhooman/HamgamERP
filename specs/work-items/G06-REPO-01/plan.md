# Bounded plan

Use existing Product and Inventory assemblies for immutable domain types and owner store contracts. Application coordinates context, authorization and bounded reads. Foundation and Host remain unchanged. Test with isolated provider-free doubles; do not represent these as relational evidence. Physical schema, migration, durable adapters, idempotency, production composition and SQL validation remain follow-up work. The bounded list is an ordinal first window, not continuation pagination.

Constitution review: scope and ownership preserved; identity conflict relies on an atomic owner-store contract whose real implementation is outstanding. No historical records are modified. No version is introduced until a supported maintenance operation exists. G03 fixture provenance and isolated owner writers require later design and implementation.

## 01B continuation (supersedes previous implementation-status statements)

Owner-scoped EF candidates, GUID-based technical generators, migrations and cursor pages are implemented. Single SaveChanges inserts one record, with no pending unrelated changes; SQL constraint/concurrency behavior is not verified. Provider-free tests inspect the model and SQL text and use guarded contexts. No host composition or database target is selected. C-R classification and retry limitation are recorded in decision-register.md.

## G06-REPO-02 plan

Provider-free test support lives solely in the existing standalone G06 test assembly. Read-only test adapters implement the owner Product/Warehouse contracts over pre-existing test records; the coordinator has no SQL or cross-owner writer, and InventoryStartingState owns the run-local quantitative starting values. A fresh run has a unique in-memory environment, bounded test scenario keys and object-capability reset. UoM compatibility is an explicit fixture declaration. Provenance is fixture metadata with setup/reset times and does not represent history. It does not implement the approved future disposable-SQL approach or operational setup.
