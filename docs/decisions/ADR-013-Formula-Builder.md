# ADR-013 Formula Builder

**Confirmed** by the Product Owner's ADR-013 implementation request. GOV-001 and GOV-002 apply. Publication statuses of baseline documents remain in place.

Product owns company-scoped Formula Sets. They reuse Product Bundle master-data grants for read, create and maintain. Codes are unique within the company. The current ordered definition is stored as one JSON value on the Formula Set row. A SQL row version guards edit and deactivation. Output bindings store Product IDs or Product Bundle GUIDs and are checked against current company-scoped master data at save and preview.

The server interprets a bounded decimal expression language. Names are case-insensitive ASCII identifiers. Formulas may use inputs and earlier results. The evaluator allows at most 64 variables and 64 formulas, with 1,024 characters, 256 tokens and 32 levels per expression. Exponents are integers from −100 to 100. Rounding accepts integer precision from −28 to 28. ROUND resolves midpoints away from zero. ROUNDUP rounds away from zero and ROUNDDOWN toward zero. Comparisons yield 1 or 0 and IF evaluates only its selected branch. Positional formula errors use one-based character offsets.

The Phase 1 standalone preview accepts temporary inputs and supports unsaved definitions. It proposes positive decimal quantities in the current Product-owned UoM for eligible Goods and positive whole quantities for active bundles. Zero emits no item. Signed intermediate results may feed later formulas. Errors reject the entire preview. Bundle quantities are shown at bundle level.

Phase 2 uses the Customer Order create grant to select and execute active sets in step 2. Confirmation reruns the saved definition and checks a fingerprint of the actor, company, set version, inputs and current proposed material. The server validates current units and scales bundle components exactly. A preview can propose up to 512 order lines after expansion.

Each confirmed Product output appends an independent line and each confirmed bundle output appends its own ADR-012 card. The browser consumes a preview once per execution. Repeats from new executions are allowed. Order creation and recovery retain only the resulting editable lines and existing bundle grouping. Formula changes leave previously appended lines and saved orders intact.

The Phase 1 migration only adds `product.FormulaSets`. Phase 2 reuses the existing schema. Restart the local demo with `-LocalDemo -EnableCustomerCreateClosure`. Focused verification covers the evaluator, company and grant checks, exact expansion, wizard transfer and creation recovery.
