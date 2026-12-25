# Product-level sales pricing implementation report

**Date** 2026-12-23  
**Branch and original HEAD** `main`, `a709943` (`fix: resolve BUG-003 and implement UI-019 delivery document workspace`)  
**Status** Implemented and verified in repository and isolated fixtures. Product Owner acceptance and persistent deployment remain pending because the authoritative Product/UoM compatibility decision is still open.

## Product and Sales changes

- Product owns the nullable current `SalesUnitPrice`, represented as an exact decimal in IRR. Newly created Goods require positive price. Existing Goods can be explicitly configured by an authorized actor under a Product row-version check.
- Direct and derived order creation obtains Product price server-side, captures it on every new line and rejects a missing price atomically. Quantity-only edits retain the captured price; adding or replacing a Product captures its current price. Historical committed monetary snapshots remain intact.
- Sales read models calculate exact line amounts and totals from stored quantity and captured price. The calculation uses integer coefficients and decimal scales, avoiding floating-point or overflow-dependent rounding of display amounts.
- The order journey proceeds from Customer Order acceptance through automatically priced Sales Order creation to separately authorized Commitment and the existing fulfillment and delivery path.
- Manual line pricing mutation is retired. Old HTTP commands are retained for request-correlated historical replay only, with new writes rejected. Both the Sales persistence guard and the command paths reject price overrides. The Persian pricing workspace and direct Sales price inputs are removed.
- The existing repository had Product reference lookups and an application create service but did not expose a Product create/edit screen. The new RTL Product workspace provides creation, collection, details and versioned price maintenance using the existing monetary display and input helpers. Product name stays optional. Commercial Product price requires a separate read authorization.

## Controlled sources and contract

[ADR-010](../decisions/ADR-010-Product-Level-Sales-Pricing.md) records the approved decision and manual acceptance checklist. It identifies the actual BREQ, BR, FSPEC, FND, SAL and UI-SCR identifiers. The affected Domain Glossary, Domain Model, Business Rules, Business Requirements, Functional, API, UI and Technical Architecture baselines, traceability matrix, implementation plan, G06 work item, BUG-003 compatibility note, and Persian Help Center source have been revised. The original source publication statuses and UI-019 decision document are preserved.

The physical checkpoint contract is `prototypes/g12-rtl/contract/checkpoint-product-pricing.openapi.yaml`. `FND-02` and `FND-03` bind to `POST /candidate/products` and `POST /candidate/products/{id}/sales-price`, and Product reference reads include authorized current price and version. Sales read facts include calculated line and order amounts. The derived path exposes `MissingProductPrice` as a business error; the direct path uses the same server-side capture and rejection policy. New Product action capabilities are separately evaluated by the existing security owner. The historic order-price grant is retained for receipt recovery.

## Database and migration

`20261223094954_AddProductSalesUnitPrice` adds nullable `product.Products.SalesUnitPriceBits` (`binary(16)`) and SQL `rowversion`. IRR is fixed for the current Product price. The existing Sales price bits and currency columns remain authoritative for transactional snapshots. Offline generated SQL contains additive schema DDL and a migration history insertion; it contains no Product/Sales business-data backfill. The migration/model snapshot check reports no pending model changes.

A read-only query on the existing `HamgamERP` database found six Goods and zero draft Sales Orders with missing prices. Those six Goods need explicit real price configuration once deployment is authorized. No transaction-derived or arbitrary backfill is performed. The demo initialization code specifies a synthetic price for a newly initialized empty demo fixture only. It was never executed during this work.

The isolated SQL pricing test migrated a legacy Product through the old and new schemas and verified its identity and unconfigured price, captured unit price, separate product maintenance, stale and foreign-Company rejection, existing-draft price retention, Product replacement, historic commitment price, later line capture, direct rejection of a partial order and manual overrides, and derived order prices. The temporary databases created by test fixtures were cleaned up by those fixtures. The existing persistent database was queried read-only and received no migrations or business-data writes from this work.

If legacy unpriced drafts are discovered later, their historical material remains intact and Commitment remains blocked. An intentionally removed and newly created direct Draft line follows the normal Product capture rule. An exceptional derived Draft correction requires a specific business decision because its accepted source mapping and exclusive lifetime ownership are protected. A pending old price request without recoverable receipt requires disposition under its original recovery scope.

## Executed verification

| Command | Executed result |
|---|---|
| `dotnet build HamgamERP.sln -c Release --no-restore -v:q` | Passed, zero warnings and errors |
| `dotnet test HamgamERP.sln -c Release --no-build --no-restore -v:q` | Architecture 6 passed; G08 75 passed; G09 99 passed, 2 isolated SQL tests skipped in this invocation |
| `dotnet test tests/Hamgam.G06Foundation.Tests -c Release --no-restore -v:q` | 45 passed |
| Set `HAMGAM_PRICING_SQL_SERVER` and `HAMGAM_BUG003_SQL_SERVER` to the approved SQL test server; `dotnet test tests/Hamgam.G07Foundation.Tests -c Release --no-restore -v:q` | 263 passed, 10 unrelated opt-in tests skipped; pricing and BUG-003 Acceptance SQL tests executed |
| Set `HAMGAM_BUG002_SQL_SERVER` to the approved SQL test server; `dotnet test tests/Hamgam.G09Foundation.Tests -c Release --no-restore -v:q` | 101 passed, zero skipped; isolated planning, departure and delivery tests executed |
| `dotnet ef migrations script 20261124135601_AddProductDisplayName 20261223094954_AddProductSalesUnitPrice --project src/Modules/Product/Hamgam.Product --context ProductDbContext --configuration Release --no-build` | Passed; reviewed additive SQL |
| `dotnet ef migrations has-pending-model-changes --project src/Modules/Product/Hamgam.Product --context ProductDbContext --configuration Release --no-build` | Passed, no pending changes |
| `npm --prefix prototypes/g12-rtl run build` | Passed TypeScript and frontend production build; final bundle retained in isolated build output |
| `npm --prefix prototypes/g12-rtl test` | 119 passed, zero failed |
| In `prototypes/g12-rtl`, `node --test --test-name-pattern='pricing workspace is absent\|Product sales price contract' tests/order-read-ui.test.mjs tests/contract.test.mjs` | Two passed after final optional-name and Product create UI test refinements |
| `dotnet build tests/Hamgam.G12ReadHttp.Tests -c Release --no-restore -v:q` | Passed, existing ASP0000 fixture warnings |
| With `HAMGAM_G12_HTTP_TEST_DLL` pointing to the Release test host, `node --test tests/order-read-http.integration.mjs tests/jwt-read-http.integration.mjs` | 77 passed, zero failed |
| `node --test tests/contract.test.mjs` | Ten passed after fixing one YAML quoting issue |
| `git diff --check` with repository-local safe-directory override | No whitespace errors; Windows line-ending advisory warnings |

The first Debug solution build encountered live-demo file locks. Release builds and tests completed without stopping the demo. Earlier tests that assumed manual pricing were revised to exercise automatic pricing, retirement, and legacy receipt recovery. Earlier frontend contract validation caught an unquoted YAML comma, corrected and rerun successfully. The frontend suites emitted pre-existing React `act` warnings for some tests, and G07 emitted existing xUnit cancellation-token advisories. The distinct, optional Customer Create Intent SQL tests remain gated and ten were skipped. The new Product write HTTP routes have contract validation, service tests and isolated SQL owner evidence; a live Product-write browser acceptance session against the persistent demo was not run.

## Deployment status and open decision

The live demo was already running at the start of the task. Its Debug API and proxy processes were preserved. The frontend production build initially refreshed the directory served by the live proxy, so the verified new bundle was subsequently built into `prototypes/g12-rtl/.test-build/product-pricing-dist`. The original HEAD frontend was rebuilt in an isolated source copy and its static assets restored to the proxy's `dist` directory. A read-only fetch from the running proxy returned the same SHA-256 as both the restored disk file and original-HEAD build. No API restart, persistent migration, reseed, data reset, commit or push occurred.

**Material acceptance blocker:** G06-REPO-01 D5 still requires Product Owner and domain-owner approval of an authoritative Good/UoM reference and compatibility binding. The registered Development validator only accepts its owner-configured Product/UoM tuple. Therefore a newly created Good with a different identity cannot be sold through the current live demo's unit selector until that binding is approved. The isolated SQL tests use explicitly fixture-scoped compatible units. The acceptance checklist can exercise the existing configured Good after explicitly configuring its price, and the full newly created Good scenario requires resolution of D5. No broader unit/catalog policy has been inferred.

After the owner approves a deployment, migration and actual prices for the six existing Goods, the manual checklist in [ADR-010](../decisions/ADR-010-Product-Level-Sales-Pricing.md#manual-acceptance-checklist) must be executed and separately accepted. The first production release has no readiness or acceptance declaration.

## Changed files

The following inventory records the tracked modifications and new deliverables at report preparation. Generated build and test outputs are ignored by Git.

- Modified `deploy/demo/Start-Demo.ps1`
- Modified `docs/baseline/Business_Requirements.md`
- Modified `docs/baseline/Business_Rules.md`
- Modified `docs/baseline/Domain_Glossary.md`
- Modified `docs/baseline/Domain_Model.md`
- Modified `docs/baseline/Hamgam_ERP_API_Specifications_v0.1_Approved.md`
- Modified `docs/baseline/Hamgam_ERP_Functional_Specifications_v0.1.md`
- Modified `docs/baseline/Hamgam_ERP_UI_Specifications_v0.1.md`
- Modified `docs/baseline/Technical_Architecture.md`
- Modified `docs/decisions/BUG-003-Command-Recovery-and-Scoped-Blocking.md`
- Modified `docs/planning/Implementation_Plan_v0.1.md`
- Modified `docs/planning/Traceability_Matrix_v0.1.csv`
- Modified `docs/user-guide/راهنمای-کاربری-همگام.md`
- Modified `prototypes/g12-rtl/contract/candidate.openapi.json`
- Modified `prototypes/g12-rtl/contract/generate.mjs`
- Modified `prototypes/g12-rtl/src/ActionReadiness.tsx`
- Modified `prototypes/g12-rtl/src/CheckpointCommands.tsx`
- Modified `prototypes/g12-rtl/src/DerivedSalesCreation.tsx`
- Modified `prototypes/g12-rtl/src/DirectSalesWorkspace.tsx`
- Modified `prototypes/g12-rtl/src/OrderReadScreen.tsx`
- Modified `prototypes/g12-rtl/src/SalesCommitment.tsx`
- Modified `prototypes/g12-rtl/src/SalesOrderPricing.tsx`
- Modified `prototypes/g12-rtl/src/contracts.ts`
- Modified `prototypes/g12-rtl/src/order-read-client.ts`
- Modified `prototypes/g12-rtl/src/test-http-plan-client.ts`
- Modified `prototypes/g12-rtl/tests/contract.test.mjs`
- Modified `prototypes/g12-rtl/tests/help.test.mjs`
- Modified `prototypes/g12-rtl/tests/order-read-ui.test.mjs`
- Modified `specs/work-items/G06-REPO-01/owner-decision-brief.md`
- Modified `src/Application/Hamgam.Application/Foundation/MasterDataServices.cs`
- Modified `src/Application/Hamgam.Application/Sales/DeriveSalesOrder.cs`
- Modified `src/Application/Hamgam.Application/Sales/SalesDraftAccess.cs`
- Modified `src/Application/Hamgam.Application/Sales/SqlDirectSalesCoordinator.cs`
- Modified `src/Application/Hamgam.Application/Sales/SqlSalesMaterialTransactions.cs`
- Modified `src/Application/Hamgam.Application/Sales/SqlSalesPriceRecovery.cs`
- Modified `src/Application/Hamgam.Application/Visibility/SalesActionReadiness.cs`
- Modified `src/Host/Hamgam.ApiHost/DevelopmentCustomerOrderSecurity.cs`
- Modified `src/Host/Hamgam.ApiHost/DevelopmentDemoDataBootstrap.cs`
- Modified `src/Host/Hamgam.ApiHost/DevelopmentDemoMasterReadAuthorizer.cs`
- Modified `src/Host/Hamgam.ApiHost/G12CheckpointCommands.cs`
- Modified `src/Host/Hamgam.ApiHost/G12MasterReferenceLookups.cs`
- Modified `src/Host/Hamgam.ApiHost/G12ReadSlices.cs`
- Modified `src/Host/Hamgam.ApiHost/KeycloakReadAuthentication.cs`
- Modified `src/Host/Hamgam.ApiHost/Program.cs`
- Modified `src/Host/Hamgam.ApiHost/SqlCustomerOrderMaintenanceReferenceValidator.cs`
- Modified `src/Host/Hamgam.ApiHost/SqlSalesDraftReferenceValidator.cs`
- Modified `src/Modules/Product/Hamgam.Product/Contracts/IProductStore.cs`
- Modified `src/Modules/Product/Hamgam.Product/Domain/Product.cs`
- Modified `src/Modules/Product/Hamgam.Product/Hamgam/Product/Persistence/Migrations/ProductDbContextModelSnapshot.cs`
- Modified `src/Modules/Product/Hamgam.Product/Persistence/EfProductStore.cs`
- Modified `src/Modules/Product/Hamgam.Product/Persistence/ProductDbContext.cs`
- Modified `src/Modules/Product/Hamgam.Product/Persistence/ProductRow.cs`
- Modified `src/Modules/Sales/Hamgam.Sales/Domain/SalesOrderDraft.cs`
- Modified `src/Modules/Sales/Hamgam.Sales/Persistence/SqlSalesDraftStore.cs`
- Modified `tests/Hamgam.G06Foundation.Tests/FoundationTests.cs`
- Modified `tests/Hamgam.G06Foundation.Tests/RepositoryCompletionTests.cs`
- Modified `tests/Hamgam.G07Foundation.Tests/MasterReferenceLookupTests.cs`
- Modified `tests/Hamgam.G07Foundation.Tests/SqlMaintenanceReferenceValidatorTests.cs`
- Modified `tests/Hamgam.G08Foundation.Tests/DeriveSalesOrderTests.cs`
- Modified `tests/Hamgam.G08Foundation.Tests/SalesBoundaryFailureTests.cs`
- Modified `tests/Hamgam.G08Foundation.Tests/SalesDraftAccessTests.cs`
- Modified `tests/Hamgam.G09Foundation.Tests/MigrationFixture/OfflineMigrationFixtureTests.cs`
- Modified `tests/Hamgam.G09Foundation.Tests/PhysicalDepartureSqlTests.cs`
- Modified `tests/Hamgam.G09Foundation.Tests/SequentialDepartureTests.cs`
- New `docs/decisions/ADR-010-Product-Level-Sales-Pricing.md`
- New `docs/planning/Product_Sales_Pricing_Implementation_Report.md`
- New `prototypes/g12-rtl/contract/checkpoint-product-pricing.openapi.yaml`
- New `prototypes/g12-rtl/src/ProductSalesPrices.tsx`
- New `src/Modules/Product/Hamgam.Product/Persistence/Migrations/20261223094954_AddProductSalesUnitPrice.Designer.cs`
- New `src/Modules/Product/Hamgam.Product/Persistence/Migrations/20261223094954_AddProductSalesUnitPrice.cs`
- New `src/Modules/Sales/Hamgam.Sales/Domain/SalesOrderAmounts.cs`
- New `tests/Hamgam.G07Foundation.Tests/ProductSalesPricingSqlTests.cs`
- New `tests/Hamgam.G08Foundation.Tests/ProductSalesPriceTests.cs`

Total: 64 tracked modifications, 9 new files. Nothing staged.
