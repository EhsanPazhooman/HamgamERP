# ADR-011 - Product UoM and Customer Order creation

- Status: Accepted product decision, authorized explicitly in the 2026-12-23 Customer Order creation and Product master-data request.
- Affected sources: BR-PROD-001, BR-SHARED-006, BR-SHARED-010, BREQ-SHARED-003, BREQ-SALES-003, FSPEC-SHARED-002, FSPEC-SALES-001/002, FND-02/03, SAL-01/03, UI-SCR-010/012.
- Governing authority: GOV-001 and GOV-002. Publication status of baseline documents is retained.

## Decision and implementation

Product owns the authoritative current UoM for a Good. The first production-phase customer order UI uses paged, partial, case-insensitive name or reference-code search (refined on 2026-12-24) and one or more independent Good lines. The existing model has no separate Customer/Product business-number field, so the existing reference ID is the searchable code. Add and remove lines before submission. Each line shows Product UoM beside quantity, with no unit input. The server resolves omitted units and checks supplied expected units against Product in the same serializable write transaction, retaining original request evidence for recovery. Quantity-only maintenance retains the historical unit. New/replaced Good lines resolve the Product unit. Derived Sales Orders preserve accepted line identities, quantities and units and capture Product prices as in ADR-010. Existing empty Open order handling and historical command recovery remain supported.

The original two-step UI is refined by the subsequent Product Owner authorization on 2026-12-23 into three explicit Persian RTL steps: select one Customer, enter one or more valid Good lines, then review the Customer and all line quantities and units before explicit creation. Backward navigation preserves entered material. Step transitions are local UI operations. The existing correlated create command is submitted only from final confirmation. This refinement requires no API, persistence or domain change.

The existing owner-approved Development UoM reference supplies the catalog value in Company scope. This resolves the Product-specific tuple restriction for configured Goods in the current host. The catalog currently exposes the configured unit only (EA in the demo), with no new catalog management or conversion. Product references expose the nullable configured unit independently of commercial price access. Product create takes the catalog unit. Version-protected UoM maintenance uses the existing authorized Product maintenance workspace and grant.

The Product owner transaction uses a host-composed history guard: an initial legacy configuration must agree with recorded Sales and Inventory quantities; a changed configured unit is rejected on existing order lines, commitment, termination, on-hand, departure, reservation or matching retained command evidence. A Good without recorded use can change to an approved catalog unit. Receipt matching is conservative and may block an ambiguous historical identity. Historical facts and captured transaction quantities are never rewritten.

## Migration and acceptance

Migration 20261223164227_AddProductAuthoritativeUom adds nullable nvarchar(128) Uom to product.Products. No default, backfill, deletion or historical update is included. Existing Goods must be explicitly configured with their actual compatible unit before use in new Customer Orders. Fresh demo fixtures explicitly configure their synthetic approved EA unit. No persistent database migration or deployment is authorized by this decision. The existing demo runtime stays on its current deployment pending manual acceptance.

ADR-010's outstanding D5 dependency is satisfied for configured Goods within the current approved catalog binding; extension of the catalog beyond its approved reference and production host authorization remains separate.

## Targeted verification

The three-step UX refinement passed TypeScript checking and 11 targeted React/JSDOM tests for navigation, selection, state preservation, multiple lines, unit display and validation, confirmation and recovery. The deployed frontend bundle hashes remained unchanged.

- Foundation and repository tests: 20 passed.
- Customer Order lifecycle, atomic creator/reference validation and master lookup tests: 28 passed.
- Product sales price/UoM and Sales Order derivation tests: 10 passed.
- Disposable SQL migration and pricing/derivation fixture: 1 passed. It covers legacy null preservation, exact reference-code and name search, authorized-compatible setup, unused-unit change, incompatible inventory unit refusal, historical unit change refusal, rejection of a wrong line unit, and two-line creation and derivation.
- Targeted React/JSDOM tests: 12 passed (two-step selection, multiple lines, automatic unit display, add/remove, lookup paging/name/code, recovery and Product workspace).
- Product OpenAPI contract validation: 1 passed.
- Backend and TypeScript builds passed using separate build output for the running host. No persistent database migration was run.

## Changed files

- Product module: Domain/Product.cs, Contracts/IProductStore.cs, Persistence/ProductRow.cs, ProductDbContext.cs, EfProductStore.cs, the new migration and designer, and ProductDbContextModelSnapshot.cs.
- Party module: Persistence/EfCustomerRelationshipStore.cs.
- Application: Foundation/MasterDataServices.cs, Sales/CustomerOrderActions.cs.
- API host: CoordinatedCustomerOrderCreator.cs, SqlCustomerOrderMaintenanceReferenceValidator.cs, SqlProductUomHistoryGuard.cs, DevelopmentUnitReferences.cs, G12MasterReferenceLookups.cs, G12CheckpointCommands.cs, DevelopmentDemoDataBootstrap.cs, Program.cs.
- RTL frontend: CheckpointCommands.tsx, CustomerOrderReferenceSelector.tsx, ProductSalesPrices.tsx, checkpoint-product-pricing.openapi.yaml.
- Tests: FoundationTests.cs, RepositoryCompletionTests.cs, CustomerOrderLifecycleTests.cs, MasterReferenceLookupTests.cs, ProductSalesPricingSqlTests.cs, ProductSalesPriceTests.cs, PhysicalDepartureSqlTests.cs (fixture only), order-read-ui.test.mjs, contract.test.mjs.
- Specifications: Domain_Model.md, Domain_Glossary.md, Business_Rules.md, Business_Requirements.md, Functional, API and UI specifications, Technical_Architecture.md, ADR-010 and this decision.
