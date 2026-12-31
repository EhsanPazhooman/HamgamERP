# Hamgam ERP — Functional Specifications v0.1

**Product:** Hamgam ERP  
**Document Type:** Functional Specifications  
**Version:** 0.1  
**Status:** Initial Specification based on Approved Functional Specifications Decision Baseline  
**Decision Baseline:** FSD-D001 .. FSD-D092 — Approved  
**Business Requirements Coverage:** 98 / 98  
**Functional Specifications:** 58  

## 1. Purpose

این سند رفتار Functional مورد انتظار Hamgam ERP را برای Scope فعلی MVP تعریف می‌کند. تمرکز اصلی بر جریان End-to-End زیر است:

`Customer Relationship → Customer Order → Sales Order / Effective Commitment → Fulfillment → optional Stock Reservation → Stock Departure → optional Shipment → Successful Delivery`

Direct Sales Order یک مسیر معتبر secondary است. سند implementation-independent است و Database، API، Framework، UI layout و Architecture را تعریف نمی‌کند.

## 2. Source Authority

ترتیب مرجع تصمیم‌گیری این نسخه:

1. Product Vision v0.1
2. Domain Glossary v0.1
3. Domain Model v0.1
4. Business Rules v0.1
5. Business Requirements v0.1
6. Approved Functional Specification Decisions FSD-D001..FSD-D092

## 3. Business Roles

- **Sales Actor** — Customer Request، Sales Order، Commitment، Termination، Cancellation و Closure.
- **Fulfillment / Operations Actor** — Fulfillment planning و execution context.
- **Warehouse / Inventory Actor** — Reservation، On-hand و Stock Departure.
- **Delivery-related Actor** — Shipment در حد MVP و Successful Delivery.
- **Manager / Supervisor** — Visibility، policy configuration و management information در scope مربوط.

Detailed Authorization/RBAC خارج از Scope v0.1 است.

## 4. Core Semantic Distinctions

Business Lifecycle ≠ Workflow; Business Status ≠ Workflow Status; Approval ≠ Business Action; Party ≠ Customer ≠ Customer Relationship; Customer Order ≠ Sales Order; Request ≠ Acceptance ≠ Commitment; Commitment ≠ Execution; Fulfillment ≠ Stock Reservation; Stock Reservation ≠ Stock Departure; Stock Departure ≠ Shipment; Shipment ≠ Delivery; Delivery ≠ Delivery Document; Termination ≠ Fulfillment; Resolved ≠ Fulfilled; Closed ≠ Cancelled; Product ≠ Item; Good ≠ Service; Identifier ≠ Business Number; Historical Fact ≠ Current Master Data.

## 5. Quantity Model

For each Good Sales Order Line:

`Remaining Executable Commitment = Committed Quantity − Successfully Delivered Quantity − Explicitly Terminated Quantity`

`Currently Unallocated Planning Capacity = Remaining Executable Commitment − Open Fulfillment Allocations`

Additional constraints are applied at line-level. UoM conversion is not defined in v0.1; quantities that must be compared/summed in an execution chain use compatible UoM.

## 6. Functional Specifications

### Domain: SHARED

#### FSPEC-SHARED-001 — Company-scoped Functional Operations
**Status:** Confirmed for v0.1  
**Domain:** Shared / Company  
**Primary Actor(s):** All operational actors  
**Related BREQ:** BREQ-SHARED-001  
**Related Business Rules:** BR-SHARED-001, BR-PROD-001, BR-INV-009  
**Related Decisions:** FSD-D001  
**Priority:** Not independently inferred; source BREQ priorities remain authoritative.

**Purpose**  
تمام عملیات MVP باید در Context همان Company مربوط انجام شوند و referenceهای cross-company نتوانند وارد Transaction شوند.

**Trigger**  
Actor یک Business Object ایجاد، تغییر، تصمیم‌گیری یا اجرا می‌کند.

**Preconditions**
- ERP Instance در Scope v0.1 برای یک Company مشخص استفاده می‌شود.

**Inputs**
- Business Object / referenceهای لازم برای Action.

**Functional Behavior**
- Company context به‌صورت system-enforced اعمال می‌شود؛ Actor برای هر Transaction Company انتخاب نمی‌کند.
- تمام referenceهای Product، Customer Relationship، Warehouse و سایر objects باید با Company context سازگار باشند.
- هر downstream object باید Company scope را از chain کسب‌وکاری معتبر خود حفظ کند.

**Validation & Business Constraints**
- Cross-company reference نامعتبر است.
- Configuration نمی‌تواند Company boundary را دور بزند.

**State / Lifecycle Effects**
- به‌خودی‌خود lifecycle transition ایجاد نمی‌کند.

**Outputs / Result**
- Business Object معتبر در Company context یا failure با business reason.

**Failure Conditions / Business Reasons**
- Reference متعلق به Company دیگر؛ یا chain دارای Company ناسازگار.

**Historical & Traceability Effects**
- Company attribution Transaction تاریخی باید قابل فهم بماند.

**Acceptance Criteria**
- Given reference از Company دیگر When Action درخواست شود Then Action reject شود.
- Given تمام references هم‌Company هستند When Action انجام شود Then Company انتخاب دستی جداگانه لازم نباشد.

#### FSPEC-SHARED-002 — Minimum Foundational Business Data Management
**Status:** Confirmed for v0.1  
**Domain:** Shared / Foundation  
**Primary Actor(s):** Authorized foundational-data actor  
**Related BREQ:** BREQ-SHARED-003  
**Related Business Rules:** BR-PROD-001, BR-SHARED-009  
**Related Decisions:** FSD-D002  
**Priority:** Not independently inferred; source BREQ priorities remain authoritative.

**Purpose**  
فراهم‌کردن حداقل Master Data لازم برای MVP بدون تبدیل Scope به CRM/Product/Warehouse Administration جامع.

ADR-012 (Confirmed): Product Bundle maintenance supports name/code search, scoped uniqueness, component validation, version-checked edits and deactivation. Show the current Product unit and the sum of current unit prices times component quantities when every component price is configured.

ADR-013 (Confirmed): Formula Sets use name/code search and version-checked edit and deactivation. Inputs may have unit labels and numeric defaults. The server validates identifiers, references and function calls and evaluates formulas in order. IF evaluates the selected branch only. Preview uses overrides where supplied and defaults otherwise. Preview returns ordered calculations and proposed quantities without changing saved definitions or business records.

**Trigger**  
Actor نیاز دارد Party/Customer Relationship، Product یا Warehouse لازم برای flow را ایجاد، مشاهده یا نگهداری کند.

**Preconditions**
- Company context معتبر است.

**Inputs**
- Party/Customer Relationship data
- Product data
- Warehouse data

**Functional Behavior**
- حداقل create/view/maintain برای Product و Warehouse فراهم است.
- ADR-011: Good create requires a configured catalog UoM; versioned maintenance checks historical quantity compatibility. Customer Order lines resolve UoM from Product, preserving saved units for existing lines and quantity-only maintenance.
- ADR-010: Good create requires positive IRR SalesUnitPrice; authorized price edit enforces expected Product version. Commercial access is separately authorized.
- Editable Product details (Product Owner authorized, 2026-12-31): Create and details save require a name of up to 200 and a code of up to 128 UTF-16 code units after trimming. Details save updates both fields atomically using the current Product version and existing Product maintenance grant. Duplicate names are allowed. The server rejects duplicate codes within a Company case-insensitively. Product lookup matches the current name or code. The Product Code migration seeds the code from the legacy reference and stops on invalid or ambiguous values. Name maintenance reuses the existing display name field and permits naming previously unnamed Products.
- برای Product/Warehouse lifecycle جدید Active/Inactive اختراع نمی‌شود مگر Source دیگر صریحاً تعریف کند.
- تغییر Master Data نباید historical references را بشکند.

**Validation & Business Constraints**
- Product و Warehouse مورد استفاده در Transaction باید با Company سازگار باشند.
- Deletion یا تغییر هویت به‌گونه‌ای که history شکسته شود مجاز نیست.

**State / Lifecycle Effects**
- Master-data maintenance به‌خودی‌خود Transaction lifecycle را تغییر نمی‌دهد.

**Outputs / Result**
- Master Data قابل استفاده در MVP و قابل reference توسط Transactions.

**Failure Conditions / Business Reasons**
- Missing required foundational data؛ cross-company data؛ یا تغییر مخرب history.

**Historical & Traceability Effects**
- Historical identity و referenceهای Transaction به Master Data باید پایدار بمانند.

**Acceptance Criteria**
- Given Product مورد استفاده تاریخی است When Master Data تغییر می‌کند Then Transaction گذشته نباید معنای خود را از دست بدهد.
- Given Warehouse معتبر همان Company است When Fulfillment ایجاد شود Then Warehouse قابل reference باشد.

#### FSPEC-SHARED-003 — Business Number Assignment and Operational Reference
**Status:** Confirmed for v0.1  
**Domain:** Shared / Identification  
**Primary Actor(s):** All relevant operational actors  
**Related BREQ:** BREQ-SHARED-004, BREQ-DOC-001, BREQ-DOC-002  
**Related Business Rules:** BR-SHARED-003, BR-SHARED-004, BR-SHARED-005, BR-SHARED-011, BR-SHARED-012, BR-SHARED-013  
**Related Decisions:** FSD-D003, FSD-D065  
**Priority:** Not independently inferred; source BREQ priorities remain authoritative.

**Purpose**  
ایجاد reference انسانی پایدار برای Business Objectهای الزام‌شده.

**Trigger**  
Business Object الزام‌شده برای نخستین‌بار ایجاد می‌شود یا Actor آن را reference/search می‌کند.

**Preconditions**
- Object creation از نظر Business معتبر است.

**Inputs**
- Business Object Type
- Company context

**Functional Behavior**
- Customer Order، Sales Order، Fulfillment و Delivery Document از ایجاد اولیه Business Number می‌گیرند.
- Business Number بلافاصله قابل مشاهده و reference است.
- Uniqueness در Company + Business Object Type اعمال می‌شود.
- Cross-domain reference باید Object Type را همراه Number قابل تشخیص کند.
- Generation/format algorithm خارج از Scope است.

**Validation & Business Constraints**
- Number در uniqueness scope reuse نمی‌شود.
- Referenced number ordinary change نمی‌کند.
- Document Number specialization از Business Number است، نه identity موازی.

**State / Lifecycle Effects**
- Cancellation/Closure شماره را تغییر یا invalidate نمی‌کند.

**Outputs / Result**
- Business Number پایدار و Business-readable.

**Failure Conditions / Business Reasons**
- Duplicate در uniqueness scope؛ renumbering عادی historical object؛ ambiguous reference بدون Object Type در context نیازمند disambiguation.

**Historical & Traceability Effects**
- Historical references به Number باید در طول زمان معتبر بمانند.

**Acceptance Criteria**
- Given Sales Order 1042 و Fulfillment 1042 When cross-domain reference نمایش داده شود Then Object Type قابل تشخیص باشد.
- Given Object Closed/Cancelled است Then Number همچنان معتبر بماند.

#### FSPEC-SHARED-004 — End-to-End Historical Trace Preservation
**Status:** Confirmed for v0.1  
**Domain:** Shared / Traceability  
**Primary Actor(s):** All relevant actors; Manager/Supervisor  
**Related BREQ:** BREQ-SHARED-002  
**Related Business Rules:** BR-SHARED-002, BR-SHARED-009  
**Related Decisions:** FSD-D004, FSD-D075  
**Priority:** Not independently inferred; source BREQ priorities remain authoritative.

**Purpose**  
حفظ Business Facts و Relationships مادی جریان MVP برای reconstruction آینده.

**Trigger**  
Business Fact مادی ایجاد می‌شود یا Actor history chain را بررسی می‌کند.

**Preconditions**
- Source object/fact معتبر وجود دارد.

**Inputs**
- Source and downstream business references

**Functional Behavior**
- Provenance بین Request، Commitment، Fulfillment، Stock Departure، optional Shipment و Delivery حفظ می‌شود.
- Facts historical silently overwrite نمی‌شوند.
- Direct Sales Order نباید Customer Order ساختگی تولید کند.
- Downstream و upstream trace در صورت وجود رابطه واقعی قابل دنبال‌کردن است.

**Validation & Business Constraints**
- Historical provenance reassignment مجاز نیست.
- Optional stage نبودنش chain را invalid نمی‌کند.

**State / Lifecycle Effects**
- No lifecycle effect; این قابلیت cross-cutting است.

**Outputs / Result**
- قابلیت reconstruction source→execution→outcome.

**Failure Conditions / Business Reasons**
- Broken provenance؛ reassignment source؛ حذف reference historical.

**Historical & Traceability Effects**
- Original Fact و relationshipها immutable از نظر معنای تاریخی باقی می‌مانند.

**Acceptance Criteria**
- Given Delivery از Derived Sales Order است When provenance دنبال شود Then Customer Order source واقعی قابل دستیابی باشد.
- Given Direct Sales Order است Then Customer Order جعلی نشان داده نشود.

#### FSPEC-SHARED-005 — Historical Context Visibility
**Status:** Confirmed for v0.1  
**Domain:** Shared / Visibility  
**Primary Actor(s):** Authorized operational actors; Manager/Supervisor  
**Related BREQ:** BREQ-SHARED-005  
**Related Business Rules:** BR-SHARED-002, BR-SHARED-007, BR-SHARED-008, BR-SHARED-010  
**Related Decisions:** FSD-D004  
**Priority:** Not independently inferred; source BREQ priorities remain authoritative.

**Purpose**  
نمایش context تاریخی Transaction بر اساس اطلاعات زمان وقوع، با تفکیک از Current Master Data.

**Trigger**  
Actor یک Transaction تاریخی را مشاهده می‌کند.

**Preconditions**
- Transaction historical snapshot یا fact موجود است.

**Inputs**
- Historical business object

**Functional Behavior**
- Historical context باید primary باشد.
- Current master data می‌تواند نمایش داده شود فقط اگر صریحاً از historical snapshot تفکیک شود.
- Product، Customer، Address و UoM historical نباید با current values جایگزین شوند.

**Validation & Business Constraints**
- نمایش current value نباید historical meaning را مبهم کند.

**State / Lifecycle Effects**
- No lifecycle effect.

**Outputs / Result**
- Historical snapshot قابل فهم با optional current-context comparison.

**Failure Conditions / Business Reasons**
- Historical context قابل reconstruct نباشد یا current data به‌جای آن نمایش داده شود.

**Historical & Traceability Effects**
- Historical snapshot مستقل از master changes باقی می‌ماند.

**Acceptance Criteria**
- Given Customer Address تغییر کرده When historical Delivery مشاهده شود Then address زمان execution حفظ و قابل تشخیص باشد.

### Domain: PARTY

#### FSPEC-PARTY-001 — Customer Relationship Creation and Stable Identity
**Status:** Confirmed for v0.1  
**Domain:** Party / Customer  
**Primary Actor(s):** Sales Actor  
**Related BREQ:** BREQ-PARTY-001, BREQ-PARTY-002  
**Related Business Rules:** BR-PARTY-001, BR-PARTY-004, BR-PARTY-005  
**Related Decisions:** FSD-D005, FSD-D006  
**Priority:** Not independently inferred; source BREQ priorities remain authoritative.

**Purpose**  
ایجاد و حفظ Customer Relationship پایدار بین Party و Company.

**Trigger**  
Sales Actor یک Party را به‌عنوان Customer همان Company وارد رابطه تجاری می‌کند.

**Preconditions**
- Party و Company معتبر و سازگارند.

**Inputs**
- Party
- Company

**Functional Behavior**
- برای Party+Company حداکثر یک Customer Relationship پایدار وجود دارد.
- Relationship جدید در Standard v0.1 با Active شروع می‌شود.
- اگر Relationship قبلی Inactive وجود دارد create duplicate رد می‌شود و reactivation Action جداگانه است.
- Party و Company تشکیل‌دهنده Relationship قابل جایگزینی نیستند.

**Customer master maintenance (Product Owner authorized, 2026-12-24)**
- Authorized actors can create a new typed Party reference and its Active Customer Relationship together, and maintain name, code, phone, address and national identifier using the stable relationship identity.
- Name, code and Person/Company type are required on creation. Name and code are required on update. Existing Party type is derived from its immutable participant reference.
- Codes are unique within Company, including inactive records, using case-insensitive comparison. Optional phone and national identifier are strings. Persian and Arabic digits are normalized; supplied national identifiers require 10 digits for Person and 11 for Company. Address is optional multiline text.
- List active customers with pagination and partial case-insensitive name/code search. Detail reads require customer-master authorization. Customer Order selection exposes current active references, names and codes only. Deletion uses existing inactivation, preserving historical records.
- Implementation evidence: `CustomerMasterDataTests`, `CustomerAndProductReferenceSearchSqlTests`, `MasterReferenceLookupTests` (10 targeted tests passed), and two targeted RTL customer-master/order-selector tests. Migration `20261223220047_AddCustomerMasterData` preserved all four demo relationships and their existing typed Party references, initialized four customer codes from displayed IDs, and left optional data empty. A verified copy-only backup preceded migration; fingerprints for 63 tables matched after excluding only new columns, rowversion tokens and the new migration history record. Live active list/detail and order-reference reads succeeded for all three active demo customers.

**Validation & Business Constraints**
- Duplicate Party+Company ممنوع.
- Cross-company mismatch ممنوع.

**State / Lifecycle Effects**
- Creation → Active.

**Outputs / Result**
- Active Customer Relationship با identity پایدار.

**Failure Conditions / Business Reasons**
- Existing Active/Inactive Relationship برای همان pair؛ invalid Party/Company.

**Historical & Traceability Effects**
- Identity Relationship در reactivation و history ثابت می‌ماند.

**Acceptance Criteria**
- Given Relationship inactive موجود است When create جدید درخواست شود Then reject و existing relationship قابل تشخیص باشد.

#### FSPEC-PARTY-002 — Customer Relationship Inactivation and Reactivation
**Status:** Confirmed for v0.1  
**Domain:** Party / Customer  
**Primary Actor(s):** Sales Actor  
**Related BREQ:** BREQ-PARTY-002  
**Related Business Rules:** BR-PARTY-003, BR-PARTY-004, BR-PARTY-006  
**Related Decisions:** FSD-D005, FSD-D007, FSD-D008  
**Priority:** Not independently inferred; source BREQ priorities remain authoritative.

**Purpose**  
کنترل lifecycle Active/Inactive بدون ازبین‌بردن history یا commitments قبلی.

**Trigger**  
Sales Actor Relationship را Inactivate یا Reactivate می‌کند.

**Preconditions**
- Relationship موجود است.

**Inputs**
- Customer Relationship
- Requested lifecycle action

**Functional Behavior**
- Active→Inactive و Inactive→Active مجاز است.
- Inactivation حتی با Open Customer Order، Draft یا Existing Commitment مجاز است.
- Inactivation existing commitments/history را invalid نمی‌کند.
- Repeated same-state action reject می‌شود.
- Reactivation همان identity قبلی را فعال می‌کند.

**Validation & Business Constraints**
- Inactivate(Inactive) و Reactivate(Active) نامعتبر است.

**State / Lifecycle Effects**
- Active ↔ Inactive.

**Outputs / Result**
- Updated relationship state با actor/timestamp.

**Failure Conditions / Business Reasons**
- Invalid state transition یا relationship missing.

**Historical & Traceability Effects**
- Inactivation/reactivation attribution historical حفظ می‌شود.

**Acceptance Criteria**
- Given Active Relationship When Inactivate Then existing commitments remain valid.
- Given Inactive Relationship When Reactivate Then same Relationship identity becomes Active.

#### FSPEC-PARTY-003 — Customer Commercial Eligibility Visibility
**Status:** Confirmed for v0.1  
**Domain:** Party / Sales Visibility  
**Primary Actor(s):** Sales Actor  
**Related BREQ:** BREQ-PARTY-003  
**Related Business Rules:** BR-PARTY-002, BR-PARTY-003, BR-PARTY-006  
**Related Decisions:** FSD-D007  
**Priority:** Not independently inferred; source BREQ priorities remain authoritative.

**Purpose**  
قابل‌تشخیص‌کردن eligibility Customer Relationship برای Acceptance و Effective Commitment.

**Trigger**  
Sales Actor request/commitment action را بررسی می‌کند.

**Preconditions**
- Customer Relationship موجود است.

**Inputs**
- Relationship state

**Functional Behavior**
- Active برای Acceptance و ایجاد Commitment جدید eligible است.
- Inactive می‌تواند Customer Order جدید/Open داشته باشد اما Acceptance/Commitment جدید را block می‌کند.
- Existing commitments پس از inactivation executable می‌مانند.

**Validation & Business Constraints**
- Eligibility نباید صرفاً از وجود Customer Order یا Draft نتیجه‌گیری شود.

**State / Lifecycle Effects**
- No lifecycle effect.

**Outputs / Result**
- Eligible / blocked with business reason.

**Failure Conditions / Business Reasons**
- Relationship inactive برای Acceptance/Commitment.

**Historical & Traceability Effects**
- Current eligibility از historical commitments جداست.

**Acceptance Criteria**
- Given Inactive Relationship When Acceptance بررسی شود Then blocked باشد.
- Given commitment قبل از inactivation ایجاد شده Then execution آن همچنان معتبر باشد.

#### FSPEC-PARTY-004 — Customer Relationship Operational History
**Status:** Confirmed for v0.1  
**Domain:** Party / Visibility  
**Primary Actor(s):** Sales Actor; Manager/Supervisor  
**Related BREQ:** BREQ-PARTY-004  
**Related Business Rules:** BR-SHARED-002, BR-PARTY-003  
**Related Decisions:** FSD-D005  
**Priority:** Not independently inferred; source BREQ priorities remain authoritative.

**Purpose**  
نمایش history عملیاتی Customer Relationship در Scope MVP بدون ایجاد Customer 360/Advanced CRM.

**Trigger**  
Actor history Customer Relationship را بررسی می‌کند.

**Preconditions**
- Relationship موجود است.

**Inputs**
- Customer Relationship

**Functional Behavior**
- حداقل Customer Orders، Sales Orders، execution progress و Delivery outcomes مرتبط قابل دنبال‌کردن باشند.
- Lifecycle history Active/Inactive نیز قابل فهم باشد.

**Validation & Business Constraints**
- History نباید با current relationship state overwrite شود.

**State / Lifecycle Effects**
- No lifecycle effect.

**Outputs / Result**
- Operational history chain قابل Trace.

**Failure Conditions / Business Reasons**
- Broken references یا history ناقص.

**Historical & Traceability Effects**
- Historical transactions پس از inactivation/reactivation باقی می‌مانند.

**Acceptance Criteria**
- Given Relationship چند lifecycle change داشته When history مشاهده شود Then orders/commitments/deliveries قبلی همچنان traceable باشند.

### Domain: SALES

#### FSPEC-SALES-001 — Customer Order Capture
**Status:** Confirmed for v0.1  
**Domain:** Sales / Customer Order  
**Primary Actor(s):** Sales Actor  
**Related BREQ:** BREQ-SALES-001, BREQ-SALES-003  
**Related Business Rules:** BR-SALES-001, BR-PROD-001, BR-SHARED-014  
**Related Decisions:** FSD-D009, FSD-D010, FSD-D011  
**Priority:** Not independently inferred; source BREQ priorities remain authoritative.

**Purpose**  
ثبت Customer Request بدون ایجاد Commitment.

**Trigger**  
Sales Actor درخواست Customer را ثبت می‌کند.

**Preconditions**
- Customer Relationship موجود است؛ Active بودن برای capture الزامی نیست.

**Inputs**
- Customer Relationship
- Optional initial order lines

**Functional Behavior**
- ADR-011: production-phase creation UI selects Customer in step one and one or more valid Goods and quantities in step two, then captures optional multiline order notes in step three and displays all selected material and notes for explicit confirmation in step four. Preserve entered values during navigation and on failure or unknown outcome. Reset the submitted form only on confirmed creation or verified recovery. Notes are nullable Unicode creation-time material; existing records and no-notes requests retain their original semantics. (Product Owner authorized, 2026-12-24.) Product supplies the authoritative unit for each new line. The prior Open empty behavior remains available at the domain boundary.
- ADR-012 (Confirmed): selecting an active bundle multiplies its initial quantities by the entered bundle quantity. Users can add, remove and edit components in each group and maintain independent lines. Final lines and captured bundle names/codes appear in review and saved detail. Acceptance and execution continue to use each Product line identity.
- ADR-013 Phase 2 (Confirmed): executing an active Formula Set previews Product and Bundle quantities from current inputs. Input and selection changes clear the preview. Confirmation revalidates the preview and appends its entire result once. Existing lines and repeated results remain separate. Order creation and recovery use the final customized lines and ADR-012 grouping only.
- Customer Order در Open ایجاد می‌شود و Business Number می‌گیرد.
- Order می‌تواند در Open بدون line باشد.
- هر line ایجادشده باید Product معتبر، Quantity مثبت و UoM داشته باشد.
- چند line با Product یکسان مجاز است و line identity مستقل دارد.
- Customer Order به‌خودی‌خود Commitment نیست.

**Validation & Business Constraints**
- Product همان Company؛ quantity > 0؛ UoM present برای line موجود.

**State / Lifecycle Effects**
- Creation → Open.

**Outputs / Result**
- Open Customer Order و lines معتبر موجود.

**Failure Conditions / Business Reasons**
- Invalid product/company؛ quantity zero/negative؛ half-defined line.

**Historical & Traceability Effects**
- Business Number و line identities برای provenance آینده حفظ می‌شوند.

**Acceptance Criteria**
- Given Inactive Relationship When Customer Order ثبت شود Then capture مجاز است.
- Given line بدون Product/positive Qty When save line Then reject شود.

#### FSPEC-SALES-002 — Open Customer Order Maintenance
**Status:** Confirmed for v0.1  
**Domain:** Sales / Customer Order  
**Primary Actor(s):** Sales Actor  
**Related BREQ:** BREQ-SALES-003, BREQ-SALES-005  
**Related Business Rules:** BR-SALES-014, BR-PROD-001, BR-SHARED-014  
**Related Decisions:** FSD-D009, FSD-D010, FSD-D011, FSD-D012  
**Priority:** Not independently inferred; source BREQ priorities remain authoritative.

**Purpose**  
نگهداری Request تا قبل از تصمیم نهایی.

**Trigger**  
Sales Actor Open Customer Order را ویرایش می‌کند.

**Preconditions**
- Customer Order = Open.

**Inputs**
- Customer Relationship
- Order lines/material request data

**Functional Behavior**
- ADR-011: resolve Product UoM on adding or replacing a Good; preserve the captured unit for quantity-only changes.
- Customer Relationship می‌تواند در Open تغییر کند اگر Company scope سازگار باشد.
- Lines قابل add/edit/delete هستند.
- Delete آخرین line مجاز است.
- Repeated Product lines مجازند.
- Acceptance بر latest valid version انجام می‌شود.

**Validation & Business Constraints**
- هر line موجود همیشه Product+positive Quantity+UoM معتبر دارد.
- After Accepted/Rejected ordinary material edit ممنوع است.

**State / Lifecycle Effects**
- Open باقی می‌ماند.

**Outputs / Result**
- Updated Open request.

**Failure Conditions / Business Reasons**
- Order final؛ invalid line؛ cross-company relationship/product.

**Historical & Traceability Effects**
- Generalized audit هر edit Open الزام نیست؛ final decision snapshot/history طبق specs بعدی حفظ می‌شود.

**Acceptance Criteria**
- Given Open Order When آخرین line حذف شود Then Order می‌تواند بدون line باقی بماند.
- Given Accepted Order When material edit درخواست شود Then reject شود.

#### FSPEC-SALES-003 — Customer Order Acceptance

**Approved technical recovery binding (BUG-003).** The original acceptance decision and its receipt remain atomic. Same-key recovery preserves the original target, version, actor scope and request. An explicit, authorized unused-key closure is a technical fence against execution. It records no acceptance decision and makes no lifecycle change. [Decision](../decisions/BUG-003-Command-Recovery-and-Scoped-Blocking.md).
**Status:** Confirmed for v0.1  
**Domain:** Sales / Customer Order Decision  
**Primary Actor(s):** Sales Actor  
**Related BREQ:** BREQ-SALES-004, BREQ-SALES-005, BREQ-SALES-007, BREQ-SALES-008  
**Related Business Rules:** BR-SALES-012, BR-SALES-013, BR-SALES-014, BR-SALES-036, BR-SALES-007  
**Related Decisions:** FSD-D013, FSD-D014, FSD-D015, FSD-D016  
**Priority:** Not independently inferred; source BREQ priorities remain authoritative.

**Purpose**  
ثبت پذیرش Request بدون ایجاد خودکار Effective Commitment.

**Trigger**  
Sales Actor Customer Order Open را Accept می‌کند.

**Preconditions**
- Order Open؛ Customer Relationship Active؛ حداقل یک line valid؛ configured workflow prerequisites satisfied if applicable.

**Inputs**
- Customer Order

**Functional Behavior**
- در لحظه Acceptance تمام eligibility دوباره validate می‌شود.
- Acceptance یک Decision Fact مستقل است و Sales Order/Commitment خودکار ایجاد نمی‌کند.
- Accepted final است.
- Actor/timestamp ثبت می‌شود.

**Validation & Business Constraints**
- Active relationship؛ >=1 valid positive line؛ same-company products; action-time validation.

**State / Lifecycle Effects**
- Open → Accepted (final).

**Outputs / Result**
- Accepted Customer Order with decision attribution.

**Failure Conditions / Business Reasons**
- Inactive relationship؛ empty order؛ invalid line؛ non-Open/final order؛ unresolved configured prerequisite.

**Historical & Traceability Effects**
- Decision و material request data پس از finality overwrite نمی‌شوند.

**Acceptance Criteria**
- Given Open Order با no lines When Accept Then reject شود.
- Given valid Open Order + Active Relationship When Accept Then state Accepted شود و Sales Order هنوز خودکار ایجاد نشود.

#### FSPEC-SALES-004 — Customer Order Rejection
**Status:** Confirmed for v0.1  
**Domain:** Sales / Customer Order Decision  
**Primary Actor(s):** Sales Actor  
**Related BREQ:** BREQ-SALES-004, BREQ-SALES-005, BREQ-SALES-008  
**Related Business Rules:** BR-SALES-013, BR-SALES-014  
**Related Decisions:** FSD-D013, FSD-D015, FSD-D016  
**Priority:** Not independently inferred; source BREQ priorities remain authoritative.

**Purpose**  
ثبت رد Request مستقل از Acceptance eligibility.

**Trigger**  
Sales Actor Open Customer Order را Reject می‌کند.

**Preconditions**
- Customer Order = Open.

**Inputs**
- Customer Order
- Optional rejection reason

**Functional Behavior**
- هر Open Order حتی بدون line یا با Inactive Relationship قابل Reject است.
- Rejected final است.
- Reason optional است؛ اگر ارائه شود immutable Decision Fact است و بعداً ordinary edit/add نمی‌شود.
- Actor/timestamp حفظ می‌شود.

**Validation & Business Constraints**
- Acceptance rules برای rejection اعمال نمی‌شوند.
- Repeated final decision reject می‌شود.

**State / Lifecycle Effects**
- Open → Rejected (final).

**Outputs / Result**
- Rejected Order and optional reason.

**Failure Conditions / Business Reasons**
- Order not Open / already final.

**Historical & Traceability Effects**
- Decision, actor, timestamp و optional reason historical باقی می‌مانند.

**Acceptance Criteria**
- Given Open empty Order When Reject Then rejection مجاز باشد.
- Given Rejected Order When Accept/Reject again Then reject شود.

#### FSPEC-SALES-005 — Direct Sales Order Draft Preparation
**Status:** Confirmed for v0.1  
**Domain:** Sales / Sales Order  
**Primary Actor(s):** Sales Actor  
**Related BREQ:** BREQ-SALES-011  
**Related Business Rules:** BR-SALES-024, BR-PROD-001  
**Related Decisions:** FSD-D017, FSD-D018, FSD-D019  
**Priority:** Not independently inferred; source BREQ priorities remain authoritative.

**Purpose**  
آماده‌سازی Direct Sales Order پیش از Effective Commitment.

**Trigger**  
Sales Actor Sales Order بدون Customer Order source ایجاد یا ویرایش می‌کند.

**Preconditions**
- Customer Relationship موجود است؛ Active بودن برای Draft الزام نیست.

**Inputs**
- Customer Relationship
- Draft lines
- Server-captured Product SalesUnitPrice (ADR-010; no client-supplied price)

**Functional Behavior**
- Draft می‌تواند بدون line یا با commitment data ناقص باشد.
- Customer Relationship در Direct Draft تا قبل از Commit قابل تغییر است.
- Each new line MUST capture a valid current Product price and currency. Quantity-only edits retain the captured price; Product replacement captures a new price. Legacy incomplete drafts remain blocked from Commitment pending authorized resolution.
- وجود Draft به‌خودی‌خود Commitment نیست.

**Validation & Business Constraints**
- Same-company references؛ هر line موجود باید Product/quantity semantics معتبر داشته باشد اگر ایجاد شده باشد.

**State / Lifecycle Effects**
- Creation/maintenance در Draft.

**Outputs / Result**
- Draft Sales Order.

**Failure Conditions / Business Reasons**
- Cross-company data؛ attempt to treat Draft as executable Commitment.

**Historical & Traceability Effects**
- Draft ordinary edits generalized audit اجباری ندارند؛ Business Number و source type (Direct) حفظ می‌شود.

**Acceptance Criteria**
- Given Inactive Relationship When Direct Draft ایجاد شود Then مجاز باشد.
- Given Draft incomplete When Commit requested Then FSPEC-SALES-007 validations اعمال شوند.

#### FSPEC-SALES-006 — Derived Sales Order Draft Creation
**Status:** Confirmed for v0.1  
**Domain:** Sales / Sales Order  
**Primary Actor(s):** Sales Actor  
**Related BREQ:** BREQ-SALES-006, BREQ-SALES-009, BREQ-SALES-010, BREQ-SALES-015, BREQ-SALES-016  
**Related Business Rules:** BR-SALES-003, BR-SALES-010, BR-SALES-015, BR-SALES-026, BR-SALES-027  
**Related Decisions:** FSD-D020, FSD-D025  
**Priority:** Not independently inferred; source BREQ priorities remain authoritative.

**Purpose**  
ایجاد Sales Order Draft مشتق‌شده از Customer Order Accepted با حفظ کل scope و provenance.

**Trigger**  
Sales Actor از Customer Order Accepted یک Sales Order Draft ایجاد می‌کند.

**Preconditions**
- Customer Order = Accepted؛ Derived Sales Order قبلی وجود ندارد.

**Inputs**
- Accepted Customer Order

**Functional Behavior**
- Draft derived به‌صورت atomic با تمام accepted scope و line provenance ایجاد می‌شود.
- ADR-010 as amended by the Product Owner (2026-12-24): new Acceptance requires authoritative current Good prices, matching reviewed prices, and a non-negative IRR order discount no greater than the exact gross total. Persist the acceptance pricing snapshot with the decision. Derive and Commit the accepted unit prices and discount unchanged. For pre-existing Accepted orders without pricing evidence, new derivation continues the previous current-price capture rule without backfill. Commitment remains explicit.
- Empty shell بدون mapping مجاز نیست.
- Customer Relationship derived از source حفظ می‌شود و قابل تغییر ordinary نیست.
- هیچ Product اضافی خارج از source وارد derived order نمی‌شود.
- هر Customer Order حداکثر یک derived Sales Order دارد.

**Validation & Business Constraints**
- Source must be Accepted at derivation time.
- Complete source line mapping؛ no extra product/quantity beyond accepted source.

**State / Lifecycle Effects**
- Creates Sales Order in Draft; source Customer Order remains Accepted.

**Outputs / Result**
- Derived Draft with line-level source links.

**Failure Conditions / Business Reasons**
- Source not Accepted؛ derived order already exists؛ inconsistent mapping.

**Historical & Traceability Effects**
- CO→SO و line provenance immutable می‌شود؛ cancellation آینده رابطه max-one را آزاد نمی‌کند.

**Acceptance Criteria**
- Given Accepted Customer Order When derive Then all accepted lines با provenance ایجاد شوند.
- Given derived SO exists When derive again Then reject شود.

#### FSPEC-SALES-007 — Create Effective Sales Commitment
**Status:** Confirmed for v0.1  
**Domain:** Sales / Commitment  
**Primary Actor(s):** Sales Actor  
**Related BREQ:** BREQ-SALES-002, BREQ-SALES-012, BREQ-SALES-013, BREQ-SALES-014  
**Related Business Rules:** BR-SALES-002, BR-SALES-004, BR-SALES-007, BR-SALES-011, BR-SALES-016, BR-SALES-022, BR-SALES-036, BR-PARTY-002  
**Related Decisions:** FSD-D021, FSD-D022, FSD-D023, FSD-D024  
**Priority:** Not independently inferred; source BREQ priorities remain authoritative.

**Purpose**  
تبدیل Draft Sales Order معتبر به Effective Commitment با snapshot کامل.

**Trigger**  
Sales Actor Commit Action را روی Draft انجام می‌دهد.

**Preconditions**
- Draft؛ Active Customer Relationship؛ حداقل یک valid line؛ تمام lines commitment-complete؛ single currency؛ configured prerequisites satisfied.

**Inputs**
- Draft Sales Order final material data

**Functional Behavior**
- Commit Action atomic در Business meaning است.
- تمام Draft lines در scope Commit قرار می‌گیرند؛ subset commit مجاز نیست.
- Committed Product/Customer/Quantity/Price/Currency context snapshot می‌شود.
- بعد از موفقیت Commitment فوراً executable source برای Fulfillment می‌شود.

**Validation & Business Constraints**
- Every committed line positive qty + UoM + material monetary data؛ single currency؛ relationship active؛ no invalid source provenance.

**State / Lifecycle Effects**
- Draft → Committed.

**Outputs / Result**
- Effective Sales Commitment with snapshots and attribution.

**Failure Conditions / Business Reasons**
- Inactive relationship؛ incomplete line؛ mixed currency؛ empty order؛ unsatisfied workflow prerequisite.

**Historical & Traceability Effects**
- Committed snapshots، actor/timestamp و source provenance historical protected هستند.

**Acceptance Criteria**
- Given Draft چند line دارد و یکی price ندارد When Commit Then reject شود.
- Given valid complete Draft When Commit Then all lines committed شوند و state Committed شود.

#### FSPEC-SALES-008 — Committed Context Visibility and Post-Commit Protection
**Status:** Confirmed for v0.1  
**Domain:** Sales / Commitment Visibility  
**Primary Actor(s):** Sales Actor; Operations; Manager/Supervisor  
**Related BREQ:** BREQ-SALES-013, BREQ-SALES-014, BREQ-SALES-015  
**Related Business Rules:** BR-SALES-011, BR-SALES-016, BR-SHARED-007, BR-SHARED-008  
**Related Decisions:** FSD-D024  
**Priority:** Not independently inferred; source BREQ priorities remain authoritative.

**Purpose**  
نمایش context Commitment و جلوگیری از ordinary material overwrite پس از Commit.

**Trigger**  
Actor committed Sales Order را مشاهده یا material edit درخواست می‌کند.

**Preconditions**
- Sales Order = Committed.

**Inputs**
- Committed Sales Order

**Functional Behavior**
- Committed Customer/Product/Quantity/Price/Currency snapshot فوراً قابل مشاهده است.
- Material commitment data ordinary edit نمی‌شود.
- Fulfillment فقط از Effective Commitment معتبر ایجاد می‌شود.
- Current Master Data در صورت نمایش از snapshot تفکیک می‌شود.

**Validation & Business Constraints**
- Post-commit material modification بدون traceable future mechanism مجاز نیست.

**State / Lifecycle Effects**
- Committed باقی می‌ماند تا explicit final action.

**Outputs / Result**
- Historical committed context and execution eligibility.

**Failure Conditions / Business Reasons**
- Ordinary material edit؛ attempt to Fulfill non-committed order.

**Historical & Traceability Effects**
- Commitment snapshot مستقل از master change باقی می‌ماند.

**Acceptance Criteria**
- Given Product Master later changes When committed order viewed Then committed product context remains historical.
- Given material edit after commit Then reject شود.

#### FSPEC-SALES-009 — Preserve Customer Order to Sales Order Provenance
**Status:** Confirmed for v0.1  
**Domain:** Sales / Traceability  
**Primary Actor(s):** Sales Actor; Manager/Supervisor  
**Related BREQ:** BREQ-SALES-006, BREQ-SALES-009, BREQ-SALES-010, BREQ-SALES-015, BREQ-SALES-016, BREQ-SALES-017, BREQ-SALES-018  
**Related Business Rules:** BR-SALES-003, BR-SALES-015, BR-SALES-025, BR-SALES-026, BR-SALES-027, BR-SALES-028  
**Related Decisions:** FSD-D025, FSD-D027, FSD-D028  
**Priority:** Not independently inferred; source BREQ priorities remain authoritative.

**Purpose**  
حفظ provenance bidirectional Request→Commitment در derived path.

**Trigger**  
Actor source/derived object را مشاهده یا lifecycle بعدی رخ می‌دهد.

**Preconditions**
- Derived relation قبلاً به‌درستی ایجاد شده است.

**Inputs**
- Customer Order / Sales Order / lines

**Functional Behavior**
- CO↔derived SO bidirectionally traceable است.
- هر derived SO line به source CO line traceable است.
- Source line mapping پس از Commit immutable است.
- Cancelled derived SO همچنان max-one relation را consume می‌کند؛ source برای derive مجدد آزاد نمی‌شود.

**Validation & Business Constraints**
- No reassignment to different CO/line; no additional source later.

**State / Lifecycle Effects**
- No lifecycle effect itself.

**Outputs / Result**
- Business-visible provenance.

**Failure Conditions / Business Reasons**
- Attempt to remap source؛ derive second SO؛ source relationship loss.

**Historical & Traceability Effects**
- Provenance historical immutable است.

**Acceptance Criteria**
- Given derived SO cancelled When source CO viewed Then same cancelled SO traceable باشد و derive جدید reject شود.

#### FSPEC-SALES-010 — Accepted Customer Order Commitment Progress Visibility
**Status:** Confirmed for v0.1  
**Domain:** Sales / Visibility  
**Primary Actor(s):** Sales Actor; Manager/Supervisor  
**Related BREQ:** BREQ-SALES-018  
**Related Business Rules:** BR-SALES-001, BR-SALES-007  
**Related Decisions:** FSD-D026  
**Priority:** Not independently inferred; source BREQ priorities remain authoritative.

**Purpose**  
نمایش فاصله بین Customer Order Acceptance و Effective Commitment بدون ساخت lifecycle state جدید.

**Trigger**  
Actor Accepted Customer Order را بررسی می‌کند.

**Preconditions**
- Customer Order = Accepted.

**Inputs**
- Accepted Customer Order and related Sales Order if any

**Functional Behavior**
- حداقل situations زیر derive شوند: Accepted / No Sales Order؛ Accepted / Draft Sales Order؛ Accepted / Effective Commitment.
- این situations status جدید Customer Order نیستند.

**Validation & Business Constraints**
- Derived situation باید از actual related objects/facts بیاید.

**State / Lifecycle Effects**
- Customer Order remains Accepted.

**Outputs / Result**
- Commitment progress situation.

**Failure Conditions / Business Reasons**
- Broken provenance or inconsistent relation.

**Historical & Traceability Effects**
- Facts source حفظ می‌شوند؛ situation recomputed است.

**Acceptance Criteria**
- Given Accepted CO no SO Then Accepted/No SO visible.
- Given derived SO Committed Then Accepted/Effective Commitment visible.

### Domain: FUL

#### FSPEC-FUL-001 — Plan Physical Fulfillment from Effective Commitment

If the submission response is lost, the actor can read the original result. When the original payload is retained, the actor can explicitly confirm a retry of the same request. The actor can also explicitly close an unused request. An in-progress command is kept pending. A confirmed closure permits a new review against current capacity. It has no Fulfillment lifecycle or allocation effect. [Recovery decision](../decisions/BUG-002-B-Fulfillment-Command-Recovery.md)
**Status:** Confirmed for v0.1  
**Domain:** Fulfillment  
**Primary Actor(s):** Fulfillment / Operations Actor  
**Related BREQ:** BREQ-FUL-001, BREQ-FUL-002, BREQ-FUL-003, BREQ-FUL-004  
**Related Business Rules:** BR-FUL-001, BR-FUL-018, BR-FUL-012, BR-FUL-016, BR-FUL-002, BR-FUL-017, BR-FUL-004, BR-PROD-002  
**Related Decisions:** FSD-D029, FSD-D030  
**Priority:** Not independently inferred; source BREQ priorities remain authoritative.

**Purpose**  
برنامه‌ریزی اجرای all/part Effective Good Commitment بدون نیاز به موجودی لحظه‌ای.

**Trigger**  
Operations Actor برای remaining executable Good commitment Fulfillment ایجاد می‌کند.

**Preconditions**
- Sales Order = Committed و non-final؛ selected lines Good هستند؛ planning capacity کافی؛ Warehouse معتبر تعیین می‌شود.

**Inputs**
- Sales Order
- Selected Sales Order Lines
- Planned quantities
- Warehouse

**Functional Behavior**
- Fulfillment فقط به یک Sales Order تعلق دارد و حداقل یک line دارد.
- می‌تواند subset lines و partial quantities را پوشش دهد.
- Planning بدون stock کافی مجاز است.
- در هر Fulfillment یک SO line حداکثر یک Fulfillment line دارد.

**Validation & Business Constraints**
- Positive qty؛ same SO؛ Good only؛ open allocations + proposed qty <= Remaining Executable Commitment per line.

**State / Lifecycle Effects**
- Creates Fulfillment = Planned.

**Outputs / Result**
- Planned Fulfillment with Business Number, warehouse and line allocations.

**Failure Conditions / Business Reasons**
- Non-committed/final SO؛ Service line؛ overplanning؛ empty fulfillment؛ invalid warehouse/company.

**Historical & Traceability Effects**
- Source SO line provenance حفظ می‌شود.

**Acceptance Criteria**
- Given Remaining=100 When plan 30 Then Fulfillment Planned ایجاد شود حتی اگر stock کافی نیست.
- Given open allocations 80 and Remaining 100 When plan 30 Then reject شود.

#### FSPEC-FUL-002 — Maintain and Cancel Planned Fulfillment
**Status:** Confirmed for v0.1  
**Domain:** Fulfillment  
**Primary Actor(s):** Fulfillment / Operations Actor  
**Related BREQ:** BREQ-FUL-002, BREQ-FUL-003, BREQ-FUL-006, BREQ-FUL-007, BREQ-FUL-009, BREQ-FUL-010  
**Related Business Rules:** BR-FUL-007, BR-FUL-008, BR-FUL-009, BR-FUL-014, BR-FUL-015, BR-INV-007  
**Related Decisions:** FSD-D029, FSD-D031, FSD-D032  
**Priority:** Not independently inferred; source BREQ priorities remain authoritative.

**Purpose**  
نگهداری scope Planned Fulfillment و cancellation قبل از physical execution.

**Trigger**  
Actor Planned Fulfillment را edit/cancel می‌کند یا اولین Stock Departure رخ می‌دهد.

**Preconditions**
- Fulfillment موجود است.

**Inputs**
- Planned line allocations / cancel action

**Functional Behavior**
- قبل از first Stock Departure lines و quantities قابل add/edit/delete با revalidation هستند.
- اولین Stock Departure → In Progress و ordinary planned-scope edit پایان می‌یابد.
- Cancellation فقط قبل از Departure مجاز است.
- Cancelled quantity planning capacity را آزاد می‌کند اما Commitment را terminate نمی‌کند.
- Cancellation Active Reservations unused را release می‌کند.

**Validation & Business Constraints**
- All allocation caps revalidated after edits.
- Cancel after any Departure ممنوع.

**State / Lifecycle Effects**
- Planned → In Progress on first Departure؛ Planned → Cancelled on valid cancel. Cancelled/Completed final.

**Outputs / Result**
- Updated plan or cancelled Fulfillment with reason/actor/timestamp where applicable.

**Failure Conditions / Business Reasons**
- Edit after Departure؛ cancel after Departure؛ final fulfillment؛ resulting over-allocation.

**Historical & Traceability Effects**
- Executed facts immutable؛ cancellation historical remains traceable.

**Acceptance Criteria**
- Given Planned no Departure When Cancel Then state Cancelled and planning capacity freed.
- Given first Departure exists When edit quantity or Cancel Then reject شود.

#### FSPEC-FUL-003 — Multi-stage Partial Fulfillment Allocation
**Status:** Confirmed for v0.1  
**Domain:** Fulfillment / Partial Execution  
**Primary Actor(s):** Fulfillment / Operations Actor  
**Related BREQ:** BREQ-FUL-001, BREQ-FUL-002, BREQ-FUL-003, BREQ-FUL-008  
**Related Business Rules:** BR-FUL-012, BR-FUL-002, BR-FUL-017  
**Related Decisions:** FSD-D033, FSD-D034, FSD-D035, FSD-D036  
**Priority:** Not independently inferred; source BREQ priorities remain authoritative.

**Purpose**  
پشتیبانی از Partial Fulfillment رسمی در Sales Order level از طریق چند Fulfillment مستقل.

**Trigger**  
Operations Actor Fulfillment جدید یا allocation جدید برای remaining capacity ایجاد می‌کند.

**Preconditions**
- Effective Commitment و unallocated planning capacity وجود دارد.

**Inputs**
- Selected line quantities

**Functional Behavior**
- یک SO line می‌تواند هم‌زمان در چند Planned/In Progress Fulfillment باشد.
- Fulfillment می‌تواند arbitrary subset از Good lines و partial qty را پوشش دهد.
- Partial Fulfillment در SO level از چند Fulfillment حاصل می‌شود؛ یک Fulfillment در v0.1 حداکثر یک Successful Delivery برای کل scope خود دارد.
- Planning allocation Remaining Executable Commitment را کم نمی‌کند؛ فقط Currently Unallocated Planning Capacity را مصرف می‌کند.

**Validation & Business Constraints**
- Sum open allocations <= Remaining Executable Commitment per line.

**State / Lifecycle Effects**
- Each created fulfillment Planned; no new global partial status.

**Outputs / Result**
- Multiple independent fulfillment allocations.

**Failure Conditions / Business Reasons**
- Over-allocation at line level.

**Historical & Traceability Effects**
- Each allocation provenance/history independent.

**Acceptance Criteria**
- Given committed100 no delivery When allocations30+40 Then Remaining=100 and Unallocated=30.
- Given one fulfillment scope partial Then no requirement to include all SO lines.

#### FSPEC-FUL-004 — Partial Fulfillment Progress and Capacity Visibility
**Status:** Confirmed for v0.1  
**Domain:** Fulfillment / Visibility  
**Primary Actor(s):** Fulfillment/Operations Actor; Sales Actor; Manager/Supervisor  
**Related BREQ:** BREQ-FUL-006, BREQ-FUL-008  
**Related Business Rules:** BR-FUL-017, BR-SALES-032  
**Related Decisions:** FSD-D036  
**Priority:** Not independently inferred; source BREQ priorities remain authoritative.

**Purpose**  
نمایش هم‌زمان commitment outcome و planning capacity بدون conflation.

**Trigger**  
Actor progress Sales Order/Fulfillment را بررسی می‌کند.

**Preconditions**
- Effective Commitment exists.

**Inputs**
- Sales Order and related Fulfillments

**Functional Behavior**
- Committed، Delivered، Terminated، Remaining Executable، Open Fulfillment Allocations و Currently Unallocated Planning Capacity جدا نمایش/derive شوند.
- Planning allocation Delivered یا Terminated محسوب نمی‌شود.

**Validation & Business Constraints**
- Derived quantities نباید منفی یا contradictory شوند.

**State / Lifecycle Effects**
- No lifecycle effect.

**Outputs / Result**
- Progress/capacity information.

**Failure Conditions / Business Reasons**
- Inconsistent aggregates.

**Historical & Traceability Effects**
- Aggregate باید به source fulfillments/deliveries/terminations traceable باشد.

**Acceptance Criteria**
- Given committed100 allocations70 no delivery Then Remaining=100 and Unallocated=30 visible.

#### FSPEC-FUL-005 — Assign and Maintain Fulfillment Warehouse
**Status:** Confirmed for v0.1  
**Domain:** Fulfillment / Warehouse  
**Primary Actor(s):** Fulfillment / Operations Actor  
**Related BREQ:** BREQ-FUL-005, BREQ-FUL-006  
**Related Business Rules:** BR-FUL-005, BR-INV-009, BR-INV-012  
**Related Decisions:** FSD-D037, FSD-D039  
**Priority:** Not independently inferred; source BREQ priorities remain authoritative.

**Purpose**  
تعیین Warehouse واحد Physical Fulfillment و کنترل تغییر آن پیش از execution.

**Trigger**  
Fulfillment ایجاد می‌شود یا Warehouse change درخواست می‌شود.

**Preconditions**
- Physical Fulfillment؛ warehouse same Company.

**Inputs**
- Warehouse

**Functional Behavior**
- Warehouse از creation الزامی است.
- قبل از first Departure قابل تغییر است.
- اگر Active Reservation ناسازگار وجود دارد Change تا explicit Release آنها block می‌شود؛ change auto-release نمی‌کند.
- بعد از first Departure Warehouse immutable است.
- Warehouse change pre-departure traceable است.

**Validation & Business Constraints**
- Same Company؛ no active reservation in >1 warehouse؛ no change after departure.

**State / Lifecycle Effects**
- Warehouse change lifecycle state را عوض نمی‌کند.

**Outputs / Result**
- Current Warehouse and change history.

**Failure Conditions / Business Reasons**
- Cross-company warehouse؛ active incompatible reservations؛ departure exists؛ final fulfillment.

**Historical & Traceability Effects**
- Previous/new warehouse, actor/timestamp برای material change حفظ می‌شود.

**Acceptance Criteria**
- Given active reservation in Warehouse A When change to B Then block until reservation released.
- Given Departure exists When change Then reject.

#### FSPEC-FUL-006 — Capture and Protect Fulfillment Destination
**Status:** Confirmed for v0.1  
**Domain:** Fulfillment / Destination  
**Primary Actor(s):** Fulfillment / Operations Actor  
**Related BREQ:** BREQ-FUL-005, BREQ-FUL-006  
**Related Business Rules:** BR-FUL-011, BR-FUL-006, BR-FUL-013  
**Related Decisions:** FSD-D038, FSD-D040  
**Priority:** Not independently inferred; source BREQ priorities remain authoritative.

**Purpose**  
ثبت Destination transactional مستقل از Current Master Address و تثبیت آن قبل از departure.

**Trigger**  
Destination تعیین/تغییر می‌شود یا first Stock Departure درخواست می‌شود.

**Preconditions**
- Fulfillment Planned/In Progress as applicable.

**Inputs**
- Destination context
- Address snapshot

**Functional Behavior**
- Planned Fulfillment می‌تواند موقتاً Destination نداشته باشد.
- قبل از first Departure Destination و Address Snapshot الزامی است.
- Pre-departure destination change مجاز و traceable است.
- Current Customer/Party Address change نباید snapshot را تغییر دهد.
- After first Departure destination immutable است.
- Destination ≠ Warehouse/Location.

**Validation & Business Constraints**
- No departure without complete destination snapshot.
- No ordinary change after departure.

**State / Lifecycle Effects**
- Destination changes do not change lifecycle; first Departure handles In Progress.

**Outputs / Result**
- Current destination plus historical prior snapshots.

**Failure Conditions / Business Reasons**
- Missing destination at departure؛ change after departure.

**Historical & Traceability Effects**
- Previous/new snapshot + actor/timestamp retained.

**Acceptance Criteria**
- Given no Destination When first Departure requested Then block.
- Given customer master address later changes Then fulfillment destination remains historical snapshot.

### Domain: INV

#### FSPEC-INV-001 — Create, Consume and Release Stock Reservation
**Status:** Confirmed for v0.1  
**Domain:** Inventory / Reservation  
**Primary Actor(s):** Warehouse / Inventory Actor  
**Related BREQ:** BREQ-INV-003, BREQ-INV-004, BREQ-INV-005  
**Related Business Rules:** BR-INV-003, BR-INV-004, BR-INV-005, BR-INV-007, BR-INV-008, BR-INV-010, BR-INV-011, BR-INV-013  
**Related Decisions:** FSD-D041, FSD-D042, FSD-D044  
**Priority:** Not independently inferred; source BREQ priorities remain authoritative.

**Purpose**  
اختصاص Stock به Fulfillment بدون خروج فیزیکی و با lifecycle quantity-based قابل Trace.

**Trigger**  
Actor Reservation ایجاد/Release می‌کند یا Stock Departure آن را Consume می‌کند.

**Preconditions**
- Fulfillment valid؛ Good + same Warehouse؛ qty positive؛ on-hand and execution remainder constraints satisfied.

**Inputs**
- Good
- Warehouse
- Quantity
- Fulfillment

**Functional Behavior**
- Multiple reservations برای یک Good مجاز است.
- Reservation می‌تواند Planned یا In Progress remainder را پوشش دهد.
- Reservation On-hand را کاهش نمی‌دهد و Fulfillment را In Progress نمی‌کند.
- Consumption فقط با actual Departure رخ می‌دهد و partial است.
- Active remainder می‌تواند Released شود.
- Fulfillment cancel unused active remainder را releases.
- Completed Fulfillment active reservation ندارد.

**Validation & Business Constraints**
- Active Reserved <= Undeparted Fulfillment Quantity.
- Aggregate active reservation <= On-hand relevant context.
- No active reservations across >1 warehouse for same fulfillment.

**State / Lifecycle Effects**
- Reservation context: Active / Released / Consumed; partial consumption may require quantity substate representation.

**Outputs / Result**
- Original reserved, consumed, active remaining, released quantities and provenance.

**Failure Conditions / Business Reasons**
- Insufficient on-hand؛ exceeds undeparted remainder؛ warehouse mismatch؛ final fulfillment؛ release > active remainder.

**Historical & Traceability Effects**
- Consumed quantity cannot be rolled back via Release; all consumption/release facts traceable.

**Acceptance Criteria**
- Given fulfillment100 departed40 When reserve70 Then reject; reserve50 may succeed if stock adequate.
- Given reservation50 consumed20 When release remainder Then only30 released and20 remains historical consumed.

#### FSPEC-INV-002 — Reservation Policy and Stock Situation Visibility
**Status:** Confirmed for v0.1  
**Domain:** Inventory / Reservation Policy  
**Primary Actor(s):** Warehouse / Inventory Actor; Fulfillment / Operations Actor  
**Related BREQ:** BREQ-INV-001, BREQ-INV-002, BREQ-INV-004  
**Related Business Rules:** BR-INV-001, BR-INV-002, BR-INV-003, BR-INV-004  
**Related Decisions:** FSD-D043, FSD-D045  
**Priority:** Not independently inferred; source BREQ priorities remain authoritative.

**Purpose**  
اعمال Policy Optional/Required در مرز Departure و نمایش quantities لازم برای تصمیم‌گیری.

**Trigger**  
Actor stock situation یا departure eligibility را بررسی می‌کند.

**Preconditions**
- Fulfillment exists.

**Inputs**
- Current reservation policy
- Stock quantities

**Functional Behavior**
- Planning بدون Reservation/Stock کافی مجاز است.
- Policy Optional: نبود Reservation به‌تنهایی departure را block نمی‌کند.
- Policy Required: departure quantity باید Reservation coverage معتبر داشته باشد.
- اگر Reservation وجود دارد، execution باید با آن سازگار باشد.
- در Optional، departure می‌تواند از reserved amount بیشتر باشد؛ reserved portion باید consume شود و remainder unreserved می‌تواند depart شود اگر سایر constraints برقرارند.

**Validation & Business Constraints**
- On-hand nonnegative؛ policy cannot break warehouse/quantity/history constraints.

**State / Lifecycle Effects**
- No lifecycle effect.

**Outputs / Result**
- On-hand, active reserved, consumed, released, undeparted and unreserved-undeparted visibility.

**Failure Conditions / Business Reasons**
- Required policy with insufficient reservation؛ insufficient on-hand؛ inconsistent warehouse/reservation.

**Historical & Traceability Effects**
- Policy application at action time traceable through config history.

**Acceptance Criteria**
- Given Required no reservation When depart Then block.
- Given Optional active reservation30 and depart50 Then 30 may consume reservation and20 unreserved depart if valid.

#### FSPEC-INV-003 — Record Physical Stock Departure
**Status:** Confirmed for v0.1  
**Domain:** Inventory / Physical Execution  
**Primary Actor(s):** Warehouse / Inventory Actor  
**Related BREQ:** BREQ-INV-006, BREQ-INV-007, BREQ-INV-008, BREQ-INV-009  
**Related Business Rules:** BR-INV-001, BR-INV-002, BR-INV-006, BR-INV-008, BR-DEL-003, BR-DEL-004  
**Related Decisions:** FSD-D045, FSD-D046, FSD-D047, FSD-D048, FSD-D085, FSD-D088  
**Priority:** Not independently inferred; source BREQ priorities remain authoritative.

**Purpose**  
ثبت خروج واقعی Stock به‌عنوان Business Fact مستقل از Reservation، Shipment و Delivery.

**Trigger**  
Warehouse Actor departure quantity را برای Fulfillment Line ثبت می‌کند.

**Preconditions**
- Executable Fulfillment؛ same Warehouse؛ destination ready؛ qty positive؛ on-hand sufficient؛ line cap valid؛ reservation policy satisfied.

**Inputs**
- Fulfillment Line / Good
- Departure Quantity
- Warehouse
- Reservation consumption mapping if any
- Occurrence time

**Functional Behavior**
- Departure Fact، On-hand decrease، reservation consumption و Fulfillment lifecycle effect باید یک Business Result سازگار باشند.
- Partial departures مجازند.
- Exact mapping quantity→reservation(s) در صورت مصرف حفظ می‌شود؛ selection algorithm FIFO/LIFO تعریف نمی‌شود.
- اولین departure Fulfillment را In Progress می‌کند.
- Departure Delivered quantity یا Shipment ایجاد نمی‌کند.

**Validation & Business Constraints**
- Cumulative Departed per line <= Fulfillment Line Quantity.
- On-hand never negative.
- Required policy coverage complete; Optional policy permits unreserved remainder.
- Line surplus cannot offset another line.

**State / Lifecycle Effects**
- First successful Departure: Planned→In Progress; subsequent departures remain In Progress.

**Outputs / Result**
- Immutable Departure fact, reduced on-hand, reservation consumption mapping, cumulative/remaining departure.

**Failure Conditions / Business Reasons**
- Insufficient stock؛ line over-departure؛ warehouse/destination invalid؛ required reservation insufficient؛ final fulfillment؛ inconsistent reservation mapping.

**Historical & Traceability Effects**
- Departure Fact material fields immutable; Stock Reversal/Correction deferred. Actor/timestamp/occurrence time preserved.

**Acceptance Criteria**
- Given line100 departed60 When depart50 Then reject.
- Given first valid departure When recorded Then fulfillment In Progress.
- Given failed prerequisite Then no successful partial departure fact created.

The G12 workspace can calculate an advisory maximum from authorized remaining allocation, physical stock, current policy and active reservations on the same product and warehouse. Review displays expected stock, allocation and reservation changes. Confirmation revalidates all prerequisites in the material transaction. The occurrence must carry an explicit offset and be at or before server time when newly recorded. A lost response can be reconciled by replaying the original outcome or explicitly closing an unused key. [Candidate workspace decision](../decisions/INV-04-Physical-Departure-Workspace.md)

#### FSPEC-INV-004 — Physical Departure Progress and Historical Visibility
**Status:** Confirmed for v0.1  
**Domain:** Inventory / Visibility  
**Primary Actor(s):** Warehouse/Inventory Actor; Operations; Sales; Manager/Supervisor  
**Related BREQ:** BREQ-INV-005, BREQ-INV-008, BREQ-INV-009  
**Related Business Rules:** BR-INV-006, BR-INV-008, BR-SHARED-002  
**Related Decisions:** FSD-D046, FSD-D048  
**Priority:** Not independently inferred; source BREQ priorities remain authoritative.

**Purpose**  
نمایش physical execution و provenance بدون conflation با Delivery.

**Trigger**  
Actor Fulfillment/line departure history را بررسی می‌کند.

**Preconditions**
- Departure facts may exist.

**Inputs**
- Fulfillment / Fulfillment Line

**Functional Behavior**
- Fulfillment qty، cumulative departed، remaining undeparted و individual departure facts قابل مشاهده/derive باشند.
- Reservation consumption mapping هر departure در صورت وجود قابل Trace باشد.
- not yet departed / partially departed / fully departed صرفاً derived situations هستند.

**Validation & Business Constraints**
- Cumulative values from facts; no manual execution status.

**State / Lifecycle Effects**
- Full departure به‌تنهایی Fulfillment Completed نمی‌کند.

**Outputs / Result**
- Execution progress with historical facts.

**Failure Conditions / Business Reasons**
- Aggregate inconsistent with facts.

**Historical & Traceability Effects**
- All departures immutable and traceable by actor/time/warehouse.

**Acceptance Criteria**
- Given departures20+30+10 on qty100 Then cumulative60 remaining40 and all facts traceable.
- Given full departed but no Delivery Then Fulfillment remains In Progress.

### Domain: SHIP

#### FSPEC-SHIP-001 — Record Minimal Actual Shipment
**Status:** Confirmed for v0.1  
**Domain:** Shipment / Logistics  
**Primary Actor(s):** Delivery-related Actor / relevant Operations Actor  
**Related BREQ:** BREQ-SHIP-001, BREQ-SHIP-002  
**Related Business Rules:** BR-SHIP-001, BR-SHIP-003  
**Related Decisions:** FSD-D049, FSD-D050, FSD-D051  
**Priority:** Not independently inferred; source BREQ priorities remain authoritative.

**Purpose**  
ثبت حداقلی actual movement پس از Full Stock Departure بدون detailed Shipment lifecycle.

**Trigger**  
Actor actual shipment را ثبت می‌کند.

**Preconditions**
- Physical Fulfillment fully departed؛ non-final؛ no existing Shipment.

**Inputs**
- Fulfillment
- Actual movement context
- Optional carrier/tracking/route

**Functional Behavior**
- Shipment فقط بعد از full departure کل Fulfillment در v0.1 ایجاد می‌شود.
- هر Fulfillment حداکثر یک Shipment دارد.
- Carrier/Tracking/Route optional هستند.
- Shipment material context ordinary edit نمی‌شود.
- Shipment Delivery یا Completion نیست.

**Validation & Business Constraints**
- No shipment on partial departure; no duplicate shipment.

**State / Lifecycle Effects**
- No Fulfillment lifecycle transition; remains In Progress.

**Outputs / Result**
- Shipment identity, Fulfillment, occurrence context, actor/time.

**Failure Conditions / Business Reasons**
- Not fully departed؛ shipment already exists؛ final fulfillment.

**Historical & Traceability Effects**
- Shipment actual movement fact historical؛ correction lifecycle deferred.

**Acceptance Criteria**
- Given departed70/100 When Shipment requested Then reject.
- Given full departed no shipment When record actual movement Then Shipment succeeds even without carrier/tracking.

#### FSPEC-SHIP-002 — Support Shipment-optional Delivery Flow
**Status:** Confirmed for v0.1  
**Domain:** Shipment / Fulfillment  
**Primary Actor(s):** Operations Actor; Delivery-related Actor  
**Related BREQ:** BREQ-SHIP-003, BREQ-SHIP-004  
**Related Business Rules:** BR-SHIP-002, BR-SHIP-003, BR-DEL-004  
**Related Decisions:** FSD-D052, FSD-D086  
**Priority:** Not independently inferred; source BREQ priorities remain authoritative.

**Purpose**  
حفظ optional بودن Shipment و پشتیبانی Direct Pickup/Direct Delivery.

**Trigger**  
Fulfillment full departed برای مرحله delivery بررسی می‌شود.

**Preconditions**
- Full Stock Departure complete.

**Inputs**
- Fulfillment and optional Shipment

**Functional Behavior**
- Successful Delivery بدون Shipment مجاز است.
- هیچ Shipment placeholder ساخته نمی‌شود.
- اگر Shipment وجود دارد، همچنان outcome Delivery مستقل لازم است.
- Shipment Delivered quantity یا Completed state ایجاد نمی‌کند.

**Validation & Business Constraints**
- Only Stock Departure is physical prerequisite; Shipment optional.

**State / Lifecycle Effects**
- No lifecycle effect from Shipment.

**Outputs / Result**
- Valid execution path with or without shipment.

**Failure Conditions / Business Reasons**
- Absence of Shipment is never failure condition by itself.

**Historical & Traceability Effects**
- Optional-path provenance reflects actual facts only.

**Acceptance Criteria**
- Given full departure no shipment When delivery eligibility checked Then absence of Shipment does not block.
- Given Shipment exists no Delivery Then Fulfillment remains In Progress.

### Domain: DEL

#### FSPEC-DEL-001 — Record Successful Physical Delivery

**Checkpoint workspace binding.** The actor reviews current departure and destination facts and provides the actual receiver and local occurrence. Documentary material derives from the protected destination and the authoritative Delivery fact. Review performs no write. The submitted command revalidates under the existing owner transaction. [FUL-10 Successful Delivery Workspace](../decisions/FUL-10-Successful-Delivery-Workspace.md)
**Status:** Confirmed for v0.1  
**Domain:** Delivery  
**Primary Actor(s):** Delivery-related Actor  
**Related BREQ:** BREQ-DEL-001, BREQ-DEL-002, BREQ-DEL-003, BREQ-DEL-004, BREQ-DEL-005  
**Related Business Rules:** BR-DEL-001, BR-DEL-002, BR-DEL-003, BR-DEL-004, BR-DEL-005, BR-DEL-006, BR-DEL-007, BR-DEL-009, BR-DEL-010  
**Related Decisions:** FSD-D053, FSD-D054, FSD-D055, FSD-D056  
**Priority:** Not independently inferred; source BREQ priorities remain authoritative.

**Purpose**  
ثبت تحویل موفق Physical Fulfillment به Actual Receiver و ایجاد Fulfillment outcome قطعی.

**Trigger**  
Delivery-related Actor successful delivery را ثبت می‌کند.

**Preconditions**
- Fulfillment In Progress؛ all lines fully departed؛ no existing Delivery؛ receiver context non-empty؛ Delivery Document outcome possible؛ configured prerequisites satisfied.

**Inputs**
- Fulfillment
- Actual Receiver Context
- Delivery occurrence context
- Document information

**Functional Behavior**
- Delivered quantity از final Fulfillment Line quantities derive می‌شود و Actor quantity جداگانه وارد نمی‌کند.
- Partial Delivery داخل یک Fulfillment واحد در v0.1 ایجاد نمی‌شود.
- Shipment prerequisite نیست.
- Successful Delivery باید هم‌زمان business-consistent با required Delivery Document و completion/fulfilled-quantity effects باشد.
- Second delivery rejected.

**Validation & Business Constraints**
- Full corresponding departure required; receiver context required; max one Delivery per Fulfillment.

**State / Lifecycle Effects**
- In Progress → Completed (final).

**Outputs / Result**
- Delivery fact, Delivery Document, fulfilled quantities, completed Fulfillment, actor/time/receiver context.

**Failure Conditions / Business Reasons**
- Not fully departed؛ existing delivery/completed fulfillment؛ missing receiver؛ invalid document outcome؛ unmet workflow prerequisite.

**Historical & Traceability Effects**
- Delivery material facts immutable; receiver/destination historical context retained; reversal/returns deferred.

**Acceptance Criteria**
- Given full departed no Shipment When successful delivery recorded Then succeeds and Fulfillment Completed.
- Given partial departed When delivery requested Then reject.
- Given Delivery already exists When second requested Then reject.

#### FSPEC-DEL-002 — Delivery Outcome and Fulfilled Quantity Visibility

**Checkpoint workspace binding.** Completed Fulfillment reads expose recorded Delivery, actual quantities, current Sales commitment effects and the typed Delivery Document reference. Preview quantities are labeled as predictions. [FUL-10 Successful Delivery Workspace](../decisions/FUL-10-Successful-Delivery-Workspace.md)
**Status:** Confirmed for v0.1  
**Domain:** Delivery / Sales Visibility  
**Primary Actor(s):** Sales Actor; Operations; Delivery Actor; Manager/Supervisor  
**Related BREQ:** BREQ-DEL-004, BREQ-DEL-005, BREQ-DEL-006  
**Related Business Rules:** BR-DEL-001, BR-DEL-009, BR-SALES-017, BR-SALES-018, BR-SALES-035  
**Related Decisions:** FSD-D054, FSD-D056  
**Priority:** Not independently inferred; source BREQ priorities remain authoritative.

**Purpose**  
نمایش outcome واقعی execution و fulfilled quantity فقط از Successful Delivery Facts.

**Trigger**  
Actor fulfillment/order delivery progress را بررسی می‌کند.

**Preconditions**
- Related delivery/fulfillment facts exist or not.

**Inputs**
- Sales Order / Fulfillments / Deliveries

**Functional Behavior**
- Successfully Delivered Quantity = sum Successful Delivery quantities.
- Stock Departure و Shipment fulfilled quantity نیستند.
- Completed Fulfillment به Delivery خود traceable است.
- Receiver Context و Delivery Document historical قابل فهم‌اند.
- Master changes historical receiver را overwrite نمی‌کنند.

**Validation & Business Constraints**
- Delivered quantity cannot exceed commitment.

**State / Lifecycle Effects**
- No lifecycle effect; derived visibility.

**Outputs / Result**
- Delivered/remaining outcome by line and fulfillment.

**Failure Conditions / Business Reasons**
- Contradictory aggregates.

**Historical & Traceability Effects**
- Delivery history remains source of truth.

**Acceptance Criteria**
- Given deliveries30+20 on committed100 Then delivered50.
- Given another fulfillment only shipped Then it contributes zero delivered.

### Domain: SALES

#### FSPEC-SALES-011 — Derive Remaining Commitment and Good Line Fulfillment Status
**Status:** Confirmed for v0.1  
**Domain:** Sales / Commitment Resolution  
**Primary Actor(s):** Sales Actor; Manager/Supervisor  
**Related BREQ:** BREQ-SALES-019, BREQ-SALES-020  
**Related Business Rules:** BR-SALES-032, BR-SALES-019, BR-SALES-017, BR-SALES-018  
**Related Decisions:** FSD-D057, FSD-D036  
**Priority:** Not independently inferred; source BREQ priorities remain authoritative.

**Purpose**  
محاسبه مقدار قابل execution و fulfillment status هر Good line از Facts واقعی.

**Trigger**  
Actor progress/remaining یک committed line را بررسی می‌کند.

**Preconditions**
- Effective Commitment exists.

**Inputs**
- Committed/Delivered/Terminated facts

**Functional Behavior**
- Remaining = Committed − Successfully Delivered − Explicitly Terminated.
- Planning allocations Remaining را کم نمی‌کنند.
- Line fulfillment status فقط از Delivered مشتق می‌شود: Not Fulfilled / Partially Fulfilled / Fulfilled.
- Termination نمی‌تواند Line را Fulfilled کند.

**Validation & Business Constraints**
- Delivered+Terminated <= Committed; compatible UoM.

**State / Lifecycle Effects**
- No lifecycle effect; derived.

**Outputs / Result**
- Committed, Delivered, Terminated, Remaining, fulfillment status.

**Failure Conditions / Business Reasons**
- Negative remaining / contradictory quantities.

**Historical & Traceability Effects**
- All components trace to immutable facts.

**Acceptance Criteria**
- Given committed100 delivered30 terminated20 Then remaining50 and status Partially Fulfilled.
- Given delivered0 terminated100 Then remaining0 but status Not Fulfilled.

#### FSPEC-SALES-012 — Explicitly Terminate Remaining Commitment
**Status:** Confirmed for v0.1  
**Domain:** Sales / Commitment Resolution  
**Primary Actor(s):** Sales Actor  
**Related BREQ:** BREQ-SALES-023, BREQ-SALES-025  
**Related Business Rules:** BR-SALES-032, BR-SALES-033, BR-SALES-034, BR-SALES-019  
**Related Decisions:** FSD-D057, FSD-D058, FSD-D059, FSD-D060  
**Priority:** Not independently inferred; source BREQ priorities remain authoritative.

**Purpose**  
خاتمه صریح quantity از Remaining Commitment بدون fake Fulfillment/Delivery.

**Trigger**  
Sales Actor line+quantity را Terminate می‌کند.

**Preconditions**
- Sales Order Committed/non-final؛ qty positive؛ qty <= Currently Terminable; mandatory reason; configured prerequisites satisfied.

**Inputs**
- Sales Order Line
- Termination Quantity
- Business Reason

**Functional Behavior**
- Termination line-level و partial/full است.
- Currently Terminable = Remaining Executable − Open Fulfillment Allocations.
- Planned/In Progress allocations protected هستند.
- Termination increases Explicitly Terminated, not Delivered; no stock/reservation effect; no auto-close.
- Fact final and ordinary reversal/reinstatement unavailable.

**Validation & Business Constraints**
- No termination of active execution; same UoM; qty positive; reason required.

**State / Lifecycle Effects**
- Sales Order remains Committed until explicit final action.

**Outputs / Result**
- Termination fact with line, qty, UoM, reason, actor/timestamp and updated remaining.

**Failure Conditions / Business Reasons**
- Qty > terminable؛ active execution overlap؛ final order؛ missing reason؛ unmet workflow prerequisite.

**Historical & Traceability Effects**
- Termination immutable; correction/reinstatement deferred.

**Acceptance Criteria**
- Given remaining70 open allocations30 Then terminable40; terminate35 succeeds and terminate50 fails.
- Given successful termination When ordinary reversal requested Then reject.

#### FSPEC-SALES-013 — Cancel Effective Sales Commitment
**Status:** Confirmed for v0.1  
**Domain:** Sales / Finalization  
**Primary Actor(s):** Sales Actor  
**Related BREQ:** BREQ-SALES-022, BREQ-SALES-024, BREQ-SALES-025  
**Related Business Rules:** BR-SALES-005, BR-SALES-008, BR-SALES-020, BR-SALES-029, BR-SALES-037, BR-SALES-032, BR-SALES-033  
**Related Decisions:** FSD-D061, FSD-D062, FSD-D063, FSD-D064  
**Priority:** Not independently inferred; source BREQ priorities remain authoritative.

**Purpose**  
خاتمه نهایی Effective Commitment بدون Successful Delivery، با termination remaining commitment.

**Trigger**  
Sales Actor Cancel Action را روی Committed Sales Order انجام می‌دهد.

**Preconditions**
- Committed؛ no Successful Delivery؛ no open Planned/In Progress Fulfillment؛ mandatory reason؛ workflow prerequisites satisfied.

**Inputs**
- Sales Order
- Cancellation Reason

**Functional Behavior**
- Cancellation eligibility action-time validate می‌شود.
- تمام remaining Good commitment به Termination Facts با cancellation source/context تبدیل می‌شود تا Remaining=0.
- Cancellation fulfilled quantity ایجاد نمی‌کند.
- Draft cancellation در این FSPEC تعریف نمی‌شود.
- Cancelled final است و actionهای execution/resolution بعدی رد می‌شوند.

**Validation & Business Constraints**
- Any delivery blocks cancellation; open fulfillment blocks; final order blocks; reason required.

**State / Lifecycle Effects**
- Committed → Cancelled (final).

**Outputs / Result**
- Cancellation fact + termination facts + zero remaining Good commitment.

**Failure Conditions / Business Reasons**
- Draft order؛ successful delivery exists؛ open fulfillment؛ already final؛ missing reason.

**Historical & Traceability Effects**
- Cancellation and termination provenance retained; prior facts unchanged.

**Acceptance Criteria**
- Given no delivery/open fulfillment When Cancel with reason Then remaining terminated and state Cancelled.
- Given any successful delivery When Cancel Then reject.

#### FSPEC-SALES-014 — Close Resolved Sales Order
**Status:** Confirmed for v0.1  
**Domain:** Sales / Finalization  
**Primary Actor(s):** Sales Actor  
**Related BREQ:** BREQ-SALES-024, BREQ-SALES-026  
**Related Business Rules:** BR-SALES-020, BR-SALES-030, BR-SALES-031, BR-SALES-037, BR-SALES-021  
**Related Decisions:** FSD-D064  
**Priority:** Not independently inferred; source BREQ priorities remain authoritative.

**Purpose**  
ثبت پایان نهایی Sales Order پس از resolve شدن Commitment/execution، با Business Action صریح.

**Trigger**  
Sales Actor Closure Action را انجام می‌دهد.

**Preconditions**
- Committed/non-final؛ no open Fulfillment؛ applicable commitments resolved; workflow prerequisites satisfied.

**Inputs**
- Sales Order

**Functional Behavior**
- Full Delivery یا Partial Delivery + Explicit Termination می‌تواند eligibility ایجاد کند.
- Remaining=0 به‌تنهایی auto-close نمی‌کند؛ Actor باید explicit Close کند.
- Open Fulfillment blocks.
- Mixed Good+Service full closure تا Service semantics قابل استنتاج نیست.

**Validation & Business Constraints**
- No remaining executable Good commitment; no open execution; service unresolved blocks if applicable.

**State / Lifecycle Effects**
- Committed → Closed (final).

**Outputs / Result**
- Closed Sales Order and closure attribution.

**Failure Conditions / Business Reasons**
- Remaining >0؛ open fulfillment؛ unresolved service; already final; unmet prerequisite.

**Historical & Traceability Effects**
- Closure does not alter delivery/termination facts.

**Acceptance Criteria**
- Given full delivery no open fulfillment Then eligible but still Committed until Close action.
- Given partial delivery + termination resolves all Then eligible for Close.

#### FSPEC-SALES-015 — Sales Order Progress and Finalization Eligibility Visibility
**Status:** Confirmed for v0.1  
**Domain:** Sales / Visibility  
**Primary Actor(s):** Sales Actor; Manager/Supervisor  
**Related BREQ:** BREQ-SALES-021, BREQ-SALES-024, BREQ-SALES-026  
**Related Business Rules:** BR-SALES-018, BR-SALES-035, BR-SALES-037  
**Related Decisions:** FSD-D061, FSD-D064, FSD-D080  
**Priority:** Not independently inferred; source BREQ priorities remain authoritative.

**Purpose**  
نمایش progress و eligibility Cancellation/Closure با حفظ semantic distinctions.

**Trigger**  
Actor Sales Order را بررسی می‌کند.

**Preconditions**
- Sales Order exists.

**Inputs**
- Sales Order and related facts

**Functional Behavior**
- Committed, Delivered, Terminated, Remaining, open Fulfillments, physical progress و final-state eligibility جدا قابل تشخیص‌اند.
- Cancelled ≠ Closed؛ Closure Eligible ≠ Closed؛ Full Delivery ≠ automatic Closure؛ Resolved ≠ Fulfilled.

**Validation & Business Constraints**
- Derived eligibility from current facts; no manual finalization status.

**State / Lifecycle Effects**
- No lifecycle effect.

**Outputs / Result**
- Progress, cancellation eligibility, closure eligibility, final state.

**Failure Conditions / Business Reasons**
- Inconsistent derived facts.

**Historical & Traceability Effects**
- All derived conditions trace to underlying facts.

**Acceptance Criteria**
- Given full delivery before close Then Eligible for Closure visible but state not Closed.
- Given no delivery/open fulfillment Then Cancellation eligibility may be visible while state remains Committed.

### Domain: DOC

#### FSPEC-DOC-001 — Preserve Operational Business Identification Across Domains
**Status:** Confirmed for v0.1  
**Domain:** Documents / Identification  
**Primary Actor(s):** All relevant operational actors  
**Related BREQ:** BREQ-DOC-001, BREQ-DOC-002  
**Related Business Rules:** BR-SHARED-003, BR-SHARED-004, BR-SHARED-005, BR-SHARED-011, BR-SHARED-013  
**Related Decisions:** FSD-D065  
**Priority:** Not independently inferred; source BREQ priorities remain authoritative.

**Purpose**  
حفظ identification عملیاتی پایدار در cross-domain references.

**Trigger**  
Actor object را reference/search/trace می‌کند.

**Preconditions**
- Business-numbered object exists.

**Inputs**
- Object Type
- Business Number

**Functional Behavior**
- Cross-domain reference Object Type + Number را قابل تشخیص نگه می‌دارد.
- Same Number across types allowed.
- No global process number.
- Closed/Cancelled number historical valid remains.

**Validation & Business Constraints**
- Uniqueness per Company+Type; no reuse invalid.

**State / Lifecycle Effects**
- No lifecycle effect.

**Outputs / Result**
- Operationally unambiguous references.

**Failure Conditions / Business Reasons**
- Ambiguous or reused number within scope.

**Historical & Traceability Effects**
- Referenced number stable.

**Acceptance Criteria**
- Given same number in SO/Fulfillment Then type disambiguates.
- Given Cancelled object Then number still traceable.

#### FSPEC-DOC-002 — Create and Trace Delivery Document with Successful Delivery

The checkpoint creates the document from the same historical receiver, occurrence, actor, destination and line facts as Successful Delivery. The Fulfillment owner issues its Business Number inside the same transaction. [FUL-10 workspace decision](../decisions/FUL-10-Successful-Delivery-Workspace.md)
**Status:** Confirmed for v0.1  
**Domain:** Documents / Delivery  
**Primary Actor(s):** Delivery-related Actor  
**Related BREQ:** BREQ-DOC-001, BREQ-DOC-004  
**Related Business Rules:** BR-DEL-005, BR-DEL-007, BR-SHARED-012  
**Related Decisions:** FSD-D055, FSD-D066, FSD-D067  
**Priority:** Not independently inferred; source BREQ priorities remain authoritative.

**Purpose**  
ایجاد Delivery Document به‌عنوان سند همان Delivery Fact بدون منبع حقیقت متناقض.

**Trigger**  
Successful Delivery business result ایجاد می‌شود.

**Preconditions**
- Delivery eligibility satisfied.

**Inputs**
- Delivery / document information

**Functional Behavior**
- هر Delivery دقیقاً Delivery Document متناظر دارد.
- Document همراه همان business result ایجاد و از ابتدا به همان Delivery مرتبط است؛ pre-created orphan document نداریم.
- Business-critical quantities/receiver/destination/provenance باید با Delivery/Fulfillment consistent باشد.
- Document Business Number دارد.

**Validation & Business Constraints**
- No inconsistent material data; one document exactly one Delivery in scope.

**State / Lifecycle Effects**
- Document creation does not create separate delivery lifecycle.

**Outputs / Result**
- Delivery Document + bidirectional trace to Delivery.

**Failure Conditions / Business Reasons**
- Missing/invalid document؛ mismatched quantities/context.

**Historical & Traceability Effects**
- Document historical provenance fixed.

**Acceptance Criteria**
- Given delivered20 When document quantity25 attempted Then reject.
- Given successful delivery Then exactly one corresponding Delivery Document exists.

#### FSPEC-DOC-003 — Keep Document State Independent from Historical Business Facts
**Status:** Confirmed for v0.1  
**Domain:** Documents / Historical Integrity  
**Primary Actor(s):** Relevant operational actors; Manager/Supervisor  
**Related BREQ:** BREQ-DOC-003, BREQ-DOC-004  
**Related Business Rules:** BR-DEL-008, BR-SHARED-002  
**Related Decisions:** FSD-D068  
**Priority:** Not independently inferred; source BREQ priorities remain authoritative.

**Purpose**  
جلوگیری از بازنویسی Delivery Fact توسط lifecycle آینده Document.

**Trigger**  
Document state/workflow changes or history viewed.

**Preconditions**
- Delivery Document exists.

**Inputs**
- Delivery Document

**Functional Behavior**
- Delivery و Document مفاهیم مستقل‌اند.
- No generic Draft/Issued/Void lifecycle invented in v0.1.
- Future document state changes cannot silently create/delete/rollback Delivery or fulfilled quantity.
- Shipment/Stock Departure mandatory documents not invented.

**Validation & Business Constraints**
- Document workflow cannot rewrite business fact.

**State / Lifecycle Effects**
- No business lifecycle effect unless future explicit mechanism specified.

**Outputs / Result**
- Document traceability without business-fact mutation.

**Failure Conditions / Business Reasons**
- Attempt to use document state as delivery reversal.

**Historical & Traceability Effects**
- Original Delivery Fact preserved; document lifecycle deferred.

**Acceptance Criteria**
- Given delivery+document exist When document workflow later changes Then Delivery remains historical unchanged.

### Domain: WF

#### FSPEC-WF-001 — Apply Configured Workflow / Approval Preconditions
**Status:** Confirmed for v0.1  
**Domain:** Workflow / Shared  
**Primary Actor(s):** Relevant Business Actor; Manager/Supervisor  
**Related BREQ:** BREQ-WF-001, BREQ-WF-002, BREQ-WF-004  
**Related Business Rules:** BR-WF-001, BR-WF-002  
**Related Decisions:** FSD-D069, FSD-D072  
**Priority:** Not independently inferred; source BREQ priorities remain authoritative.

**Purpose**  
اعمال Workflow/Approval به‌عنوان optional configurable prerequisite نه Business Action.

**Trigger**  
Business Action با CP-02 applicable درخواست می‌شود.

**Preconditions**
- Current configuration available.

**Inputs**
- Business object/action context
- Current prerequisites

**Functional Behavior**
- اگر prerequisite configured نیست، Approval نبودنش block نمی‌کند.
- اگر چند prerequisite required هستند همه باید satisfy شوند.
- Approval فقط prerequisite را satisfy می‌کند و Action را خودکار اجرا نمی‌کند.
- Material Context change approval قبلی را برای context جدید نامعتبر می‌کند.
- Business Status و Workflow Status مستقل‌اند.

**Validation & Business Constraints**
- Action-time prerequisite evaluation; no bypass by one approval.

**State / Lifecycle Effects**
- No business lifecycle transition by workflow alone.

**Outputs / Result**
- Eligibility and outstanding prerequisite visibility.

**Failure Conditions / Business Reasons**
- Missing/rejected/revoked/context-stale prerequisite.

**Historical & Traceability Effects**
- Historical approvals retained separately.

**Acceptance Criteria**
- Given no configured approval When business rules otherwise valid Then Action not blocked.
- Given two required and one satisfied Then Action blocked.

#### FSPEC-WF-002 — Record and Evaluate Approval Decisions
**Status:** Confirmed for v0.1  
**Domain:** Workflow / Approval  
**Primary Actor(s):** Authorized Approval Actor; Relevant Business Actor  
**Related BREQ:** BREQ-WF-003, BREQ-WF-004  
**Related Business Rules:** BR-WF-001, BR-WF-002, BR-APP-001  
**Related Decisions:** FSD-D069, FSD-D070, FSD-D071  
**Priority:** Not independently inferred; source BREQ priorities remain authoritative.

**Purpose**  
ثبت Approval Decision مستقل و قابل Trace برای Business Object/Action/Context.

**Trigger**  
Approval decision ثبت یا business action eligibility evaluate می‌شود.

**Preconditions**
- Approval prerequisite/config context applicable است.

**Inputs**
- Business Object
- Business Action
- Material Context
- Decision

**Functional Behavior**
- Approval positive prerequisite satisfy می‌کند، نه Action.
- Rejected فقط Action وابسته را block می‌کند و lifecycle final نمی‌کند.
- پس از context correction Approval attempt جدید مجاز و history قبلی حفظ است.
- Revocation قبل از Action eligibility را از بین می‌برد.
- Authorization model detailed deferred.

**Validation & Business Constraints**
- Approval must trace object/action/context/actor/time.

**State / Lifecycle Effects**
- No business lifecycle transition from decision alone.

**Outputs / Result**
- Approval decision history and current applicability.

**Failure Conditions / Business Reasons**
- Rejected/revoked/stale approval برای required action.

**Historical & Traceability Effects**
- Approval attempts immutable history; no overwrite.

**Acceptance Criteria**
- Given approval rejected Then business status unchanged and action blocked.
- Given context corrected Then new approval attempt allowed and old rejection remains historical.

#### FSPEC-WF-003 — Preserve Business Facts from Workflow Changes
**Status:** Confirmed for v0.1  
**Domain:** Workflow / Historical Integrity  
**Primary Actor(s):** Relevant actors; Manager/Supervisor  
**Related BREQ:** BREQ-WF-005  
**Related Business Rules:** BR-WF-003, BR-APP-001  
**Related Decisions:** FSD-D071  
**Priority:** Not independently inferred; source BREQ priorities remain authoritative.

**Purpose**  
حفظ Facts قبلاً واقع‌شده در برابر reset/delete/revocation Workflow/Approval.

**Trigger**  
Workflow/approval بعد از Business Action تغییر می‌کند.

**Preconditions**
- Historical Business Fact exists.

**Inputs**
- Workflow/Approval record

**Functional Behavior**
- Reset/change/delete/revocation workflow نباید Fact قبلی را rollback/reinterpret کند.
- Revocation بعد از action هیچ effect خودکار بر commitment/delivery/cancellation ندارد.
- Correction future independent mechanism required.

**Validation & Business Constraints**
- Workflow Status ≠ Business Status.

**State / Lifecycle Effects**
- No automatic business lifecycle reversal.

**Outputs / Result**
- Independent view of business status, workflow status, approval and outcome.

**Failure Conditions / Business Reasons**
- Attempt to rollback fact through workflow change.

**Historical & Traceability Effects**
- Historical approval and business fact both remain.

**Acceptance Criteria**
- Given Delivery occurred then approval revoked Then Delivery and Completion remain.
- Given workflow reset Then Effective Commitment facts unchanged.

### Domain: HIST

#### FSPEC-HIST-001 — Reconstruct Historical Business Transaction Context
**Status:** Confirmed for v0.1  
**Domain:** Historical Traceability  
**Primary Actor(s):** Relevant operational actors; Manager/Supervisor  
**Related BREQ:** BREQ-HIST-001, BREQ-HIST-002  
**Related Business Rules:** BR-SHARED-002, BR-SHARED-007, BR-SHARED-008, BR-SHARED-009, BR-SHARED-010  
**Related Decisions:** FSD-D073, FSD-D075  
**Priority:** Not independently inferred; source BREQ priorities remain authoritative.

**Purpose**  
بازسازی Business Context گذشته از source تا outcome بدون وابستگی به Current Master Data.

**Trigger**  
Actor Transaction history را بررسی می‌کند.

**Preconditions**
- Related facts/snapshots exist.

**Inputs**
- Historical transaction/facts

**Functional Behavior**
- Committed customer/product/quantity/monetary context، fulfillment, warehouse/destination, departure, optional shipment, delivery/receiver/document و termination/finalization در حد relevant قابل فهم‌اند.
- Current master values historical snapshots را replace نمی‌کنند.
- Direct vs derived source درست منعکس می‌شود.
- General audit every Open/Draft edit الزام نیست.

**Validation & Business Constraints**
- Provenance and snapshots must remain intelligible.

**State / Lifecycle Effects**
- No lifecycle effect.

**Outputs / Result**
- Reconstructable historical business story.

**Failure Conditions / Business Reasons**
- Broken snapshot/provenance.

**Historical & Traceability Effects**
- Historical context immutable in meaning.

**Acceptance Criteria**
- Given product/customer master changed Then historical commitment/delivery retains original context.
- Given derived flow Then delivery traces to CO source.

#### FSPEC-HIST-002 — Preserve Material Business Fact Attribution and Time Context
**Status:** Confirmed for v0.1  
**Domain:** Historical Traceability / Attribution  
**Primary Actor(s):** Relevant Business Actors; Manager/Supervisor  
**Related BREQ:** BREQ-HIST-003  
**Related Business Rules:** BR-SHARED-002  
**Related Decisions:** FSD-D073, FSD-D074, FSD-D076  
**Priority:** Not independently inferred; source BREQ priorities remain authoritative.

**Purpose**  
حفظ Actor و زمان material decisions/facts و تفکیک occurrence time از recording time در رخدادهای فیزیکی.

**Trigger**  
Material fact/decision ثبت یا مشاهده می‌شود.

**Preconditions**
- Action/fact in required scope.

**Inputs**
- Actor
- Timestamp
- Occurrence time where applicable

**Functional Behavior**
- Acceptance/Rejection، relationship lifecycle، Commitment، Fulfillment Cancellation، Departure، Sales Cancellation/Termination، Shipment و Delivery حداقل actor/timestamp دارند.
- Rename/deactivation/role change actor history را بازتفسیر نمی‌کند.
- Departure/Shipment/Delivery می‌توانند occurrence time مستقل از recording time داشته باشند.
- Ordinary Open/Draft edits generalized audit اجباری ندارند مگر spec خاص.

**Validation & Business Constraints**
- Historical attribution remains interpretable.

**State / Lifecycle Effects**
- No lifecycle effect.

**Outputs / Result**
- Attribution + occurrence/recording time context.

**Failure Conditions / Business Reasons**
- Missing required attribution or time meaning ambiguity.

**Historical & Traceability Effects**
- Actor identity-at-time and times preserved.

**Acceptance Criteria**
- Given User renamed later Then historical action attribution remains understandable.
- Given shipment occurred14:00 recorded14:20 Then occurrence14:00 remains distinct.

#### FSPEC-HIST-003 — Protect Historical Provenance and Identifier Continuity
**Status:** Confirmed for v0.1  
**Domain:** Historical Traceability  
**Primary Actor(s):** Relevant actors; Manager/Supervisor  
**Related BREQ:** BREQ-HIST-004, BREQ-HIST-005  
**Related Business Rules:** BR-SHARED-003, BR-SHARED-004, BR-SHARED-009, BR-SHARED-013  
**Related Decisions:** FSD-D075  
**Priority:** Not independently inferred; source BREQ priorities remain authoritative.

**Purpose**  
حفظ provenance و identifiers تاریخی بدون reassignment یا overwrite.

**Trigger**  
History chain viewed or change attempt occurs.

**Preconditions**
- Historical facts/references exist.

**Inputs**
- Business references/provenance

**Functional Behavior**
- CO→SO, line source, SO→Fulfillment, Fulfillment→Departure/Shipment/Delivery, Delivery→Document relationships بعداً reassociate نمی‌شوند.
- Business Numbers historical پس از finality معتبر می‌مانند.
- Correction/Reversal/Return/Amendment future original Fact را حفظ می‌کند و independent traceable mechanism می‌خواهد.

**Validation & Business Constraints**
- No source reassignment; no number invalidation/reuse.

**State / Lifecycle Effects**
- No lifecycle effect.

**Outputs / Result**
- Immutable provenance chain and historical identifiers.

**Failure Conditions / Business Reasons**
- Remapping source; reassociating document/delivery; renumbering historical object.

**Historical & Traceability Effects**
- Original fact/reference retained.

**Acceptance Criteria**
- Given derived SO source A Then later source B assignment rejected.
- Given Closed order Then number still referenceable.

### Domain: VIS

#### FSPEC-VIS-001 — Derive Operational Attention and Execution Situations
**Status:** Confirmed for v0.1  
**Domain:** Operational Visibility  
**Primary Actor(s):** Sales; Operations; Warehouse; Delivery actors  
**Related BREQ:** BREQ-VIS-001, BREQ-VIS-007  
**Related Business Rules:** BR-SALES-032, BR-FUL-007, BR-DEL-001  
**Related Decisions:** FSD-D077, FSD-D080  
**Priority:** Not independently inferred; source BREQ priorities remain authoritative.

**Purpose**  
قابل‌تشخیص‌کردن Business Items نیازمند اقدام از Facts جاری بدون Task/status موازی.

**Trigger**  
Actor operational workload/progress را بررسی می‌کند.

**Preconditions**
- Relevant business objects exist.

**Inputs**
- Current facts

**Functional Behavior**
- Conditions مانند undecided request، Accepted-but-Uncommitted، Committed-but-Unplanned، Planned with insufficient stock، partially departed، Departed-but-Undelivered و unresolved remaining derive می‌شوند.
- Condition Object/lifecycle جدید نیست و manually maintained نمی‌شود.
- هر condition به facts مبنا traceable است.

**Validation & Business Constraints**
- Derived condition must match current facts.

**State / Lifecycle Effects**
- No lifecycle effect.

**Outputs / Result**
- Attention situations with provenance.

**Failure Conditions / Business Reasons**
- Condition contradicts facts.

**Historical & Traceability Effects**
- Condition recomputed; source facts remain historical.

**Acceptance Criteria**
- Given Accepted CO no commitment Then Accepted-but-Uncommitted visible.
- Given full departure no delivery Then Departed-but-Undelivered visible and traceable.

#### FSPEC-VIS-002 — Provide Role-relevant Operational Information
**Status:** Confirmed for v0.1  
**Domain:** Operational Visibility  
**Primary Actor(s):** Sales Actor; Operations Actor; Warehouse Actor; Delivery Actor  
**Related BREQ:** BREQ-VIS-002, BREQ-VIS-003, BREQ-VIS-004, BREQ-VIS-005, BREQ-VIS-006  
**Related Business Rules:** BR-SHARED-001  
**Related Decisions:** FSD-D078, FSD-D080  
**Priority:** Not independently inferred; source BREQ priorities remain authoritative.

**Purpose**  
ارائه اطلاعات cross-domain متناسب با مسئولیت Actor بدون الزام به full-domain visibility.

**Trigger**  
Actor business object/process را مشاهده یا action آماده می‌کند.

**Preconditions**
- Actor context relevant.

**Inputs**
- Role-relevant business objects/facts

**Functional Behavior**
- Sales: request→decision→SO→commitment→fulfillment/departure/shipment level→delivery→remaining/terminated.
- Operations: executable commitment, fulfillments, quantities, warehouse/destination, reservation, physical progress.
- Warehouse: On-hand, reservation, fulfillment/departed quantities, departure constraints.
- Delivery: fulfillment, departure state, optional shipment, destination, receiver context.
- Facts cross-domain به source واقعی traceable‌اند.

**Validation & Business Constraints**
- Detailed RBAC/authorization not defined here.

**State / Lifecycle Effects**
- No lifecycle effect.

**Outputs / Result**
- Role-relevant readable business information.

**Failure Conditions / Business Reasons**
- Missing information necessary for actor decision/action.

**Historical & Traceability Effects**
- Visible facts maintain source provenance.

**Acceptance Criteria**
- Given Warehouse Actor preparing departure Then stock/reservation/departure blockers visible without requiring all commercial details.
- Given Sales Actor Then committed/delivered/terminated/remaining distinguishable.

#### FSPEC-VIS-003 — Explain Business Action Blockers
**Status:** Confirmed for v0.1  
**Domain:** Operational Visibility / Validation  
**Primary Actor(s):** Actor performing Business Action  
**Related BREQ:** BREQ-VIS-007  
**Related Business Rules:** BR-SHARED-001  
**Related Decisions:** FSD-D079  
**Priority:** Not independently inferred; source BREQ priorities remain authoritative.

**Purpose**  
نمایش Business reasons مادی برای action failure بدون تحمیل wording/UI specific.

**Trigger**  
Action eligibility check fails.

**Preconditions**
- Applicable rules evaluated.

**Inputs**
- Business action context

**Functional Behavior**
- همه blockerهای material/current باید قابل تشخیص باشند، نه فقط اولین failure.
- Reason باید business-readable باشد مانند insufficient stock, missing reservation, missing destination, open execution, unresolved approval.
- Error wording/UI mechanism خارج از Scope است.

**Validation & Business Constraints**
- Only applicable current blockers reported.

**State / Lifecycle Effects**
- No lifecycle effect.

**Outputs / Result**
- List/set of business blockers.

**Failure Conditions / Business Reasons**
- Hidden relevant blockers causing trial-and-error.

**Historical & Traceability Effects**
- Blocker derived from current facts/rules.

**Acceptance Criteria**
- Given destination missing + reservation required insufficient Then both blockers identifiable.
- Given closure remaining>0 + open fulfillment Then both reasons identifiable.

#### FSPEC-VIS-004 — Provide Aggregated End-to-End Management Visibility
**Status:** Confirmed for v0.1  
**Domain:** Management Visibility  
**Primary Actor(s):** Manager / Supervisor  
**Related BREQ:** BREQ-VIS-008, BREQ-VIS-009, BREQ-VIS-011  
**Related Business Rules:** BR-SALES-032, BR-SALES-035  
**Related Decisions:** FSD-D081, FSD-D082, FSD-D084  
**Priority:** Not independently inferred; source BREQ priorities remain authoritative.

**Purpose**  
ارائه aggregate view در Company Scope بر اساس همان Facts عملیاتی.

**Trigger**  
Manager وضعیت مجموعه orders/commitments را بررسی می‌کند.

**Preconditions**
- Company context.

**Inputs**
- Underlying orders/commitments/execution facts

**Functional Behavior**
- Committed, Delivered, Remaining, Terminated aggregateها معنایی جدا دارند.
- Planning/Reservation/Departure/Shipment/Delivery stageها distinguishable هستند.
- No manually-maintained management total/status.
- Aggregate به constituent objects/facts drill-through/traceable است.
- Organizational Unit aggregation requirement ایجاد نمی‌شود.

**Validation & Business Constraints**
- Aggregates from source facts only; termination not delivered.

**State / Lifecycle Effects**
- No lifecycle effect.

**Outputs / Result**
- Company-level aggregate metrics/sets with traceability.

**Failure Conditions / Business Reasons**
- Aggregate disconnected from facts or semantic mixing.

**Historical & Traceability Effects**
- Underlying facts are authoritative.

**Acceptance Criteria**
- Given aggregate Delivered shown Then only Successful Delivery facts contribute.
- Given aggregate selected Then constituent objects traceable.

#### FSPEC-VIS-005 — Identify Management Bottlenecks and Pending Business Stages
**Status:** Confirmed for v0.1  
**Domain:** Management Visibility / Bottlenecks  
**Primary Actor(s):** Manager / Supervisor  
**Related BREQ:** BREQ-VIS-008, BREQ-VIS-010, BREQ-VIS-011  
**Related Business Rules:** BR-SALES-035, BR-FUL-007  
**Related Decisions:** FSD-D083, FSD-D084  
**Priority:** Not independently inferred; source BREQ priorities remain authoritative.

**Purpose**  
نمایش bottleneck/stage conditions مشتق‌شده بدون universal management lifecycle.

**Trigger**  
Manager pending stages/bottlenecks را بررسی می‌کند.

**Preconditions**
- Company business facts exist.

**Inputs**
- Current facts

**Functional Behavior**
- حداقل undecided, Accepted-but-Uncommitted, Committed-but-Unplanned, open Fulfillment, Planned with insufficient stock, Departed-but-Undelivered, Partially Fulfilled, Fully Fulfilled, Cancelled, Closed with Explicit Termination قابل derive هستند.
- Conditions lifecycle state نیستند و manual set نمی‌شوند.
- Counts/sets و source objects traceable هستند.

**Validation & Business Constraints**
- Optional Reservation/Shipment semantics respected.

**State / Lifecycle Effects**
- No lifecycle effect.

**Outputs / Result**
- Bottleneck categories and constituent items.

**Failure Conditions / Business Reasons**
- Condition incompatible with source facts.

**Historical & Traceability Effects**
- Conditions recomputed from facts.

**Acceptance Criteria**
- Given partial delivery+termination closed Then Closed with Explicit Termination visible, not Fully Fulfilled unless Delivered=Committed.

### Domain: XDOM

#### FSPEC-XDOM-001 — Validate End-to-End Business Readiness at Action Time
**Status:** Confirmed for v0.1  
**Domain:** Cross-Domain  
**Primary Actor(s):** Actor performing applicable Business Action  
**Related BREQ:** BREQ-XDOM-001, BREQ-XDOM-005  
**Related Business Rules:** BR-WF-001, BR-INV-001, BR-DEL-003, BR-DEL-004  
**Related Decisions:** FSD-D085, FSD-D086, FSD-D088  
**Priority:** Not independently inferred; source BREQ priorities remain authoritative.

**Purpose**  
اعتبارسنجی prerequisiteهای واقعی upstream در لحظه هر downstream action.

**Trigger**  
Effective Commitment, Fulfillment, Departure, Delivery یا finalization action درخواست می‌شود.

**Preconditions**
- Current business facts available.

**Inputs**
- Action + current upstream facts + current configuration

**Functional Behavior**
- Readiness action-specific و derived است، نه lifecycle status.
- Current facts دوباره validate می‌شوند؛ readiness قبلی guarantee نیست.
- Optional Reservation فقط در Required policy prerequisite Departure است.
- Shipment هرگز prerequisite Delivery نیست.
- یک satisfied prerequisite سایر constraints را bypass نمی‌کند.
- Failed action هیچ downstream fact ناقص ایجاد نمی‌کند و upstream facts را تغییر نمی‌دهد.

**Validation & Business Constraints**
- All applicable core invariants, policy and workflow prerequisites at action time.

**State / Lifecycle Effects**
- Readiness check itself no lifecycle effect.

**Outputs / Result**
- Eligible action or complete business blockers.

**Failure Conditions / Business Reasons**
- Any prerequisite failure.

**Historical & Traceability Effects**
- No partial downstream fact on failure.

**Acceptance Criteria**
- Given on-hand changed after readiness view When departure attempted Then current on-hand revalidated.
- Given no Shipment after full departure Then Delivery may still be ready.

#### FSPEC-XDOM-002 — Enforce Cross-Domain Quantity Consistency
**Status:** Confirmed for v0.1  
**Domain:** Cross-Domain / Quantity  
**Primary Actor(s):** Sales; Operations; Warehouse; Delivery actors  
**Related BREQ:** BREQ-XDOM-002, BREQ-XDOM-003  
**Related Business Rules:** BR-SHARED-006, BR-SALES-032, BR-FUL-017, BR-INV-006, BR-DEL-010  
**Related Decisions:** FSD-D087  
**Priority:** Not independently inferred; source BREQ priorities remain authoritative.

**Purpose**  
حفظ quantity consistency در پایین‌ترین granularity معتبر execution chain.

**Trigger**  
هر action quantity-bearing انجام می‌شود یا resolution derive می‌شود.

**Preconditions**
- Valid line provenance and UoM.

**Inputs**
- Committed/Fulfillment/Reserved/Departed/Delivered/Terminated quantities

**Functional Behavior**
- Consistency per Sales Order Line/Fulfillment Line/Good enforce می‌شود.
- Order totals فقط derived aggregate‌اند و line violation را offset نمی‌کنند.
- Delivered+Terminated<=Committed; Open allocations<=Remaining; Departed<=Fulfillment Line; Active Reserved<=Undeparted; Delivery scope=final Fulfillment scope.
- UoM conversion تا future spec انجام نمی‌شود.

**Validation & Business Constraints**
- Compatible UoM; no negative/over quantities.

**State / Lifecycle Effects**
- No lifecycle effect beyond action-specific specs.

**Outputs / Result**
- Consistent quantities and resolution state.

**Failure Conditions / Business Reasons**
- Over-allocation/departure/reservation/delivery; incompatible UoM.

**Historical & Traceability Effects**
- Quantity facts traceable to sources.

**Acceptance Criteria**
- Given line A remaining10 line B100 When allocate A20 Then reject even if order total capacity enough.

#### FSPEC-XDOM-003 — Preserve Semantic Separation Across the Execution Chain
**Status:** Confirmed for v0.1  
**Domain:** Cross-Domain / Semantics  
**Primary Actor(s):** All relevant business actors  
**Related BREQ:** BREQ-XDOM-001, BREQ-XDOM-003, BREQ-XDOM-004  
**Related Business Rules:** BR-SALES-019, BR-SHIP-003, BR-DEL-008, BR-WF-002  
**Related Decisions:** FSD-D086, FSD-D088  
**Priority:** Not independently inferred; source BREQ priorities remain authoritative.

**Purpose**  
جلوگیری از semantic shortcut میان مراحل و facts مستقل.

**Trigger**  
Business flow executes or information derives.

**Preconditions**
- Canonical terms/rules available.

**Inputs**
- Execution facts

**Functional Behavior**
- Reservation ≠ Departure؛ Departure ≠ Shipment؛ Shipment ≠ Delivery؛ Delivery ≠ Delivery Document.
- Planning ≠ execution؛ Termination ≠ Fulfillment؛ Resolved ≠ Fully Fulfilled؛ Approval ≠ Business Action.
- Optional stage skipped means no fake placeholder object.
- Derived statuses never replace source facts.

**Validation & Business Constraints**
- No action may synthesize meaning of another stage.

**State / Lifecycle Effects**
- Each domain lifecycle controlled by own facts.

**Outputs / Result**
- Semantically correct chain.

**Failure Conditions / Business Reasons**
- Any shortcut such as shipment completing fulfillment or termination counted delivered.

**Historical & Traceability Effects**
- Each fact preserves own historical meaning.

**Acceptance Criteria**
- Given reservation complete Then stock not departed.
- Given full departure+shipment no delivery Then no completed/fulfilled outcome.
- Given termination Then not delivered.

### Domain: CFG

#### FSPEC-CFG-001 — Manage Stock Reservation Requirement Policy
**Status:** Confirmed for v0.1  
**Domain:** Configuration / Inventory  
**Primary Actor(s):** Manager/Supervisor or authorized configuration actor  
**Related BREQ:** BREQ-CFG-001  
**Related Business Rules:** BR-INV-001  
**Related Decisions:** FSD-D089, FSD-D090, FSD-D092  
**Priority:** Not independently inferred; source BREQ priorities remain authoritative.

**Purpose**  
مدیریت CP-01 با semantics action-time و history-safe.

**Trigger**  
Authorized actor Reservation policy را تغییر می‌دهد یا departure eligibility evaluate می‌شود.

**Preconditions**
- Company context.

**Inputs**
- Policy value Optional / Required

**Functional Behavior**
- Supported values فقط Optional و Required before physical Departure؛ default Optional.
- Current policy برای departures آینده حتی existing fulfillments اعمال می‌شود.
- Optional→Required history قبلی را invalidate نمی‌کند.
- Required→Optional active reservations را auto-release نمی‌کند.
- Planning تحت هر دو policy بدون reservation ممکن است.

**Validation & Business Constraints**
- Policy cannot break reservation/stock/warehouse/history invariants.

**State / Lifecycle Effects**
- No transaction lifecycle effect by config change.

**Outputs / Result**
- Current policy + traceable change history.

**Failure Conditions / Business Reasons**
- Unsupported policy value or invariant-breaking behavior.

**Historical & Traceability Effects**
- Previous/New value + actor/timestamp retained; past facts unchanged.

**Acceptance Criteria**
- Given existing fulfillment created under Optional then policy Required before next departure Then next departure needs coverage.
- Given change to Optional Then active reservations remain.

#### FSPEC-CFG-002 — Manage Workflow / Approval Preconditions Policy
**Status:** Confirmed for v0.1  
**Domain:** Configuration / Workflow  
**Primary Actor(s):** Manager/Supervisor or authorized configuration actor  
**Related BREQ:** BREQ-CFG-002  
**Related Business Rules:** BR-WF-001  
**Related Decisions:** FSD-D091, FSD-D092  
**Priority:** Not independently inferred; source BREQ priorities remain authoritative.

**Purpose**  
مدیریت CP-02 برای Business Actionهای منتخب بدون اثر retroactive.

**Trigger**  
Authorized actor prerequisite configuration را تغییر می‌دهد یا action evaluate می‌شود.

**Preconditions**
- Company context.

**Inputs**
- Selected Business Action
- Workflow/Approval prerequisite configuration

**Functional Behavior**
- No action approval-required by default.
- Current configuration at action time applies to future applicable actions.
- Enabling later does not invalidate past business facts.
- Disabling does not delete historical approvals.
- Detailed workflow/authorization deferred.

**Validation & Business Constraints**
- Configuration cannot create business fact itself.

**State / Lifecycle Effects**
- No transaction lifecycle effect by config change.

**Outputs / Result**
- Current prerequisite configuration and history.

**Failure Conditions / Business Reasons**
- Unsupported implicit configurable behavior.

**Historical & Traceability Effects**
- Changes traced with previous/new actor/time; facts/approvals historical remain.

**Acceptance Criteria**
- Given commitment created validly without approval then policy later requires approval Then old commitment remains valid and future action follows new policy.

#### FSPEC-CFG-003 — Protect Core Invariants and Trace Configuration Changes
**Status:** Confirmed for v0.1  
**Domain:** Configuration / Shared  
**Primary Actor(s):** Manager/Supervisor or authorized configuration actor  
**Related BREQ:** BREQ-CFG-003, BREQ-CFG-004  
**Related Business Rules:** BR-SHARED-002, BR-INV-001, BR-WF-001  
**Related Decisions:** FSD-D092  
**Priority:** Not independently inferred; source BREQ priorities remain authoritative.

**Purpose**  
جلوگیری از استفاده Configuration برای شکستن semantics و محدودکردن configurability به تصمیم‌های صریح.

**Trigger**  
Configuration change requested.

**Preconditions**
- Policy is explicitly configurable.

**Inputs**
- Previous Value
- New Value

**Functional Behavior**
- فقط CP-01 و CP-02 در v0.1 configurable هستند.
- Config cannot break Core Business Invariant, Historical Integrity or Canonical Semantics.
- Material changes trace previous/new/actor/time.
- No retroactive rewrite of facts.

**Validation & Business Constraints**
- Implicit new policy not allowed; invariant-breaking value/behavior invalid.

**State / Lifecycle Effects**
- No business lifecycle effect.

**Outputs / Result**
- Valid configuration and audit history.

**Failure Conditions / Business Reasons**
- Attempt to make Shipment=Delivery, allow negative stock, edit history, or make approval itself action.

**Historical & Traceability Effects**
- Configuration history retained and facts untouched.

**Acceptance Criteria**
- Given config would permit delivery before departure Then invalid.
- Given policy change Then previous/new/actor/time traceable.

## 7. Cross-cutting Historical Integrity

Historical Business Facts and Transactional Snapshots must not be silently overwritten by later Master Data, Workflow, Document or Configuration changes. Future Amendment, Correction, Return or Reversal mechanisms must preserve the original Fact and be independently traceable.

## 8. Configurable Business Policies

Only two policies are configurable in v0.1: **CP-01 Stock Reservation Requirement** (default Optional; optionally Required before physical Stock Departure) and **CP-02 Workflow / Approval Preconditions** for selected actions. No other behavior is configurable unless explicitly specified.

## 9. Deferred Boundaries

Partial Acceptance; Sales Order Amendment/Revision; Variant; Product Composition; Service Fulfillment/Completion; Available Stock formula; Location-level Reservation/Execution; detailed Stock Movement taxonomy; Stock Reversal/Transfer correction; detailed Shipment lifecycle; Delivery Attempts; Returns; Delivery Reversal/Correction; Receiver Authorization; UoM Conversion; Multi-currency Sales Order; detailed Authorization/RBAC; Business Number generation/formatting; detailed Workflow transitions; Multi-company ERP Instance; Procurement; Manufacturing; Finance/Accounting effects.

## 10. Non-blocking Refinement Candidates

- **Partial Reservation consumption representation:** behavior is specified, but the Domain Model may later refine `Active / Released / Consumed` to represent partially-consumed reservations more explicitly.
- **Mixed Good + Service Closure:** Full Sales Order Closure with unresolved Service commitment remains dependent on future Service Fulfillment semantics.

## 11. BREQ → FSPEC Traceability Matrix

| BREQ | FSPEC Coverage |
|---|---|
| BREQ-CFG-001 | FSPEC-CFG-001 |
| BREQ-CFG-002 | FSPEC-CFG-002 |
| BREQ-CFG-003 | FSPEC-CFG-003 |
| BREQ-CFG-004 | FSPEC-CFG-003 |
| BREQ-DEL-001 | FSPEC-DEL-001 |
| BREQ-DEL-002 | FSPEC-DEL-001 |
| BREQ-DEL-003 | FSPEC-DEL-001 |
| BREQ-DEL-004 | FSPEC-DEL-001, FSPEC-DEL-002 |
| BREQ-DEL-005 | FSPEC-DEL-001, FSPEC-DEL-002 |
| BREQ-DEL-006 | FSPEC-DEL-002 |
| BREQ-DOC-001 | FSPEC-SHARED-003, FSPEC-DOC-001, FSPEC-DOC-002 |
| BREQ-DOC-002 | FSPEC-SHARED-003, FSPEC-DOC-001 |
| BREQ-DOC-003 | FSPEC-DOC-003 |
| BREQ-DOC-004 | FSPEC-DOC-002, FSPEC-DOC-003 |
| BREQ-FUL-001 | FSPEC-FUL-001, FSPEC-FUL-003 |
| BREQ-FUL-002 | FSPEC-FUL-001, FSPEC-FUL-002, FSPEC-FUL-003 |
| BREQ-FUL-003 | FSPEC-FUL-001, FSPEC-FUL-002, FSPEC-FUL-003 |
| BREQ-FUL-004 | FSPEC-FUL-001 |
| BREQ-FUL-005 | FSPEC-FUL-005, FSPEC-FUL-006 |
| BREQ-FUL-006 | FSPEC-FUL-002, FSPEC-FUL-004, FSPEC-FUL-005, FSPEC-FUL-006 |
| BREQ-FUL-007 | FSPEC-FUL-002 |
| BREQ-FUL-008 | FSPEC-FUL-003, FSPEC-FUL-004 |
| BREQ-FUL-009 | FSPEC-FUL-002 |
| BREQ-FUL-010 | FSPEC-FUL-002 |
| BREQ-HIST-001 | FSPEC-HIST-001 |
| BREQ-HIST-002 | FSPEC-HIST-001 |
| BREQ-HIST-003 | FSPEC-HIST-002 |
| BREQ-HIST-004 | FSPEC-HIST-003 |
| BREQ-HIST-005 | FSPEC-HIST-003 |
| BREQ-INV-001 | FSPEC-INV-002 |
| BREQ-INV-002 | FSPEC-INV-002 |
| BREQ-INV-003 | FSPEC-INV-001 |
| BREQ-INV-004 | FSPEC-INV-001, FSPEC-INV-002 |
| BREQ-INV-005 | FSPEC-INV-001, FSPEC-INV-004 |
| BREQ-INV-006 | FSPEC-INV-003 |
| BREQ-INV-007 | FSPEC-INV-003 |
| BREQ-INV-008 | FSPEC-INV-003, FSPEC-INV-004 |
| BREQ-INV-009 | FSPEC-INV-003, FSPEC-INV-004 |
| BREQ-PARTY-001 | FSPEC-PARTY-001 |
| BREQ-PARTY-002 | FSPEC-PARTY-001, FSPEC-PARTY-002 |
| BREQ-PARTY-003 | FSPEC-PARTY-003 |
| BREQ-PARTY-004 | FSPEC-PARTY-004 |
| BREQ-SALES-001 | FSPEC-SALES-001 |
| BREQ-SALES-002 | FSPEC-SALES-007 |
| BREQ-SALES-003 | FSPEC-SALES-001, FSPEC-SALES-002 |
| BREQ-SALES-004 | FSPEC-SALES-003, FSPEC-SALES-004 |
| BREQ-SALES-005 | FSPEC-SALES-002, FSPEC-SALES-003, FSPEC-SALES-004 |
| BREQ-SALES-006 | FSPEC-SALES-006, FSPEC-SALES-009 |
| BREQ-SALES-007 | FSPEC-SALES-003 |
| BREQ-SALES-008 | FSPEC-SALES-003, FSPEC-SALES-004 |
| BREQ-SALES-009 | FSPEC-SALES-006, FSPEC-SALES-009 |
| BREQ-SALES-010 | FSPEC-SALES-006, FSPEC-SALES-009 |
| BREQ-SALES-011 | FSPEC-SALES-005 |
| BREQ-SALES-012 | FSPEC-SALES-007 |
| BREQ-SALES-013 | FSPEC-SALES-007, FSPEC-SALES-008 |
| BREQ-SALES-014 | FSPEC-SALES-007, FSPEC-SALES-008 |
| BREQ-SALES-015 | FSPEC-SALES-006, FSPEC-SALES-008, FSPEC-SALES-009 |
| BREQ-SALES-016 | FSPEC-SALES-006, FSPEC-SALES-009 |
| BREQ-SALES-017 | FSPEC-SALES-009 |
| BREQ-SALES-018 | FSPEC-SALES-009, FSPEC-SALES-010 |
| BREQ-SALES-019 | FSPEC-SALES-011 |
| BREQ-SALES-020 | FSPEC-SALES-011 |
| BREQ-SALES-021 | FSPEC-SALES-015 |
| BREQ-SALES-022 | FSPEC-SALES-013 |
| BREQ-SALES-023 | FSPEC-SALES-012 |
| BREQ-SALES-024 | FSPEC-SALES-013, FSPEC-SALES-014, FSPEC-SALES-015 |
| BREQ-SALES-025 | FSPEC-SALES-012, FSPEC-SALES-013 |
| BREQ-SALES-026 | FSPEC-SALES-014, FSPEC-SALES-015 |
| BREQ-SHARED-001 | FSPEC-SHARED-001 |
| BREQ-SHARED-002 | FSPEC-SHARED-004 |
| BREQ-SHARED-003 | FSPEC-SHARED-002 |
| BREQ-SHARED-004 | FSPEC-SHARED-003 |
| BREQ-SHARED-005 | FSPEC-SHARED-005 |
| BREQ-SHIP-001 | FSPEC-SHIP-001 |
| BREQ-SHIP-002 | FSPEC-SHIP-001 |
| BREQ-SHIP-003 | FSPEC-SHIP-002 |
| BREQ-SHIP-004 | FSPEC-SHIP-002 |
| BREQ-VIS-001 | FSPEC-VIS-001 |
| BREQ-VIS-002 | FSPEC-VIS-002 |
| BREQ-VIS-003 | FSPEC-VIS-002 |
| BREQ-VIS-004 | FSPEC-VIS-002 |
| BREQ-VIS-005 | FSPEC-VIS-002 |
| BREQ-VIS-006 | FSPEC-VIS-002 |
| BREQ-VIS-007 | FSPEC-VIS-001, FSPEC-VIS-003 |
| BREQ-VIS-008 | FSPEC-VIS-004, FSPEC-VIS-005 |
| BREQ-VIS-009 | FSPEC-VIS-004 |
| BREQ-VIS-010 | FSPEC-VIS-005 |
| BREQ-VIS-011 | FSPEC-VIS-004, FSPEC-VIS-005 |
| BREQ-WF-001 | FSPEC-WF-001 |
| BREQ-WF-002 | FSPEC-WF-001 |
| BREQ-WF-003 | FSPEC-WF-002 |
| BREQ-WF-004 | FSPEC-WF-001, FSPEC-WF-002 |
| BREQ-WF-005 | FSPEC-WF-003 |
| BREQ-XDOM-001 | FSPEC-XDOM-001, FSPEC-XDOM-003 |
| BREQ-XDOM-002 | FSPEC-XDOM-002 |
| BREQ-XDOM-003 | FSPEC-XDOM-002, FSPEC-XDOM-003 |
| BREQ-XDOM-004 | FSPEC-XDOM-003 |
| BREQ-XDOM-005 | FSPEC-XDOM-001 |

**Coverage Result:** 98 / 98 BREQs covered; uncovered requirements: 0.
