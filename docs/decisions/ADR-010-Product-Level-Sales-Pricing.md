# ADR-010 — Product-level sales pricing

- **Status:** Accepted product decision; implementation verification and Product Owner acceptance tracked separately.
- **Decision date:** 2026-12-23.
- **Authority:** Hamgam ERP Product Owner, explicit authorization in the product-level sales pricing release-scope request.
- **Affected source identifiers:** BR-PROD-001, BR-SALES-011, BREQ-SHARED-003, BREQ-SALES-011, BREQ-SALES-013, FSPEC-SHARED-002, FSPEC-SALES-005, FSPEC-SALES-006, FSPEC-SALES-007, FSPEC-SALES-008, FND-02, FND-03, SAL-06, SAL-07, SAL-08, SAL-09, SAL-10, UI-SCR-010, UI-SCR-013. Prior accepted source publication status is preserved under GOV-001 and GOV-002.

## Decision

Previously, a Sales Order Draft could contain unpriced lines and an actor separately supplied unit price and currency before Commitment. Product master data had no current sales price.

The first production release adopts one positive current `SalesUnitPrice` for every newly created sellable Good, in Iranian rial (IRR). Product owns this value. Create and version-protected price maintenance are authorized at the Product boundary. Reference-only Product reads reveal no commercial price. Existing unconfigured Products remain referenceable.

Sales owns the captured transactional unit price. New direct lines capture the current authoritative Product price in Company scope. Product Owner amendment (2026-12-24): newly accepted Customer Orders capture reviewed current prices and an optional bounded order-level IRR discount atomically. Derived Sales Orders and their Commitment preserve these facts without repricing. Legacy Accepted orders without a snapshot retain the former derivation-time pricing behavior for new Sales Orders, with no backfill of historical values. A Product replacement captures a new price and a quantity-only edit retains the captured price. The SQL owner transaction protects creation against partial writes and validates the applicable Product price. Missing current price rejects the whole affected creation. The existing captured monetary representation and commitment snapshots remain durable. Calculated line and order amounts use exact coefficients from decimal quantity and captured price. The display is read-only in Sales, and mixed-currency historical data retains its original currency context.

Sales Commitment remains explicit. Acceptance, Fulfillment, Inventory, Shipment, Delivery, and Delivery Document semantics are preserved. Service pricing and Service Fulfillment remain outside this release's added scope. Multiple prices, price lists, overrides, discounts, promotions, time and quantity pricing, tax, margin, cost and procurement pricing are outside scope.

## Contract and security evolution

`FND-02` creates a Good with positive price; `FND-03` changes its price using an expected Product row version. The checkpoint binding uses `POST /candidate/products` and `POST /candidate/products/{id}/sales-price`, and extends authorized Product reference reads. Explicit create, commercial price read and price maintenance grants follow the existing trusted security owner decision contract. The isolated local demo configuration declares these grants for its approved identity. Existing Sales grants provide no implicit Product price-maintenance grant.

The obsolete `line-price` and `line-price-correlated` endpoints are deprecated and reject any new manual write. Previously correlated receipts remain recoverable, including the original actor, Company, scope, request identity and version. Direct create and maintenance reject non-null client prices for a new mutation; legacy correlated requests may replay their original outcome. The Persian order journey omits the pricing workspace and moves from derived creation to explicit Commitment. A Product master-data workspace supplies authorized creation, details, collection and price editing.

Physical contract details are in `prototypes/g12-rtl/contract/checkpoint-product-pricing.openapi.yaml`. The candidate `SAL-07` proposal now models draft line material rather than price override. BUG-003 pending records for `SalesPrice` are retained for historical recovery only.

## Migration and existing data

`20261223094954_AddProductSalesUnitPrice` adds nullable `product.Products.SalesUnitPriceBits` (`binary(16)`, the exact .NET decimal coefficient representation used in Sales) and a SQL `rowversion`. IRR is the fixed Product pricing currency; Sales continues persisting explicit captured currency. No Product or Sales row is deleted or updated by the migration. Existing Goods remain unconfigured until a Product owner-authorized user supplies the actual price. There is no transaction-derived backfill. The isolated fresh demo fixture has an explicit synthetic IRR test price only when initialized from empty fixture data; its existing-data branch supplies no price backfill.

A read-only query on the existing `HamgamERP` database on 2026-12-23 identified six Goods and zero draft Sales Orders with missing line prices. All six existing Goods require explicit price configuration after approved migration. No persistent migration was applied. Existing order, commitment, stock, delivery and document data were untouched by the change.

If an unpriced legacy draft is found later, leave its captured and missing prices as stored and block Commitment until a business-authorized disposition exists. In a direct Draft, permitted removal and creation of a new line can capture the current configured Product price when the actor intentionally changes that material. A derived Draft has immutable accepted source mapping and exclusive lifetime ownership; an exceptional correction requires a separate Product Owner decision. Do not fabricate a price at its original creation time. A legacy pending price request without a receipt also remains recoverable only through its original evidence and requires explicit disposition if no receipt can be established.

## Outstanding production-scope dependency

ADR-011 supersedes this dependency for Goods configured from the approved current catalog binding. The following records the original ADR-010 acceptance context.

G06-REPO-01 D5 still requires an authoritative Product/UoM compatibility decision. The current Development unit validator supports exactly one approved Product/UoM tuple. A newly created Good with a different identity cannot be used in the existing customer-order unit selection and server validation until the owner authorizes a reference binding. The Product-level pricing request approves price maintenance, and the existing unit compatibility boundary remains in force. The pricing integration tests use an explicitly isolated test-only unit validator to exercise multiple Goods. Product Owner acceptance of a newly created Good through the live sales journey remains dependent on resolving D5 or installing an approved binding. Existing demo Good pricing can be accepted independently after migration and explicit price configuration.

## Manual acceptance checklist

Use an authorized isolated environment or an explicitly approved persistent deployment. Record observed results and owner acceptance separately.

- [ ] Create a Good with a positive `قیمت فروش واحد` in IRR; reject blank, zero, negative and invalid input.
- [ ] Find it in the Product collection and confirm exact price display and separators.
- [ ] Edit its current price and verify saved value; exercise a stale version and a reference-only actor.
- [ ] With an approved Product/UoM binding, create and accept a Customer Order for this Good.
- [ ] Derive its Sales Order and verify Product, quantity, UoM, captured unit price, line amount and total.
- [ ] Verify `قیمت‌گذاری سفارش فروش` is absent and Sales prices have no editable controls.
- [ ] Explicitly register Sales Commitment; confirm the newly created Draft was not automatically committed.
- [ ] Change the Good's current price. Confirm the prior Sales Order and Commitment retain captured values.
- [ ] Create a new Sales Order with a new line. Verify it captures the updated current price.
- [ ] In a direct Draft, change only quantity and confirm saved unit price persists; add/replace a Product and confirm current price capture.
- [ ] Attempt creation with an unconfigured Good; verify no partially priced order was created.
- [ ] Verify operational actors without commercial authorization cannot read Product price.
- [ ] Check existing deliveries, documents and inventory balances against the pre-deployment record.
- [ ] Confirm existing BUG-003 scoped recovery and UI-019 document workspace behavior.

Product Owner acceptance is pending. No persistent migration, deployment, commit or push is authorized by this record.

## Verification record

See the [implementation report](../planning/Product_Sales_Pricing_Implementation_Report.md) for executed tests, build results, migration SQL inspection, deployment status, remaining limitations and the full file inventory.
