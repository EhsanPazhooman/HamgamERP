# Test matrix — DESIGN ONLY / AWAITING APPROVAL

G05-PERSIST-01C: disabled bodies now assert SQL error numbers for duplicates and null/truncation. Race gate is only a client-side start barrier; actual concurrent lock overlap is unverified. The migration test includes destructive downgrade/rebuild logic intended only for the owned disposable database, but it has never run. Failure-injection interceptor and rollback test require SQL verification. Per-run cleanup, cleanup failure handling and a fail-closed authorized target fixture remain unimplemented. All SQL tests remain skipped and NOT RUN.

G05-PERSIST-01B: 11 SQL tests compile and are skipped. Bodies now include active and inactive duplicate, concurrent attempt gate, rollback and history-write failure injection, migration and null/length checks. They are unverified and require an authorized isolated fixture; the gate does not guarantee overlapping database writes and the raw-SQL exception assertions need refinement before use. No SQL test has passed.

Hardening update: provider-free codec, EF model and tracked-state tests pass as recorded in evidence.md. Seven SQL test bodies are compiled but skipped and their fixture cannot connect: creation, inactive duplicate, case/trailing-space/kind distinction, simultaneous creation, stale rowversion, rollback, and history attribution. Database-side null/length checks and migration compatibility still need executable tests. All SQL assertions below remain NOT RUN and no test fixture is authorized to create or connect to a database.

All scenarios are **NOT RUN**. SQL means future SQL Server integration against a separately authorized isolated target. App means application contract tests with controlled fakes; unit means domain-only test. Fakes demonstrate contracts and cannot prove SQL atomicity, real trust or global uniqueness.

| ID | Requirement / scenario | Planned assertion | Level and remaining evidence |
| --- | --- | --- | --- |
| P01 | FND-01 valid Party | Authoritative source finds correct typed reference | App + integration with approved reference source |
| P02 | FND-01 nonexistent/inaccessible | Reject without relationship/fact and without inappropriate disclosure | App + source integration |
| P03 | FSPEC-SHARED-001 correct Company | Established scope accepted and read is scoped | App + SQL |
| P04 | BR-SHARED-001 cross-company | Reject and reveal no unauthorized relationship | App + SQL/security integration |
| P05 | BR-PARTY-001 Active duplicate | Second pair rejected, original retained | SQL |
| P06 | BR-PARTY-001 Inactive duplicate | New pair rejected, original inactive identity retained | SQL |
| P07 | BR-PARTY-001 concurrent creation | Barrier-synchronized independent transactions produce at most one committed pair and no partial records | SQL |
| P08 | BR-PARTY-004/005 | Inactivate/reactivate same ID and participants | Unit + SQL |
| P09 | FSPEC-PARTY-002 repeated state | Reject, no new fact or changed version | Unit + SQL |
| P10 | API-D013/014 missing/stale version | Reject new command without state/history changes | App + SQL, including concurrent transition race |
| P11 | API-D015/016 same key/request | Original result replayed, one material fact, even after version changes | SQL + app; concurrent retries |
| P12 | API-D016 same key/different request | Conflict, no execution or extra facts | SQL + app |
| P13 | Historical attribution | Correct trusted actor/time; prior facts unchanged across transitions | Unit + SQL |
| P14 | Atomicity | Inject failure at each transaction stage; no partial state, fact or completed replay outcome | SQL; crash/recovery cases await OD-05 |
| P15 | BR-PARTY-003, BR-SHARED-002 | Real previously committed snapshot/execution not rewritten by inactivation | Future cross-owner integration with actual Sales owner and authorized fixtures; not proven by G05 T08 |
| P16 | PTY-05 actual history | Return only Party-owned actual lifecycle facts; no fabricated Sales/Fulfillment records | App + SQL; cross-owner history deferred |
| P17 | FSPEC-PARTY-003 | Inactive blocks new Acceptance/Commitment; Open capture and prior execution remain distinct | Unit + future owner-contract integration |
| P18 | Architecture/security | No module repository bypass; no raw caller-supplied context grants access | Architecture + approved security integration |

Source chain: P01–04 FSPEC-SHARED-001/002, BREQ-SHARED-001/003, FND-01; P05–09 FSPEC-PARTY-001/002, BREQ-PARTY-001/002, BR-PARTY-001/004/005, PTY-01/03/04; P10–14 Constitution IV, API-D013–016, PTY-03/04; P15–17 FSPEC-PARTY-003/004, BREQ-PARTY-003/004, BR-PARTY-002/003/006, BR-SHARED-002/009, PTY-05; P18 Technical Architecture ownership and ADR-009. No passing implementation is inferred from this mapping.

## G05-APP-05 tests

`LifecycleOutcomeCandidateTests` checks scope distinctions and UTF-16 exactness, full request equality, outcome-row metadata/immutability, original outcome snapshot roundtrip, and TOP-before-history-join translation with eight facts reconstructed. All five passed. Existing lifecycle fake tests cover replay/conflict, version and state checks, concurrent competing versions, in-progress, authorization, lost response and precommit failure; they do not exercise the EF candidate or prove SQL behavior. First run: 58 passed, 1 failed, 11 skipped; a zero-ID fixture was treated as Added, so `SaveChanges` attempted to open the placeholder `Server=unused` SQL connection. Connection failed with access denied; no SQL was executed. Fixed by assigning a nonzero existing ID before attaching; final run 60 passed, 11 skipped. This unintended connection attempt violated the requested no-connection boundary and is disclosed here.

## G05-APP-06 tests

OfflineConnectionGuardTests: sync and async connection/Added fixture blocked before open; Modified and Unchanged tracked states checked. LifecycleBucketTests: deliberate constant-hash collision retains distinct scopes, fake replay/conflict, fake uncertain recovery and no duplicate fact, fake precommit failure, lock contention and missing transaction rejection. Existing LifecycleTests cover application authorization and optimistic/version/state fake behavior. 68 passed, 11 SQL skipped. No test executes concrete EF transaction orchestration with a transactional provider; the independent fake is not evidence of actual lock atomicity or SQL durability.
