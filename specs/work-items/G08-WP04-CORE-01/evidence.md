# G08 provider-free core — partial, not gate acceptance

Starting HEAD 82743b56282fb7dddb691339bf163dc171d9f2f5; initial index empty. Existing G07 owner request modification and two ZIP archives are unrelated and retained.

| Requirement | Status and evidence | Remaining dependency |
| --- | --- | --- |
| FSPEC-SALES-005 / SAL-06 | Not implemented | Direct path deferred. |
| FSPEC-SALES-006 / SAL-08 | Partially implemented: DeriveSalesOrder and controlled tests | Authoritative source/version, lifetime uniqueness, issuer and durable replay transaction bindings. |
| SAL-07 | Partially implemented: SalesDraftAccess price-only maintenance and tests | Other approved draft material maintenance and durable versioned transaction. |
| FSPEC-SALES-007 / SAL-10 | Partially implemented: CommitSalesOrder and controlled tests, including source revalidation | Binding source and Party/Product/CP-02 facts consistently through an owner transaction; durable idempotency and outcome recovery. |
| FSPEC-SALES-008 | Partially implemented: SalesCommitment snapshots, domain and application tests | Persistence/rehydration and historical integration verification. |
| FSPEC-SALES-009 / SAL-11 | Partially implemented: ReadSalesProgress and source line tests | Authoritative reader binding and all finality outcomes. |
| FSPEC-SALES-010 / SAL-09/11 | Partially implemented: company-scoped read and three progress situations tested | Authoritative reader binding and broader read capabilities. |

Full solution build passed, 0 errors, 7 NU1900 warnings (vulnerability feed unavailable). G08 23 passed; G07 153; G06 45; G05 provider-free filtered 61; architecture 6. No test failures or skips in those runs. SQL tests excluded/not run. Controlled fakes do not prove SQL, durability, concurrency, authorization or atomicity. RG-01..06 remain unresolved. G07 remains blocked; neither G07 nor G08 is formally accepted. Direct and broader draft paths, real persistence, transaction, source consistency, authorization and integration remain open.

Correction after review: SalesOrderFacts compares every represented aggregate and commitment fact for fresh outcomes; distinct equivalent instances and inconsistent results are tested for derive, commit and maintenance. Replay remains a transaction-recorded outcome and must not invoke the callback. Boundary tests cover pre-transaction context/authorization exceptions and cancellation; transaction uncertainty remains unknown. The controlled derivation fake binds replay to company, actor, source and expected version and tests conflict/in-progress/unknown without claiming durable idempotency. G08 30 passed; G07 153, G06 45, filtered G05 61, architecture 6 passed. Build succeeded; NU1900 feed warnings remain. SQL not run; SAL-07/11 remain partial and RG-01..06 unresolved.
