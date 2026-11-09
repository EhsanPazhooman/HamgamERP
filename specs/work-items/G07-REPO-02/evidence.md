# G07-REPO-02 rejection foundation

Approved semantics: FSPEC-SALES-004, SAL-05, BR-SALES-013/014 and BR-SHARED-002 require an explicit final rejection of an Open order, including empty orders and inactive relationships, with an immutable actor/time decision and optional reason. SAL-05 is C-M and requires target version and scoped idempotency. API sections 5.2–5.3 retain unresolved concrete token, key retention, canonicalization and recovery decisions. No acceptance is implemented.

| Source | Code | Provider-free test |
| --- | --- | --- |
| FSPEC-SALES-004, SAL-05, BR-SALES-013/014, BR-SHARED-002 | Sales/Domain/CustomerOrder.cs | Open_empty_order_rejects_with_immutable_attributed_decision; Final_rejection_cannot_repeat_or_reopen; Order_captured_with_inactive_relationship_can_be_rejected_without_issuing_another_number |
| SAL-05, FSPEC-SHARED-001, ADR-009 | Application/Sales/RejectCustomerOrder.cs; Sales/Contracts/ICustomerOrderRejectionTransaction.cs | Context_authorization_company_and_version_fail_closed |
| SAL-05, API 5.2–5.3 | Application/Sales/RejectCustomerOrder.cs; Sales/Contracts/ICustomerOrderRejectionTransaction.cs | Failures_and_unknown_outcomes_do_not_report_success; Test_transaction_replays_same_request_conflicts_on_change_and_does_not_repeat_final_decision |

Domain transition returns a new aggregate with one immutable rejection fact. Application validates trusted context, operation authorization and presence of version/key; the transaction seam owns authoritative scope, version, prerequisite evaluation, atomic fact/outcome and replay. The in-memory test transaction demonstrates only that one fake implementation can coordinate these operations; it does not prove production atomicity, SQL isolation, concurrent replay, durable idempotency or recovery. There is no production transaction, security, clock or approval binding, and no durable rejection history. Exception after dispatch is treated as unknown; cancellation propagates and can also leave the result unknown. Formal acceptance is pending.

G07-REPO-01's unbounded Business Number exact uniqueness and lookup decision remains an external dependency; its blocked EF writes and lookup are unchanged. SQL verification is deferred and no migration applied. Rejected state persistence and history rehydration are not implemented. Do not treat this candidate as full SAL-05.

Project-count provenance: `docs/planning/G04_SDK_10_0_403_Change_Evidence.md` and `specs/work-items/G05-REPO-COMPLETE/evidence.md` say nine **solution** projects. `tests/Hamgam.ArchitectureTests/ProjectReferenceRulesTests.cs` enumerates eight production projects plus that test project. ADR-005 explicitly does not prescribe an exact assembly tree. The assertion of nine production projects is not supported by these records; the solution was not changed.

## G07-REPO-02-B — rejected read and decision history

| Sources | Code | Provider-free test |
| --- | --- | --- |
| SAL-02/05, FSPEC-SALES-001/004, BR-SALES-013/014, BR-SHARED-002 | Application/Sales/ReadCustomerOrders.cs, Sales/Domain/CustomerOrder.cs | Created_order_rejection_and_reads_preserve_actual_immutable_history |
| SAL-02/05, FSPEC-SHARED-001 | Application/Sales/ReadCustomerOrders.cs, RejectCustomerOrder.cs | Replay_finality_and_scoped_reads_preserve_one_decision |
| SAL-05, API outcome semantics | Application/Sales/RejectCustomerOrder.cs, ReadCustomerOrders.cs | Failed_and_unknown_rejection_only_expose_committed_state |

The read projection exposes the actual immutable rejection fact separately from current state. The test-only shared store coordinates create, rejection and reads, and explicitly tests both committed and uncommitted possible observations following an unknown result. It is single-threaded and does not prove production persistence, concurrent atomicity, durable idempotency or recovery. EF writes and number lookup remain blocked; no SQL verification or migration. Production authorization, rejection persistence and historical rehydration remain decision blocked. SAL-02/05 remain partial and formal acceptance pending.
