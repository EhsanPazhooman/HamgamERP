# Historical REPO-01 requirement traceability (current status follows)

Mapped, implemented, locally verified, externally deferred and decision blocked are separate columns. Local verification refers only to the named provider-free tests.

| Source | Mapped | Implemented | Locally verified | Externally deferred | Decision blocked |
|---|---|---|---|---|---|
| FSPEC-SHARED-001, BR-PROD-001, BR-INV-009 | Product.cs, Warehouse.cs, MasterDataServices.cs | Company ownership and scoped service reads | Product_access_create_conflict_and_scoped_listing; Warehouse_access_create_conflict_and_scoped_listing; Missing_or_denied_security_never_writes | Real boundary/security provider and durable stores | No |
| BREQ-SHARED-003, FSPEC-SHARED-002, FND-02/04 | Product.cs, Warehouse.cs, owner stores, MasterDataServices.cs | Minimum create seam only | invariant and create/conflict tests | Idempotency, attribution and SQL | Field selection |
| FND-03/05, UI-SCR-010/011 | MasterDataServices.cs | Scoped first-window read/list only | scoped listing tests | Real repository, continuation, UI | Editable fields and kind mutation |
| BR-PROD-002 | Product.cs | Good/Service classification only | Product_invariants_and_distinct_identity_types | Physical fulfillment | No |
| BR-SHARED-006/007/009/010, FSPEC-SHARED-005 | spec.md | Stable references; no historical snapshot or quantity operation | Identity immutability tests only | Snapshot and UoM behavior | UoM association |
| ADR-005, ADR-009 | owner contracts, services; existing architecture tests | Owner dependency direction and fail-closed seam | 6 architecture tests; security test | Real provider and SQL writes | Security provider |

Product versus Item and Warehouse versus Location are represented by absence of conflation; no Item or Location implementation is claimed. Tests use in-memory doubles and do not establish concurrent store atomicity or durable behavior.

## 01B continuation (supersedes previous implementation-status cells)

| Requirement | Mapped | Implemented | Locally verified | Externally deferred | Decision blocked |
|---|---|---|---|---|---|
| FND-02/04, BR-PROD-001, BR-INV-009 | owner types, generators, EfProductStore/EfWarehouseStore, DbContexts | Candidate single-owner create and primary key; immutable Company | FoundationTests, Failed_store_create_never_reports_success, Owner_models_have_separate_schemas_binary_primary_keys_and_valid_kind_constraint | SQL insert, duplicate races, rollback, commit uncertainty | Retry/unknown outcome |
| FND-03/05, FSPEC-SHARED-001/002 | MasterDataServices, owner stores | scoped read and cursor page candidate | Product_pages_are_ordered_and_company_scoped_across_cursor; Warehouse_pages_are_ordered_and_company_scoped_across_cursor; Invalid_and_wrong_resource_cursors_are_rejected; Denied_reads_do_not_reach_either_store; Queries_include_scope_bounds_and_ordinal_candidate_order_without_connecting | SQL ordering/prefix/zero behavior, runtime security | Maintenance/version fields |
| BR-SHARED-009, FSPEC-SHARED-005 | domain and contexts | Stable identities; context refuses tracked mutation/delete | Both_contexts_reject_destructive_changes_before_connection; Binary_keys_are_defensive_copies_and_detect_mutation | Direct SQL controls and snapshot verification | Maintenance history policy |
| ADR-005/009 | owner contexts and service security | separate models, fail-closed security | Owner_contexts_cannot_track_the_other_modules_row; Denied_reads_do_not_reach_either_store; architecture suite | Runtime composition and provider | Security provider |
| BR-PROD-002, BR-SHARED-006/007/010 | ProductKind; no stock/UoM/snapshot workflow | classification only | existing Product invariant test | downstream semantics | UoM/fixture association |

No free-form filter or sort input is exposed; unsupported fields/operators therefore cannot be requested through these typed methods. A cursor is bounded and Company/resource-bound, but unsigned and not confidential. Tests verify generated query shape, not SQL execution or isolation.

## G06-REPO-02 traceability

| Source / requirement | Code | Locally verified tests | Externally deferred / decision blocked |
|---|---|---|---|
| G03 plan §§2–4; BR-PROD-001/002; BR-INV-009 | `Fixtures/ControlledFixture.cs`: ProductFixtureReader, WarehouseFixtureReader, InventoryStartingState | Good_and_existing_warehouse_form_a_valid_fixture; Service_is_rejected_without_fixture_state_or_history; Foreign_company_good_or_warehouse_is_rejected; Missing_good_or_warehouse_reference_is_rejected | SQL reference validity; Warehouse wording |
| BR-SHARED-006; BR-INV-002; G03 on-hand | FixtureUomCatalog and InventoryStartingState | Unsupported_or_incompatible_uom_is_rejected; Missing_uom_is_not_a_valid_quantity; Negative_on_hand_is_rejected; Zero_insufficient_and_sufficient_amounts_are_starting_values | Authoritative Product/UoM association, SQL stock state; no departure behavior |
| G03 §§3–6; ADR-005/006/009 | ControlledFixtureRun and separate FixtureProvenance | Repeated_setup_is_idempotent_and_changed_input_conflicts; Runs_and_scenarios_are_isolated_and_reset_cannot_cross_run; Provenance_records_owners_configuration_and_reset_outside_business_history; Cancellation_and_bad_scenario_never_create_partial_state | Disposable SQL isolation/cleanup, real policy and security providers |
| No operational facts/production composition | test-only fixture classes, no production references | Fixture_api_has_no_database_or_operational_history_dependency; Fixture_assembly_is_excluded_from_production_references_and_host_guard_remains | Production artifact review and real SQL boundary verification |

Every new fixture is in the standalone xUnit project. An isolated memory run has no DB handle and cannot accept a connection, EF context or production store. Other existing EF provider-free tests use connection-opening interceptors. The test catalog accepts only declared test UoMs; it is not a UoM authority or conversion implementation. CP scenario metadata is not policy evaluation.

## REPO-03 verification additions

`ConvergenceTests.Invalid_kind_returns_invalid_input_after_authorization_without_write` maps invalid input, authorization and no mutation; `Unordered_store_window_fails_instead_of_hiding_missing_items` maps pagination contract enforcement; `Concurrent_identical_setups_share_one_result_and_reset_once` and `Failed_setup_can_be_retried_and_reset_with_a_forged_handle_fails` map memory-run isolation/recovery; `G05_relationship_variants_reuse_party_owned_semantics_without_bootstrap` maps separate G05 Party evidence. See g03-coverage.md for all requested fixture rows and their exact status.
