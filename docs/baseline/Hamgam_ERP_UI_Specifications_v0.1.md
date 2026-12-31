# Hamgam ERP — UI Specifications v0.1

**Document type:** Official UI Specifications — specification-level normative deliverable  
**Status:** ISSUED v0.1 — based on explicitly APPROVED UI Decision Baseline (2026-10-09); implementation and detailed visual validation pending  
**Approval authority:** 37 UI Decisions and consolidated traceability baseline explicitly approved by user on 2026-10-09  
**Product / MVP:** Hamgam ERP — Customer Order → Successful Delivery → linked Delivery Document  
**Version / Date:** v0.1 / 2026-10-09  
**Document scope:** Product UI behavior, interaction semantics, conceptual screen contracts and traceability — not visual mockups, code or physical API bindings.

> **Governance:** The approved UI decisions and analytical mappings are the authorized baseline. “Issued v0.1” identifies this compiled official specification; it does **not** assert that a rendered UI, published physical API binding, WCAG certification, production tests, or all deferred refinements have been completed. Where detailed schema/permission/locale values are not available, this document does not invent them.

## 1. Document Purpose & Status
هدف سند: تعریف دقیق رفتار قابل مشاهده و قابل آزمون UI برای MVP سفارش تا تحویل، قابل استفاده توسط Product Design، Frontend، QA و API Integration. این سند قراردادهای Business را بازنویسی یا توسعه نمی‌دهد و برای اجرای UI، اسناد مرجع و Approved Baseline بر آن حاکمند.

**Normative precedence:** Domain Glossary و Product Vision → Domain Model → Business Rules → Business Requirements → Functional Specifications → Technical Architecture → Approved API Specifications → Approved UI Decisions → این UI Specification. در تعارض با Semantic/Business/API، مرجع بالادستی حاکم است و Issue ثبت می‌شود؛ UI حق تغییر ضمنی ندارد.

**Controlled companion documents:** `Hamgam_ERP_UI_Decision_Baseline_v0.1_Approved.md` (37 decisions); `Hamgam_ERP_UI_Traceability_v0.1_Approved.md` (58 FSPEC + 58 logical API mappings).

## 2. Authoritative Sources
- `Product_Vision.md`
- `Domain_Glossary.md`
- `Domain_Model.md`
- `Business_Rules.md`
- `Business_Requirements.md`
- `Hamgam_ERP_Functional_Specifications_v0.1.md`
- `Technical_Architecture.md`
- `Hamgam_ERP_API_Specifications_v0.1_Approved.md`
- `Hamgam_ERP_UI_Decision_Baseline_v0.1_Approved.md`
- `Hamgam_ERP_UI_Traceability_v0.1_Approved.md`
`API Specification Decision Baseline` جداگانه در اختیار این تدوین نبود؛ تصمیم‌های `API-D001..API-D036` در سند Approved API Specifications به‌صورت normative موجودند. اختلاف برچسب Approval در برخی Source Headerها طبق G-07 یک Governance Follow-up است، نه مجوز تغییر Semantic.

## 3. UI Goals & Principles
1. **Semantic Fidelity:** Customer Order ≠ Sales Order؛ Acceptance ≠ Commitment؛ Planning ≠ Physical Execution؛ Reservation ≠ Departure؛ Shipment ≠ Delivery ≠ Document؛ Approval ≠ Authorization ≠ Business Action؛ Terminated ≠ Delivered.
2. **Explicit Material Action:** تغییر Status Field هیچ‌گاه جای `SAL-04`, `SAL-10`, `INV-04`, `FUL-10` یا دیگر Named Commands را نمی‌گیرد. Ordinary Draft/Open Save مجزاست.
3. **Actor-relevant Progressive Complexity:** Workspaceهای مرتبط در Shared Shell؛ Management جدا ولی در همان Shell؛ داده‌های ضروری هر Actor بدون افشای غیرمجاز.
4. **Authoritative Outcome:** Action-time Revalidation در Backend؛ Readiness advisory؛ نتیجه Action از typed committed result، نه projection.
5. **Honest Reliability:** Loading، Empty، Business Rejection، Unauthorized، StaleConflict، Pending و Outcome Unknown هم‌معنا نیستند.
6. **Traceability & History:** همه links typed و مبتنی بر facts واقعی؛ snapshots تاریخی از master کنونی مستقل.
7. **Iran-first / Internationalizable:** فارسی RTL اولیه، ساختار direction-aware؛ نمایش محلی بدون تغییر مقادیر Domain.
8. **No speculative features:** هیچ API، Role/Permission Catalog، Stage، Task Entity یا Document Lifecycle به صرف نیاز ظاهری UI خلق نشود.

## 4. Scope & Non-Scope
**In scope:** Customer Relationship، Product/Warehouse minimum foundation، Customer Order (Open/Accept/Reject)، Sales Order Direct/Derived Draft و Effective Commitment، Fulfillment Planning/Allocation، Reservation (optional/CP-01)، Physical Stock Departure، optional Shipment، Successful Delivery و linked read-only Delivery Document؛ Approval/Revocation/Applicability، CP-01/CP-02، Operational/Management Visibility، History/Trace، Typed Business Number Lookup، Shared UX States.

**Out of scope / explicitly deferred:** Procurement، Manufacturing، Accounting/Finance، Invoicing، Returns، Delivery Reversal/Correction، Service Fulfillment/Completion، Sales Order Amendment/Revision، Product Composition/Variant، UoM Conversion، General Workflow Engine/Designer، Task Assignment/Task Entity، generic role/permission management، arbitrary Dashboard Builder، generic Document CRUD/Draft/Issue/Void، Global ERPProcess Identifier، global status model، stock transfer/correction، universal Business Number Resolver، downloadable PDF/Print mandate، arbitrary query/filter engine.

**Optionality rule:** Reservation در CP-01 Optional پیش‌فرض است؛ Required only before physical Departure when policy configured. Shipment یک actual optional fact است و نبودنش هیچ‌گاه prerequisite تحویل موفق نیست. Direct SO مسیر جایگزین معتبر است و Customer Order مصنوعی ندارد.

## 5. Actor & Task Model
| Actor work context | Core task entry | Information required | Explicit Action route | Authority boundary |
|---|---|---|---|---|
| Sales | UI-SCR-004 → UI-SCR-012/013 | CO decisions, source/commitment/progress, remaining/termination | Accept/Reject, Derive SO, Commit, Terminate/Cancel/Close | Backend authorizes individually |
| Operations | UI-SCR-005 → UI-SCR-014 | Committed Good lines, allocation capacity, Warehouse/Destination, progress | Plan/Edit/Cancel Fulfillment | No stock departure via planning |
| Warehouse | UI-SCR-006 → UI-SCR-015/016 | On-hand, reservation, CP-01, departure constraints | Reserve/Release, Stock Departure | Inventory-owned actual physical stock action |
| Delivery | UI-SCR-007 → UI-SCR-017/018 | Fully departed lines, optional Shipment, receiver, document input | Record optional Shipment; Successful Delivery | Fulfillment/Delivery owner actions |
| Manager/Supervisor | UI-SCR-008 → UI-SCR-026 | Committed/Delivered/Terminated/Remaining; source bottlenecks | Drill-through; separate authorized actions only | Management projections are not command authority |
| Approval/config actor | UI-SCR-020..022 | Current applicability/history, CP-01/CP-02 | Approval Decision/Revocation; typed policy changes | No assumed RBAC/permission matrix |
Workspace بخشی از Information Architecture است، نه Role یا Permission Object. همه Fieldها و Actionها تابع Authorization منتشرشده هستند؛ دسترسی به یک Workspace به‌تنهایی مجوز Command نمی‌دهد.

## 6. Information Architecture
**Shared Shell:** Home / Actor Workspace Entry؛ Domain-first primary navigation؛ Process Entry مکمل؛ Shared Typed Search؛ Base Data؛ Settings / Policies؛ Dedicated Management Workspace. از نام‌گذاری یا نمای ساختگی برای Domainهای خارج از Scope اجتناب شود.

**Domain-owned areas:** Sales (Customer Orders, Sales Orders)؛ Fulfillment (Fulfillments, Shipment, Delivery)؛ Inventory (Stock, Reservation, Departure)؛ Party Relationship؛ Foundation (Product, Warehouse/Party Lookup)؛ Approval؛ Configuration (CP-01, CP-02)؛ History/Trace؛ Documents فقط در ارتباط با Delivery حقیقی.

**Conceptual hierarchy:** Shared Shell → Domain / Actor Workspace → Collection → Resource Detail → Structured Create/Edit or Named Action Context → Authoritative Result → optional Guided Navigation؛ Related Objects and History available from real typed references.

## 7. Navigation Architecture
- **Primary:** Domain-oriented navigation; **secondary:** process-oriented entry. Neither creates an ERPProcess entity (`UI-D001`).
- **Foundation / Settings:** dedicated supporting areas with contextual links (`UI-D002`).
- **Cross-domain:** Related Objects + read-only Process Trace; no fake object/stage, valid typed refs only (`UI-D003`).
- **Business Number:** explicit Resource Type selection, then owner-specific lookup in Company Scope; local search retained (`UI-D004`).
- **Actor:** shared shell + role-relevant landing; workspace combines derived attention and collections (`UI-D005/006`).
- **Handoff:** post-action suggested navigation to valid existing next context, never an automatic next Business Action (`UI-D007`).
- **Manager:** dedicated workspace and two data groups with inline preview + supported constituent list + drill to true source (`UI-D008`, `UI-D020/021`).

## 8. Screen Inventory & Screen IDs
**ID policy:** `UI-SCR-nnn` denotes a conceptual **View Family**, not a specific route/file or a commitment to one browser page. Variants are `:Collection`, `:Detail`, `:Create`, `:Edit`, `:Action`, `:History`, as applicable; do not create each variant mechanically. An Action Context is reusable across owner resources. Mapping to physical routes is deferred.

| Screen ID | View family / purpose | Primary actors | Related API operations |
|---|---|---|---|
| `UI-SCR-001` | Shared Shell & Primary Navigation | تمام Actorهای دارای دسترسی | `VIS-02,HIS-02` |
| `UI-SCR-002` | Shared Typed Business Number Search | تمام Actorهای دارای lookup مجاز | `SAL-02,SAL-09,FUL-02,DOC-01` |
| `UI-SCR-003` | Process Entry & Read-only Trace | Sales، Operations، Warehouse، Delivery، Manager/Supervisor (در حد مجاز) | `HIS-02,SAL-11,FUL-07,FUL-11,DOC-01` |
| `UI-SCR-004` | Sales Actor Workspace | Sales | `VIS-01,VIS-02,SAL-11,SAL-12,SAL-16` |
| `UI-SCR-005` | Operations Actor Workspace | Operations | `VIS-01,VIS-02,SAL-12,FUL-02,FUL-07` |
| `UI-SCR-006` | Warehouse Actor Workspace | Warehouse | `VIS-02,INV-03,INV-05,CFG-01` |
| `UI-SCR-007` | Delivery Actor Workspace | Delivery | `VIS-02,FUL-09,FUL-11,VIS-03` |
| `UI-SCR-008` | Dedicated Management Workspace | Manager/Supervisor (در صورت authorization) | `VIS-04,VIS-05` |
| `UI-SCR-009` | Customer Relationship Collection / Detail / Create | Sales و authorized base-data actors | `FND-01,PTY-01..05` |
| `UI-SCR-010` | Product Foundation Collection / Detail / Form | Authorized foundation actors؛ Sales/Operations برای reference | `FND-02,FND-03` |
| `UI-SCR-011` | Warehouse Foundation Collection / Detail / Form | Authorized foundation actors؛ Operations/Warehouse برای reference | `FND-04,FND-05` |
| `UI-SCR-012` | Customer Order Collection / Detail / Form | Sales | `SAL-01..05,SAL-11,VIS-03` |
| `UI-SCR-013` | Sales Order Collection / Detail / Draft Form | Sales؛ Operations read context | `SAL-06..16,HIS-01,VIS-03` |
| `UI-SCR-014` | Fulfillment Collection / Detail / Planning Form | Operations؛ Warehouse/Delivery read related | `FUL-01..07,SAL-12,HIS-01` |
| `UI-SCR-015` | Stock & Reservation Context | Warehouse؛ Operations read context | `INV-01..03,CFG-01,FUL-07` |
| `UI-SCR-016` | Physical Stock Departure Action & History | Warehouse | `INV-03..05,VIS-03` |
| `UI-SCR-017` | Optional Shipment Context | Delivery، Operations | `FUL-08,FUL-09,VIS-03` |
| `UI-SCR-018` | Successful Delivery Action & Outcome | Delivery | `FUL-10,FUL-11,VIS-03,DOC-01` |
| `UI-SCR-019` | Delivery Document Read-only Detail | Delivery، Sales، Manager/Supervisor طبق authorization | `DOC-01,HIS-02` |
| `UI-SCR-020` | Approval Entry / Applicability / Immutable History | Authorized Approval Actor و Relevant Business Actor | `WF-01..04,VIS-03,CFG-03` |
| `UI-SCR-021` | CP-01 Settings & Operational Policy Context | Authorized configuration actor؛ Warehouse/Operations read scope | `CFG-01,CFG-02,INV-03` |
| `UI-SCR-022` | CP-02 Configuration Overview & Typed Action Detail | Authorized configuration actor | `CFG-03,CFG-04,WF-03` |
| `UI-SCR-023` | Shared Named Business Action Context | Authorized actor invoking action | `VIS-03,SAL-04,SAL-05,SAL-08,SAL-10,SAL-13..15,FUL-04,FUL-08,FUL-10,INV-01,INV-02,INV-04,WF-01,WF-02,CFG-02,CFG-04` |
| `UI-SCR-024` | Historical Context & Related Facts | Relevant authorized operational or management actors | `HIS-01,HIS-02` |
| `UI-SCR-025` | Operational Attention Condition Views | Sales, Operations, Warehouse, Delivery | `VIS-01,VIS-02,VIS-03` |
| `UI-SCR-026` | Management Constituent Drill-through | Manager/Supervisor | `VIS-04,VIS-05,HIS-02` |
| `UI-SCR-027` | Shared Typed Reference Selector | Authorized create/edit actors | `FND-01,FND-03,FND-05,PTY-02,SAL-09,SAL-12` |

## 9. Screen Specifications
**Inherited contract for every relevant UI-SCR:** Company-scoped authorized queries; semantic distinctions; structured Error categories; honest Query Authority/Freshness; no unapproved API shape. For any screen with create/edit/action, apply sections 10–20 below. Each screen family declares exactly the relevant interactions and need not expose all generic states.

### UI-SCR-001 — Shared Shell & Primary Navigation
| Screen contract field | Normative specification |
|---|---|
| **Purpose** | نمای مفهومی برای دسترسی یا اجرای قابلیت تعریف‌شده در همین Screen Contract؛ محصول یا API جدید ایجاد نمی‌کند. |
| **Related Actors** | تمام Actorهای دارای دسترسی |
| **Related Business Objects** | Domain/Resource references (no ERPProcess object) |
| **Related FSPEC** | FSPEC-SHARED-001,FSPEC-VIS-002,FSPEC-SHARED-004 |
| **Navigation Entry Points** | ورود به برنامه؛ Navigation اصلی |
| **Information Displayed** | دسترسی Domain-first به Sales، Fulfillment، Inventory، Base Data، Settings/Policies و Management؛ Process Entry مکمل؛ Context جاری شرکت به‌صورت System-enforced |
| **Data Authority / Freshness** | Owner authoritative query برای State/Facts؛ derived query با provenance و در صورت projection با freshness metadata؛ Result پس از command authoritative است. |
| **User Inputs** | انتخاب Navigation، بدون Company Selector تراکنشی |
| **Available Actions** | Navigation و مشاهده مسیرها؛ Business Action مستقیم ندارد |
| **Preconditions** | Actor authenticated؛ هر مقصد مستقلاً authorized |
| **Validation & Business Blockers** | Unavailable/Unauthorized مقصد مستقل گزارش شود؛ عدم افشای داده |
| **Success Behavior** | نمای مقصد باز شود؛ Context مبدا در Guided Continuation فقط با انتخاب کاربر تغییر کند |
| **Error / Empty / Loading States** | Initial/Loading/Ready/Empty/No Results در موارد مربوط؛ InvalidInput، Business Rejection، Unauthorized، NotFound، StaleConflict، TechnicalFailure و Unknown Outcome به تفکیک. فقط برای query/action مربوط. |
| **Concurrency / Retry Behavior** | در mutation مشمول version از expectedTargetVersion؛ در Material Command از idempotencyKey مطابق API؛ Pending فقط Target متعارض را محدود کند؛ Unknown Outcome بدون success ادعایی و با recovery مجاز. |
| **Related API Operations** | VIS-02,HIS-02 |
| **Related Screens / Navigation** | Shared Shell؛ Related/History و Contextual Guided Continuation فقط با لینک و مسیر حقیقی مجاز. |
| **Historical & Traceability Requirements** | Navigation هرگز Source Provenance را جعل نمی‌کند |
| **Responsive / Accessibility** | Task-adaptive layout؛ فارسی RTL؛ keyboard focus و visible labels، critical messages non-color-only؛ precise device testing deferred. |
| **Acceptance Criteria** | مسیر Domain-first و Process Entry مکمل کار کند؛ Direct SO به CO ساختگی منتهی نشود. |

### UI-SCR-002 — Shared Typed Business Number Search
| Screen contract field | Normative specification |
|---|---|
| **Purpose** | نمای مفهومی برای دسترسی یا اجرای قابلیت تعریف‌شده در همین Screen Contract؛ محصول یا API جدید ایجاد نمی‌کند. |
| **Related Actors** | تمام Actorهای دارای lookup مجاز |
| **Related Business Objects** | Customer Order, Sales Order, Fulfillment, Delivery Document و هر Type دارای lookup مصوب |
| **Related FSPEC** | FSPEC-SHARED-003,FSPEC-DOC-001 |
| **Navigation Entry Points** | Shared Shell و Collectionهای مربوط |
| **Information Displayed** | Object Type انتخاب‌شده، Business Number، نتیجه‌های همان Type و Company Scope، ResourceRef واقعی |
| **Data Authority / Freshness** | Owner authoritative query برای State/Facts؛ derived query با provenance و در صورت projection با freshness metadata؛ Result پس از command authoritative است. |
| **User Inputs** | Object Type صریح + Business Number؛ query مطابق allowlist همان resource |
| **Available Actions** | Search و Navigation به Detail؛ بدون mutation |
| **Preconditions** | Lookup منتشرشده برای نوع انتخابی و authorization معتبر |
| **Validation & Business Blockers** | No Results ≠ Unauthorized؛ Type نامعتبر یا query unsupported نباید fallback به universal resolver داشته باشد |
| **Success Behavior** | Resource Detail متناظر باز شود |
| **Error / Empty / Loading States** | Initial/Loading/Ready/Empty/No Results در موارد مربوط؛ InvalidInput، Business Rejection، Unauthorized، NotFound، StaleConflict، TechnicalFailure و Unknown Outcome به تفکیک. فقط برای query/action مربوط. |
| **Concurrency / Retry Behavior** | در mutation مشمول version از expectedTargetVersion؛ در Material Command از idempotencyKey مطابق API؛ Pending فقط Target متعارض را محدود کند؛ Unknown Outcome بدون success ادعایی و با recovery مجاز. |
| **Related API Operations** | SAL-02,SAL-09,FUL-02,DOC-01 |
| **Related Screens / Navigation** | Shared Shell؛ Related/History و Contextual Guided Continuation فقط با لینک و مسیر حقیقی مجاز. |
| **Historical & Traceability Requirements** | شماره‌های تاریخی پس از Close/Cancel همچنان lookupپذیر باقی می‌مانند |
| **Responsive / Accessibility** | Task-adaptive layout؛ فارسی RTL؛ keyboard focus و visible labels، critical messages non-color-only؛ precise device testing deferred. |
| **Acceptance Criteria** | دو Type با شماره یکسان بدون ابهام تفکیک شوند؛ جست‌وجو از owner API انجام شود. |

### UI-SCR-003 — Process Entry & Read-only Trace
| Screen contract field | Normative specification |
|---|---|
| **Purpose** | نمای مفهومی برای دسترسی یا اجرای قابلیت تعریف‌شده در همین Screen Contract؛ محصول یا API جدید ایجاد نمی‌کند. |
| **Related Actors** | Sales، Operations، Warehouse، Delivery، Manager/Supervisor (در حد مجاز) |
| **Related Business Objects** | Customer Order, Sales Order, Fulfillment, Reservation, Departure, Shipment, Delivery, Document |
| **Related FSPEC** | FSPEC-SHARED-004,FSPEC-HIST-003,FSPEC-XDOM-003 |
| **Navigation Entry Points** | Process-oriented Entry و Related Objects در Resource Detail |
| **Information Displayed** | زنجیره واقعی linked facts؛ Direct/Derived SO؛ چند Fulfillment؛ absent optional stage as absence، نه object واقعی |
| **Data Authority / Freshness** | Owner authoritative query برای State/Facts؛ derived query با provenance و در صورت projection با freshness metadata؛ Result پس از command authoritative است. |
| **User Inputs** | انتخاب typed source/reference و پیمایش links |
| **Available Actions** | Navigation و بازکردن Historical Context؛ بدون status change |
| **Preconditions** | Source واقعی و Query مجاز موجود باشد |
| **Validation & Business Blockers** | Broken/unauthorized link: نمایش امن و قابل تشخیص؛ عدم جعل مرحله |
| **Success Behavior** | History/Detail resource منتخب باز شود |
| **Error / Empty / Loading States** | Initial/Loading/Ready/Empty/No Results در موارد مربوط؛ InvalidInput، Business Rejection، Unauthorized، NotFound، StaleConflict، TechnicalFailure و Unknown Outcome به تفکیک. فقط برای query/action مربوط. |
| **Concurrency / Retry Behavior** | در mutation مشمول version از expectedTargetVersion؛ در Material Command از idempotencyKey مطابق API؛ Pending فقط Target متعارض را محدود کند؛ Unknown Outcome بدون success ادعایی و با recovery مجاز. |
| **Related API Operations** | HIS-02,SAL-11,FUL-07,FUL-11,DOC-01 |
| **Related Screens / Navigation** | Shared Shell؛ Related/History و Contextual Guided Continuation فقط با لینک و مسیر حقیقی مجاز. |
| **Historical & Traceability Requirements** | Typed provenance، original source line refs و snapshotهای تاریخی حفظ شوند |
| **Responsive / Accessibility** | Task-adaptive layout؛ فارسی RTL؛ keyboard focus و visible labels، critical messages non-color-only؛ precise device testing deferred. |
| **Acceptance Criteria** | Direct SO بدون CO؛ absent Shipment بلاک‌کننده Delivery نیست؛ trace هیچ stage مصنوعی ایجاد نکند. |

### UI-SCR-004 — Sales Actor Workspace
| Screen contract field | Normative specification |
|---|---|
| **Purpose** | نمای مفهومی برای دسترسی یا اجرای قابلیت تعریف‌شده در همین Screen Contract؛ محصول یا API جدید ایجاد نمی‌کند. |
| **Related Actors** | Sales |
| **Related Business Objects** | Customer Relationship, Customer Order, Sales Order و Fulfillment progress |
| **Related FSPEC** | FSPEC-VIS-001,FSPEC-VIS-002,FSPEC-SALES-010,FSPEC-SALES-015 |
| **Navigation Entry Points** | Shared Shell → Sales Workspace |
| **Information Displayed** | Undecided, Accepted-but-Uncommitted, Committed-but-Unplanned و progress واقعی؛ CO/SO جدا؛ Committed/Delivered/Terminated/Remaining مستقل |
| **Data Authority / Freshness** | Owner authoritative query برای State/Facts؛ derived query با provenance و در صورت projection با freshness metadata؛ Result پس از command authoritative است. |
| **User Inputs** | Domain-allowlisted filters و navigation |
| **Available Actions** | Entry به جزئیات و action context مجاز، نه mutation از indicator |
| **Preconditions** | Authorized role-relevant data availability |
| **Validation & Business Blockers** | Derived data freshness/provenance مشخص؛ absence در وضعیت empty مدیریت شود |
| **Success Behavior** | انتقال اختیاری به resource یا Action Context |
| **Error / Empty / Loading States** | Initial/Loading/Ready/Empty/No Results در موارد مربوط؛ InvalidInput، Business Rejection، Unauthorized، NotFound، StaleConflict، TechnicalFailure و Unknown Outcome به تفکیک. فقط برای query/action مربوط. |
| **Concurrency / Retry Behavior** | در mutation مشمول version از expectedTargetVersion؛ در Material Command از idempotencyKey مطابق API؛ Pending فقط Target متعارض را محدود کند؛ Unknown Outcome بدون success ادعایی و با recovery مجاز. |
| **Related API Operations** | VIS-01,VIS-02,SAL-11,SAL-12,SAL-16 |
| **Related Screens / Navigation** | Shared Shell؛ Related/History و Contextual Guided Continuation فقط با لینک و مسیر حقیقی مجاز. |
| **Historical & Traceability Requirements** | Trace به منابع واقعی؛ current vs historical جدا |
| **Responsive / Accessibility** | Task-adaptive layout؛ فارسی RTL؛ keyboard focus و visible labels، critical messages non-color-only؛ precise device testing deferred. |
| **Acceptance Criteria** | Accepted CO بدون SO به‌عنوان commitment نمایش داده نشود. |

### UI-SCR-005 — Operations Actor Workspace
| Screen contract field | Normative specification |
|---|---|
| **Purpose** | نمای مفهومی برای دسترسی یا اجرای قابلیت تعریف‌شده در همین Screen Contract؛ محصول یا API جدید ایجاد نمی‌کند. |
| **Related Actors** | Operations |
| **Related Business Objects** | Effective Commitment و Fulfillment |
| **Related FSPEC** | FSPEC-VIS-001,FSPEC-VIS-002,FSPEC-FUL-003,FSPEC-FUL-004 |
| **Navigation Entry Points** | Shared Shell → Operations Workspace |
| **Information Displayed** | Commitments قابل برنامه‌ریزی، تخصیص Line، Warehouse/Destination، Reservation و Physical Progress |
| **Data Authority / Freshness** | Owner authoritative query برای State/Facts؛ derived query با provenance و در صورت projection با freshness metadata؛ Result پس از command authoritative است. |
| **User Inputs** | فیلترهای پشتیبانی‌شده و انتخاب Source |
| **Available Actions** | هدایت به Plan/Edit Fulfillment و detail و readiness |
| **Preconditions** | Committed SO برای Fulfillment Planning؛ Company Scope |
| **Validation & Business Blockers** | Stock shortage در Planning به‌اشتباه مانع ساخت Fulfillment نشود |
| **Success Behavior** | پیمایش به Fulfillment Detail/Action Context |
| **Error / Empty / Loading States** | Initial/Loading/Ready/Empty/No Results در موارد مربوط؛ InvalidInput، Business Rejection، Unauthorized، NotFound، StaleConflict، TechnicalFailure و Unknown Outcome به تفکیک. فقط برای query/action مربوط. |
| **Concurrency / Retry Behavior** | در mutation مشمول version از expectedTargetVersion؛ در Material Command از idempotencyKey مطابق API؛ Pending فقط Target متعارض را محدود کند؛ Unknown Outcome بدون success ادعایی و با recovery مجاز. |
| **Related API Operations** | VIS-01,VIS-02,SAL-12,FUL-02,FUL-07 |
| **Related Screens / Navigation** | Shared Shell؛ Related/History و Contextual Guided Continuation فقط با لینک و مسیر حقیقی مجاز. |
| **Historical & Traceability Requirements** | Committed snapshots read-only؛ execution references حقیقی |
| **Responsive / Accessibility** | Task-adaptive layout؛ فارسی RTL؛ keyboard focus و visible labels، critical messages non-color-only؛ precise device testing deferred. |
| **Acceptance Criteria** | Planning بدون stock کافی مجاز باشد؛ quantity capacity per line نمایش معتبر داشته باشد. |

### UI-SCR-006 — Warehouse Actor Workspace
| Screen contract field | Normative specification |
|---|---|
| **Purpose** | نمای مفهومی برای دسترسی یا اجرای قابلیت تعریف‌شده در همین Screen Contract؛ محصول یا API جدید ایجاد نمی‌کند. |
| **Related Actors** | Warehouse |
| **Related Business Objects** | Stock, Reservations, Fulfillment, Departure facts |
| **Related FSPEC** | FSPEC-VIS-002,FSPEC-INV-001,FSPEC-INV-002,FSPEC-INV-004 |
| **Navigation Entry Points** | Shared Shell → Warehouse Workspace |
| **Information Displayed** | On-hand، active reservation، consumed/released، departure progress، current CP-01 |
| **Data Authority / Freshness** | Owner authoritative query برای State/Facts؛ derived query با provenance و در صورت projection با freshness metadata؛ Result پس از command authoritative است. |
| **User Inputs** | Good/Warehouse/Fulfillment reference و filterهای موجود |
| **Available Actions** | هدایت به Reservation/Release و Departure Action Context |
| **Preconditions** | Authorized stock and fulfillment context |
| **Validation & Business Blockers** | Stock/Reservation/Departure blockers جدا و actionable بیان شوند |
| **Success Behavior** | پس از action نتیجه authoritative نمایش یابد |
| **Error / Empty / Loading States** | Initial/Loading/Ready/Empty/No Results در موارد مربوط؛ InvalidInput، Business Rejection، Unauthorized، NotFound، StaleConflict، TechnicalFailure و Unknown Outcome به تفکیک. فقط برای query/action مربوط. |
| **Concurrency / Retry Behavior** | در mutation مشمول version از expectedTargetVersion؛ در Material Command از idempotencyKey مطابق API؛ Pending فقط Target متعارض را محدود کند؛ Unknown Outcome بدون success ادعایی و با recovery مجاز. |
| **Related API Operations** | VIS-02,INV-03,INV-05,CFG-01 |
| **Related Screens / Navigation** | Shared Shell؛ Related/History و Contextual Guided Continuation فقط با لینک و مسیر حقیقی مجاز. |
| **Historical & Traceability Requirements** | Reservation fact و Departure fact مستقل با mapping واقعی |
| **Responsive / Accessibility** | Task-adaptive layout؛ فارسی RTL؛ keyboard focus و visible labels، critical messages non-color-only؛ precise device testing deferred. |
| **Acceptance Criteria** | Reservation باعث کاهش On-hand یا In Progress شدن Fulfillment نشود. |

### UI-SCR-007 — Delivery Actor Workspace
| Screen contract field | Normative specification |
|---|---|
| **Purpose** | نمای مفهومی برای دسترسی یا اجرای قابلیت تعریف‌شده در همین Screen Contract؛ محصول یا API جدید ایجاد نمی‌کند. |
| **Related Actors** | Delivery |
| **Related Business Objects** | Fulfillment, Departure, optional Shipment, Successful Delivery |
| **Related FSPEC** | FSPEC-VIS-002,FSPEC-SHIP-002,FSPEC-DEL-001,FSPEC-DEL-002 |
| **Navigation Entry Points** | Shared Shell → Delivery Workspace |
| **Information Displayed** | Full/partial departure، مقصد، receiver context، actual Shipment اگر موجود باشد، Delivery readiness |
| **Data Authority / Freshness** | Owner authoritative query برای State/Facts؛ derived query با provenance و در صورت projection با freshness metadata؛ Result پس از command authoritative است. |
| **User Inputs** | Fulfillment selection و allowed filters |
| **Available Actions** | هدایت به Optional Shipment یا Successful Delivery explicit action |
| **Preconditions** | Delivery پس از full departure؛ Shipment optional |
| **Validation & Business Blockers** | Receiver یا document input missing، full departure ناقص؛ all blockers |
| **Success Behavior** | نتیجه Delivery + linked Document پس از commit قابل مشاهده شود |
| **Error / Empty / Loading States** | Initial/Loading/Ready/Empty/No Results در موارد مربوط؛ InvalidInput، Business Rejection، Unauthorized، NotFound، StaleConflict، TechnicalFailure و Unknown Outcome به تفکیک. فقط برای query/action مربوط. |
| **Concurrency / Retry Behavior** | در mutation مشمول version از expectedTargetVersion؛ در Material Command از idempotencyKey مطابق API؛ Pending فقط Target متعارض را محدود کند؛ Unknown Outcome بدون success ادعایی و با recovery مجاز. |
| **Related API Operations** | VIS-02,FUL-09,FUL-11,VIS-03 |
| **Related Screens / Navigation** | Shared Shell؛ Related/History و Contextual Guided Continuation فقط با لینک و مسیر حقیقی مجاز. |
| **Historical & Traceability Requirements** | Receiver/Delivery occurrence و recorded attribution واقعی |
| **Responsive / Accessibility** | Task-adaptive layout؛ فارسی RTL؛ keyboard focus و visible labels، critical messages non-color-only؛ precise device testing deferred. |
| **Acceptance Criteria** | Full departure بدون Shipment همچنان امکان Delivery داشته باشد. |

### UI-SCR-008 — Dedicated Management Workspace
| Screen contract field | Normative specification |
|---|---|
| **Purpose** | نمای مفهومی برای دسترسی یا اجرای قابلیت تعریف‌شده در همین Screen Contract؛ محصول یا API جدید ایجاد نمی‌کند. |
| **Related Actors** | Manager/Supervisor (در صورت authorization) |
| **Related Business Objects** | Company-level committed, delivered, terminated, remaining quantities and bottlenecks |
| **Related FSPEC** | FSPEC-VIS-004,FSPEC-VIS-005 |
| **Navigation Entry Points** | Shared Shell → Management |
| **Information Displayed** | Aggregate section جدا از Bottleneck section؛ source count/sets و metadata freshness |
| **Data Authority / Freshness** | Owner authoritative query برای State/Facts؛ derived query با provenance و در صورت projection با freshness metadata؛ Result پس از command authoritative است. |
| **User Inputs** | Company-scoped allowlisted filters |
| **Available Actions** | Constituent preview و Drill-through به UI-SCR-026 |
| **Preconditions** | Authorized Company-scoped projection |
| **Validation & Business Blockers** | Projection delay/unknown freshness روشن؛ no invented financial KPI |
| **Success Behavior** | درخواست constituent view بر اساس supported references |
| **Error / Empty / Loading States** | Initial/Loading/Ready/Empty/No Results در موارد مربوط؛ InvalidInput، Business Rejection، Unauthorized، NotFound، StaleConflict، TechnicalFailure و Unknown Outcome به تفکیک. فقط برای query/action مربوط. |
| **Concurrency / Retry Behavior** | در mutation مشمول version از expectedTargetVersion؛ در Material Command از idempotencyKey مطابق API؛ Pending فقط Target متعارض را محدود کند؛ Unknown Outcome بدون success ادعایی و با recovery مجاز. |
| **Related API Operations** | VIS-04,VIS-05 |
| **Related Screens / Navigation** | Shared Shell؛ Related/History و Contextual Guided Continuation فقط با لینک و مسیر حقیقی مجاز. |
| **Historical & Traceability Requirements** | Drill-through به real fact، نه pseudo-management status |
| **Responsive / Accessibility** | Task-adaptive layout؛ فارسی RTL؛ keyboard focus و visible labels، critical messages non-color-only؛ precise device testing deferred. |
| **Acceptance Criteria** | Delivered فقط actual Successful Delivery را بشمارد؛ Terminated جدا گزارش شود. |

### UI-SCR-009 — Customer Relationship Collection / Detail / Create

Customer master workspace (Product Owner authorized, 2026-12-24) is labelled «اطلاعات مشتریان» above «اطلاعات پایه کالا». The searchable paginated RTL table shows name, code, type, phone and authorized view/edit/delete actions. The create and detail/edit forms show all six fields, with required name, code and type, optional phone and multiline address. The national ID label and digit count follow Person (10) or Company (11); normalized strings preserve leading zeros. Existing type is read-only to preserve Party identity. Delete requires confirmation and performs inactivation. Current active name/code is immediately searchable in Customer Order selection. Full personal details are restricted to authorized master reads.

| Screen contract field | Normative specification |
|---|---|
| **Purpose** | نمای مفهومی برای دسترسی یا اجرای قابلیت تعریف‌شده در همین Screen Contract؛ محصول یا API جدید ایجاد نمی‌کند. |
| **Related Actors** | Sales و authorized base-data actors |
| **Related Business Objects** | Party, Customer Relationship |
| **Related FSPEC** | FSPEC-PARTY-001..004 |
| **Navigation Entry Points** | Base Data یا Sales → Customer Relationships؛ Typed references |
| **Information Displayed** | Party typed ref، Active/Inactive، current commercial eligibility و history |
| **Data Authority / Freshness** | Owner authoritative query برای State/Facts؛ derived query با provenance و در صورت projection با freshness metadata؛ Result پس از command authoritative است. |
| **User Inputs** | Existing Party reference برای create؛ action-specific fields |
| **Available Actions** | Create Relationship؛ Inactivate؛ Reactivate؛ history/eligibility queries |
| **Preconditions** | یک Relationship برای Company+Party؛ account history unchanged by inactivation |
| **Validation & Business Blockers** | Duplicate inactive relationship؛ authorization و current version errors |
| **Success Behavior** | Typed RelationshipRef و action outcome نشان داده شود |
| **Error / Empty / Loading States** | Initial/Loading/Ready/Empty/No Results در موارد مربوط؛ InvalidInput، Business Rejection، Unauthorized، NotFound، StaleConflict، TechnicalFailure و Unknown Outcome به تفکیک. فقط برای query/action مربوط. |
| **Concurrency / Retry Behavior** | در mutation مشمول version از expectedTargetVersion؛ در Material Command از idempotencyKey مطابق API؛ Pending فقط Target متعارض را محدود کند؛ Unknown Outcome بدون success ادعایی و با recovery مجاز. |
| **Related API Operations** | FND-01,PTY-01..05 |
| **Related Screens / Navigation** | Shared Shell؛ Related/History و Contextual Guided Continuation فقط با لینک و مسیر حقیقی مجاز. |
| **Historical & Traceability Requirements** | مستندات history گذشته حتی پس از inactivation حفظ شوند |
| **Responsive / Accessibility** | Task-adaptive layout؛ فارسی RTL؛ keyboard focus و visible labels، critical messages non-color-only؛ precise device testing deferred. |
| **Acceptance Criteria** | Inactivate مانع Accept/Commit جدید باشد اما fulfillment تعهد قبلی را پاک نکند. |

### UI-SCR-010 — Product Foundation Collection / Detail / Form

Editable Product details (Product Owner authorized, 2026-12-31): «اطلاعات پایه کالا» shows «کد کالا» in its own column in the full-width RTL table. The form requires «نام کالا» and «کد کالا». The edit form places both fields side by side and saves them together with «ذخیره مشخصات کالا». Price and UoM retain their own save actions. The list and Product selectors in Customer Orders, Product Bundles and Formula Builder show and search the current name and code while submitting the stable ProductId.
| Screen contract field | Normative specification |
|---|---|
| **Purpose** | نمای مفهومی برای دسترسی یا اجرای قابلیت تعریف‌شده در همین Screen Contract؛ محصول یا API جدید ایجاد نمی‌کند. |
| **Related Actors** | Authorized foundation actors؛ Sales/Operations برای reference |
| **Related Business Objects** | Product (Good/Service), not Item composition |
| **Related FSPEC** | FSPEC-SHARED-002,FSPEC-SHARED-005 |
| **Navigation Entry Points** | Base Data → Products؛ Reference Selector |
| **Information Displayed** | Current Product master fields including قیمت فروش واحد (IRR), price configuration status and version for authorized commercial actors; configured UoM and typed ref (ADR-010, ADR-011) |
| **Data Authority / Freshness** | Owner authoritative query برای State/Facts؛ derived query با provenance و در صورت projection با freshness metadata؛ Result پس از command authoritative است. |
| **User Inputs** | Minimum approved Product fields including required catalog UoM for Good creation and maintenance; mutations only if allowed |
| **Available Actions** | Create/Edit supported Product master; selection in other contexts |
| **Preconditions** | Company scope و published schema |
| **Validation & Business Blockers** | Validation/authorization؛ immutability of committed snapshots |
| **Success Behavior** | Current master query و reference در دسترس |
| **Error / Empty / Loading States** | Initial/Loading/Ready/Empty/No Results در موارد مربوط؛ InvalidInput، Business Rejection، Unauthorized، NotFound، StaleConflict، TechnicalFailure و Unknown Outcome به تفکیک. فقط برای query/action مربوط. |
| **Concurrency / Retry Behavior** | در mutation مشمول version از expectedTargetVersion؛ در Material Command از idempotencyKey مطابق API؛ Pending فقط Target متعارض را محدود کند؛ Unknown Outcome بدون success ادعایی و با recovery مجاز. |
| **Related API Operations** | FND-02,FND-03 |
| **Related Screens / Navigation** | Shared Shell؛ Related/History و Contextual Guided Continuation فقط با لینک و مسیر حقیقی مجاز. |
| **Historical & Traceability Requirements** | Historical committed Product snapshot با current master جایگزین نشود |
| **Responsive / Accessibility** | Task-adaptive layout؛ فارسی RTL؛ keyboard focus و visible labels، critical messages non-color-only؛ precise device testing deferred. |
| **Acceptance Criteria** | تغییر Product Master هیچ committed line historical content را بازنویسی نکند. |

### UI-SCR-011 — Warehouse Foundation Collection / Detail / Form
| Screen contract field | Normative specification |
|---|---|
| **Purpose** | نمای مفهومی برای دسترسی یا اجرای قابلیت تعریف‌شده در همین Screen Contract؛ محصول یا API جدید ایجاد نمی‌کند. |
| **Related Actors** | Authorized foundation actors؛ Operations/Warehouse برای reference |
| **Related Business Objects** | Warehouse |
| **Related FSPEC** | FSPEC-SHARED-002,FSPEC-FUL-005 |
| **Navigation Entry Points** | Base Data → Warehouses؛ Reference Selector |
| **Information Displayed** | Warehouse master data مطابق minimum schema؛ typed ref |
| **Data Authority / Freshness** | Owner authoritative query برای State/Facts؛ derived query با provenance و در صورت projection با freshness metadata؛ Result پس از command authoritative است. |
| **User Inputs** | Minimum approved warehouse fields; allowed edits |
| **Available Actions** | Create/Maintain Warehouse و Select |
| **Preconditions** | Company Scope |
| **Validation & Business Blockers** | Invalid Warehouse یا protected active fulfillment execution |
| **Success Behavior** | Warehouse ref در supported selector در دسترس |
| **Error / Empty / Loading States** | Initial/Loading/Ready/Empty/No Results در موارد مربوط؛ InvalidInput، Business Rejection، Unauthorized، NotFound، StaleConflict، TechnicalFailure و Unknown Outcome به تفکیک. فقط برای query/action مربوط. |
| **Concurrency / Retry Behavior** | در mutation مشمول version از expectedTargetVersion؛ در Material Command از idempotencyKey مطابق API؛ Pending فقط Target متعارض را محدود کند؛ Unknown Outcome بدون success ادعایی و با recovery مجاز. |
| **Related API Operations** | FND-04,FND-05 |
| **Related Screens / Navigation** | Shared Shell؛ Related/History و Contextual Guided Continuation فقط با لینک و مسیر حقیقی مجاز. |
| **Historical & Traceability Requirements** | Fulfillment Warehouse snapshot پس از first departure ثابت می‌ماند |
| **Responsive / Accessibility** | Task-adaptive layout؛ فارسی RTL؛ keyboard focus و visible labels، critical messages non-color-only؛ precise device testing deferred. |
| **Acceptance Criteria** | warehouse edit از طریق Foundation باعث تغییر retrospective execution snapshot نشود. |

### UI-SCR-012 — Customer Order Collection / Detail / Form
| Screen contract field | Normative specification |
|---|---|
| **Purpose** | نمای مفهومی برای دسترسی یا اجرای قابلیت تعریف‌شده در همین Screen Contract؛ محصول یا API جدید ایجاد نمی‌کند. |
| **Related Actors** | Sales |
| **Related Business Objects** | Customer Order, Order Lines, Relationship |
| **Related FSPEC** | FSPEC-SALES-001..004,FSPEC-SALES-010 |
| **Navigation Entry Points** | Sales Workspace → Customer Orders؛ Process Entry؛ related links |
| **Information Displayed** | Business Number، Open/Accepted/Rejected، independent lines and captured bundle groups (ADR-012)، decision actor/time، actual SO linkage |
| **Data Authority / Freshness** | Owner authoritative query برای State/Facts؛ derived query با provenance و در صورت projection با freshness metadata؛ Result پس از command authoritative است. |
| **User Inputs** | ADR-011 and Product Owner notes extension (2026-12-24): four-step creation: select one Customer, add/remove one or more Good lines with positive quantities, optionally enter multiline notes, then review the Customer, all line quantities and units, and notes before explicit confirmation. The graphical RTL stepper remains centered below the active step and actions. Notes appear in order detail and are cleared only after confirmed creation or verified recovery. Search by name or existing reference code; display Product-owned UoM read-only beside quantity. Preserve input when navigating backward; require selection and valid lines before advancing. Open maintenance preserves historical units. Previously supported Open empty records remain valid. |
| **Available Actions** | Create Open؛ Explicit Save on Open؛ Accept/Reject explicit; Derive via action link to Sales Order |
| **Preconditions** | Accept only Open nonempty valid with active Relationship and configured Approval؛ Reject may work even for empty/inactive |
| **Validation & Business Blockers** | All current applicable blockers for Accept؛ version conflict؛ form issues |
| **Success Behavior** | Typed Accepted/Rejected fact without automatic SO/Commitment |
| **Error / Empty / Loading States** | Initial/Loading/Ready/Empty/No Results در موارد مربوط؛ InvalidInput، Business Rejection، Unauthorized، NotFound، StaleConflict، TechnicalFailure و Unknown Outcome به تفکیک. فقط برای query/action مربوط. |
| **Concurrency / Retry Behavior** | در mutation مشمول version از expectedTargetVersion؛ در Material Command از idempotencyKey مطابق API؛ Pending فقط Target متعارض را محدود کند؛ Unknown Outcome بدون success ادعایی و با recovery مجاز. |
| **Related API Operations** | SAL-01..05,SAL-11,VIS-03 |
| **Related Screens / Navigation** | Shared Shell؛ Related/History و Contextual Guided Continuation فقط با لینک و مسیر حقیقی مجاز. |
| **Historical & Traceability Requirements** | Accepted immutable decision؛ source line identities preserved |
| **Responsive / Accessibility** | Task-adaptive layout؛ فارسی RTL؛ keyboard focus و visible labels، critical messages non-color-only؛ precise device testing deferred. |
| **Acceptance Criteria** | Open empty save and Reject allowed؛ Accept Open empty blocked؛ Accept no automatic Sales Order. |

ADR-012 (Confirmed): the «پکیج‌های کالا» sidebar entry follows Product Master Data and opens the searchable bundle master. The existing wizard's step two shows «پکیج‌های انتخاب‌شده» as collapsible teal cards and «اقلام مستقل» as a separate editable table. Users add a bundle with a quantity, customize its components, and review the groups in step four. The Persian RTL layout uses Vazirmatn, the existing teal palette, and the bottom-centered stepper.

ADR-013 (Confirmed): «فرمول‌ساز» follows «پکیج‌های کالا» and opens the Formula Set list and compact RTL editor. Tabs are «متغیرها»، «فرمول‌ها»، «خروجی‌ها» and «آزمایش». The editor provides row ordering, available references, expression help and searchable Product and Product Bundle pickers. The test tab shows temporary inputs, formula errors and proposed quantities using the shared Vazirmatn and teal design system.

ADR-013 Phase 2 (Confirmed): step two includes a compact «اجرای فرمول» panel for active-set search, labeled temporary inputs with units and defaults, errors and quantity preview. «افزودن نتایج به سفارش» appends independent rows and editable ADR-012 bundle cards.

### UI-SCR-013 — Sales Order Collection / Detail / Draft Form
| Screen contract field | Normative specification |
|---|---|
| **Purpose** | نمای مفهومی برای دسترسی یا اجرای قابلیت تعریف‌شده در همین Screen Contract؛ محصول یا API جدید ایجاد نمی‌کند. |
| **Related Actors** | Sales؛ Operations read context |
| **Related Business Objects** | Sales Order, Draft/Committed, SO Lines, Commitment, Termination |
| **Related FSPEC** | FSPEC-SALES-005..009,FSPEC-SALES-011..015 |
| **Navigation Entry Points** | Sales Workspace → Sales Orders؛ Derived from Accepted CO؛ Direct SO entry |
| **Information Displayed** | Direct vs Derived source؛ Draft/Committed/Closed/Cancelled؛ line quantities, price/currency snapshots؛ Committed/Delivered/Terminated/Remaining |
| **Data Authority / Freshness** | Owner authoritative query برای State/Facts؛ derived query با provenance و در صورت projection با freshness metadata؛ Result پس از command authoritative است. |
| **User Inputs** | Direct Draft create/edit; derived Draft permitted edits only; quantities/UoM as supported; captured price/currency, calculated line amounts and total read-only; no independent pricing workspace |
| **Available Actions** | Derive (target CO context)؛ Explicit Commit؛ Terminate supported Good qty/reason؛ Cancel committed with reason؛ Close resolved; query progress/readiness |
| **Preconditions** | Commit all Draft lines valid, single currency, relationship active, CP-02; Cancel no Delivery/open execution; Close remaining/open fulfillments zero |
| **Validation & Business Blockers** | Per-line validation, unallocated/remaining constraints, approval blockers, stale target |
| **Success Behavior** | Typed committed or terminated/cancelled/closed outcome; no automatic Fulfillment |
| **Error / Empty / Loading States** | Initial/Loading/Ready/Empty/No Results در موارد مربوط؛ InvalidInput، Business Rejection، Unauthorized، NotFound، StaleConflict، TechnicalFailure و Unknown Outcome به تفکیک. فقط برای query/action مربوط. |
| **Concurrency / Retry Behavior** | در mutation مشمول version از expectedTargetVersion؛ در Material Command از idempotencyKey مطابق API؛ Pending فقط Target متعارض را محدود کند؛ Unknown Outcome بدون success ادعایی و با recovery مجاز. |
| **Related API Operations** | SAL-06..16,HIS-01,VIS-03 |
| **Related Screens / Navigation** | Shared Shell؛ Related/History و Contextual Guided Continuation فقط با لینک و مسیر حقیقی مجاز. |
| **Historical & Traceability Requirements** | Immutable committed snapshots; derived source links never reassigned |
| **Responsive / Accessibility** | Task-adaptive layout؛ فارسی RTL؛ keyboard focus و visible labels، critical messages non-color-only؛ precise device testing deferred. |
| **Acceptance Criteria** | Derived SO preserves all accepted CO lines; no second derive; Termination never counted Delivered; Close always explicit. |

### UI-SCR-014 — Fulfillment Collection / Detail / Planning Form
| Screen contract field | Normative specification |
|---|---|
| **Purpose** | نمای مفهومی برای دسترسی یا اجرای قابلیت تعریف‌شده در همین Screen Contract؛ محصول یا API جدید ایجاد نمی‌کند. |
| **Related Actors** | Operations؛ Warehouse/Delivery read related |
| **Related Business Objects** | Fulfillment, Fulfillment Lines, Warehouse, Destination |
| **Related FSPEC** | FSPEC-FUL-001..006 |
| **Navigation Entry Points** | Operations Workspace؛ Committed SO → Plan Fulfillment |
| **Information Displayed** | Planned/In Progress/Completed/Cancelled؛ selected Good SO lines, allocated/departed quantities, Warehouse/Destination, related facts |
| **Data Authority / Freshness** | Owner authoritative query برای State/Facts؛ derived query با provenance و در صورت projection با freshness metadata؛ Result پس از command authoritative است. |
| **User Inputs** | Plan: one Committed SO, >=1 Good lines, qty/UoM, Warehouse; destination optional at planning; edits before first departure only |
| **Available Actions** | Create Planned؛ Edit allocation؛ Cancel Planned؛ change Warehouse/Destination while allowed; examine progress |
| **Preconditions** | Committed SO; line available planning capacity; no reservation requirement at planning |
| **Validation & Business Blockers** | Allocation over line capacity; incompatible reservations before warehouse change require explicit release |
| **Success Behavior** | Planned Fulfillment ID + Business Number; never Delivery fact |
| **Error / Empty / Loading States** | Initial/Loading/Ready/Empty/No Results در موارد مربوط؛ InvalidInput، Business Rejection، Unauthorized، NotFound، StaleConflict، TechnicalFailure و Unknown Outcome به تفکیک. فقط برای query/action مربوط. |
| **Concurrency / Retry Behavior** | در mutation مشمول version از expectedTargetVersion؛ در Material Command از idempotencyKey مطابق API؛ Pending فقط Target متعارض را محدود کند؛ Unknown Outcome بدون success ادعایی و با recovery مجاز. |
| **Related API Operations** | FUL-01..07,SAL-12,HIS-01 |
| **Related Screens / Navigation** | Shared Shell؛ Related/History و Contextual Guided Continuation فقط با لینک و مسیر حقیقی مجاز. |
| **Historical & Traceability Requirements** | Warehouse/Destination execution context protected after first departure |
| **Responsive / Accessibility** | Task-adaptive layout؛ فارسی RTL؛ keyboard focus و visible labels، critical messages non-color-only؛ precise device testing deferred. |
| **Acceptance Criteria** | Multiple Fulfillments per SO line supported within capacity; complete departure ≠ Completed until Delivery. |

### UI-SCR-015 — Stock & Reservation Context
| Screen contract field | Normative specification |
|---|---|
| **Purpose** | نمای مفهومی برای دسترسی یا اجرای قابلیت تعریف‌شده در همین Screen Contract؛ محصول یا API جدید ایجاد نمی‌کند. |
| **Related Actors** | Warehouse؛ Operations read context |
| **Related Business Objects** | Stock, Good, Warehouse, Fulfillment Line, Reservation Facts |
| **Related FSPEC** | FSPEC-INV-001,FSPEC-INV-002 |
| **Navigation Entry Points** | Warehouse Workspace؛ Fulfillment Detail |
| **Information Displayed** | On-hand، active reserved، consumed/released، undeparted qty؛ current CP-01؛ do not invent Available Stock formula |
| **Data Authority / Freshness** | Owner authoritative query برای State/Facts؛ derived query با provenance و در صورت projection با freshness metadata؛ Result پس از command authoritative است. |
| **User Inputs** | Good, Warehouse, Fulfillment Line، reservation/release qty |
| **Available Actions** | Create Reservation؛ Release only active remainder؛ query coverage |
| **Preconditions** | Good and compatible Warehouse; reserve qty within supported bounds |
| **Validation & Business Blockers** | Insufficient stock/reservation over capacity؛ no automatic release |
| **Success Behavior** | Reservation/release immutable fact and correct active remainder |
| **Error / Empty / Loading States** | Initial/Loading/Ready/Empty/No Results در موارد مربوط؛ InvalidInput، Business Rejection، Unauthorized، NotFound، StaleConflict، TechnicalFailure و Unknown Outcome به تفکیک. فقط برای query/action مربوط. |
| **Concurrency / Retry Behavior** | در mutation مشمول version از expectedTargetVersion؛ در Material Command از idempotencyKey مطابق API؛ Pending فقط Target متعارض را محدود کند؛ Unknown Outcome بدون success ادعایی و با recovery مجاز. |
| **Related API Operations** | INV-01..03,CFG-01,FUL-07 |
| **Related Screens / Navigation** | Shared Shell؛ Related/History و Contextual Guided Continuation فقط با لینک و مسیر حقیقی مجاز. |
| **Historical & Traceability Requirements** | Consumed vs released portions kept separate; no stock movement by reserve/release |
| **Responsive / Accessibility** | Task-adaptive layout؛ فارسی RTL؛ keyboard focus و visible labels، critical messages non-color-only؛ precise device testing deferred. |
| **Acceptance Criteria** | Reservation never deducts On-hand; release consumed part rejected. |

### UI-SCR-016 — Physical Stock Departure Action & History
| Screen contract field | Normative specification |
|---|---|
| **Purpose** | نمای مفهومی برای دسترسی یا اجرای قابلیت تعریف‌شده در همین Screen Contract؛ محصول یا API جدید ایجاد نمی‌کند. |
| **Related Actors** | Warehouse |
| **Related Business Objects** | Fulfillment Line, Stock, Reservations, Departure Facts |
| **Related FSPEC** | FSPEC-INV-003..004,FSPEC-XDOM-001..002 |
| **Navigation Entry Points** | Warehouse Workspace؛ Fulfillment Detail → Record Departure |
| **Information Displayed** | Per-line remaining departable qty, destination, Warehouse, on-hand, CP-01 coverage and prior departures |
| **Data Authority / Freshness** | Owner authoritative query برای State/Facts؛ derived query با provenance و در صورت projection با freshness metadata؛ Result پس از command authoritative است. |
| **User Inputs** | Actual qty/UoM per supported line, warehouse, reservation mapping if relevant, occurrence time and action-specific fields |
| **Available Actions** | Named Stock Departure؛ view historical facts |
| **Preconditions** | Destination present; stock positive/adequate; CP-01 current; no per-line departure overflow |
| **Validation & Business Blockers** | All current destination/stock/reservation blockers; version and idempotency conflicts independent |
| **Success Behavior** | Atomic departure fact, on-hand deduction, mapped reservation consumption; first departure sets In Progress |
| **Error / Empty / Loading States** | Initial/Loading/Ready/Empty/No Results در موارد مربوط؛ InvalidInput، Business Rejection، Unauthorized، NotFound، StaleConflict، TechnicalFailure و Unknown Outcome به تفکیک. فقط برای query/action مربوط. |
| **Concurrency / Retry Behavior** | در mutation مشمول version از expectedTargetVersion؛ در Material Command از idempotencyKey مطابق API؛ Pending فقط Target متعارض را محدود کند؛ Unknown Outcome بدون success ادعایی و با recovery مجاز. |
| **Related API Operations** | INV-03..05,VIS-03 |
| **Related Screens / Navigation** | Shared Shell؛ Related/History و Contextual Guided Continuation فقط با لینک و مسیر حقیقی مجاز. |
| **Historical & Traceability Requirements** | Each departure immutable with actor/time, qty, reservation consumption |
| **Responsive / Accessibility** | Task-adaptive layout؛ فارسی RTL؛ keyboard focus و visible labels، critical messages non-color-only؛ precise device testing deferred. |
| **Acceptance Criteria** | Partial departures valid within cap; departure never creates Shipment/Delivery Document. |

### UI-SCR-017 — Optional Shipment Context
| Screen contract field | Normative specification |
|---|---|
| **Purpose** | نمای مفهومی برای دسترسی یا اجرای قابلیت تعریف‌شده در همین Screen Contract؛ محصول یا API جدید ایجاد نمی‌کند. |
| **Related Actors** | Delivery، Operations |
| **Related Business Objects** | Fulfillment, actual Shipment |
| **Related FSPEC** | FSPEC-SHIP-001..002 |
| **Navigation Entry Points** | Fulfillment Detail یا Delivery Workspace |
| **Information Displayed** | Actual Shipment reference/context if exists; otherwise absence without pseudo-stage |
| **Data Authority / Freshness** | Owner authoritative query برای State/Facts؛ derived query با provenance و در صورت projection با freshness metadata؛ Result پس از command authoritative است. |
| **User Inputs** | Optional actual movement context, carrier/tracking when supported |
| **Available Actions** | Record Shipment explicit, once after fully departed; inspect Shipment |
| **Preconditions** | All fulfillment lines fully departed, no prior Shipment |
| **Validation & Business Blockers** | Incomplete departure/duplicate Shipment |
| **Success Behavior** | One actual Shipment fact; no Fulfillment completion |
| **Error / Empty / Loading States** | Initial/Loading/Ready/Empty/No Results در موارد مربوط؛ InvalidInput، Business Rejection، Unauthorized، NotFound، StaleConflict، TechnicalFailure و Unknown Outcome به تفکیک. فقط برای query/action مربوط. |
| **Concurrency / Retry Behavior** | در mutation مشمول version از expectedTargetVersion؛ در Material Command از idempotencyKey مطابق API؛ Pending فقط Target متعارض را محدود کند؛ Unknown Outcome بدون success ادعایی و با recovery مجاز. |
| **Related API Operations** | FUL-08,FUL-09,VIS-03 |
| **Related Screens / Navigation** | Shared Shell؛ Related/History و Contextual Guided Continuation فقط با لینک و مسیر حقیقی مجاز. |
| **Historical & Traceability Requirements** | Historical Shipment context only when actual fact exists |
| **Responsive / Accessibility** | Task-adaptive layout؛ فارسی RTL؛ keyboard focus و visible labels، critical messages non-color-only؛ precise device testing deferred. |
| **Acceptance Criteria** | Without Shipment, Successful Delivery still allowed; Shipment does not imply Delivery. |

### UI-SCR-018 — Successful Delivery Action & Outcome

The Persian RTL workspace follows INV-04. It provides scoped business-number selection, protected destination and departure evidence, receiver and local occurrence inputs, a read-only review of projected effects, explicit confirmation and a recorded-outcome view. Pending commands support original-key lookup, exact retry and explicit closure. The recorded outcome opens UI-SCR-019 through the typed document reference. [FUL-10 workspace decision](../decisions/FUL-10-Successful-Delivery-Workspace.md)
| Screen contract field | Normative specification |
|---|---|
| **Purpose** | نمای مفهومی برای دسترسی یا اجرای قابلیت تعریف‌شده در همین Screen Contract؛ محصول یا API جدید ایجاد نمی‌کند. |
| **Related Actors** | Delivery |
| **Related Business Objects** | Fulfillment, Successful Delivery, Delivery Document |
| **Related FSPEC** | FSPEC-DEL-001..002,FSPEC-DOC-002 |
| **Navigation Entry Points** | Delivery Workspace؛ In Progress Fulfillment Detail |
| **Information Displayed** | Full departure verification، receiver/destination، optional actual Shipment، document requirements، resulting facts |
| **Data Authority / Freshness** | Owner authoritative query برای State/Facts؛ derived query با provenance و در صورت projection با freshness metadata؛ Result پس از command authoritative است. |
| **User Inputs** | Receiver nonempty, occurrence context, required document data, expected target version/idempotency |
| **Available Actions** | Record Successful Delivery explicit; view outcome |
| **Preconditions** | Full departure of all Fulfillment lines; no prior Successful Delivery; document input valid; Shipment NOT required |
| **Validation & Business Blockers** | Multiple material blockers; unknown result separated from rejection |
| **Success Behavior** | Atomic Successful Delivery + exactly one Document + Completed Fulfillment؛ authoritative links to both |
| **Error / Empty / Loading States** | Initial/Loading/Ready/Empty/No Results در موارد مربوط؛ InvalidInput، Business Rejection، Unauthorized، NotFound، StaleConflict، TechnicalFailure و Unknown Outcome به تفکیک. فقط برای query/action مربوط. |
| **Concurrency / Retry Behavior** | در mutation مشمول version از expectedTargetVersion؛ در Material Command از idempotencyKey مطابق API؛ Pending فقط Target متعارض را محدود کند؛ Unknown Outcome بدون success ادعایی و با recovery مجاز. |
| **Related API Operations** | FUL-10,FUL-11,VIS-03,DOC-01 |
| **Related Screens / Navigation** | Shared Shell؛ Related/History و Contextual Guided Continuation فقط با لینک و مسیر حقیقی مجاز. |
| **Historical & Traceability Requirements** | Receiver/quantity/destination snapshot, author/time and one-to-one document relation |
| **Responsive / Accessibility** | Task-adaptive layout؛ فارسی RTL؛ keyboard focus و visible labels، critical messages non-color-only؛ precise device testing deferred. |
| **Acceptance Criteria** | Second Delivery forbidden; identical request same-key replay returns original outcome; no partial Delivery within one Fulfillment. |

### UI-SCR-019 — Delivery Document Read-only Detail

The Product Owner approved the Persian RTL «مشاهده سند تحویل» workspace with scoped document-number selection, shared read-only summary, historical destination, delivered-item table, actual related-fact trace and authorized navigation from Delivery, Successful Delivery and Information Read. Use the shared Persian time display with original timestamp access. The Product Owner also explicitly approved the concrete DOC-01 search/number-lookup binding. [UI-019 workspace decision](../decisions/UI-019-Delivery-Document-Workspace.md)

| Screen contract field | Normative specification |
|---|---|
| **Purpose** | نمای مفهومی برای دسترسی یا اجرای قابلیت تعریف‌شده در همین Screen Contract؛ محصول یا API جدید ایجاد نمی‌کند. |
| **Related Actors** | Delivery، Sales، Manager/Supervisor طبق authorization |
| **Related Business Objects** | Delivery Document, linked Successful Delivery |
| **Related FSPEC** | FSPEC-DOC-001..003 |
| **Navigation Entry Points** | Delivery Result/Detail؛ Fulfillment Related Objects؛ Typed Document Lookup |
| **Information Displayed** | Document Business Number، immutable delivery data, receiver/quantity/destination, typed actual Delivery reference |
| **Data Authority / Freshness** | Owner authoritative query برای State/Facts؛ derived query با provenance و در صورت projection با freshness metadata؛ Result پس از command authoritative است. |
| **User Inputs** | Document typed ref یا Business Number+Object Type |
| **Available Actions** | Read only; navigate to Delivery/History |
| **Preconditions** | Actual successful Delivery exists; authorized query |
| **Validation & Business Blockers** | NotFound/Unauthorized جدا؛ no create/void/edit |
| **Success Behavior** | Read-only document view shows one real Delivery source |
| **Error / Empty / Loading States** | Initial/Loading/Ready/Empty/No Results در موارد مربوط؛ InvalidInput، Business Rejection، Unauthorized، NotFound، StaleConflict، TechnicalFailure و Unknown Outcome به تفکیک. فقط برای query/action مربوط. |
| **Concurrency / Retry Behavior** | در mutation مشمول version از expectedTargetVersion؛ در Material Command از idempotencyKey مطابق API؛ Pending فقط Target متعارض را محدود کند؛ Unknown Outcome بدون success ادعایی و با recovery مجاز. |
| **Related API Operations** | DOC-01,HIS-02 |
| **Related Screens / Navigation** | Shared Shell؛ Related/History و Contextual Guided Continuation فقط با لینک و مسیر حقیقی مجاز. |
| **Historical & Traceability Requirements** | Snapshot historically fixed; no independent Document lifecycle |
| **Responsive / Accessibility** | Task-adaptive layout؛ فارسی RTL؛ keyboard focus و visible labels، critical messages non-color-only؛ precise device testing deferred. |
| **Acceptance Criteria** | Document cannot be created/edited/voided independent of Successful Delivery. |

### UI-SCR-020 — Approval Entry / Applicability / Immutable History
| Screen contract field | Normative specification |
|---|---|
| **Purpose** | نمای مفهومی برای دسترسی یا اجرای قابلیت تعریف‌شده در همین Screen Contract؛ محصول یا API جدید ایجاد نمی‌کند. |
| **Related Actors** | Authorized Approval Actor و Relevant Business Actor |
| **Related Business Objects** | Approval Decision, Business Object, Business Action, Material Context |
| **Related FSPEC** | FSPEC-WF-001..003 |
| **Navigation Entry Points** | Business Action Context؛ Resource Detail؛ Dedicated Approval View |
| **Information Displayed** | Current applicability and reasons (none/rejected/revoked/stale), separately immutable decisions/actor/time/context |
| **Data Authority / Freshness** | Owner authoritative query برای State/Facts؛ derived query با provenance و در صورت projection با freshness metadata؛ Result پس از command authoritative است. |
| **User Inputs** | Target typed ref, supported action, material context, decision; revocation context where allowed |
| **Available Actions** | Explicit Record Approval Decision؛ Revoke Applicable Approval؛ Query Current Applicability/History |
| **Preconditions** | CP-02 prerequisite applicable; authorization separate |
| **Validation & Business Blockers** | Rejected/revoked/stale approvals and outstanding prereqs; must not equate approval to action authorization |
| **Success Behavior** | Approval fact only; dependent Business Action NOT executed |
| **Error / Empty / Loading States** | Initial/Loading/Ready/Empty/No Results در موارد مربوط؛ InvalidInput، Business Rejection، Unauthorized، NotFound، StaleConflict، TechnicalFailure و Unknown Outcome به تفکیک. فقط برای query/action مربوط. |
| **Concurrency / Retry Behavior** | در mutation مشمول version از expectedTargetVersion؛ در Material Command از idempotencyKey مطابق API؛ Pending فقط Target متعارض را محدود کند؛ Unknown Outcome بدون success ادعایی و با recovery مجاز. |
| **Related API Operations** | WF-01..04,VIS-03,CFG-03 |
| **Related Screens / Navigation** | Shared Shell؛ Related/History و Contextual Guided Continuation فقط با لینک و مسیر حقیقی مجاز. |
| **Historical & Traceability Requirements** | Decision and revocation immutable; no rollback of prior commitment/delivery |
| **Responsive / Accessibility** | Task-adaptive layout؛ فارسی RTL؛ keyboard focus و visible labels، critical messages non-color-only؛ precise device testing deferred. |
| **Acceptance Criteria** | Changing material context invalidates previous approval applicability but retains history. |

### UI-SCR-021 — CP-01 Settings & Operational Policy Context
| Screen contract field | Normative specification |
|---|---|
| **Purpose** | نمای مفهومی برای دسترسی یا اجرای قابلیت تعریف‌شده در همین Screen Contract؛ محصول یا API جدید ایجاد نمی‌کند. |
| **Related Actors** | Authorized configuration actor؛ Warehouse/Operations read scope |
| **Related Business Objects** | Company-scoped CP-01 policy |
| **Related FSPEC** | FSPEC-CFG-001,FSPEC-CFG-003 |
| **Navigation Entry Points** | Settings / Policies؛ related Warehouse/Departure context (read) |
| **Information Displayed** | Current value Optional/Required before physical Departure؛ before/after history actor/time |
| **Data Authority / Freshness** | Owner authoritative query برای State/Facts؛ derived query با provenance و در صورت projection با freshness metadata؛ Result پس از command authoritative است. |
| **User Inputs** | Select only supported typed value |
| **Available Actions** | Explicit change policy under authorization; query history; navigation to Settings |
| **Preconditions** | Current Company context; valid value |
| **Validation & Business Blockers** | Unsupported enum, concurrency or authorization failure |
| **Success Behavior** | Policy result authoritative; applies future departures incl existing Planned Fulfillments |
| **Error / Empty / Loading States** | Initial/Loading/Ready/Empty/No Results در موارد مربوط؛ InvalidInput، Business Rejection، Unauthorized، NotFound، StaleConflict، TechnicalFailure و Unknown Outcome به تفکیک. فقط برای query/action مربوط. |
| **Concurrency / Retry Behavior** | در mutation مشمول version از expectedTargetVersion؛ در Material Command از idempotencyKey مطابق API؛ Pending فقط Target متعارض را محدود کند؛ Unknown Outcome بدون success ادعایی و با recovery مجاز. |
| **Related API Operations** | CFG-01,CFG-02,INV-03 |
| **Related Screens / Navigation** | Shared Shell؛ Related/History و Contextual Guided Continuation فقط با لینک و مسیر حقیقی مجاز. |
| **Historical & Traceability Requirements** | No rewrite past facts; optional mode does not auto-release active reservations |
| **Responsive / Accessibility** | Task-adaptive layout؛ فارسی RTL؛ keyboard focus و visible labels، critical messages non-color-only؛ precise device testing deferred. |
| **Acceptance Criteria** | Optional→Required affects next physical departure, not historic outcomes. |

### UI-SCR-022 — CP-02 Configuration Overview & Typed Action Detail
| Screen contract field | Normative specification |
|---|---|
| **Purpose** | نمای مفهومی برای دسترسی یا اجرای قابلیت تعریف‌شده در همین Screen Contract؛ محصول یا API جدید ایجاد نمی‌کند. |
| **Related Actors** | Authorized configuration actor |
| **Related Business Objects** | Company CP-02 supported Action prerequisites |
| **Related FSPEC** | FSPEC-CFG-002..003,FSPEC-WF-001 |
| **Navigation Entry Points** | Settings / Policies → CP-02 |
| **Information Displayed** | Overview supported actions + current requirement (none by default) + change history |
| **Data Authority / Freshness** | Owner authoritative query برای State/Facts؛ derived query با provenance و در صورت projection با freshness metadata؛ Result پس از command authoritative است. |
| **User Inputs** | Select only published supported action and typed prerequisites |
| **Available Actions** | Read configuration; explicit change; trace history |
| **Preconditions** | Permission and published supported values |
| **Validation & Business Blockers** | Unsupported action/prerequisite; stale target; no general flow designer |
| **Success Behavior** | Recorded policy change with prior/new/actor/time; future action-time checks |
| **Error / Empty / Loading States** | Initial/Loading/Ready/Empty/No Results در موارد مربوط؛ InvalidInput، Business Rejection، Unauthorized، NotFound، StaleConflict، TechnicalFailure و Unknown Outcome به تفکیک. فقط برای query/action مربوط. |
| **Concurrency / Retry Behavior** | در mutation مشمول version از expectedTargetVersion؛ در Material Command از idempotencyKey مطابق API؛ Pending فقط Target متعارض را محدود کند؛ Unknown Outcome بدون success ادعایی و با recovery مجاز. |
| **Related API Operations** | CFG-03,CFG-04,WF-03 |
| **Related Screens / Navigation** | Shared Shell؛ Related/History و Contextual Guided Continuation فقط با لینک و مسیر حقیقی مجاز. |
| **Historical & Traceability Requirements** | Old approvals and facts persist; non-retroactive configuration |
| **Responsive / Accessibility** | Task-adaptive layout؛ فارسی RTL؛ keyboard focus و visible labels، critical messages non-color-only؛ precise device testing deferred. |
| **Acceptance Criteria** | Enabling Approval does not invalidate past commitment; no workflow scripting UI. |

### UI-SCR-023 — Shared Named Business Action Context
| Screen contract field | Normative specification |
|---|---|
| **Purpose** | نمای مفهومی برای دسترسی یا اجرای قابلیت تعریف‌شده در همین Screen Contract؛ محصول یا API جدید ایجاد نمی‌کند. |
| **Related Actors** | Authorized actor invoking action |
| **Related Business Objects** | Typed target resource + named action |
| **Related FSPEC** | FSPEC-VIS-003,FSPEC-XDOM-001,FSPEC-XDOM-002 |
| **Navigation Entry Points** | Resource Detail یا Actor Workspace contextual entry |
| **Information Displayed** | Action name/target; progressive readiness; action-specific inputs; risk-based confirmation; pending/result/blockers |
| **Data Authority / Freshness** | Owner authoritative query برای State/Facts؛ derived query با provenance و در صورت projection با freshness metadata؛ Result پس از command authoritative است. |
| **User Inputs** | Only fields of published action; expectedTargetVersion/idempotency where applicable |
| **Available Actions** | Perform named action once, no direct status patch |
| **Preconditions** | Auth then current Workflow/Business prerequisites; readiness advisory |
| **Validation & Business Blockers** | Structured all evaluable material blockers; InvalidInput/Unauthorized/Stale/Unknown distinct |
| **Success Behavior** | Authoritative typed outcome and committed references; guided next-step navigation optional |
| **Error / Empty / Loading States** | Initial/Loading/Ready/Empty/No Results در موارد مربوط؛ InvalidInput، Business Rejection، Unauthorized، NotFound، StaleConflict، TechnicalFailure و Unknown Outcome به تفکیک. فقط برای query/action مربوط. |
| **Concurrency / Retry Behavior** | در mutation مشمول version از expectedTargetVersion؛ در Material Command از idempotencyKey مطابق API؛ Pending فقط Target متعارض را محدود کند؛ Unknown Outcome بدون success ادعایی و با recovery مجاز. |
| **Related API Operations** | VIS-03,SAL-04,SAL-05,SAL-08,SAL-10,SAL-13..15,FUL-04,FUL-08,FUL-10,INV-01,INV-02,INV-04,WF-01,WF-02,CFG-02,CFG-04 |
| **Related Screens / Navigation** | Shared Shell؛ Related/History و Contextual Guided Continuation فقط با لینک و مسیر حقیقی مجاز. |
| **Historical & Traceability Requirements** | No partial facts on failure; successful material facts attributable |
| **Responsive / Accessibility** | Task-adaptive layout؛ فارسی RTL؛ keyboard focus و visible labels، critical messages non-color-only؛ precise device testing deferred. |
| **Acceptance Criteria** | No implicit business action via Save; same-key replay original result; UI pending ≠ success. |

### UI-SCR-024 — Historical Context & Related Facts
| Screen contract field | Normative specification |
|---|---|
| **Purpose** | نمای مفهومی برای دسترسی یا اجرای قابلیت تعریف‌شده در همین Screen Contract؛ محصول یا API جدید ایجاد نمی‌کند. |
| **Related Actors** | Relevant authorized operational or management actors |
| **Related Business Objects** | Immutable business facts, snapshots and typed cross-domain refs |
| **Related FSPEC** | FSPEC-SHARED-004..005,FSPEC-HIST-001..003 |
| **Navigation Entry Points** | Resource Detail related/history; Process Trace; Document |
| **Information Displayed** | Source and business-number type, committed snapshots vs current master, occurrence/recording time, actor and trace |
| **Data Authority / Freshness** | Owner authoritative query برای State/Facts؛ derived query با provenance و در صورت projection با freshness metadata؛ Result پس از command authoritative است. |
| **User Inputs** | Source ResourceRef/FactRef and selection of real related fact |
| **Available Actions** | Read-only inspect/history navigation |
| **Preconditions** | Authorized source access; trace does not guarantee all linked object fields accessible |
| **Validation & Business Blockers** | Unavailable link or permission-safe redaction without fake source facts |
| **Success Behavior** | Historical context accurately reconstructed from stored actual facts |
| **Error / Empty / Loading States** | Initial/Loading/Ready/Empty/No Results در موارد مربوط؛ InvalidInput، Business Rejection، Unauthorized، NotFound، StaleConflict، TechnicalFailure و Unknown Outcome به تفکیک. فقط برای query/action مربوط. |
| **Concurrency / Retry Behavior** | در mutation مشمول version از expectedTargetVersion؛ در Material Command از idempotencyKey مطابق API؛ Pending فقط Target متعارض را محدود کند؛ Unknown Outcome بدون success ادعایی و با recovery مجاز. |
| **Related API Operations** | HIS-01,HIS-02 |
| **Related Screens / Navigation** | Shared Shell؛ Related/History و Contextual Guided Continuation فقط با لینک و مسیر حقیقی مجاز. |
| **Historical & Traceability Requirements** | Historical snapshot independent of current masters and policies |
| **Responsive / Accessibility** | Task-adaptive layout؛ فارسی RTL؛ keyboard focus و visible labels، critical messages non-color-only؛ precise device testing deferred. |
| **Acceptance Criteria** | Product/Party change does not change previous committed snapshot. |

### UI-SCR-025 — Operational Attention Condition Views
| Screen contract field | Normative specification |
|---|---|
| **Purpose** | نمای مفهومی برای دسترسی یا اجرای قابلیت تعریف‌شده در همین Screen Contract؛ محصول یا API جدید ایجاد نمی‌کند. |
| **Related Actors** | Sales, Operations, Warehouse, Delivery |
| **Related Business Objects** | Source-linked derived business situations |
| **Related FSPEC** | FSPEC-VIS-001..003 |
| **Navigation Entry Points** | Actor Workspace Attention Group |
| **Information Displayed** | Condition-oriented overview؛ resource-oriented constituents؛ source provenance, authority/freshness |
| **Data Authority / Freshness** | Owner authoritative query برای State/Facts؛ derived query با provenance و در صورت projection با freshness metadata؛ Result پس از command authoritative است. |
| **User Inputs** | Published role/domain filters and cursor navigation |
| **Available Actions** | Navigate to Resource Detail/Action Context; never manually close a derived condition |
| **Preconditions** | Authorized visible source facts |
| **Validation & Business Blockers** | Stale projection vs authoritative blockers distinguished |
| **Success Behavior** | Attention constituent opens real source record |
| **Error / Empty / Loading States** | Initial/Loading/Ready/Empty/No Results در موارد مربوط؛ InvalidInput، Business Rejection، Unauthorized، NotFound، StaleConflict، TechnicalFailure و Unknown Outcome به تفکیک. فقط برای query/action مربوط. |
| **Concurrency / Retry Behavior** | در mutation مشمول version از expectedTargetVersion؛ در Material Command از idempotencyKey مطابق API؛ Pending فقط Target متعارض را محدود کند؛ Unknown Outcome بدون success ادعایی و با recovery مجاز. |
| **Related API Operations** | VIS-01,VIS-02,VIS-03 |
| **Related Screens / Navigation** | Shared Shell؛ Related/History و Contextual Guided Continuation فقط با لینک و مسیر حقیقی مجاز. |
| **Historical & Traceability Requirements** | Derived condition recomputed from current facts; source history immutable |
| **Responsive / Accessibility** | Task-adaptive layout؛ فارسی RTL؛ keyboard focus و visible labels، critical messages non-color-only؛ precise device testing deferred. |
| **Acceptance Criteria** | Accepted-but-Uncommitted and Departed-but-Undelivered trace to their actual source facts. |

### UI-SCR-026 — Management Constituent Drill-through
| Screen contract field | Normative specification |
|---|---|
| **Purpose** | نمای مفهومی برای دسترسی یا اجرای قابلیت تعریف‌شده در همین Screen Contract؛ محصول یا API جدید ایجاد نمی‌کند. |
| **Related Actors** | Manager/Supervisor |
| **Related Business Objects** | Company-level aggregates and constituent business references |
| **Related FSPEC** | FSPEC-VIS-004..005,FSPEC-HIST-003 |
| **Navigation Entry Points** | Management Workspace → Aggregate/Bottleneck selected |
| **Information Displayed** | Inline preview + supported constituent collection + resource/detail/provenance link; projection freshness |
| **Data Authority / Freshness** | Owner authoritative query برای State/Facts؛ derived query با provenance و در صورت projection با freshness metadata؛ Result پس از command authoritative است. |
| **User Inputs** | Selected aggregate/stage and published filters |
| **Available Actions** | Drill to actual Source Records and Process Trace |
| **Preconditions** | Allowlisted query and authorized Company Scope |
| **Validation & Business Blockers** | Unsupported drill-down filter cannot be replaced with invented general query |
| **Success Behavior** | Source object opened, with management projection vs authoritative distinction intact |
| **Error / Empty / Loading States** | Initial/Loading/Ready/Empty/No Results در موارد مربوط؛ InvalidInput، Business Rejection، Unauthorized، NotFound، StaleConflict، TechnicalFailure و Unknown Outcome به تفکیک. فقط برای query/action مربوط. |
| **Concurrency / Retry Behavior** | در mutation مشمول version از expectedTargetVersion؛ در Material Command از idempotencyKey مطابق API؛ Pending فقط Target متعارض را محدود کند؛ Unknown Outcome بدون success ادعایی و با recovery مجاز. |
| **Related API Operations** | VIS-04,VIS-05,HIS-02 |
| **Related Screens / Navigation** | Shared Shell؛ Related/History و Contextual Guided Continuation فقط با لینک و مسیر حقیقی مجاز. |
| **Historical & Traceability Requirements** | Actual historical fact drill-down supported where present |
| **Responsive / Accessibility** | Task-adaptive layout؛ فارسی RTL؛ keyboard focus و visible labels، critical messages non-color-only؛ precise device testing deferred. |
| **Acceptance Criteria** | Every displayed aggregate/bottleneck can identify supported constituent sources. |

### UI-SCR-027 — Shared Typed Reference Selector
| Screen contract field | Normative specification |
|---|---|
| **Purpose** | نمای مفهومی برای دسترسی یا اجرای قابلیت تعریف‌شده در همین Screen Contract؛ محصول یا API جدید ایجاد نمی‌کند. |
| **Related Actors** | Authorized create/edit actors |
| **Related Business Objects** | Party, Relationship, Product, Warehouse and supported source lines |
| **Related FSPEC** | FSPEC-SHARED-002..004,FSPEC-PARTY-001,FSPEC-FUL-001 |
| **Navigation Entry Points** | Structured Create/Edit Forms |
| **Information Displayed** | Owner ResourceRef type, contextual record summary, Company-scoped lookup |
| **Data Authority / Freshness** | Owner authoritative query برای State/Facts؛ derived query با provenance و در صورت projection با freshness metadata؛ Result پس از command authoritative است. |
| **User Inputs** | Type-scoped search or Navigate-and-Select with return to form |
| **Available Actions** | Select existing authorized referenced record (not create new resource) |
| **Preconditions** | Owner lookup/filter API actually supports selected type/query |
| **Validation & Business Blockers** | Unavailable/unauthorized resource; invalid source/provenance; no arbitrary lookup |
| **Success Behavior** | Form receives typed reference, original draft state retained |
| **Error / Empty / Loading States** | Initial/Loading/Ready/Empty/No Results در موارد مربوط؛ InvalidInput، Business Rejection، Unauthorized، NotFound، StaleConflict، TechnicalFailure و Unknown Outcome به تفکیک. فقط برای query/action مربوط. |
| **Concurrency / Retry Behavior** | در mutation مشمول version از expectedTargetVersion؛ در Material Command از idempotencyKey مطابق API؛ Pending فقط Target متعارض را محدود کند؛ Unknown Outcome بدون success ادعایی و با recovery مجاز. |
| **Related API Operations** | FND-01,FND-03,FND-05,PTY-02,SAL-09,SAL-12 |
| **Related Screens / Navigation** | Shared Shell؛ Related/History و Contextual Guided Continuation فقط با لینک و مسیر حقیقی مجاز. |
| **Historical & Traceability Requirements** | Locked derived/committed source references cannot be reassigned |
| **Responsive / Accessibility** | Task-adaptive layout؛ فارسی RTL؛ keyboard focus و visible labels، critical messages non-color-only؛ precise device testing deferred. |
| **Acceptance Criteria** | Reference selection returns existing typed reference and does not mutate referenced resource. |

## 10. Resource Collection / Detail / Form Patterns
**Collection:** dedicated listing per applicable Resource; deterministic order and opaque cursor (`API-D018`)؛ search/filter/sort تنها براساس allowlist هر Collection (`API-D019`). Empty، No Results، Unauthorized و Failure مستقل‌اند؛ cursor snapshot consistency را تضمین نمی‌کند. Click به typed Resource Detail می‌رود.

**Detail:** Business Number به همراه Object Type، resource lifecycle state، derived progress، Related Objects، Historical Context و Material Actions تنها با authorization. Workflow/Approval separate؛ source provenance and current master vs snapshots جدا. Business Number identity اصلی API نیست.

**Create/Edit:** Structured Single-view با sections؛ Explicit Save؛ Dirty State و leave guard. Field requirements به FSPEC/schema منتشرشده مقیدند. Open Customer Order می‌تواند بدون Line ایجاد/ذخیره شود؛ Sales Order Direct Draft می‌تواند incomplete باشد؛ Fulfillment Planning requires valid committed source, Warehouse و حداقل یک Good line/positive qty. Draft save هیچ‌گاه Material Action خودکار نیست.

**Line Editor:** Source Line Ref، Good/Product، qty و UoM معتبر و constraints per line؛ full-order aggregate نمی‌تواند line over-allocation را جبران کند. Invalid line issues روی line مربوط و در aggregate error summary نمایش یابند؛ UoM conversion فرض نشود.

**Reference Selector:** Contextual fast select + navigate-and-select to real authorized typed resource. Return-to-form preserves permitted draft. Owner-specific queries؛ no implicit creation or reassociation of immutable source.

## 11. Business Action Interaction Specifications
**Normative interaction pipeline (UI-level, not server execution order):** open named Action Context → identify typed target and action → fetch available `VIS-03`/specific readiness where supported → display current material blockers → collect action-specific inputs → risk-based confirmation if configured by future action UX matrix → submit named command with expected version/idempotency as required → show Context-scoped Pending → render authoritative typed Result or correctly categorized Failure → offer optional Guided Continuation. Readiness never locks/reserves/executes.

| Action family | Logical operation(s) | Primary context | Minimal semantic checks and result guard |
|---|---|---|---|
| Customer Relationship activate/inactivate | PTY-03,PTY-04 | UI-SCR-009 | No new Relationship; old commitments unchanged. |
| Customer Order Accept / Reject | SAL-04,SAL-05 | UI-SCR-012 | Accept requires nonempty valid Open + active relationship, current reviewed IRR line prices and optional non-negative discount bounded by gross. Display line price/amount, gross, discount and net in review and accepted detail. Sales detail carries the captured discount and totals. Stale prices require fresh review. Reject can reject empty Open; never auto-Commit. |
| Derive Sales Order Draft | SAL-08 | UI-SCR-012/013 | Exactly one derived Draft per source, all accepted lines mapped; no automatic Commit. |
| Commit Sales Order | SAL-10 | UI-SCR-013 | All Draft material valid; snapshots immutable; no Fulfillment side effect. |
| Terminate / Cancel / Close | SAL-13,SAL-14,SAL-15 | UI-SCR-013 | Reasons where required; open allocation/delivery/remaining constraints; termination ≠ delivered; Close explicit. |
| Plan / Cancel Planned Fulfillment | FUL-01,FUL-04 | UI-SCR-014 | Planning may occur without Stock; cancellation only before Departure; releases unused active reserve. |
| Stock reserve / release | INV-01,INV-02 | UI-SCR-015 | Reservation not departure; release active remainder only. |
| Physical Stock Departure | INV-04 | UI-SCR-016 | Stock, Destination, CP-01, per-line cap current; atomic departure without Shipment/Delivery. |
| Optional Shipment | FUL-08 | UI-SCR-017 | Only after full departure; not mandatory before Delivery. |
| Successful Delivery | FUL-10 | UI-SCR-018 | Full departure + receiver + valid doc inputs; atomic Delivery + exactly one Document. |
| Approval / Revocation | WF-01,WF-02 | UI-SCR-020 | Approval is prerequisite only; immutable history; no business rollback. |
| Configuration change | CFG-02,CFG-04 | UI-SCR-021/022 | CP-01/CP-02 only; actor/old/new/time trace; non-retroactive. |

**Confirmation (`UI-D015`):** Risk-based؛ exact per-action matrix G-05 deferred. هیچ Action بدون explicit user submission به‌صورت خودکار بر اثر Navigation یا Save اجرا نمی‌شود. Confirmation یا Approval مجزای Backend ایجاد نمی‌کند.

**Result (`UI-D016`):** Contextual authoritative result summary شامل actual outcome/refs/attribution؛ eventual projection ممکن است عقب باشد. Result باید قابل ادامه به linked committed resources باشد و هیچ post-commit event notification را به‌عنوان Business Fact جایگزین نکند.

**Rejection (`UI-D017`):** Unified Error Summary + contextual field/line/condition; all currently evaluable material blockers; structural `InvalidInput` / `BusinessPrecondition` / `BusinessRuleViolation` / `Unauthorized` / `StaleConflict` / `IdempotencyConflict` / `TechnicalFailure` separated. Sensitive details must not leak.

## 12. Workflow & Approval UI
**Entry:** combined Business Context (Resource/Action) + Dedicated Approval Views; both invoke `WF-01..04` and backend authorization independently. No default approval prerequisite unless CP-02 config requires it. Approval Decision does not execute target Action.

**Current vs History:** summary of current applicability (`WF-03`) distinctly separate from immutable decisions/revocations (`WF-04`). `Rejected`, `Revoked`, `Stale context`, unmet prerequisites need semantically precise presentation. Changing Material Context can invalidate applicability without deleting history. Approval and Business Lifecycle statuses remain independent.

**No Workflow Engine:** no generic transition graph, assignment queue, task state, permission management or automatic transition. UI Action-level readiness uses `VIS-03` for broader blockers, not Approval alone.

## 13. Configuration UI
**Settings / Policies** area is dedicated and authorized; typed configuration only.

- **CP-01:** `CFG-01` current+history, `CFG-02` change. Values `Optional` (default), `Required before physical Departure`; read-only current value may surface in relevant Departure Context; changing value affects future departures even for existing Plans; no auto reserve/release, no past fact rewrite.
- **CP-02:** `CFG-03` overview and typed supported-action prerequisite detail؛ `CFG-04` named change. No approval required by default, only explicitly supported action values. New configuration applies future checks; committed history and approvals unchanged.
- **Historical trace:** old/new value, actor and time wherever specified; no generic policy scripting, no extra policies.

## 14. Document UI
`DOC-01` provides Delivery-linked **read-only** Document with Document Business Number and typed Delivery reference; reachable via `FUL-10` authoritative result, `FUL-11`, real Related Object links, and Type-scoped Business Number lookup. Exactly one Document accompanies successful Delivery atomically. No independent Create/Edit/Issue/Void/Download PDF workflow is implied. History distinct from Current Master.

## 15. Operational & Management Visibility
**Operational:** Condition-oriented attention overview → resource-oriented constituent view; Sales/Operations/Warehouse/Delivery workspaces show appropriate current source facts. Examples: Undecided, Accepted-but-Uncommitted, Committed-but-Unplanned, Planned with insufficient Stock, Partially Departed, Departed-but-Undelivered, unresolved remaining. No derived Condition manually persisted or assigned.

**Status presentation:** Layered approach: lifecycle primary; labeled derived progress alongside; Workflow/Approval deeper but separate. `Committed/Delivered/Terminated/Remaining` separately shown; Fully Fulfilled only actual delivered condition; termination cannot satisfy delivered quantity.

**Management:** Balanced overview (`VIS-04/05`) with separate quantitative aggregates and bottleneck sets; drilling to authorized constituent source facts. Aggregates Company-scoped; no invented OU aggregation or financial KPIs. Projection Authority and Freshness visible contextually, missing metadata not interpreted as current.

## 16. UX State & Error Handling
| State | Applicability | Required UI behavior |
|---|---|---|
| Initial/Loading | Resource queries, list, views | View-level initial loading; independent section loading when primary context ready. |
| Empty/No Results | Collection, Attention, Lookup | Empty true absence and filter No Results distinct from NotFound/Unauthorized/Failure. |
| Ready/Read-only | Detail, History, Document | Immutable snapshots and Document protected; lifecycle vs derived separate. |
| Editing/Dirty/Saving | Open/Draft and allowed policy forms | Explicit Save, visible dirty indicator, leave with Stay/Save/Discard. |
| InvalidInput | Forms and command payloads | Multiple field/line issues and summary; no command success claim. |
| BusinessPrecondition/Violation | Named actions | All evaluable structured blockers; no partial material facts. |
| Unauthorized/Unauthenticated/NotFound | All scopes | Independent categories, no cross-Company/privileged-data leak. |
| StaleConflict | Versioned update/command | Guided refresh/review/manual reapply; no auto merge/force override. |
| Pending | Material command | Context-scoped controls disabled for conflicting target; not full-app lock. |
| Unknown Outcome | Timeout/disconnect | Explicit unknown, no duplicate submit/new key; guided safe reconciliation. |
| Success | Material command | Only authoritative typed actual outcome; linked actual refs. |
| Stale Projection | Derived/management data | Authority/freshness metadata and refresh as published, not action authority. |
| TechnicalFailure | All relevant requests | No fake Business Status; distinguish known vs unknown command outcome. |

## 17. Concurrency, Retry & Idempotency UX

**BUG-003 approved refinement.** Pending restrictions use Company, Actor, operation, target, verified business relationships and shared-resource dependencies. Independent creation and authorized read-only navigation remain available. Unclassified conflicts remain restricted until safe independence can be established. Pending evidence is preserved across authentication interruption and reload. SAL-04 recovery displays the business reference where available, original time and recovery status. It offers original lookup, explicitly confirmed exact retry and transactionally fenced unused-key closure; only authoritative terminal evidence releases the affected restriction. See [decision and conflict matrix](../decisions/BUG-003-Command-Recovery-and-Scoped-Blocking.md). Inline recovery presents only the pending command matching the selected Company, Actor, operation and business target. Global pending selection explicitly restores the original target. Recovery confirmation identifies that target. The original request time, advisory readiness check time and local recovery check time have distinct labels.

1. Before version-protected operations, client retains relevant `expectedTargetVersion` from target context. Server checks version and *always* re-evaluates current dependencies; client readiness not binding.
2. When `StaleConflict`, show conflict type; fetch authoritative version when supported; hold unsaved draft input in UI temporarily; user reviews and manually reapplies allowed fields. No silent save, merge or snapshot rewrite.
3. Material commands require idempotency. A single user submission has a stable scoped key for retries of the **same canonical request**. Same key+different request must not be sent intentionally; if detected, display IdempotencyConflict.
4. Pending UI prevents conflicting duplicate submissions on target, not all navigation. Network timeout may mean committed outcome; cannot claim failure without evidence.
5. Recovery (`UI-D032`): explain Outcome Unknown; use published same-key replay/reconciliation where actually provided; original result is authoritative. Retention, in-progress response and recovery endpoint bindings (G-02) deferred. No unbounded retry promise.

   Customer Order creation preserves the reviewed request and key through reauthentication under the original Actor and Company. A confirmed rejection before execution permits explicit same-key retry. An interrupted or unconfirmed attempt supports receipt lookup, explicit replay with the saved request, or explicit confirmed closure where separately authorized. See [BUG-004](../decisions/BUG-004-Authentication-Expiry-and-Recovery.md).
6. No rolled-back material fact is inferred from failure to publish an Integration Event after commit; post-commit failure is separate from transaction success.

## 18. Localization & Accessibility
**Language/direction:** Initial Persian RTL. Components/navigation direction-aware for future LTR; no current English localization commitment. Use Persian-first labels plus contextual English canonical terms; preserve glossary distinctions.

**Local formats:** Jalali primary display and localized numeric presentation with contextual reference where supported; do not rewrite underlying time, numeric, Money, Currency, UoM, Business Number or identifier. Occurrence vs recording timestamps remain distinguishable. UI-017 specifies device-local date/time presentation and UTC command conversion for the current business frontend; the API retains its offset-aware timestamp contract.

**Accessibility:** keyboard reachability and visible focus; accessible labels, text alternatives for status not solely by color; summary+contextual error association; clear Pending/Unknown Outcome/Confirm/Success semantics. Specific conformance standard, test matrix and acceptance threshold deferred (G-06).

## 19. Responsive Behavior
Task-adaptive responsive behavior applies by view family: navigation shell preserves domain/process model; collections preserve key record identity and navigation; structured forms/line editors preserve required inputs and validation; detail preserves action context and typed related refs; management view preserves aggregate/bottleneck distinction and drill-down; approval/document/history remain available according to published device support. Exact breakpoints, device/browser matrix, scroll/column strategies and full parity not yet approved (G-06).

## 20. UI Components & Interaction Patterns (conceptual only)
| Pattern | Normative semantics | UI decisions |
|---|---|---|
| Shared navigation / Process Entry | Domain-first + process entry as navigation only | UI-D001,UI-D005,UI-D007 |
| Typed Search / Reference Selector | Explicit type; owner query; existing typed ResourceRef | UI-D004,UI-D012 |
| Dedicated Collection / Detail | Cursor/allowlist; separate list and detail | UI-D009 |
| Structured Form + Line Editor | Explicit Save; per-line validation; protected snapshots | UI-D010,UI-D011 |
| Related Objects / Read-only Trace | Only real source facts, no pseudo-stage | UI-D003 |
| Named Action Context + Readiness | Action-specific input; advisory blockers; independent submission | UI-D013,UI-D014 |
| Risk-based Confirmation | Independent from Approval; action-specific matrix deferred | UI-D015 |
| Contextual Result Summary | Typed committed facts/refs, not stale projection | UI-D016 |
| Error Summary + Contextual Detail | Multiple typed blockers and distinct failure categories | UI-D017 |
| Attention / Management Drill-down | Derived provenance and safe constituent navigation | UI-D018,UI-D020,UI-D021 |
| Approval/Policy Context | Current applicability vs history; typed CP-01/CP-02 | UI-D023..D026 |
| Loading/Dirty/Conflict/Pending/Unknown | Section-level and context-scoped safe interactions | UI-D028..D032 |
| Localization / Accessibility / Responsive | RTL initial; task-adaptive; non-color-only feedback | UI-D033..D037 |
Selection of specific UI component library, framework, typography, colors, layout tokens and physical routes is **not** made in v0.1.

## 21. UI → API Contract Mapping (58 logical operations)
پایین، جدول عملیات منطقی API و UI destination به‌صورت نگاشت مصوب درج شده است؛ **هیچ Endpoint/HTTP/JSON Binding جدیدی تعریف نمی‌شود**. جهت پیاده‌سازی دقیق، شناسه عملیات و API Specifications مرجع است.
| API logical operation | Approved contract name | UI entry surface / behavior | Relevant UI decisions |
|---|---|---|---|
| `FND-01` | Find/reference Party for relationship | Party Reference Lookup for Customer Relationship | UI-D002,UI-D009,UI-D010,UI-D012 |
| `FND-02` | Create minimum Product record | Create minimum Product master form | UI-D002,UI-D009,UI-D010,UI-D012 |
| `FND-03` | Read/list/maintain Product master data | Product master Detail/Collection/Edit, selector | UI-D002,UI-D009,UI-D010,UI-D012 |
| `FND-04` | Create minimum Warehouse record | Create minimum Warehouse master form | UI-D002,UI-D009,UI-D010,UI-D012 |
| `FND-05` | Read/list/maintain Warehouse data | Warehouse Detail/Collection/Edit, selector | UI-D002,UI-D009,UI-D010,UI-D012 |
| `PTY-01` | Create Customer Relationship | Create Customer Relationship | UI-D002,UI-D009,UI-D013,UI-D014,UI-D024 |
| `PTY-02` | Read/list Customer Relationships | Customer Relationship Collection/Detail | UI-D002,UI-D009,UI-D013,UI-D014,UI-D024 |
| `PTY-03` | Inactivate Customer Relationship | Inactivate Customer Relationship action | UI-D002,UI-D009,UI-D013,UI-D014,UI-D024 |
| `PTY-04` | Reactivate Customer Relationship | Reactivate Customer Relationship action | UI-D002,UI-D009,UI-D013,UI-D014,UI-D024 |
| `PTY-05` | Query commercial eligibility and history | Relationship eligibility, linked transaction/history context | UI-D002,UI-D009,UI-D013,UI-D014,UI-D024 |
| `SAL-01` | Create Customer Order (Open) | Create Open Customer Order form | UI-D003,UI-D007,UI-D009..017,UI-D029..032 |
| `SAL-02` | Read/list Customer Orders | Customer Order Collection/Detail and typed Business Number lookup | UI-D003,UI-D007,UI-D009..017,UI-D029..032 |
| `SAL-03` | Maintain Open Customer Order | Open Customer Order Edit/Explicit Save | UI-D003,UI-D007,UI-D009..017,UI-D029..032 |
| `SAL-04` | Accept Customer Order | Accept Customer Order action/readiness/result | UI-D003,UI-D007,UI-D009..017,UI-D029..032 |
| `SAL-05` | Reject Customer Order | Reject Customer Order action/readiness/result | UI-D003,UI-D007,UI-D009..017,UI-D029..032 |
| `SAL-06` | Create direct Sales Order Draft | Create Direct Sales Order Draft | UI-D003,UI-D007,UI-D009..017,UI-D029..032 |
| `SAL-07` | Maintain direct/derived Sales Order Draft | Edit Direct/Derived Sales Order Draft | UI-D003,UI-D007,UI-D009..017,UI-D029..032 |
| `SAL-08` | Derive Sales Order Draft from Accepted Customer Order | Derive SO Draft from Accepted CO; next-step result | UI-D003,UI-D007,UI-D009..017,UI-D029..032 |
| `SAL-09` | Read/list Sales Orders | Sales Order Collection/Detail and typed lookup | UI-D003,UI-D007,UI-D009..017,UI-D029..032 |
| `SAL-10` | Commit Sales Order | Explicit Commit; authoritative outcome | UI-D003,UI-D007,UI-D009..017,UI-D029..032 |
| `SAL-11` | Query CO→SO provenance and commitment progress | CO→SO actual provenance and progress | UI-D003,UI-D007,UI-D009..017,UI-D029..032 |
| `SAL-12` | Query Sales Commitment lines and progress | Committed/delivered/terminated/remaining and allocation | UI-D003,UI-D007,UI-D009..017,UI-D029..032 |
| `SAL-13` | Terminate executable remaining Good commitment | Explicit Termination Action for Good line | UI-D003,UI-D007,UI-D009..017,UI-D029..032 |
| `SAL-14` | Cancel committed Sales Order | Committed Sales Order Cancellation action | UI-D003,UI-D007,UI-D009..017,UI-D029..032 |
| `SAL-15` | Close resolved Sales Order | Explicit Close Sales Order action | UI-D003,UI-D007,UI-D009..017,UI-D029..032 |
| `SAL-16` | Query finalization readiness | Cancel/Close readiness and blockers | UI-D003,UI-D007,UI-D009..017,UI-D029..032 |
| `FUL-01` | Create planned Fulfillment | Fulfillment planning form from SO | UI-D003,UI-D007,UI-D009..017,UI-D027,UI-D029..032 |
| `FUL-02` | Read/list Fulfillments | Fulfillment Collection/Detail/typed lookup | UI-D003,UI-D007,UI-D009..017,UI-D027,UI-D029..032 |
| `FUL-03` | Maintain pre-departure Fulfillment allocation | Planned Fulfillment allocations edit | UI-D003,UI-D007,UI-D009..017,UI-D027,UI-D029..032 |
| `FUL-04` | Cancel planned Fulfillment | Cancel Planned Fulfillment action | UI-D003,UI-D007,UI-D009..017,UI-D027,UI-D029..032 |
| `FUL-05` | Assign/change Fulfillment Warehouse | Assign/change Fulfillment Warehouse | UI-D003,UI-D007,UI-D009..017,UI-D027,UI-D029..032 |
| `FUL-06` | Set/change Fulfillment destination snapshot | Maintain Fulfillment Destination Snapshot | UI-D003,UI-D007,UI-D009..017,UI-D027,UI-D029..032 |
| `FUL-07` | Query line allocations and fulfillment progress | Fulfillment allocation/progress per line | UI-D003,UI-D007,UI-D009..017,UI-D027,UI-D029..032 |
| `FUL-08` | Record optional actual Shipment | Record optional Shipment actual action | UI-D003,UI-D007,UI-D009..017,UI-D027,UI-D029..032 |
| `FUL-09` | Query Shipment status | Shipment existence / actual context (absence allowed) | UI-D003,UI-D007,UI-D009..017,UI-D027,UI-D029..032 |
| `FUL-10` | Record Successful Delivery | Record Successful Delivery; authoritative Delivery+Document result | UI-D003,UI-D007,UI-D009..017,UI-D027,UI-D029..032 |
| `FUL-11` | Query delivery outcome and fulfilled quantities | Delivery outcome, receiver, fulfilled quantities | UI-D003,UI-D007,UI-D009..017,UI-D027,UI-D029..032 |
| `INV-01` | Create Stock Reservation | Create Stock Reservation action | UI-D005,UI-D013..017,UI-D025,UI-D029..032 |
| `INV-02` | Release active reservation remainder | Release active Reservation remainder action | UI-D005,UI-D013..017,UI-D025,UI-D029..032 |
| `INV-03` | Query on-hand / reservation coverage | Stock on-hand / reservation coverage and policy | UI-D005,UI-D013..017,UI-D025,UI-D029..032 |
| `INV-04` | Record actual physical Stock Departure | Record physical Stock Departure action | UI-D005,UI-D013..017,UI-D025,UI-D029..032 |
| `INV-05` | Query physical departure progress/history | Departure immutable facts and progress | UI-D005,UI-D013..017,UI-D025,UI-D029..032 |
| `DOC-01` | Read Delivery Document linked to Delivery | Read-only Delivery Document and typed document lookup | UI-D003,UI-D004,UI-D009,UI-D027 |
| `WF-01` | Record Approval Decision | Record configured-context Approval Decision | UI-D013..017,UI-D023,UI-D024 |
| `WF-02` | Revoke applicable Approval Decision | Revoke applicable Approval Decision action | UI-D013..017,UI-D023,UI-D024 |
| `WF-03` | Read Approval applicability | Current Approval Applicability / prerequisites | UI-D013..017,UI-D023,UI-D024 |
| `WF-04` | Read Approval decision history | Immutable Approval History | UI-D013..017,UI-D023,UI-D024 |
| `CFG-01` | Read CP-01 policy and history | CP-01 current policy and change history | UI-D002,UI-D015,UI-D025,UI-D026 |
| `CFG-02` | Change CP-01 policy | Change CP-01 policy | UI-D002,UI-D015,UI-D025,UI-D026 |
| `CFG-03` | Read CP-02 selected action prerequisites/history | CP-02 configuration for supported Actions | UI-D002,UI-D015,UI-D025,UI-D026 |
| `CFG-04` | Change CP-02 prerequisites for selected action | Change supported Action prerequisites | UI-D002,UI-D015,UI-D025,UI-D026 |
| `HIS-01` | Query historical committed/fulfillment/delivery context | Actual historical committed / fulfillment / delivery context | UI-D003,UI-D021,UI-D034 |
| `HIS-02` | Trace related business facts and source lines | Real typed source→outcome provenance trace | UI-D003,UI-D021,UI-D034 |
| `VIS-01` | Query operational attention situations | Operational Attention Groups / constituent resources | UI-D005,UI-D006,UI-D008,UI-D014,UI-D018..022 |
| `VIS-02` | Query actor-relevant work context | Actor-relevant Work Context | UI-D005,UI-D006,UI-D008,UI-D014,UI-D018..022 |
| `VIS-03` | Query named action readiness | Named Action Readiness and Blocker detail | UI-D005,UI-D006,UI-D008,UI-D014,UI-D018..022 |
| `VIS-04` | Query management aggregates with drill-through | Management Company aggregates + drill-through | UI-D005,UI-D006,UI-D008,UI-D014,UI-D018..022 |
| `VIS-05` | Query management bottleneck stages | Management Bottlenecks and pending stages | UI-D005,UI-D006,UI-D008,UI-D014,UI-D018..022 |

### 21.1 Cross-cutting Contracts
| Contract group | UI behavior requirement | Related API decision(s) |
|---|---|---|
| Company / Authorization | Single Company Context, authorized commands/queries, no inferred permission introspection | API-D033; §5, §12 |
| Typed References and Business Number | Real Object Type + stable IDs; company/type-scoped number lookup from owner resource | API-D005..D008 |
| Query Authority/Freshness | Differentiate authoritative reads, derived views, eventual management projections | API-D004, API-D017..D020 |
| Named Material Actions | Action-specific inputs, readiness, authoritative typed results | API-D009..D012 |
| Concurrency and Replay | Target version, server revalidation, idempotent original-outcome replay | API-D013..D016 |
| Business / Technical Errors | Structured blockers, field validation, category separation, known/unknown recovery | API-D021..D024 |
| Approval / Policy / Document | Independent approval facts; CP-01 and CP-02 only; read-only linked Delivery Document | API-D025..D028 |
| History/Events Boundary | History is business facts, not general audit or synthetic event-based state | API-D029..D031, API-D035 |
| Published API Binding | No REST/HTTP paths or exact JSON fields available at current semantic level | API-D032, API-D036 |

### 21.2 Explicit Logical API Operation → UI-SCR View Family Mapping

قراردادها با شناسه عملیاتی Logical API نگاشت می‌شوند. قرارگرفتن یک operation در چند View به معنی Endpoint جدید، اجرای پنهانی Command یا Authorization یکسان نیست.

| Logical operation | UI-SCR consumer / action context |
|---|---|
| `CFG-01` | `UI-SCR-006`, `UI-SCR-015`, `UI-SCR-021` |
| `CFG-02` | `UI-SCR-021`, `UI-SCR-023` |
| `CFG-03` | `UI-SCR-020`, `UI-SCR-022` |
| `CFG-04` | `UI-SCR-022`, `UI-SCR-023` |
| `DOC-01` | `UI-SCR-002`, `UI-SCR-003`, `UI-SCR-018`, `UI-SCR-019` |
| `FND-01` | `UI-SCR-009`, `UI-SCR-027` |
| `FND-02` | `UI-SCR-010` |
| `FND-03` | `UI-SCR-010`, `UI-SCR-027` |
| `FND-04` | `UI-SCR-011` |
| `FND-05` | `UI-SCR-011`, `UI-SCR-027` |
| `FUL-01` | `UI-SCR-014` |
| `FUL-02` | `UI-SCR-002`, `UI-SCR-005`, `UI-SCR-014` |
| `FUL-03` | `UI-SCR-014` |
| `FUL-04` | `UI-SCR-014`, `UI-SCR-023` |
| `FUL-05` | `UI-SCR-014` |
| `FUL-06` | `UI-SCR-014` |
| `FUL-07` | `UI-SCR-003`, `UI-SCR-005`, `UI-SCR-014`, `UI-SCR-015` |
| `FUL-08` | `UI-SCR-017`, `UI-SCR-023` |
| `FUL-09` | `UI-SCR-007`, `UI-SCR-017` |
| `FUL-10` | `UI-SCR-018`, `UI-SCR-023` |
| `FUL-11` | `UI-SCR-003`, `UI-SCR-007`, `UI-SCR-018` |
| `HIS-01` | `UI-SCR-013`, `UI-SCR-014`, `UI-SCR-024` |
| `HIS-02` | `UI-SCR-001`, `UI-SCR-003`, `UI-SCR-019`, `UI-SCR-024`, `UI-SCR-026` |
| `INV-01` | `UI-SCR-015`, `UI-SCR-023` |
| `INV-02` | `UI-SCR-015`, `UI-SCR-023` |
| `INV-03` | `UI-SCR-006`, `UI-SCR-015`, `UI-SCR-016`, `UI-SCR-021` |
| `INV-04` | `UI-SCR-016`, `UI-SCR-023` |
| `INV-05` | `UI-SCR-006`, `UI-SCR-016` |
| `PTY-01` | `UI-SCR-009` |
| `PTY-02` | `UI-SCR-009`, `UI-SCR-027` |
| `PTY-03` | `UI-SCR-009` |
| `PTY-04` | `UI-SCR-009` |
| `PTY-05` | `UI-SCR-009` |
| `SAL-01` | `UI-SCR-012` |
| `SAL-02` | `UI-SCR-002`, `UI-SCR-012` |
| `SAL-03` | `UI-SCR-012` |
| `SAL-04` | `UI-SCR-012`, `UI-SCR-023` |
| `SAL-05` | `UI-SCR-012`, `UI-SCR-023` |
| `SAL-06` | `UI-SCR-013` |
| `SAL-07` | `UI-SCR-013` |
| `SAL-08` | `UI-SCR-013`, `UI-SCR-023` |
| `SAL-09` | `UI-SCR-002`, `UI-SCR-013`, `UI-SCR-027` |
| `SAL-10` | `UI-SCR-013`, `UI-SCR-023` |
| `SAL-11` | `UI-SCR-003`, `UI-SCR-004`, `UI-SCR-012`, `UI-SCR-013` |
| `SAL-12` | `UI-SCR-004`, `UI-SCR-005`, `UI-SCR-013`, `UI-SCR-014`, `UI-SCR-027` |
| `SAL-13` | `UI-SCR-013`, `UI-SCR-023` |
| `SAL-14` | `UI-SCR-013`, `UI-SCR-023` |
| `SAL-15` | `UI-SCR-013`, `UI-SCR-023` |
| `SAL-16` | `UI-SCR-004`, `UI-SCR-013` |
| `VIS-01` | `UI-SCR-004`, `UI-SCR-005`, `UI-SCR-025` |
| `VIS-02` | `UI-SCR-001`, `UI-SCR-004`, `UI-SCR-005`, `UI-SCR-006`, `UI-SCR-007`, `UI-SCR-025` |
| `VIS-03` | `UI-SCR-007`, `UI-SCR-012`, `UI-SCR-013`, `UI-SCR-016`, `UI-SCR-017`, `UI-SCR-018`, `UI-SCR-020`, `UI-SCR-023`, `UI-SCR-025` |
| `VIS-04` | `UI-SCR-008`, `UI-SCR-026` |
| `VIS-05` | `UI-SCR-008`, `UI-SCR-026` |
| `WF-01` | `UI-SCR-020`, `UI-SCR-023` |
| `WF-02` | `UI-SCR-020`, `UI-SCR-023` |
| `WF-03` | `UI-SCR-020`, `UI-SCR-022` |
| `WF-04` | `UI-SCR-020` |

## 22. FSPEC → UI Traceability (58 source requirements)
ماتریس زیر هر ۵۸ شناسه FSPEC را با capability/view مربوط و contract منطقی API مرتبط می‌کند. `UI guard` و `Shared invariant` به معنی Screen اضافی نیستند. این پوشش تحلیل specification-level است، نه نتیجه تست نرم‌افزار.
| FSPEC | Authoritative specification title | UI area / behavior | Supporting published logical API contracts | UI decisions | Coverage class |
|---|---|---|---|---|---|
| `FSPEC-SHARED-001` | Company-scoped Functional Operations | Shared Shell؛ Company-scoped references/actions؛ permission-safe errors | FND-01,PTY-02,SAL-09,VIS-02; all-contract Company guard | UI-D005,UI-D012,UI-D017 | Shared invariant |
| `FSPEC-SHARED-002` | Minimum Foundational Business Data Management | Foundation & Base Data؛ Product/Warehouse/Party selectors and forms | FND-01..05 | UI-D002,UI-D010,UI-D012 | Direct UI |
| `FSPEC-SHARED-003` | Business Number Assignment and Operational Reference | Typed Business Number Search؛ Resource Headers | SAL-01,SAL-02,SAL-06,SAL-09,FUL-01,FUL-02,DOC-01 | UI-D004,UI-D009,UI-D027 | Direct UI |
| `FSPEC-SHARED-004` | End-to-End Historical Trace Preservation | Related Objects؛ source-to-outcome Process Trace | HIS-02 | UI-D003,UI-D007,UI-D021 | Direct UI |
| `FSPEC-SHARED-005` | Historical Context Visibility | Historical Context؛ snapshot/current distinction | HIS-01 | UI-D009,UI-D019,UI-D034 | Direct UI |
| `FSPEC-PARTY-001` | Customer Relationship Creation and Stable Identity | Customer Relationship Create/Detail/Collection | FND-01,PTY-01,PTY-02 | UI-D002,UI-D009,UI-D012 | Direct UI |
| `FSPEC-PARTY-002` | Customer Relationship Inactivation and Reactivation | Relationship Inactivate/Reactivate action views | PTY-03,PTY-04,PTY-02 | UI-D013,UI-D015,UI-D016 | Direct UI |
| `FSPEC-PARTY-003` | Customer Commercial Eligibility Visibility | Relationship Eligibility and dependent Action Readiness | PTY-05,VIS-03 | UI-D014,UI-D017,UI-D019 | Direct UI |
| `FSPEC-PARTY-004` | Customer Relationship Operational History | Customer Relationship operational history and links | PTY-05,HIS-01,HIS-02 | UI-D003,UI-D009 | Direct UI |
| `FSPEC-SALES-001` | Customer Order Capture | Customer Order Create/Open Detail/Collection | SAL-01,SAL-02 | UI-D009,UI-D010,UI-D012 | Direct UI |
| `FSPEC-SALES-002` | Open Customer Order Maintenance | Open Customer Order Edit/Save/Validation | SAL-03 | UI-D010,UI-D011,UI-D029,UI-D030 | Direct UI |
| `FSPEC-SALES-003` | Customer Order Acceptance | Accept Customer Order business action/readiness | SAL-04,VIS-03 | UI-D013..017,UI-D031,UI-D032 | Direct UI |
| `FSPEC-SALES-004` | Customer Order Rejection | Reject Customer Order action/result | SAL-05,VIS-03 | UI-D013,UI-D015..017,UI-D031 | Direct UI |
| `FSPEC-SALES-005` | Direct Sales Order Draft Preparation | Direct Sales Order Draft Create/Edit | SAL-06,SAL-07,SAL-09 | UI-D009..012,UI-D029,UI-D030 | Direct UI |
| `FSPEC-SALES-006` | Derived Sales Order Draft Creation | Derive Sales Order Draft from Accepted Customer Order | SAL-08,SAL-07,SAL-11 | UI-D003,UI-D007,UI-D013,UI-D016 | Direct UI |
| `FSPEC-SALES-007` | Create Effective Sales Commitment | Explicit Commit and Effective Commitment Result | SAL-10,VIS-03 | UI-D013..017,UI-D030..032 | Direct UI |
| `FSPEC-SALES-008` | Committed Context Visibility and Post-Commit Protection | Committed Sales Order Detail؛ material snapshots/read-only | SAL-09,SAL-12,HIS-01 | UI-D003,UI-D009,UI-D019 | Direct UI |
| `FSPEC-SALES-009` | Preserve Customer Order to Sales Order Provenance | CO→SO provenance and actual source line trace | SAL-11,HIS-02 | UI-D003,UI-D007,UI-D009 | Direct UI |
| `FSPEC-SALES-010` | Accepted Customer Order Commitment Progress Visibility | Accepted CO progress and derived attention | SAL-02,SAL-11,VIS-01 | UI-D006,UI-D018,UI-D019 | Direct UI |
| `FSPEC-FUL-001` | Plan Physical Fulfillment from Effective Commitment | Plan Fulfillment from committed SO؛ form/links | FUL-01,FUL-02,SAL-12 | UI-D007,UI-D009,UI-D010,UI-D012 | Direct UI |
| `FSPEC-FUL-002` | Maintain and Cancel Planned Fulfillment | Pre-departure Fulfillment edit and Cancel Planned | FUL-03,FUL-04 | UI-D011,UI-D013,UI-D015,UI-D029 | Direct UI |
| `FSPEC-FUL-003` | Multi-stage Partial Fulfillment Allocation | Allocation Line Editor / per-line quantity validation | FUL-01,FUL-03,FUL-07 | UI-D010,UI-D012,UI-D017,UI-D036 | Direct UI |
| `FSPEC-FUL-004` | Partial Fulfillment Progress and Capacity Visibility | Fulfillment progress/capacity Detail and collections | FUL-02,FUL-07 | UI-D009,UI-D019,UI-D018 | Direct UI |
| `FSPEC-FUL-005` | Assign and Maintain Fulfillment Warehouse | Fulfillment Warehouse selection/change | FUL-05,FND-05,INV-03 | UI-D010,UI-D012,UI-D014 | Direct UI |
| `FSPEC-FUL-006` | Capture and Protect Fulfillment Destination | Fulfillment Destination snapshot/Edit until Departure | FUL-06,HIS-01 | UI-D010,UI-D011,UI-D019 | Direct UI |
| `FSPEC-INV-001` | Create, Consume and Release Stock Reservation | Reservation Create/Release؛ consumed/released coverage | INV-01,INV-02,INV-03,INV-04 | UI-D013..017,UI-D019,UI-D025 | Direct UI |
| `FSPEC-INV-002` | Reservation Policy and Stock Situation Visibility | Warehouse On-hand / reservation / policy awareness | INV-03,CFG-01,VIS-02 | UI-D005,UI-D014,UI-D019,UI-D025 | Direct UI |
| `FSPEC-INV-003` | Record Physical Stock Departure | Stock Departure explicit action/typed blockers | INV-04,VIS-03 | UI-D013..017,UI-D030..032 | Direct UI |
| `FSPEC-INV-004` | Physical Departure Progress and Historical Visibility | Departure progress and immutable departure history | INV-05,HIS-01 | UI-D003,UI-D009,UI-D019 | Direct UI |
| `FSPEC-SHIP-001` | Record Minimal Actual Shipment | Optional actual Shipment action and link | FUL-08,FUL-09 | UI-D013,UI-D016,UI-D019 | Direct UI |
| `FSPEC-SHIP-002` | Support Shipment-optional Delivery Flow | No Shipment prerequisite؛ absent Shipment accurately shown | FUL-09,FUL-10,VIS-03 | UI-D003,UI-D014,UI-D019 | Direct UI |
| `FSPEC-DEL-001` | Record Successful Physical Delivery | Successful Delivery action؛ linked Document result | FUL-10,VIS-03 | UI-D013..017,UI-D027,UI-D031,UI-D032 | Direct UI |
| `FSPEC-DEL-002` | Delivery Outcome and Fulfilled Quantity Visibility | Successful Delivery details/quantities/receiver | FUL-11,HIS-01 | UI-D003,UI-D009,UI-D019 | Direct UI |
| `FSPEC-SALES-011` | Derive Remaining Commitment and Good Line Fulfillment Status | Committed/Delivered/Terminated/Remaining per-line progress | SAL-12 | UI-D019,UI-D020,UI-D021 | Direct UI |
| `FSPEC-SALES-012` | Explicitly Terminate Remaining Commitment | Terminate executable Good remainder explicit action | SAL-13,SAL-12,VIS-03 | UI-D013..017,UI-D030 | Direct UI |
| `FSPEC-SALES-013` | Cancel Effective Sales Commitment | Cancel committed Sales Order action and result | SAL-14,SAL-16,VIS-03 | UI-D013..017,UI-D031 | Direct UI |
| `FSPEC-SALES-014` | Close Resolved Sales Order | Explicit Close resolved Sales Order | SAL-15,SAL-16,VIS-03 | UI-D013..017,UI-D019 | Direct UI |
| `FSPEC-SALES-015` | Sales Order Progress and Finalization Eligibility Visibility | SO progress/finalization readiness and derived semantics | SAL-12,SAL-16,VIS-03 | UI-D014,UI-D018,UI-D019 | Direct UI |
| `FSPEC-DOC-001` | Preserve Operational Business Identification Across Domains | Cross-domain Business Number and typed Delivery Document lookup | SAL-02,SAL-09,FUL-02,DOC-01 | UI-D004,UI-D027 | Direct UI |
| `FSPEC-DOC-002` | Create and Trace Delivery Document with Successful Delivery | Delivery-linked Read-only Document Detail | FUL-10,DOC-01,HIS-02 | UI-D003,UI-D016,UI-D027 | Direct UI |
| `FSPEC-DOC-003` | Keep Document State Independent from Historical Business Facts | Document/Delivery semantic separation; no edit/void actions | DOC-01,HIS-01 | UI-D019,UI-D027 | UI guard |
| `FSPEC-WF-001` | Apply Configured Workflow / Approval Preconditions | Configured approval prerequisites and action readiness | WF-03,CFG-03,VIS-03 | UI-D014,UI-D019,UI-D023,UI-D024 | Direct UI |
| `FSPEC-WF-002` | Record and Evaluate Approval Decisions | Approval Decision/Revocation and applicability/history | WF-01..04 | UI-D013,UI-D023,UI-D024 | Direct UI |
| `FSPEC-WF-003` | Preserve Business Facts from Workflow Changes | Approval history independent of previously committed facts | WF-02,WF-04,HIS-01 | UI-D019,UI-D024 | UI guard |
| `FSPEC-HIST-001` | Reconstruct Historical Business Transaction Context | Historical snapshot/context view, separate current master | HIS-01 | UI-D003,UI-D009,UI-D034 | Direct UI |
| `FSPEC-HIST-002` | Preserve Material Business Fact Attribution and Time Context | Historical actor, occurrence/record times | HIS-01 | UI-D003,UI-D034,UI-D035 | Direct UI |
| `FSPEC-HIST-003` | Protect Historical Provenance and Identifier Continuity | Typed provenance, stable historic references | HIS-02 | UI-D003,UI-D004,UI-D027 | Direct UI |
| `FSPEC-VIS-001` | Derive Operational Attention and Execution Situations | Derived attention situations grouped with resource navigation | VIS-01 | UI-D006,UI-D018,UI-D022 | Direct UI |
| `FSPEC-VIS-002` | Provide Role-relevant Operational Information | Actor-relevant Workspaces / appropriate data subsets | VIS-02 | UI-D005,UI-D006,UI-D018,UI-D036 | Direct UI |
| `FSPEC-VIS-003` | Explain Business Action Blockers | Action-readiness multiple structured blockers | VIS-03 | UI-D014,UI-D017,UI-D037 | Direct UI |
| `FSPEC-VIS-004` | Provide Aggregated End-to-End Management Visibility | Management Company aggregate + drill-through | VIS-04 | UI-D008,UI-D020..022 | Direct UI |
| `FSPEC-VIS-005` | Identify Management Bottlenecks and Pending Business Stages | Management pending stages and bottlenecks | VIS-05 | UI-D008,UI-D020..022 | Direct UI |
| `FSPEC-XDOM-001` | Validate End-to-End Business Readiness at Action Time | Action-time revalidation؛ conflict/readiness semantics | VIS-03; all relevant material-command guards | UI-D014,UI-D017,UI-D030,UI-D032 | Shared invariant |
| `FSPEC-XDOM-002` | Enforce Cross-Domain Quantity Consistency | Per-line quantities and cross-domain consistency safeguards | FUL-01,FUL-03,INV-04,SAL-13; server-enforced guard | UI-D010,UI-D017,UI-D019 | Shared invariant |
| `FSPEC-XDOM-003` | Preserve Semantic Separation Across the Execution Chain | No semantic shortcuts/fake stages; genuine trace | HIS-02; cross-contract semantic guard | UI-D003,UI-D019,UI-D027 | Shared invariant |
| `FSPEC-CFG-001` | Manage Stock Reservation Requirement Policy | CP-01 typed detail, history and departure-context policy | CFG-01,CFG-02,INV-03 | UI-D002,UI-D025 | Direct UI |
| `FSPEC-CFG-002` | Manage Workflow / Approval Preconditions Policy | CP-02 overview + per-action typed detail | CFG-03,CFG-04,WF-03 | UI-D002,UI-D026 | Direct UI |
| `FSPEC-CFG-003` | Protect Core Invariants and Trace Configuration Changes | Policy change history/immutable invariants | CFG-01..04; policy-command guards | UI-D015,UI-D024..026 | Shared invariant |

**Coverage interpretation:** 58/58 source FSPEC identifiers explicitly mapped; **0 unmapped**. Three coverage modes exist: Direct UI exposure, UI constraint/guard, and Shared invariant enforced in backend but accurately represented/communicated by UI. This is *semantic mapping*, not evidence of implemented screens or passed acceptance tests.

### 22.1 Explicit FSPEC → UI-SCR View Family Mapping

این جدول افزون بر ماتریس معنایی §22، برای هر شناسه FSPEC یک یا چند View Family واقعی در **Screen Inventory** تعیین می‌کند؛ برای Shared Guards، Viewهای مصرف‌کننده همان constraint ثبت شده‌اند.

| FSPEC | UI-SCR consumers / views |
|---|---|
| `FSPEC-CFG-001` | `UI-SCR-021` |
| `FSPEC-CFG-002` | `UI-SCR-022` |
| `FSPEC-CFG-003` | `UI-SCR-021`, `UI-SCR-022` |
| `FSPEC-DEL-001` | `UI-SCR-007`, `UI-SCR-018` |
| `FSPEC-DEL-002` | `UI-SCR-007`, `UI-SCR-018` |
| `FSPEC-DOC-001` | `UI-SCR-002`, `UI-SCR-019` |
| `FSPEC-DOC-002` | `UI-SCR-018`, `UI-SCR-019` |
| `FSPEC-DOC-003` | `UI-SCR-019` |
| `FSPEC-FUL-001` | `UI-SCR-014`, `UI-SCR-027` |
| `FSPEC-FUL-002` | `UI-SCR-014` |
| `FSPEC-FUL-003` | `UI-SCR-005`, `UI-SCR-014` |
| `FSPEC-FUL-004` | `UI-SCR-005`, `UI-SCR-014` |
| `FSPEC-FUL-005` | `UI-SCR-011`, `UI-SCR-014` |
| `FSPEC-FUL-006` | `UI-SCR-014` |
| `FSPEC-HIST-001` | `UI-SCR-024` |
| `FSPEC-HIST-002` | `UI-SCR-024` |
| `FSPEC-HIST-003` | `UI-SCR-003`, `UI-SCR-024`, `UI-SCR-026` |
| `FSPEC-INV-001` | `UI-SCR-006`, `UI-SCR-015` |
| `FSPEC-INV-002` | `UI-SCR-006`, `UI-SCR-015` |
| `FSPEC-INV-003` | `UI-SCR-016` |
| `FSPEC-INV-004` | `UI-SCR-006`, `UI-SCR-016` |
| `FSPEC-PARTY-001` | `UI-SCR-009`, `UI-SCR-027` |
| `FSPEC-PARTY-002` | `UI-SCR-009` |
| `FSPEC-PARTY-003` | `UI-SCR-009` |
| `FSPEC-PARTY-004` | `UI-SCR-009` |
| `FSPEC-SALES-001` | `UI-SCR-012` |
| `FSPEC-SALES-002` | `UI-SCR-012` |
| `FSPEC-SALES-003` | `UI-SCR-012` |
| `FSPEC-SALES-004` | `UI-SCR-012` |
| `FSPEC-SALES-005` | `UI-SCR-013` |
| `FSPEC-SALES-006` | `UI-SCR-013` |
| `FSPEC-SALES-007` | `UI-SCR-013` |
| `FSPEC-SALES-008` | `UI-SCR-013` |
| `FSPEC-SALES-009` | `UI-SCR-013` |
| `FSPEC-SALES-010` | `UI-SCR-004`, `UI-SCR-012` |
| `FSPEC-SALES-011` | `UI-SCR-013` |
| `FSPEC-SALES-012` | `UI-SCR-013` |
| `FSPEC-SALES-013` | `UI-SCR-013` |
| `FSPEC-SALES-014` | `UI-SCR-013` |
| `FSPEC-SALES-015` | `UI-SCR-004`, `UI-SCR-013` |
| `FSPEC-SHARED-001` | `UI-SCR-001` |
| `FSPEC-SHARED-002` | `UI-SCR-010`, `UI-SCR-011`, `UI-SCR-027` |
| `FSPEC-SHARED-003` | `UI-SCR-002`, `UI-SCR-027` |
| `FSPEC-SHARED-004` | `UI-SCR-001`, `UI-SCR-003`, `UI-SCR-024`, `UI-SCR-027` |
| `FSPEC-SHARED-005` | `UI-SCR-010`, `UI-SCR-024` |
| `FSPEC-SHIP-001` | `UI-SCR-017` |
| `FSPEC-SHIP-002` | `UI-SCR-007`, `UI-SCR-017` |
| `FSPEC-VIS-001` | `UI-SCR-004`, `UI-SCR-005`, `UI-SCR-025` |
| `FSPEC-VIS-002` | `UI-SCR-001`, `UI-SCR-004`, `UI-SCR-005`, `UI-SCR-006`, `UI-SCR-007`, `UI-SCR-025` |
| `FSPEC-VIS-003` | `UI-SCR-023`, `UI-SCR-025` |
| `FSPEC-VIS-004` | `UI-SCR-008`, `UI-SCR-026` |
| `FSPEC-VIS-005` | `UI-SCR-008`, `UI-SCR-026` |
| `FSPEC-WF-001` | `UI-SCR-020`, `UI-SCR-022` |
| `FSPEC-WF-002` | `UI-SCR-020` |
| `FSPEC-WF-003` | `UI-SCR-020` |
| `FSPEC-XDOM-001` | `UI-SCR-016`, `UI-SCR-023` |
| `FSPEC-XDOM-002` | `UI-SCR-016`, `UI-SCR-023` |
| `FSPEC-XDOM-003` | `UI-SCR-003` |

## 23. UI Acceptance Criteria & Test Scenarios
این معیارها **test cases اجراشده نیستند**؛ آنها کلاس‌های سناریویی لازم برای قبول UI در آینده‌اند. جزئیات هر View در §9 نیز آزمون‌پذیرند.
| ID | Given / When | Then expected UI outcome | Evidence scope |
|---|---|---|---|
| UI-AC-001 | Given typed lookup number occurs in distinct Object Types / When search by selected type | Only owner-type results and corresponding typed refs are navigable | UI-SCR-002; API-D006 |
| UI-AC-002 | Given Open empty CO / When Save and separately Accept attempted | Save succeeds where inputs valid; Accept rejects with reasons; no SO automatically created | SAL-01,SAL-04 |
| UI-AC-003 | Given Open empty/inactive Relationship-linked CO / When Reject | Rejection may succeed if other applicable rules valid; no implicit Commitment | SAL-05 |
| UI-AC-004 | Given Accepted CO / When Derive once then Derive again | Only first actual derived Draft is created; second request blocked; all accepted lines preserved | SAL-08,SAL-11 |
| UI-AC-005 | Given direct Sales Order / When view Process Trace | No fabricated Customer Order, provenance shows Direct | SAL-06,HIS-02 |
| UI-AC-006 | Given incomplete Draft SO / When Commit | Material blockers reported; no partial effective Commitment | SAL-10,VIS-03 |
| UI-AC-007 | Given insufficient Stock at planning / When Plan Fulfillment | Valid planning allowed; Stock checked at Departure | FUL-01,INV-04 |
| UI-AC-008 | Given CP-01 Required and insufficient Reservation/destination / When Departure readiness/action | Multiple current blockers shown; no physical fact created | INV-04,VIS-03 |
| UI-AC-009 | Given first partial departure / When inspect fulfillment | In Progress and accurate line departure; NOT Completed/Delivered | INV-04,FUL-07 |
| UI-AC-010 | Given complete departure without Shipment / When record Delivery | Shipment absence does not block; valid Delivery creates exactly one Document | FUL-10,DOC-01 |
| UI-AC-011 | Given actual Shipment without Delivery / When inspect resource | Shipment present, Delivery absent, Fulfillment not Completed | FUL-08,FUL-09 |
| UI-AC-012 | Given one Successful Delivery / When repeat new submission or same-key replay | New duplicate rejected; same-key/same request returns original outcome, not duplicate | FUL-10,API-D016 |
| UI-AC-013 | Given committed qty partly delivered and partly terminated / When aggregate | Terminated separate from Delivered; Closed≠Fully Fulfilled unless Delivered=Committed | SAL-12,VIS-04 |
| UI-AC-014 | Given Approval revoked or stale after material context change / When inspect | Current inapplicable status separate from immutable history; old business fact unchanged | WF-03,WF-04 |
| UI-AC-015 | Given Source Master changes / When view historical Commitment | Historical snapshot remains original; present master explicitly separate | HIS-01 |
| UI-AC-016 | Given malformed line and business blockers / When submit | Summary and contextual details reveal all currently evaluable issues without hiding category | API-D021..023 |
| UI-AC-017 | Given stale target version / When Save/Action | Conflict, guided authoritative refresh, user-controlled manual reapply; no force overwrite | API-D013,D014 |
| UI-AC-018 | Given network timeout after material action / When open recovery | Outcome Unknown until reconciled; only published same-key safe recovery | API-D015,D016,D024 |

For FUL-01, show distinct Persian feedback for processing, recovery unavailable, inconclusive result, recorded success and closed unused request. Keep the pending record until authoritative resolution. Require a second, explicit confirmation before retrying the original request or closing it. Legacy entries without the original request can use closure and then review the current order and capacity. [Recovery decision](../decisions/BUG-002-B-Fulfillment-Command-Recovery.md)

For FUL-06 under UI-SCR-014, use the business-number Fulfillment selector, current allocation and destination summary, explicit review and a separate confirmation. Manage the version and replay key internally. Keep the prior recorded snapshot visible during review. A protected or unreadable destination is read-only. Confirm the original response independently from the current-state refresh. [Destination workspace](../decisions/FUL-06-Destination-Workspace.md)

For INV-04 under UI-SCR-016, **ثبت خروج فیزیکی کالا** uses the business-number selector and carries the current selection from Delivery Destination. Display the read-only destination, source warehouse, progress per line, physical stock and applicable reservation limits. Use the existing Persian quantity and unit conventions, a local date/time control, **بازبینی ثبت خروج کالا**, and a separate confirmation. Present previews separately from recorded history and retain the original request for recovery when the outcome is uncertain. [Physical Departure workspace](../decisions/INV-04-Physical-Departure-Workspace.md)
| UI-AC-019 | Given management projection lag / When inspect totals | Freshness/Authority distinguished, drill-through to actual constituents, no action based solely on projection | VIS-04,VIS-05 |
| UI-AC-020 | Given keyboard-only/non-color cues / When confirm/review error/recovery | Focus and textual feedback available; no color-only critical meaning | UI-D037 |
| UI-AC-021 | Given Jalali displayed historical time / When inspecting record | Occurrence and recording time distinguishable; stored authoritative values unchanged | UI-D034,HIS-01 |

**Shared Persian date/time control (UI-017, 2026-12-18).** All applicable business-facing date, time and datetime editing uses the controlled shared Persian picker. Use a Saturday-first Jalali calendar, Persian digits, localized validation and 24-hour time. Accept manual entry in Persian, Arabic or Latin digits. The device-local wall time is converted to the existing offset-aware API instant. Date-only values remain civil dates. INV-04 and FUL-10 disable future dates and reject future occurrence times; other consumers supply their own bounds. The shared read-only formatter preserves original-time inspection. Review freezes the converted timestamp and returning to edit retains the draft. [UI-017 decision and verification](../decisions/UI-017-Shared-Persian-Date-Time-Picker.md)
| UI-AC-022 | Given navigating away from Dirty Draft / When unsaved | Stay/Save/Discard presented; Discard not Business Cancellation | UI-D029 |
| UI-AC-023 | Given CP-01 policy changes / When next departure for previously planned fulfillment | Current rule applies future departure; previous facts unaffected | CFG-02,INV-04 |
| UI-AC-024 | Given identical Business Number across Types / When choosing Delivery Document | Document type-specific lookup leads read-only doc, no independent edit/void | DOC-01 |

## 24. Deferred UI Decisions
- **Visual design and component implementation:** type scales, palette, spacing, breakpoints, specific data-grid and dialog component, frontend framework, routing or CSS architecture not selected.
- **Action confirmation** per-operation matrix (`UI-D015`) pending product UX detail; not a universal confirmation rule.
- **Field-level detail:** schema/enum, required/optional fields, validation message text per API binding pending. UI must honor published domain guards until filled.
- **Localization:** UI-017 resolves the Persian date/time input and display policy for the current business frontend. Currency precision, English translation release and the full accessibility standard/conformance test matrix remain deferred.
- **Mobile/device parity:** exact supported devices and task capabilities deferred. No automatic obligation to implement all actions on all viewports.
- **Approval policy:** supported CP-02 actions/prerequisites only when allowlisted and published; no speculative UI types.
- **Mixed Good/Service:** unresolved service-related closure and completion not surfaced as inferred actions or statuses.

## 25. Open Issues & Non-blocking Refinements
G-01..G-08 به‌صورت کامل و بدون تغییر معنایی از Baseline تأییدشده حفظ می‌شوند:
| Ref | Follow-on work | Why not closed now |
|---|---|---|
| G-01 | Per-operation field schemas, enum literals, error reason codes, field paths, concrete lookup/filter/paging | API Specifications are approved at semantic level, not wire-binding level |
| G-02 | Idempotency key lifecycle, recovery mechanism, timeout/in-progress behavior and target version token | API-D013..016/D024 leave binding details for implementation-level contract |
| G-03 | Authorized action visibility and per-field permissions | Detailed RBAC matrix and identity technology deferred by API-D033 |
| G-04 | CP-02 supported action/prerequisite value allowlist | Must use only explicitly published supported values; generic workflow modeling not assumed |
| G-05 | Specific action Confirmation Matrix, UX copy, loading/failure variants, history layouts | UI detailed design/validation follow-on |
| G-06 | Locale/date precision/timezone formats, mobile device support matrix, accessibility pass criteria | Product Vision sets direction, not locale or device-specific binding |
| G-07 | Upstream document status labels | Domain Model and some intermediary document headers conflict with later baseline governance; reconcile only status metadata |
| G-08 | Mixed Good/Service Sales Order finalization details | Upstream semantic refinement deferred; no inferred Service Completion UI |
**Resolution governance:** هیچ G-item به‌صورت خودکار Closed نمی‌شود. هر تغییر در دامنه Business، API Contract یا UI Decision باید در Source مالک آن مصوب و به این نسخه با Trace ID ارجاع داده شود.

## 26. Definition of Done & Quality Gates
### 26.1 Specification delivery (this document)
- [x] 37/37 user-approved UI decisions preserved
- [x] 58/58 authoritative FSPEC identifiers represented in approved matrix
- [x] 58/58 approved logical API operations represented, no physical endpoint invented
- [x] Conceptual screen inventory with UI-SCR IDs and view-level contracts
- [x] Material Business Action semantics preserved; read-only/history/optional stages protected
- [x] Error, concurrency, idempotency and unknown-outcome behavior defined at semantic UI level
- [x] Deferred/G-01..G-08 explicitly retained; no visual/implementation completion asserted

### 26.2 Gates before implementable UI delivery / acceptance testing
- [ ] Publish field-by-field API wire binding and supported per-collection query allowlists (G-01)
- [ ] Publish retry/recovery/idempotency binding and version token behavior (G-02)
- [ ] Resolve applicable permission/action/field matrix with independent backend enforcement (G-03)
- [ ] Publish CP-02 supported action/prerequisite set (G-04)
- [ ] Finalize action confirmation matrix, microcopy and validation details (G-05)
- [ ] Approve localization/device/a11y test criteria and format conventions (G-06)
- [ ] Reconcile upstream governance status labels without rewriting semantics (G-07)
- [ ] Resolve mixed Good/Service deferred Business behavior or explicitly scope its unavailable UI (G-08)
- [ ] Design and validate detailed wireframes/interaction flows per UI-SCR
- [ ] Perform implementation, contract and end-to-end UI test runs, including negative conditions

**Final disposition:** Official UI Specifications v0.1 issued on the approved Decision Baseline. Document content is ready for detailed UI design and implementation planning **subject to the gates above**, not a claim that design system, physical endpoints, implemented screens or acceptance tests are complete.

### Implementation note — Order Journey help (2026-12-18)

[UI-018](../decisions/UI-018-Order-Journey-Help.md) records the Product Owner-requested content/presentation revision of the existing Help route: chapters 1, 2 and 10, nine nested Journey topics, independent overview, search and sequential navigation. The shared Persian Markdown under docs/user-guide is the content source. The Product Owner explicitly accepted this Help revision on 2026-12-18; provenance is recorded in UI-018. This acceptance changes no approved domain semantics, document publication status or acceptance gate for other capabilities.

## Approved Stitch home and shell presentation (2026-12-24)
The Product Owner authorized implementation of `docs/design/stich/hamgam_erp (1).html` and its companion JPG as the visual reference for Home, shared navigation and header. See [UI-020](../decisions/UI-020-Stitch-Home-Shell.md). Existing capability filtering, Company Scope, named actions, recovery and internal workspace semantics remain authoritative and unchanged.
