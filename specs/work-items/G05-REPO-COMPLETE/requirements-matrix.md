# Requirements matrix

Tests are provider-free unless explicitly stated. Every listed test passed locally; SQL and integration columns remain unverified. Names in code are grouped and should not be read as independent tests for each label. FSPEC/BREQ source publication and decision scope remain as recorded by GOV-001.

| ID | Requirement in scoped terms | Implementation | Automated evidence | Unverified / decision |
|---|---|---|---|---|
| FSPEC-SHARED-001 / BREQ-SHARED-001 | Company-scoped operations and references | context and authorization seam, scoped store | A01–03, A06/A11/A16, A12–15, L16–18, QuerySqlEnforcesCompanyKindAndBoundedOrdinalOrderWithoutConnection | Real trust, database isolation; OD-04/07/08 |
| FSPEC-SHARED-002 / BREQ-SHARED-003 | Minimum foundational data and stable valid references | typed references and lookup seam | A04/A05, A06/A11/A16, MappingPreservesTypedParticipantsAndBinaryIdentity | Authoritative Party source, search criteria; Product/Warehouse outside this batch; OD-08 |
| FSPEC-PARTY-001 / BREQ-PARTY-001 | Stable Company–Party relationship, unique through lifecycle | domain, application create/read and EF adapter/index | A07–10, A12–15, A17, SqlServerModelHasAllStatesUniquePairAndConcurrencyToken | SQL uniqueness/races; real reference; create durable retry semantics OD-05/06/07/08 |
| FSPEC-PARTY-002 / BREQ-PARTY-002 | Inactivate/reactivate preserving identity and history | domain, lifecycle service, primitive | L01–09, L19–20, L23; MappingReconstructsAttributedHistoryAndStableIdentity | Durable transaction and replay, SQL concurrency/rollback; OD-05/06/07 |
| FSPEC-PARTY-003 / BREQ-PARTY-003 | Show relationship-state eligibility | PartyLifecycleService.EligibilityAsync | L21/L22/L24 | Real other-domain action guards and authoritative snapshot; OD-07 |
| FSPEC-PARTY-004 / BREQ-PARTY-004 | Relationship history and linked actual operational history | PartyRowMapper, lifecycle query; unavailable capability marker | L23/L24, MappingReconstructsAttributedHistoryAndStableIdentity | Sales/Fulfillment owner contracts and actual facts unavailable; OD-07 |
| BR-PARTY-001 | One relationship per Company and Party including inactive | atomic store contract and unique index | A07–09/A17, model index test | SQL enforcement/race; OD-06 |
| BR-PARTY-002 | Active relationship required for new commitment | domain eligibility | L21/L22/L24 | Sales action-time revalidation; OD-07 |
| BR-PARTY-003 | Existing valid commitments survive inactivation | eligibility preserves execution; no Sales writes | L21/L22/L24, G05_T08_PriorSnapshotIsUnaffected | Actual commitment/execution integration; OD-07 |
| BR-PARTY-004 | Reactivation retains identity | immutable domain | L01–04/L19/L23 | SQL persistence; OD-06 |
| BR-PARTY-005 | Relationship participants remain stable | domain and tracked guards | L01–04/L19/L23, ParticipantModificationIsRejectedBeforeDatabaseAccess | Direct SQL protection; OD-06 |
| BR-PARTY-006 | Open request capture remains possible after inactivation; no new acceptance | eligibility | L21/L22/L24 | Sales integration and other guards; OD-07 |
| FND-01 | Find/reference existing Party in Company scope | LookupReferenceAsync, IPartyReferenceReader | A04/A05, A06/A11/A16 | Only supplied ID lookup; no authoritative provider/search, OD-04/08 |
| PTY-01 | Create initial Active relationship for existing scoped Party | CreateAsync, EfCustomerRelationshipStore.TryCreateAsync | A07–10, A17, model index test | SQL and authoritative existence/race, idempotency decision; OD-05/06/07/08 |
| PTY-02 | Scoped read/list typed Party and state | ReadAsync/ListAsync, EF queries and mapper | A12–15, QuerySqlEnforcesCompanyKindAndBoundedOrdinalOrderWithoutConnection | SQL ordering, scoped execution and consistent history snapshot; OD-06/07 |
| PTY-03 | Versioned idempotent inactivation with attributed fact | PartyLifecycleService, domain, transaction contract, EF primitive | L01/L05/L07–20/L23 | No durable idempotent transaction; OD-05/06/07 |
| PTY-04 | Versioned idempotent reactivation, same ID | PartyLifecycleService, domain, transaction contract, EF primitive | L02–04/L06–20/L23 | No durable idempotent transaction; OD-05/06/07 |
| PTY-05 | Current eligibility and actual history | eligibility and Party history; operational history unavailable | L21–24, MappingReconstructsAttributedHistoryAndStableIdentity | Snapshot and owner-module integrations; OD-06/07 |

## G05-APP-04 update — incomplete item classifications

This update supersedes the earlier separate-read description. PTY-02 Party state/history now use one scoped left-join statement, with bounded listing window before the join and deterministic mapping. It does not prove a statement-level snapshot under every SQL isolation mode. A: integration with a configured consistent SQL isolation boundary remains; B: isolation decision OD-06/07; C: SQL execution, concurrency and ordering evidence remain. PTY-03/04: A: durable idempotency reservation/outcome/fencing adapter and schema missing; B: OD-05/06/07 candidate choices remain unapproved; C: SQL atomicity and recovery tests pending. PTY-05/FSPEC-PARTY-004: D: actual Sales/Fulfillment history contracts and facts remain unavailable; A/B/C as for Party read and durable commands. FND-01: A/D: authoritative Party reference provider/search not supplied; B: OD-04/08; C: production security/source validation. PTY-01: A/B: durable retry decision and provider integration; C: real SQL uniqueness and concurrent creation. Existing matrix rows above continue to apply with these qualifications.

## G05-APP-05 coverage update

FND-01 remains a compiled fake-tested lookup seam without an authoritative provider. PTY-01/02 have compiled EF read/create candidate and offline query tests; SQL uniqueness, ordinal ordering and isolation remain unverified. PTY-03/04 application and controlled fake tests pass; Party outcome entity, codecs and migration are now prepared but the durable transaction adapter is not implemented. PTY-05 returns Party facts and eligibility in application/fake tests; authoritative Sales/Fulfillment operational history remains unavailable. Production Actor/Company and authorizer integration remains absent for all operations. The Owner-approved semantic scope and canonical equality are recorded in the G05-PERSIST-01 decision register; physical locking and recovery source work remains.

## G05-APP-06 update

PTY-03/04 now have a non-production EF transaction candidate (`EfPartyLifecycleTransaction`, `SqlLifecycleBucketLock`) with transaction-scoped hashed lock, full scope comparison, recorded outcome and unknown-commit lookup. Compilation and independent fake contract scenarios pass; the actual EF/SQL transaction is not executed by provider-free tests. SQL isolation, permissions and durability remain unverified. FND-01 production Party source/trust remains absent; PTY-01/02 SQL behavior remains unverified; PTY-05 Sales/Fulfillment history remains unavailable. Existing OD-04/05/06/07/08 remain open to their stated extent.

## G05-APP-07 operation readiness matrix

A = implemented and provider-free tested; B = SQL candidate prepared but unverified; C = production integration/Owner decision; D = external evidence; E = later module owner. Categories are not acceptance claims.

| Operation | A | B | C / D / E |
|---|---|---|---|
| FND-01 | Typed reference/accessibility seam and fake tests | No authoritative EF Party master provider | C OD-04/08 trusted identity/source; D source/security validation |
| PTY-01 | Create orchestration and fake uniqueness tests | EF create and all-state unique index/migration | C OD-05/08 production retry/reference; D SQL uniqueness and race |
| PTY-02 | Scoped query/mapping and ordinal model tests | EF scoped TOP then history join, length tie-break | C OD-06/07 isolation; D SQL binary ordering, scope and snapshot |
| PTY-03 | Authorization and actual extracted orchestration tested with controlled units | EF transaction, app-lock, history/outcome candidate | C OD-04/05/06/07; D SQL lock/rollback/recovery; E Sales commitment integration |
| PTY-04 | Same as PTY-03 with domain identity/history tests | Same EF candidate | C/D same; E downstream integrations |
| PTY-05 | Relationship-state eligibility and actual Party history, unavailable marker | Joined Party read candidate | C OD-04/06/07; D isolation; E actual Sales/Fulfillment history and action-time guards |
