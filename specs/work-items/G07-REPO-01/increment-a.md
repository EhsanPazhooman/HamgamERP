# G07-REPO-01 Increment A evidence

Repository implementation: `CustomerOrder` and `ICustomerOrderStore` belong to Sales; `CreateEmptyCustomerOrder` coordinates the Party-owned scoped lookup in Application. This is the empty-order portion of SAL-01, not the complete contract.

| Source | Code | Provider-free tests |
| --- | --- | --- |
| FSPEC-SALES-001, BREQ-SALES-001/003, BR-SALES-001, BR-PARTY-002, SAL-01 | Sales Domain/CustomerOrder.cs; Application/Sales/CreateEmptyCustomerOrder.cs | Active_and_inactive_relationships_create_empty_open_order; Missing_and_cross_company_relationships_are_rejected |
| FSPEC-SHARED-001, BREQ-SHARED-001, BR-SHARED-001 | Application/Sales/CreateEmptyCustomerOrder.cs | Missing_and_cross_company_relationships_are_rejected; Context_and_authorization_fail_closed |
| FSPEC-SHARED-003, BREQ-SHARED-004, BR-SHARED-003/005/011 | Sales Contracts/ICustomerOrderStore.cs; Application/Sales/CreateEmptyCustomerOrder.cs | Duplicate_number_and_identity_are_distinguished; Issuer_and_store_failures_do_not_report_success |
| FSPEC-SHARED-001, SAL-01 | Application/Sales/CreateEmptyCustomerOrder.cs | Denied_requests_do_not_issue_numbers_or_write; Incorrect_returned_relationship_identity_is_rejected_before_issuance |
| FSPEC-SHARED-003, BR-SHARED-011 | Sales Contracts/ICustomerOrderStore.cs | Same_number_is_allowed_in_distinct_company_scopes |
| SAL-01 technical outcome | Application/Sales/CreateEmptyCustomerOrder.cs | Known_persistence_failure_and_unknown_outcome_are_distinct; Cancellation_from_store_is_propagated |

Provider-free verification covers the test store only. Its uniqueness checks do not prove concurrency or durable persistence. The absence of downstream objects in the current model is checked structurally, not by integration with downstream stores.

Production number issuance and recovery are decision blocked; no production issuer, authorization provider, or Sales store binding is supplied. EF persistence, database uniqueness, SQL verification and decision history remain future work. Create retry and unknown-outcome recovery are unresolved. A store may report a known non-commit failure; an exception during persistence is classified as unknown. Cancellation propagates and may also leave the outcome unknown if persistence was dispatched. Optional initial lines remain unimplemented. Formal gate acceptance is pending.

## Increment B — Open order read subset

| Source | Code | Provider-free evidence |
| --- | --- | --- |
| SAL-02, FSPEC-SALES-001, FSPEC-SHARED-001/003, BR-SHARED-001/011 | Sales/Contracts/ICustomerOrderReader.cs; Application/Sales/ReadCustomerOrders.cs | Same_company_reads_preserve_open_empty_order_fields_without_mutation; Missing_foreign_and_faulty_store_responses_do_not_disclose; Identical_numbers_are_resolved_within_company |
| SAL-02, FSPEC-SHARED-001 | Application/Sales/ReadCustomerOrders.cs | Missing_context_and_denied_authorization_never_query_store; Scoped_ordinal_pages_have_validated_cursors_and_end; Read_store_failure_is_not_not_found |
| FSPEC-SALES-001, BR-PARTY-002 | Application/Sales/ReadCustomerOrders.cs | Captured_order_remains_readable_without_party_lookup |

Typed ID/number lookup and Company-scoped ordinal pages cover only currently represented empty Open orders. The API accepts no filtering or custom sorting. The reused G06 cursor is Company and resource-kind scoped; it is not a snapshot. FSPEC-SALES-010 accepted-order progress and SAL-02 actual decision history and line references remain unimplemented. No SQL store or production authorization is bound; provider-free adapters do not establish durable authority, database collation or snapshot behavior. Formal gate acceptance is pending.

## Increment C — offline Sales EF candidate

| Source | Code | Provider-free evidence |
| --- | --- | --- |
| SAL-01/02, FSPEC-SALES-001, FSPEC-SHARED-001/003, BR-SHARED-001/005/011 | Sales/Persistence/CustomerOrderRow.cs, SalesDbContext.cs | Model_has_sales_ownership_required_fields_and_distinct_key_without_false_number_uniqueness; Row_round_trips_identity_reference_number_and_open_without_truncation |
| SAL-02, FSPEC-SHARED-001 | Sales/Persistence/EfCustomerOrderCandidate.cs | Offline_queries_include_scope_bounded_ordinal_candidate_and_never_connect |
| FSPEC-SHARED-003, BR-SHARED-011 | Sales/Persistence/EfCustomerOrderCandidate.cs, SalesDbContext.cs | Blocked_write_and_number_lookup_fail_without_connection; Context_blocks_all_writes_before_opening_connection |

The candidate uses lossless V1 identifier bytes and unbounded UTF-16 code-unit bytes for Business Number. The Customer Order table would implicitly identify the object type. No Company/number unique index is claimed: an unbounded value cannot safely use a normal bounded SQL Server index, and no approved physical uniqueness or exact lookup mechanism is selected. Candidate writes return known non-commit and context writes are rejected; number lookup raises a technical failure. No duplicate or unknown outcome is fabricated. No migration was generated: selecting a lossless exact uniqueness/lookup design is the blocking decision. Proposed decision: approve a physically enforceable exact scheme without an unapproved visible length rule, and review collision handling, comparison and recovery before enabling writes. Production issuer and retry recovery remain decision blocked.

ID queries and bounded Company-scoped SQL windows are offline candidates. They follow the G06 payload-byte plus length ordering design because the V1 length prefix alone is not ordinal ordering. SQL Server padding, prefix/null and continuation behavior, uniqueness, constraints, transactions, and database execution need external SQL verification; model and query-string tests do not establish runtime behavior. No migration was applied. Formal acceptance remains pending.
