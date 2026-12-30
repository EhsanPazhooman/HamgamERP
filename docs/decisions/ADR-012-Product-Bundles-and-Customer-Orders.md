# ADR-012 Product bundles and Customer Order grouping

**Status** — Confirmed by the Product Owner's Product Bundle Management and Customer Order Integration request. GOV-001 and GOV-002 apply. The baseline documents retain their publication status.

Product owns reusable, company-scoped bundles with a case-insensitively unique code, name, optional description, active status, and positive Product quantities. Bundle master data uses the current Product UoM and computes its indicative IRR value from current component prices. A missing price makes the value unavailable. Master access reuses the existing Product read, create and maintenance grants. Customer Order creation uses its existing grant for active bundle lookup and receives no bundle value.

The four-step Customer Order wizard copies multiplied bundle components into editable groups in step 2, alongside independent lines. Sales saves the group ID and name/code snapshot on each chosen component line. All lines retain their individual identities and quantities through acceptance, Sales, reservation, fulfillment and delivery. The creation transaction verifies the active bundle's company, code and name on new writes. A committed command replays its original snapshot even after later master edits or deactivation. Creation and BUG-004 recovery include the customized lines and grouping with the original key. Existing ungrouped request encodings remain valid.

The Product migration adds the bundle and component tables. The Sales migration adds three nullable grouping columns. Both are additive and preserve historical rows. Run the local demo with `-LocalDemo -EnableCustomerCreateClosure` as specified in [BUG-004](BUG-004-Authentication-Expiry-and-Recovery.md).

The Sales lifecycle reader recognizes the notes, acceptance financials and bundle migrations while retaining its checks for unknown schema changes. Historical commitments without discounts retain coverage under their original snapshot encoding. Focused fixtures verified repeated Goods through distinct reservations, departures and delivery lines, including replay without duplicate stock deduction.
