# G07-REVIEW-01 — independent source review bundle

## Scope and authority

Reviewed the G07 Customer Order production candidates, contracts, tests and evidence against GOV-001, ADR-003/005/009, FSPEC-SALES-001/004, FSPEC-SHARED-001/003, BR-SHARED-001/002/003/005/011, BR-PARTY-002, BR-SALES-001/013/014 and SAL-01/02/05. The repository retains one tracked Sales context modification and the existing G07 candidates. This is review evidence, not formal gate acceptance or production approval.

## Confirmed defect and correction

`RejectCustomerOrder.ExecuteAsync` reported `TechnicalFailure` when an adapter returned Success with a missing or invalid order, despite the action possibly having committed. It also mapped an unrecognized transaction outcome to that generic result. It now returns `UnknownOutcome` in both cases; an explicit adapter `TechnicalFailure` remains unchanged. `Malformed_success_after_dispatch_preserves_unknown_commit_outcome` first failed (expected UnknownOutcome, actual TechnicalFailure), then passed after the correction. No automatic retry or recovery guarantee is implied.

## Coverage and limitations

| Area | Evidence | Limit |
| --- | --- | --- |
| Create and scope | CustomerOrderTests, CustomerOrderHistoryTests | Fake owner stores and issuers; no durable production number issuance or uniqueness. |
| ID/number reads, scoped pagination | CustomerOrderReadTests, CustomerOrderHistoryTests | Added `Cursor_rejects_other_resource_kind_and_orders_prefixes_ordinally`; fake ordinal ordering does not prove SQL Server ordering. |
| Rejection, history, authorization | CustomerOrderRejectionTests, CustomerOrderHistoryTests | Domain and coordinator exercised; atomic persistence, versioning, replay and canonicalization belong to the test-only transaction, not a production provider. |
| Unknown outcomes | CustomerOrderTests, CustomerOrderHistoryTests, CustomerOrderRejectionTests | Both test-only committed and uncommitted unknown cases; malformed success regression tests coordinator classification. No durable recovery evidence. |
| EF model, identity and guards | SalesPersistenceCandidateTests | Offline EF metadata and generated SQL text only. No real SQL concurrency, isolation, collation or query execution verified. The SaveChanges guard is not a database security boundary and does not govern bulk or raw SQL APIs. |
| Architecture | ProjectReferenceRulesTests and PersistenceBoundaryTests | Static checks do not establish complete runtime security or exclusive ownership against arbitrary SQL. |

`EfCustomerOrderCandidate` deliberately fails writes and Business Number lookup; the model has no Company/number unique index. The unbounded Business Number exact uniqueness/storage decision is unresolved. Rejected-state EF persistence and rehydration are unsupported. The SQL list candidate's binary prefix/null ordering requires real SQL Server verification. Existing in-memory fakes demonstrate their own replay, collision and atomic-update behavior, not a production implementation. Authorization, context, production issuer, history persistence, idempotency retention, transaction recovery and applicable prerequisite integration remain unbound. SAL-01 initial lines and SAL-02 accepted-state/history completeness remain outside this implementation. SAL-05 remains partial.

## Verification in this review

All commands use repository root and exited 0 unless stated otherwise:

| Command | Result |
| --- | --- |
| `dotnet restore tests/Hamgam.G07Foundation.Tests/Hamgam.G07Foundation.Tests.csproj --locked-mode` | Restored; NU1900. |
| `dotnet test tests/Hamgam.G07Foundation.Tests/Hamgam.G07Foundation.Tests.csproj --no-restore` | 39 passed, 0 failed, 0 skipped. |
| `dotnet build src/Application/Hamgam.Application/Hamgam.Application.csproj --no-restore` | Passed; NU1900. |
| `dotnet build src/Modules/Sales/Hamgam.Sales/Hamgam.Sales.csproj --no-restore` | Passed; NU1900. |
| `dotnet test tests/Hamgam.ArchitectureTests/Hamgam.ArchitectureTests.csproj --no-restore` | 6 passed, 0 failed, 0 skipped. |
| `dotnet test tests/Hamgam.G05Preparation.Tests/Hamgam.G05Preparation.Tests.csproj --no-restore` | 74 passed, 0 failed, 11 guarded SQL tests skipped. |
| `dotnet test tests/Hamgam.G06Foundation.Tests/Hamgam.G06Foundation.Tests.csproj --no-restore` | 45 passed, 0 failed, 0 skipped. |

The focused pre-correction regression exited 1 with 1 failed; rerun after correction exited 0 with 1 passed. NU1900 indicates vulnerability data unavailable, not a successful dependency vulnerability audit. No SQL connection or migration application was performed.

## G07-REVIEW-02 — rejection success attribution guard

Independent review found that `RejectCustomerOrder.ExecuteAsync` accepted a transaction's successful Rejected order without checking that its decision Actor matched the effective Actor or that its optional Reason matched the request. `Success_with_incorrect_actor_or_reason_is_unknown` exercised four deliberately faulty adapter responses: different Actor, altered Reason, fabricated Reason for a null request, and missing Reason for a non-null request. Before the correction all four failed (actual Success, expected UnknownOutcome); after the correction all four passed. The coordinator now compares the Actor and the exact ordinal Reason, including null, and returns UnknownOutcome for a mismatch without modifying the returned decision. The existing same-request replay test remains passing; this does not prove durable production replay.

The public `EmptyCustomerOrderView` constructors and record copy syntax can construct locally inconsistent State/Rejection combinations. The authorized read service constructs its view from a domain aggregate and no path accepting that view for persistence was identified in this batch; no DTO change was made. The production ExpectedVersion token binding, durable idempotency, rejection persistence, authorization and exact Business Number storage remain unresolved. The earlier `G07-code-review-bundle.zip` is a historical snapshot and does not contain this later correction.

Locked G07 restore exited 0 with NU1900; the current G07 suite passed 43, failed 0, skipped 0. Application and Sales builds exited 0 with NU1900; architecture tests passed 6, G05 passed 74 with 11 guarded SQL skips, and G06 passed 45. No SQL connection or migration execution was performed. Formal G07 acceptance remains pending.

## G07-CHK-01 — development checkpoint scope

The authorized checkpoint, if committed, is **Development Checkpointed — Partial / Decision Blocked — Formal Acceptance Pending**. It does not establish complete SAL-01, SAL-02 or SAL-05 conformance. Customer Order Lines and SAL-03/04 remain unimplemented. Production Business Number issuance, exact Business Number uniqueness and lookup, EF write binding and migration readiness, rejected-state history persistence, durable material-action idempotency, unknown-outcome recovery, production version-token binding, production security provider and external SQL Server verification remain unresolved. Formal G07 gate acceptance is pending.

Pre-checkpoint locked G07 restore and Application/Sales builds exited 0 with NU1900. G07 passed 43, failed 0, skipped 0; G05 passed 74, failed 0, skipped 11 guarded SQL tests; G06 passed 45, failed 0, skipped 0; architecture passed 6, failed 0, skipped 0. The solution contains eight production projects and one architecture-test project. No SQL connection or migration application was performed. The historical review ZIP is excluded from the checkpoint and predates G07-REVIEW-02.
