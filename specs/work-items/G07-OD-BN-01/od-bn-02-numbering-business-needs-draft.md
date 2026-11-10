# OD-BN-02 — Numbering business needs for four object types

**BUSINESS NEEDS DRAFT — OWNER REVIEW REQUIRED — NUMERIC MAXIMUM PENDING — BINDING APPROVAL PENDING.** The owner confirms representative operational Business Number samples are currently unavailable. This document requests business evidence; it does not approve a format, prefix, sequence, reset, issuer, numeric bound, validation or physical storage design.

Labels: **APPROVED BASELINE** means requirements within the approved/confirmed scope under GOV-001; **DESIGN CANDIDATE** means a question or potential use for review, not a requirement; **OWNER INPUT REQUIRED** means a decision or evidence is missing; **NO EVIDENCE** means no supporting source was found in this review, not proof that a need does not exist.

**OWNER-SELECTED MVP DESIGN DIRECTION — NON-BINDING:** For Customer Order, Sales Order, Fulfillment and Delivery Document, the capacity-design assumption is internal Hamgam usage and the already-approved domain-specific API lookup. This introduces no NEW external integration, import, printing or partner-numbering commitment. It does not prohibit all externally facing behavior, alter existing approved API/document/history/reference semantics, or approve a candidate UI workflow. Numeric capacity and evidence remain unresolved.

## 1. Purpose and governance

`AGENTS.md`, `.specify/memory/constitution.md` and `docs/decisions/GOV-001-SDD-Foundation-Ratification.md` require source precedence, approved semantic scope and preservation of historical facts. P0.2-RC2 remains a non-binding equality/input candidate. Owner-selected OD-BN-02 directions are a shared explicit business-visible bound, `CountUnicodeScalars(NFC(DisplayValue))` for a valid candidate, and separately reviewed and approved type exceptions. They are **design directions only**, not implemented rules or binding approval. No default or exception maximum has been selected.

## 2. Authoritative shared requirements

- **APPROVED BASELINE:** `docs/baseline/Domain_Glossary.md` §§12.1–12.3 and `docs/baseline/Domain_Model.md` §21 distinguish stable technical identity from Business Number; Document Number is a specialization, not a parallel numeric identity (BR-SHARED-012).
- **APPROVED BASELINE:** `docs/baseline/Business_Rules.md` BR-SHARED-003/004/005/011/013 and `docs/baseline/Hamgam_ERP_Functional_Specifications_v0.1.md` FSPEC-SHARED-003 require at least these four object types to receive a visible, referenceable Business Number on initial creation. Uniqueness is Company + Business Object Type; the same number may exist in different types, and cross-domain references must distinguish type. Referenced numbers must not silently change, closure/cancellation does not permit reuse, and valid historical references remain valid.
- **APPROVED BASELINE:** `docs/baseline/Business_Requirements.md` BREQ-SHARED-004 and `docs/baseline/Hamgam_ERP_API_Specifications_v0.1_Approved.md` §8 and API-D005/006/007 require operational identification/lookup, stable opaque technical identity and typed references with owner-specific number lookup. They do not select a physical API binding. `docs/baseline/Technical_Architecture.md` §21.3 preserves ownership and defers formatting/generation; it does not define a numeric bound.

## 3. Object-type profiles

### Customer Order

**OWNER-SELECTED GENERATION DIRECTION — NON-BINDING:** Hamgam-generated Business Number for continued MVP design; no Actor-supplied number is proposed. Issuer ownership, format, algorithm, durability and recovery remain unresolved.

**APPROVED BASELINE:** Capture creates an Open Customer Order; it can be empty and its existing Customer Relationship need not be active. A Business Number is assigned at creation; the Order itself does not create a Commitment. The Order and line identities support later provenance. Sources: FSPEC-SALES-001/SHARED-003; approved API SAL-01/02.

**OWNER-SELECTED DIRECTION:** Evaluate internal capture/reference use and the already-approved Customer Order lookup (SAL-02). No new external, printing, import or partner-numbering commitment follows. Capacity evidence is still needed for internal use and the approved API; no specific UI workflow is approved by this direction.

**DESIGN CANDIDATE:** Review how staff and customers may refer to a captured request, locate it by number, and trace it into an eventual derived Sales Order. Such interactions are use-context questions, not new workflows or a promise that both objects share a number.

**OWNER INPUT REQUIRED / NO EVIDENCE:** Who reads or enters the number, in which channels and languages; are imports, partner systems, printed/exported references or a type exception needed; what growth, retention and historic-number distributions are expected? No representative operational values or external contract were supplied.

### Sales Order

**OWNER-SELECTED GENERATION DIRECTION — NON-BINDING:** Hamgam-generated Business Number for continued MVP design for direct and derived orders; no Actor-supplied number is proposed. Issuer ownership, format, algorithm, durability and recovery remain unresolved.

**APPROVED BASELINE:** A direct Sales Order is created as Draft without a Customer Order source; a derived Draft is created from an Accepted Customer Order with complete source-line provenance and the approved max-one relationship. Each gets its own Business Number at creation. A Draft is not automatically an Effective Commitment. Sources: FSPEC-SALES-005/006, FSPEC-SHARED-003; API SAL-06/08/09.

**OWNER-SELECTED DIRECTION:** Evaluate internal direct/derived order reference use and the already-approved Sales Order lookup (SAL-09). No new external, printing, import or partner-numbering commitment follows. Capacity evidence is still needed for internal use and the approved API; no specific UI workflow is approved by this direction.

**DESIGN CANDIDATE:** Review number use while distinguishing direct from derived orders, finding an order and following the retained source relationship. Do not assume equality or inequality between the source number and the Sales Order number; Company/type scope permits, but does not require, identical values across types.

**OWNER INPUT REQUIRED / NO EVIDENCE:** Which commercial references, printed/exported materials, partners or imports need the number; what volume and retention horizon apply; are there documented reasons for a distinct bound? No actual external format or volume is established here.

### Fulfillment

**OWNER-SELECTED GENERATION DIRECTION — NON-BINDING:** Hamgam-generated Business Number for continued MVP design; no Actor-supplied number is proposed. Issuer ownership, format, algorithm, durability and recovery remain unresolved.

**APPROVED BASELINE:** Planning creates a Planned Fulfillment for one eligible committed Sales Order, with at least one line and a Business Number; source Sales Order-line provenance is preserved. It may cover a subset and partial quantities. Number lookup is owner-specific and typed. Sources: FSPEC-FUL-001, FSPEC-SHARED-003; API FUL-01/02.

**OWNER-SELECTED DIRECTION:** Evaluate internal fulfillment reference use and the already-approved Fulfillment lookup (FUL-02). No new external, printing, import or partner-numbering commitment follows. Capacity evidence is still needed for internal use and the approved API; no specific UI workflow is approved by this direction.

**DESIGN CANDIDATE:** Review how operations might distinguish a Fulfillment from its source order while looking up or communicating planning and execution context. This does not impose an external label, print format or additional workflow.

**OWNER INPUT REQUIRED / NO EVIDENCE:** Which operators, devices, printed/exported materials or integrations would use the number; are manual entry or import needed; how many references per order and what retention horizon must be supported; is a type exception justified? Actual volumes and external contracts are unavailable.

### Delivery Document

**OWNER-SELECTED GENERATION DIRECTION — NON-BINDING:** Hamgam-generated Business Number for continued MVP design; no Actor-supplied number is proposed. Issuer ownership, format, algorithm, durability and recovery remain unresolved. The approved creation event remains the Successful Delivery business result.

**APPROVED BASELINE:** A Delivery Document with its Business Number is created with the Successful Delivery business result and linked to that Delivery from inception. In scope, each Delivery has exactly one corresponding document; no pre-created orphan or separate delivery lifecycle is introduced. Document data and provenance must remain consistent, historical provenance is fixed, and read supports document identity or type-specific number lookup. Sources: FSPEC-DOC-001/002/003, FSPEC-SHARED-003; API FUL-10 and DOC-01; BR-SHARED-012.

**OWNER-SELECTED DIRECTION:** Evaluate internal document reference use and the already-approved type-specific document lookup (DOC-01). No new external, printing, import or partner-numbering commitment follows. Capacity evidence is still needed for internal use and the approved API; existing document and Delivery semantics remain intact, and no specific UI workflow is approved by this direction.

**DESIGN CANDIDATE:** Review how a recipient or operator might use the document's reference in a rendered or exported artifact and trace it back to Delivery. Rendering, delivery channels and external requirements are not selected here.

**OWNER INPUT REQUIRED / NO EVIDENCE:** Are physical print, electronic export or external document interfaces needed; who enters or exchanges the number; what retention, expected volume and evidence would justify a type-specific exception? No actual document-number format or representative sample has been provided.

## 4. Proposed operational-use matrix

All entries below are **DESIGN CANDIDATE** questions; none establishes a new business operation or channel.

| Type | Potential human use to validate | Cross-domain context to preserve | Potential display/export question |
| --- | --- | --- | --- |
| Customer Order | Identify and retrieve a captured request | Source relationship to a derived order if one is created | Where must the reference be readable or copied? |
| Sales Order | Find a direct or derived Draft/order | Preserve direct/derived classification and source provenance | Which parties or systems would view or exchange it? |
| Fulfillment | Locate a planned fulfillment | Retain source Sales Order and line provenance | Which operational devices or documents need it? |
| Delivery Document | Identify the document associated with a Delivery | Preserve bidirectional Delivery trace and historical context | What print or electronic display constraints actually apply? |

## 5. Owner input worksheets

Complete each row with an evidence source and an explicitly authorized, sanitized sample or documented constraint where available. **NO EVIDENCE** currently means representative production values, partner limits, projected volume and retention specifics were not supplied. Synthetic Golden vectors are not business-volume evidence.

| Owner input | Customer Order | Sales Order | Fulfillment | Delivery Document |
| --- | --- | --- | --- | --- |
| Business use: who reads, speaks, searches or transcribes it? | __________ | __________ | __________ | __________ |
| External interoperability: partners, identifiers and documented contract constraints? | __________ | __________ | __________ | __________ |
| Display, printed/exported representation and accessibility constraints? | __________ | __________ | __________ | __________ |
| Manual entry, copy/paste and import scenarios, if any? | __________ | __________ | __________ | __________ |
| Expected volume, growth and planning/retention horizon, with basis? | __________ | __________ | __________ | __________ |
| Evidence source, owner and permitted sample provenance? | __________ | __________ | __________ | __________ |
| Shared default adequate? If exception requested, justification and separate approval? | __________ | __________ | __________ | __________ |
| Open questions and dependencies for this type? | __________ | __________ | __________ | __________ |

## 6. Cross-type design questions

**OWNER INPUT REQUIRED:** What does the business need users to distinguish when the same number occurs across types? Which provenance views should show both technical/typed references and human-facing numbers? Which permitted channels or integrations have actual width or encoding constraints? Who approves an object-type exception and how is it retained and changed? What are the lifecycle enforcement point and error behaviors? How should historical values incompatible with a future policy be assessed without silently rewriting them? None of these questions authorizes an automatic override.

## 7. Capacity evidence gaps

**NO EVIDENCE:** No representative production values, population distribution, external import/partner limit, actual print width, volume forecast or retention horizon was supplied. Do not infer them from synthetic test vectors or treat a SQL index byte budget as a business length. Historical collision and compatibility status are **UNKNOWN**.

The owner-selected measurement direction counts Unicode scalar values in an NFC copy of the accepted Display Value; this differs from a candidate Match Key, raw UTF-16 code units, and serialized/storage bytes. Versioned normalization and supported environments require further review. Windows candidate vectors passed in one documented environment; Linux conformance remains **UNTESTED**. No numeric maximum or physical capacity is established by that result.

## 8. Reviewable acceptance scenarios

These are traceability scenarios, not evidence of implementation or executed tests.

- **APPROVED BASELINE — Customer Order:** Given valid capture, when the Customer Order is created Open, then it has its own immediately referenceable Business Number. Sources: FSPEC-SALES-001/SHARED-003; SAL-01.
- **APPROVED BASELINE — Sales Order:** Given valid direct Draft creation or valid derivation from an Accepted Customer Order, when the Sales Order Draft is created, then it has its own immediately referenceable Business Number and the applicable source classification/provenance. Sources: FSPEC-SALES-005/006, FSPEC-SHARED-003; SAL-06/08.
- **APPROVED BASELINE — Fulfillment:** Given valid planning against eligible commitment, when Planned Fulfillment is created, then it has its own immediately referenceable Business Number and retains source-line provenance. Sources: FSPEC-FUL-001/SHARED-003; FUL-01.
- **APPROVED BASELINE — Delivery Document:** Given successful Delivery, when the business result is recorded, then exactly one corresponding Delivery Document is created with a Business Number and linked to that Delivery; no orphan document or separate delivery lifecycle is implied. Sources: FSPEC-DOC-002/SHARED-003; FUL-10.
- **APPROVED BASELINE — typed reference:** Given the same number exists in two permitted object types within a Company, when a cross-domain reference is shown, then its type disambiguates it. Sources: BR-SHARED-011, FSPEC-DOC-001; API-D006/007.
- **APPROVED BASELINE — historical continuity:** Given an object is Closed or Cancelled, when its historical number is referenced, then the reference remains valid and its number is not reused for another object within scope. Sources: BR-SHARED-003/013, FSPEC-SHARED-003.
- **PROPOSED — future bound, not approved:** Given a future binding length policy with an explicitly approved maximum and exceptions, when a valid candidate is assessed, then apply the approved measurement and outcome rules without silently changing its original Display Value. Exact enforcement stage, failure behavior, handling of legacy values and all numeric values require separate decisions.

## 9. Implications for decisions

| Decision | Dependency; all binding decisions remain pending |
| --- | --- |
| OD-BN-01 | Final equality/input policy, normalization and reproducible versioning affect reference comparison and historical collisions. RC2 is not binding. |
| OD-BN-02 | Owner evidence is needed for the default maximum, exception criteria, enforcement point, historical treatment and binding approval. |
| OD-BN-03 | Physical uniqueness, exact lookup, storage capacity and index feasibility require a separate design and evidence; a business bound does not itself select one. |
| OD-BN-06 | Issuance and known/unknown persistence outcomes require an independently approved contract; this draft selects no algorithm, sequence or retry guarantee. |

## 10. Recommendations and gates

**Recommendation:** Have business owners complete the four worksheets with sources and sanitized evidence before choosing any numeric bound. Review cross-type provenance and actual interface requirements, separately assess historical compatibility and physical capacities, then return a concrete OD-BN-02 proposal for explicit governance review. Do not infer real-world limits from the synthetic fixture.

**Gates:** OD-BN-01 binding approval **PENDING**; OD-BN-02 binding approval **PENDING**; Linux conformance **UNTESTED**; historical collision **UNKNOWN**; SQL experimentation **NOT AUTHORIZED**; production **NOT AUTHORIZED**; formal G07 acceptance **PENDING**. This document authorizes none of them.
