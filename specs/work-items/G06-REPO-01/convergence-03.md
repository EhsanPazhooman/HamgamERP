# G06 repository convergence

## Review findings

| Classification | Location | Finding / disposition |
|---|---|---|
| Confirmed defect, corrected | `MasterDataServices.cs` Product CreateAsync | Unsupported kind previously escaped as an argument exception; now maps the domain's specific `kind` exception to InvalidInput after authorization and without a store write. Other generator/store exceptions still propagate. |
| Confirmed defect, corrected | `MasterDataServices.cs` PageAsync and both EF stores | Application previously sorted an already limited store window, masking an order-contract violation. It now rejects non-increasing/duplicate windows; EF stores retain the SQL order instead of masking it after the limit. Missing candidates within a window cannot be detected by the service. |
| Unverified risk | `EfProductStore.cs`, `EfWarehouseStore.cs` ListQuery | SQL varbinary comparison, zero-padding/prefix ordering, duplicate races and SQL provider error semantics require real SQL verification. SQL text inspection and in-memory tests cannot establish them. |
| Unverified risk | `ControlledFixture.cs` | Semaphore serializes setup/read/reset/provenance within a memory run; deterministic concurrent setup/reset test passes, but SQL isolation/cleanup is not implemented. Fixture failure attempts are not recorded in provenance. |
| Decision blocked | decision-register.md | Editable fields, kind mutability and expected-version behavior; authoritative Good/UoM association; C-R retry and unknown outcome; Warehouse wording; SQL fixture ownership/schema/isolation; production opening-stock policy and security provider. |
| Externally deferred | contexts, migration factories and snapshots | Real SQL equality/constraints, isolation, transactions, migration application, permissions and production security provider. Down drops master tables; history creation is outside migration transaction. |

IDs use V1 lossless bounded UTF-16 keys and immutable Company; domain kinds remain Good/Service; scope and authorization precede protected access. Cursor is bounded, resource/Company-bound, encoded but neither secret nor authenticated, and provides no snapshot. Context guards only tracked EF writes, not bulk/direct SQL. C-R creation is not automatically governed by C-M replay protocol; generated-ID retry after unknown outcome can create a second record.

## Status and source mapping

FSPEC-SHARED-001 and BR-PROD-001/BR-INV-009 map to scoped application services and owner stores; FSPEC-SHARED-002, BREQ-SHARED-003 and FND-02..05 map to minimum create/read/page candidate code; BR-PROD-002 maps to ProductKind and fixture Good validation; BR-SHARED-006/007/009/010 and FSPEC-SHARED-005 map to stable references and scenario-local quantity only, with historical snapshot and authoritative UoM work deferred. See test-matrix.md and g03-coverage.md for named tests and boundaries.

FND-02/04: C-R create candidates, SQL and retry evidence deferred. FND-03/05: read and cursor candidates, maintenance decision-blocked. No physical API or production composition. Repository engineering is **partial**: unresolved approved-contract maintenance and SQL/fixture design must not be treated as completed. Provider-free checks pass only within their scope; external verification and formal G06 acceptance remain pending.

## G06-DEC-01 governance clarification

The remaining work is partitioned in owner-decision-brief.md. SQL unavailability alone is external verification, not an unimplemented provider-free repository feature. The G03 Warehouse table wording is a documentation ambiguity, not a competing higher-authority ownership decision; the Inventory interpretation for this batch remains explicitly authorized. Current in-memory fixtures and EF code are implemented candidates within their stated scope; maintenance, physical fixture design and formal acceptance remain separate dimensions.
