# Specification Index v0.1

**Purpose:** source-authority and traceability inventory for Hamgam ERP Gate G01.
**Authority:** apply [GOV-001](../decisions/GOV-001-SDD-Foundation-Ratification.md) and the precedence below. This index is analytical; it does not approve new content or alter source semantics.
**Evidence boundary:** documented mappings are not evidence that behavior is implemented or that tests were executed.

## 1. Authority and controlled source set

GOV-001 accepts the nine baseline documents as the controlled specification source set. Precedence is: Product Vision → Domain Glossary → Domain Model → Business Rules → Business Requirements → Functional Specifications → Technical Architecture → API → UI. Approval of a decision baseline is distinct from the publication/approval status of its containing document. The Domain Model v0.1 is the MVP semantic baseline only within explicit, non-deferred scope; Business Rules and Business Requirements decision baselines bind only to their approved extent. Proposed, Deferred, unconfirmed draft/candidate and future-scope material is not promoted by citation or roadmap placement.

| # | Controlled document | Stated status / publication metadata | Controlling decision authority and precedence |
|---|---|---|---|
| 1 | `docs/baseline/Product_Vision.md` | “Approved Baseline / Initial Vision”; Decision Baseline Approved | Vision decision baseline; first in precedence. |
| 2 | `docs/baseline/Domain_Glossary.md` | “Approved Baseline / Initial Glossary”; Decision Baseline Approved | Glossary decision baseline; second, subject to Vision. Proposed/Deferred terms remain classified as such. |
| 3 | `docs/baseline/Domain_Model.md` | “0.1 Candidate”; “Proposed for Approval”; §1 says not final | GOV-001 approves it as the MVP semantic baseline only for explicitly scoped, non-deferred decisions; third, subject to Vision and Glossary. Historical header remains unchanged. |
| 4 | `docs/baseline/Business_Rules.md` | “Draft for Review”; Decision Baseline Approved (header and §36) | GOV-001 recognizes the previously approved BR decision baseline as binding to its approved extent; fourth. Draft publication status does not approve all prose. |
| 5 | `docs/baseline/Business_Requirements.md` | “Draft for Review”; BREQ Decision Baseline Approved (header/final approval state) | GOV-001 recognizes the previously approved BREQ decision baseline as binding to its approved extent; fifth. Draft status does not approve all prose. |
| 6 | `docs/baseline/Hamgam_ERP_Functional_Specifications_v0.1.md` | Initial specification based on approved Functional Specifications Decision Baseline; FSD-D001…FSD-D092 stated approved | Functional decomposition and official BREQ→FSPEC mapping; sixth, subordinate to preceding sources. |
| 7 | `docs/baseline/Technical_Architecture.md` | Approved; Decision Baseline Approved | TAD-D001…TAD-D040; seventh, subordinate to functional semantics. |
| 8 | `docs/baseline/Hamgam_ERP_API_Specifications_v0.1_Approved.md` | Approved authoritative semantic API v0.1; user sign-off stated 2026-10-09 | API-D001…API-D036 and logical API semantics; eighth. Logical semantics do not by themselves settle physical HTTP/JSON binding. |
| 9 | `docs/baseline/Hamgam_ERP_UI_Specifications_v0.1.md` | Issued v0.1; 37 UI decisions stated approved; implementation pending | UI decisions and screen/interaction semantics; ninth. Issuance is not implementation/test evidence. |

`docs/planning/Implementation_Plan_v0.1.md` is a proposed roadmap, not a tenth baseline source or authority for business rules. Its work-package assignments and gates below are proposals only.

## 2. Identifier namespaces and source locations

| Identifier family | Count / source coverage | Origin and interpretation |
|---|---:|---|
| Vision decisions | Section-based, no serial ID namespace | Product Vision §§1–27 and its final approval state. |
| Glossary terms | Terms in §§4–13; no global decision-ID namespace | Domain Glossary §§4–13; Proposed/Deferred classifications §§14–15; approval state §16. |
| Domain concepts/decisions | No TAD-style serial namespace | Domain Model §§2–29; open/deferred scope §§30–31; summary/status §32. Treat only GOV-001-scoped, non-deferred decisions as approved. |
| `BR-*` | 103 rule headings | Business Rules §§5–30; boundary/refinement/approval context §§31–36. FSPEC-level BR references are in Functional Specifications §6. |
| `BREQ-*` | 98 requirements | Business Requirements §§7–26; deferred/open scope §§27–29. The official reverse mapping is Functional Specifications §11. |
| `FSD-D001…FSD-D092` | 92 stated decisions | Functional Specifications §2 and decision records; 58 FSPEC definitions and per-FSPEC metadata in §6. |
| `FSPEC-*` | 58 specifications | Functional Specifications §6; official BREQ→FSPEC table §11. |
| `TAD-D001…TAD-D040` | 40 architecture decisions | Technical Architecture §§8–34; inventory/decision references §35 and FSPEC traceability/components §36. |
| `API-D001…API-D036` | 36 API decisions | API Specification §15; operation catalogue §6; FSPEC capability/decision trace §16. |
| Logical API operation IDs | 58 operations | API Specification §6. FSPEC-to-logical-operation links are explicitly listed in UI Specification §22; API §16 links capabilities/decision IDs, not a one-to-one operation inventory. |
| `UI-D001…UI-D037` | 37 UI decisions, stated approved | UI Specification header and decision/trace sections §§21–23; detailed companion decision-baseline material is referenced by the UI document but is not among these nine controlled files. |
| `UI-SCR-001…UI-SCR-027` | 27 screen families | UI Specification §8; explicit FSPEC screen mapping §22.1. |
| `UI-AC-001…UI-AC-024` | 24 acceptance criteria | UI Specification §23. |
| `G-01…G-08` | 8 UI refinement gaps | UI Specification §25; G-07’s status-label authority ambiguity is reconciled by GOV-001, while its original source headers remain historical. |

## 3. FSPEC inventory and explicit traceability

The matrix [Traceability_Matrix_v0.1.csv](Traceability_Matrix_v0.1.csv) contains exactly one row for each FSPEC, with BREQ and BR links from the Functional Specifications §6 metadata, API operation links and screens from UI §22/§22.1, architecture references from Technical Architecture §36, and proposed work package/gate from the Implementation Plan §4/Appendix B. “MAPPED” means source links are present for that FSPEC row; it does not mean implemented or tested.

| FSPEC ID | Domain | Title |
|---|---|---|
| FSPEC-SHARED-001 | Shared / Company | Company-scoped Functional Operations |
| FSPEC-SHARED-002 | Shared / Foundation | Minimum Foundational Business Data Management |
| FSPEC-SHARED-003 | Shared / Identification | Business Number Assignment and Operational Reference |
| FSPEC-SHARED-004 | Shared / Traceability | End-to-End Historical Trace Preservation |
| FSPEC-SHARED-005 | Shared / Visibility | Historical Context Visibility |
| FSPEC-PARTY-001 | Party / Customer | Customer Relationship Creation and Stable Identity |
| FSPEC-PARTY-002 | Party / Customer | Customer Relationship Inactivation and Reactivation |
| FSPEC-PARTY-003 | Party / Sales Visibility | Customer Commercial Eligibility Visibility |
| FSPEC-PARTY-004 | Party / Visibility | Customer Relationship Operational History |
| FSPEC-SALES-001 | Sales / Customer Order | Customer Order Capture |
| FSPEC-SALES-002 | Sales / Customer Order | Open Customer Order Maintenance |
| FSPEC-SALES-003 | Sales / Customer Order Decision | Customer Order Acceptance |
| FSPEC-SALES-004 | Sales / Customer Order Decision | Customer Order Rejection |
| FSPEC-SALES-005 | Sales / Sales Order | Direct Sales Order Draft Preparation |
| FSPEC-SALES-006 | Sales / Sales Order | Derived Sales Order Draft Creation |
| FSPEC-SALES-007 | Sales / Commitment | Create Effective Sales Commitment |
| FSPEC-SALES-008 | Sales / Commitment Visibility | Committed Context Visibility and Post-Commit Protection |
| FSPEC-SALES-009 | Sales / Traceability | Preserve Customer Order to Sales Order Provenance |
| FSPEC-SALES-010 | Sales / Visibility | Accepted Customer Order Commitment Progress Visibility |
| FSPEC-FUL-001 | Fulfillment | Plan Physical Fulfillment from Effective Commitment |
| FSPEC-FUL-002 | Fulfillment | Maintain and Cancel Planned Fulfillment |
| FSPEC-FUL-003 | Fulfillment / Partial Execution | Multi-stage Partial Fulfillment Allocation |
| FSPEC-FUL-004 | Fulfillment / Visibility | Partial Fulfillment Progress and Capacity Visibility |
| FSPEC-FUL-005 | Fulfillment / Warehouse | Assign and Maintain Fulfillment Warehouse |
| FSPEC-FUL-006 | Fulfillment / Destination | Capture and Protect Fulfillment Destination |
| FSPEC-INV-001 | Inventory / Reservation | Create, Consume and Release Stock Reservation |
| FSPEC-INV-002 | Inventory / Reservation Policy | Reservation Policy and Stock Situation Visibility |
| FSPEC-INV-003 | Inventory / Physical Execution | Record Physical Stock Departure |
| FSPEC-INV-004 | Inventory / Visibility | Physical Departure Progress and Historical Visibility |
| FSPEC-SHIP-001 | Shipment / Logistics | Record Minimal Actual Shipment |
| FSPEC-SHIP-002 | Shipment / Fulfillment | Support Shipment-optional Delivery Flow |
| FSPEC-DEL-001 | Delivery | Record Successful Physical Delivery |
| FSPEC-DEL-002 | Delivery / Sales Visibility | Delivery Outcome and Fulfilled Quantity Visibility |
| FSPEC-SALES-011 | Sales / Commitment Resolution | Derive Remaining Commitment and Good Line Fulfillment Status |
| FSPEC-SALES-012 | Sales / Commitment Resolution | Explicitly Terminate Remaining Commitment |
| FSPEC-SALES-013 | Sales / Finalization | Cancel Effective Sales Commitment |
| FSPEC-SALES-014 | Sales / Finalization | Close Resolved Sales Order |
| FSPEC-SALES-015 | Sales / Visibility | Sales Order Progress and Finalization Eligibility Visibility |
| FSPEC-DOC-001 | Documents / Identification | Preserve Operational Business Identification Across Domains |
| FSPEC-DOC-002 | Documents / Delivery | Create and Trace Delivery Document with Successful Delivery |
| FSPEC-DOC-003 | Documents / Historical Integrity | Keep Document State Independent from Historical Business Facts |
| FSPEC-WF-001 | Workflow / Shared | Apply Configured Workflow / Approval Preconditions |
| FSPEC-WF-002 | Workflow / Approval | Record and Evaluate Approval Decisions |
| FSPEC-WF-003 | Workflow / Historical Integrity | Preserve Business Facts from Workflow Changes |
| FSPEC-HIST-001 | Historical Traceability | Reconstruct Historical Business Transaction Context |
| FSPEC-HIST-002 | Historical Traceability / Attribution | Preserve Material Business Fact Attribution and Time Context |
| FSPEC-HIST-003 | Historical Traceability | Protect Historical Provenance and Identifier Continuity |
| FSPEC-VIS-001 | Operational Visibility | Derive Operational Attention and Execution Situations |
| FSPEC-VIS-002 | Operational Visibility | Provide Role-relevant Operational Information |
| FSPEC-VIS-003 | Operational Visibility / Validation | Explain Business Action Blockers |
| FSPEC-VIS-004 | Management Visibility | Provide Aggregated End-to-End Management Visibility |
| FSPEC-VIS-005 | Management Visibility / Bottlenecks | Identify Management Bottlenecks and Pending Business Stages |
| FSPEC-XDOM-001 | Cross-Domain | Validate End-to-End Business Readiness at Action Time |
| FSPEC-XDOM-002 | Cross-Domain / Quantity | Enforce Cross-Domain Quantity Consistency |
| FSPEC-XDOM-003 | Cross-Domain / Semantics | Preserve Semantic Separation Across the Execution Chain |
| FSPEC-CFG-001 | Configuration / Inventory | Manage Stock Reservation Requirement Policy |
| FSPEC-CFG-002 | Configuration / Workflow | Manage Workflow / Approval Preconditions Policy |
| FSPEC-CFG-003 | Configuration / Shared | Protect Core Invariants and Trace Configuration Changes |

### Screen family inventory

The following 27 families are source IDs from UI Specification §8; matrix assignments are taken only from §22.1.

| UI-SCR-001 | Shared Shell & Primary Navigation |
| UI-SCR-002 | Shared Typed Business Number Search |
| UI-SCR-003 | Process Entry & Read-only Trace |
| UI-SCR-004 | Sales Actor Workspace |
| UI-SCR-005 | Operations Actor Workspace |
| UI-SCR-006 | Warehouse Actor Workspace |
| UI-SCR-007 | Delivery Actor Workspace |
| UI-SCR-008 | Dedicated Management Workspace |
| UI-SCR-009 | Customer Relationship Collection / Detail / Create |
| UI-SCR-010 | Product Foundation Collection / Detail / Form |
| UI-SCR-011 | Warehouse Foundation Collection / Detail / Form |
| UI-SCR-012 | Customer Order Collection / Detail / Form |
| UI-SCR-013 | Sales Order Collection / Detail / Draft Form |
| UI-SCR-014 | Fulfillment Collection / Detail / Planning Form |
| UI-SCR-015 | Stock & Reservation Context |
| UI-SCR-016 | Physical Stock Departure Action & History |
| UI-SCR-017 | Optional Shipment Context |
| UI-SCR-018 | Successful Delivery Action & Outcome |
| UI-SCR-019 | Delivery Document Read-only Detail |
| UI-SCR-020 | Approval Entry / Applicability / Immutable History |
| UI-SCR-021 | CP-01 Settings & Operational Policy Context |
| UI-SCR-022 | CP-02 Configuration Overview & Typed Action Detail |
| UI-SCR-023 | Shared Named Business Action Context |
| UI-SCR-024 | Historical Context & Related Facts |
| UI-SCR-025 | Operational Attention Condition Views |
| UI-SCR-026 | Management Constituent Drill-through |
| UI-SCR-027 | Shared Typed Reference Selector |

### Work packages and gates

The proposed work-package assignment is transcribed from Implementation Plan §4 / Appendix B. WP-01 through WP-10 are roadmap groupings, not approvals or evidence of completion. Checkpoint A is proposed after WP-07; Checkpoint B is the full MVP candidate after WP-10 (Plan §3). Cross-domain invariants apply whenever the corresponding action first appears; WP-09 is not authority to defer an invariant. The source mapping and proposed package are not equivalent to “done.”

## 4. Coverage summaries

- **BREQ coverage:** 98 BREQs are declared in the Business Requirements source. The official table in Functional Specifications §11 has 98 BREQ entries. Reverse comparison against every FSPEC §6 “Related BREQ” field found 98/98 matching requirements, no unmatched requirements, no duplicate BREQ→FSPEC pairs, and no conflicting reverse assignments. Requirements may map to multiple FSPECs; that is intentional where the source table says so.
- **Business Rules:** 103 BR rule headings were inventoried. FSPEC §6 explicitly references 102 distinct BR IDs. **BR-FUL-010 (Business Rules §16, “Completion”) is not referenced by any FSPEC §6 Related Business Rules field.** This is an unresolved source traceability gap, not a basis to attach it to a plausible FSPEC. A human/specification owner should confirm whether the link is absent or the rule is covered without explicit attribution.
- **Functional decisions/specifications:** 92 FSD decisions are stated approved; there are 58 FSPEC records. They are source artifacts, not implementation records.
- **Architecture:** 40 TAD decisions are declared. Technical Architecture §36 provides an architecture/component reference for all 58 FSPECs; the matrix explicitly carries 26 distinct TAD decision IDs. The remaining 14 declared IDs (TAD-D001, TAD-D002, TAD-D004, TAD-D008, TAD-D026, TAD-D027, TAD-D028, TAD-D030, TAD-D034, TAD-D035, TAD-D036, TAD-D037, TAD-D039, TAD-D040) are not directly cited in the extracted per-FSPEC references. This may reflect foundational decisions rather than missing coverage; confirm instead of assigning links.
- **API:** 36 API decisions and 58 logical operation catalogue entries. UI §22 carries explicit per-FSPEC operation links. API §16 is a separate capability/decision mapping and must not be mistaken for the physical route contract.
- **UI:** 37 UI decisions are stated approved, 27 screen families, 24 UI acceptance criteria, and 8 refinement gaps. The UI document states implementation is pending. The companion UI decision-baseline artifact it cites is not part of the nine-document source set, so the decision-level provenance package should be checked before a detailed UI decision audit.
- **Implementation Plan:** work packages are proposed assignments only. Open implementation choices remain in the Open Decision Register; the plan does not settle them.

## 5. Source mapping, implementation, and test evidence

This index and CSV establish documented source coverage only. Neither artifact inspected a running implementation or establishes that any feature is implemented. Neither establishes that tests were executed or passed. The UI specification explicitly leaves implementation pending; no source traceability relationship can be promoted to implementation or test status. Future evidence should separately record source identifiers, owning module/contracts, code changes, test identifiers, execution result, and date/environment. Unexecuted tests must remain unclaimed.

## 6. Review items

1. Resolve the explicit BR-FUL-010 coverage gap without inventing a link.
2. Confirm availability/provenance of the UI decision-baseline companion referenced by the issued UI specification.
3. Keep all roadmap gates, proposed work packages, Proposed/Deferred clauses, and remaining technical choices classified as non-approved until their proper authority records approval.

