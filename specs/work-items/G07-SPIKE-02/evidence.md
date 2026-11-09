# G07-SPIKE-02 — transactional uniqueness protocol feasibility

**TECHNICAL PROTOCOL CANDIDATE / OWNER DECISION PENDING / EXTERNAL SQL VERIFICATION PENDING.** Option B is challenged here; no architecture or business equality policy is approved, and no SQL was executed.

## A. Approved requirements

GOV-001 governs authority. Domain Model §21, BR-SHARED-003/004/005/011/013, FSPEC-SHARED-003 and SAL-01/02 establish Business Number distinct from technical identity, issuance at initial creation, Company + Business Object Type uniqueness, owner-specific lookup, historical continuity and non-reuse. They do not select number formatting, a new length bound, physical encoding, lock scheme or production recovery contract. SAL-01 is C-R; this analysis does not silently impose the full C-M idempotency protocol.

## B. Observed current implementation

`CustomerOrderBusinessNumber` rejects null/empty/whitespace-only, otherwise stores the original .NET string; record equality currently follows string value equality. `CustomerOrderRow` maps UTF-16 code units to two big-endian bytes each, with checked allocation and exact in-memory round trip for tested inputs. `SalesDbContext` maps required Number to `varbinary(max)` without a Company/number unique constraint; tracked writes are blocked. `EfCustomerOrderCandidate` declines Create and throws for number lookup. This is the current candidate behavior, not owner approval of ordinal UTF-16 business equality. See G07-SPIKE-01 for evidence. SQL and .NET have finite storage/allocation capacities; no new business-visible maximum is approved.

## C. Option B — NON-DEPLOYABLE / NOT APPROVED protocol candidate

1. Establish trusted Company, owner object type, operation and proposed number, without inventing a business format. Begin a transaction using a specifically approved isolation/read strategy.
2. Construct a deterministic, versioned lock resource for the **same Company + object type**; acquire an exclusive transaction-owned lock in the designated database/principal namespace. Any hashing is solely for lock grouping, never value equality. No number is normalized or truncated to form equality.
3. Check acquisition result. On timeout, cancellation, deadlock or error, do not check-and-write as though locked; execute the designed rollback/cleanup and return the appropriate non-success. Distinguish cancellation and uncertain transaction state.
4. Only after lock acquisition, perform a **fresh authoritative** duplicate/history ownership read. Do not use a cached/pre-lock result or a transaction snapshot whose visibility predates another holder's commit. A lock itself is not a unique constraint.
5. Compare the complete stored number with the proposal, including length and every UTF-16 code unit under the *candidate* byte-equality policy. Preserve exact original values; SQL comparison behavior must be demonstrated, including trailing zero bytes. Treat inconsistent/multiple matches as an integrity error.
6. Retain a durable owner record or tombstone after closure/cancellation or permitted deletion. Existing numbers remain attributed and cannot be silently reassigned.
7. Insert authoritative Customer Order and any required durable number ownership record in the **same transaction**. No partial state or separate best-effort reservation should masquerade as success.
8. Commit atomically; report Success only on known successful commit. Roll back known pre-commit failures; distinguish physical capacity errors from duplicate values and never truncate.
9. If commit outcome cannot be established, return unknown rather than Success or known non-commit. Use only a separately approved recovery/retry contract; a later duplicate does not prove which request committed.

**Critical assumptions to challenge:** every writer, including administrative repair, migrations, bulk and direct SQL, must obey the same lock and retention protocol or be prevented from writing; all use the same database and principal namespace; every same-scope write maps to the same lock; post-lock read visibility and exact full-value SQL comparison are proven; check, history ownership and insert share one transaction; all errors trigger correct transaction cleanup. A separate authentication/authorization and issuer contract is still required. Coarse locks serialize unrelated values in one scope and can cause head-of-line blocking. Cross-scope work remains independent only where resource construction does not collide. Lock hashes or resource-name collisions are acceptable only if they cause *extra serialization*; unequal numbers must still be compared in full and allowed. Different locks for the same scope are unsafe.

For a possible SQL Server application lock, Microsoft documents a 255-character `@Resource` limit with truncation of longer names; names are binary compared, and database ID, principal and resource together determine the namespace. Transaction-owned locks require an active transaction. The caller must distinguish success (`0` immediate, `1` after waiting) from timeout (`-1`), cancellation (`-2`), deadlock victim (`-3`) and call error (`-999`). In particular, the documented application-lock deadlock return does not itself roll back the requesting transaction; required rollback is the caller's responsibility. These are platform facts, not an approved design. [Microsoft `sp_getapplock`](https://learn.microsoft.com/en-us/sql/relational-databases/system-stored-procedures/sp-getapplock-transact-sql?view=sql-server-ver17).

## D–E. Provider-free model checks and counterexamples

`tests/Hamgam.G07Foundation.Tests/BusinessNumberProtocolModelTests.cs` is a deterministic, single-threaded sequential interleaving **MODEL CHECK**, using the actual production row mapper for sampled values. Locks, wait, capacity and commit are simulated. It is not a SQL Server runtime, asynchronous scheduler, exhaustive model checker, physical constraint, production service or proof of concurrent behavior. Its length-prefixed scope labels and eight-byte capacity in one test are test inventions, not proposals for production lock names or a business maximum.

| Scenario | Test / modeled outcome |
| --- | --- |
| T01 same number, T06 waiter | Same_number_waits_then_fresh_check_rejects_duplicate — waiter runs after first commit and detects duplicate. |
| T02 different numbers | Different_numbers_serialize_in_same_scope_but_both_survive — same-scope contention does not imply equality. |
| T03 Company, T04 object type | Distinct_companies_and_object_types_are_independent_scopes — abstract scopes, not multi-company deployment approval. |
| T05 lock failure, T08 rollback | Failed_lock_and_rollback_do_not_reserve_or_insert — fail closed and next writer can proceed in the model. |
| T07 stale pre-lock snapshot | Prelock_snapshot_can_miss_committed_value_and_cause_duplicate — intentionally unsafe path produces two rows; this counterexample illustrates why a fresh post-lock read matters. |
| T09 lost acknowledgement | Lost_commit_response_remains_unknown_even_when_record_exists — retry finds duplicate but cannot identify the original request. No safe replay is claimed. |
| T10 bypass | Bypass_writer_breaks_uniqueness_despite_cooperating_lock — bypass inserts two duplicates despite a held lock. |
| T11 closure/deletion | Closure_preserves_number_but_unsafe_delete_permits_reuse — retention works only while the model preserves ownership; deliberate deletion shows the failure. |
| T12 lock collision | Colliding_lock_names_add_contention_not_value_equality and Different_numbers_serialize_in_same_scope_but_both_survive — intentionally shared locks block contenders but exact values/scopes remain distinct. No cryptographic collision guarantees are assumed. |
| T13 very long value | Model_capacity_rejection_is_explicit_and_does_not_define_a_business_limit — simulated eight-byte physical ceiling yields failure/no row, not evidence of SQL capacity. |
| T14 exact candidates | Candidate_exact_bytes_distinguish_case_whitespace_unicode_and_nulls — production row bytes keep sampled values distinct under the modeled byte policy, not an approved business rule. |

Focused `dotnet test tests/Hamgam.G07Foundation.Tests/Hamgam.G07Foundation.Tests.csproj --no-restore --filter FullyQualifiedName~BusinessNumberProtocolModelTests`: exit 0, 11 passed, 0 failed, 0 skipped. Full G07 test run: exit 0, 60 passed, 0 failed, 0 skipped. Locked restore and Application/Sales builds exited 0 with NU1900; architecture 6 passed, G05 74 passed/11 guarded SQL skipped, G06 45 passed. NU1900 leaves dependency vulnerability verification incomplete.

## F. Proposed controlled SQL verification — NOT EXECUTED; separate authorization required

Only after a reviewed physical design and explicit owner authorization: provision a uniquely named **disposable isolated database**, using no production data or credentials; establish creation/cleanup authority and verify exact target before any operation. Execute through a documented harness, record SQL Server version, isolation settings and connection identities; remove only the explicitly authorized disposable database after verification under its approved cleanup procedure. Do not run this plan as part of this spike.

| Test group | Proposed measurements / assertions |
| --- | --- |
| Value/equality | Exact full byte and length comparison for empty-invalid boundaries, case, trailing spaces and zero bytes, embedded nulls, composed/decomposed text, supplementary characters, lone surrogates, long values and capacity failures; actual parameter/storage round trips. |
| Namespace/acquisition | Same/different database IDs, principals, resource names and 255-character behavior; success, wait, timeout, cancellation, deadlock return/rollback, and permissions. Validate target and cleanup. |
| Isolation/stale reads | Actual READ COMMITTED/RCSI/SNAPSHOT or other chosen configuration; establish read snapshots before waiting and demonstrate the approved post-lock read really observes prior commit. |
| Concurrency | Coordinated barriers for simultaneous same number, distinct values same scope, distinct Companies/types, and deliberately colliding lock names; verify committed owner rows and timeout outcomes. |
| Bypass and history | Attempt direct SQL, bulk, administrative and deletion paths with deployed privileges; prove all-writer enforcement and non-reuse after finality/history retention. |
| Rollback/uncertainty | Fail before lock, after lock, after ownership insert and at commit; simulate process/connection loss around commit, verify atomic state and recovery classification with the approved recovery contract. |
| Contention and capacity | Measure wait time, throughput and log/storage costs under representative workloads; characterize oversize failure without treating platform capacity as an approved business limit. |

## G–I. Owner decisions, alternatives and stop/go

**Owner decisions required:** (1) intended business equality for case, whitespace, normalization and invalid UTF-16 code units; (2) whether any business-visible bound is authorized and migration of existing values; (3) Option A/B/C or another physical approach, exact comparison and practical limits; (4) durable number-ownership retention and all-writer permissions; (5) Company/type lock resource encoding, database/principal scope, isolation, failover and capacity; (6) issuance and unknown-commit recovery; (7) separate authorization for disposable SQL testing and later production design.

**Tradeoffs:** A offers a database uniqueness constraint if an approved bounded, exact representation fits the composite index key; it cannot be inferred from physical limits. B preserves full candidate values up to finite storage limits but depends on every writer, verified fresh reads and potentially costly coarse locks. C adds hash-assisted lookup/locking and throughput opportunities but requires exact comparison, collision-safe bucket serialization and hash-version discipline. Hash-only uniqueness is unacceptable for exact semantics. [SQL Server index and key limits](https://learn.microsoft.com/en-us/sql/t-sql/statements/create-index-transact-sql?view=sql-server-ver17).

**STOP** production persistence if equality, representable capacity, historical retention, all-writer enforcement, transaction/visibility semantics or unknown-outcome recovery remain unresolved, or if required disposable SQL tests are unapproved or fail. No GO is granted here. A future GO requires explicit owner approval of the concrete semantics and design, reviewed migration/permissions, successful authorized SQL integration evidence, and security/recovery review.

**Recommendation:** proceed to an owner decision review using these counterexamples, then—only after a specific design and isolated environment are authorized—test the selected protocol against disposable SQL Server. Do not adopt Option B merely because the model passes.

## G07-SPIKE-CORR-01 — snapshot aliasing correction

Independent review identified that `Snapshot()` copied only the collection: each snapshot entry still shared the authoritative mutable `Number` byte array. The focused test `Snapshot_bytes_are_isolated_and_later_commits_do_not_change_snapshot` first failed because mutating a snapshot byte changed the result of the committed-state lookup. The model now creates a new entry with a cloned Number array, preserving Scope and Closed. The test then passed and also checks that a later commit does not appear in the earlier snapshot, that the original remains a duplicate, and that a distinct prefix-sharing value is accepted. The existing `Prelock_snapshot_can_miss_committed_value_and_cause_duplicate` and `Bypass_writer_breaks_uniqueness_despite_cooperating_lock` counterexamples continue to pass in the model suite. This corrects test-model aliasing only; no production semantics changed.

The model's `Rollback` has no provisional number-ownership write to undo; its `Close` selects an entry by Scope rather than exact Business Object/Number identity; `UnsafeDelete` is deliberately destructive and is not a production deletion model. Sequential `Commit` is not real concurrency. The test does not prove any SQL Server runtime property, atomic rollback, isolation or durable historical ownership. Both existing ZIP archives predate this correction.

The focused regression was RED before correction: exit 1, 1 failed; GREEN after correction: exit 0, 1 passed. Locked restore exited 0 with NU1900; the complete model suite passed 12, full G07 passed 61, architecture passed 6, G05 passed 74 with 11 guarded SQL tests skipped, and G06 passed 45. Application and Sales builds exited 0 with NU1900. No SQL connection or migration execution was performed. Option B, business equality and production persistence remain unapproved; owner decision and external SQL verification remain pending.
