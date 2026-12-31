**Hamgam ERP — Business Requirements**

**Version:** 0.1  
**Status:** Draft for Review  
**Product:** Hamgam ERP  
**Specification Type:** Business Requirements  
**Business Requirements Discovery:** Completed  
**Business Requirements Decision Baseline:** Approved

**1\. Purpose**

این سند Business Requirements نسخه v0.1 پروژه Hamgam ERP را برای Scope فعلی محصول تعریف می‌کند.

هدف سند مشخص‌کردن این است که:

**کسب‌وکار در Scope فعلی چه قابلیت‌ها، اطلاعات، کنترل‌ها، نتایج و visibilityهایی از Hamgam ERP نیاز دارد تا فرآیند Customer Order → Delivery به‌صورت منسجم و قابل اتکا انجام شود.**

Business Requirement در این سند بر **Business Need، Business Capability و Business Outcome** تمرکز دارد و درباره نحوه پیاده‌سازی تصمیم نمی‌گیرد.

این سند حلقه زیر را تکمیل می‌کند:

**Product Vision  
→ Domain Vocabulary  
→ Domain Model  
→ Business Rules  
→ Business Requirements  
→ Functional Specifications  
→ Architecture**

Business Requirements این سند نباید به‌عنوان Screen Specification، API Specification، Database Design، Permission Implementation یا Workflow Engine Design تفسیر شوند.

**2\. Scope**

**2.1 Current MVP Scope**

Scope اصلی Business Requirements v0.1 فرآیند End-to-End زیر است:

**Customer Relationship  
→ Customer Order  
→ Sales Order / Effective Commitment  
→ Fulfillment  
→ optional Stock Reservation  
→ Stock Departure  
→ optional Shipment  
→ Successful Delivery**

Product Vision نیز MVP فعلی را بر فرآیند Customer Order → Delivery متمرکز کرده و Vision بلندمدت ERP را از MVP جدا می‌کند.

**2.2 Shared / Foundational Scope**

فقط Shared Capabilityهایی در این نسخه قرار دارند که برای اجرای جریان MVP ضروری‌اند، از جمله:

- Company Scope؛
- Party / Customer Relationship؛
- Product identification؛
- Business Number؛
- Quantity و Monetary semantics؛
- Transactional Snapshot؛
- Historical Traceability؛
- Document semantics؛
- Workflow / Approval در حد Business Need.

**2.3 Direct Domains**

Domainهای مستقیم مورد استفاده عبارت‌اند از:

- Business Parties؛
- Product & Offering؛
- Sales؛
- Fulfillment؛
- Inventory / Warehouse؛
- Shipment در حد minimal confirmed capability؛
- Delivery؛
- Shared Documents & Identification؛
- Workflow & Approval؛
- Operational and Management Visibility.

Domain Model نیز Scope فعلی را در دو لایه Shared / Foundational Concepts و MVP Flow تعریف کرده است.

**2.4 Valid Secondary Paths**

Sales Order مستقیم بدون Customer Order یک Business Path معتبر است.

با این حال، مسیر اصلی End-to-End MVP و مسیر اصلی validation محصول همچنان Customer Order-originated flow است.

Direct Sales Order از نظر Commitment، Fulfillment و Delivery semantics با Sales Order مشتق‌شده یکسان است؛ تفاوت آن فقط در Source Provenance است.

**3\. Source Documents & Traceability**

Source of Truth این نسخه عبارت است از:

1. **Product Vision v0.1**
2. **Domain Glossary v0.1**
3. **Domain Model v0.1 / Approved Decision Baseline**
4. **Business Rules v0.1**
5. **Approved Business Requirements Decision Baseline**

Product Vision جهت کلان، Product Principles، MVP Relationship و Management Visibility را تعیین می‌کند.

Domain Glossary Canonical Vocabulary و Semantic Distinctionهای مشترک را تعریف می‌کند.

Domain Model ساختار مفهومی، Relationships، Lifecycles و Business Boundaries را تثبیت می‌کند.

Business Rules constraint مستقیم Requirementهای این سند هستند و Core Invariantها، Configurable Policies و Historical Integrity را تعیین می‌کنند.

Refinementهای GR-01..GR-06 ثبت‌شده در Domain Model بر نسخه اولیه Glossary حاکم‌اند.

**4\. Business Context**

Hamgam یک ERP عمومی، یکپارچه و modular است که باید سازمان‌ها را از فرآیندهای پراکنده، Excel و نرم‌افزارهای جزیره‌ای به جریان‌های کسب‌وکاری قابل اتکا منتقل کند.

سه ارزش مرتبط مستقیم با این Specification عبارت‌اند از:

- **Integrated Organization**
- **Reduced Fragmentation and Manual Work**
- **Reliable Management Information**

Business Requirements v0.1 بنابراین صرفاً ثبت Transactionهای منفرد را کافی نمی‌دانند؛ Facts ایجادشده در Sales، Fulfillment، Inventory و Delivery باید یک جریان Cross-Domain سازگار ایجاد کنند.

**5\. Actors & Business Roles**

Actorهای Business این نسخه عبارت‌اند از:

| **Actor**                          | **Business Responsibility**                                                                |
| ---------------------------------- | ------------------------------------------------------------------------------------------ |
| **Customer**                       | External Business Actor که Customer Request از او ناشی می‌شود                              |
| **Sales Actor**                    | Customer Order decisions، Sales Commitment، Sales Order Cancellation/Termination و Closure |
| **Fulfillment / Operations Actor** | Fulfillment Planning، execution coordination و Fulfillment Cancellation                    |
| **Warehouse / Inventory Actor**    | Stock Reservation و Stock Departure                                                        |
| **Delivery-related Actor**         | Shipment و Successful Delivery                                                             |
| **Manager / Supervisor**           | End-to-End oversight و Management Visibility                                               |

Customer در v0.1 الزاماً User مستقیم Hamgam نیست.

Customer Portal، Self-service، external authentication و Customer-facing UI خارج از Scope این نسخه‌اند.

Business Roleهای فوق Permission Model ایجاد نمی‌کنند. Authorization تفصیلی در Specification جداگانه تعریف خواهد شد.

**6\. Requirement Principles**

تمام Requirementهای این سند باید مطابق اصول زیر تفسیر شوند:

1. Business Meaning بر implementation precedence دارد.
2. Request، Acceptance، Commitment و Execution مفاهیم مستقل هستند.
3. Business Fact با Document یکی نیست.
4. Business Lifecycle با Workflow Lifecycle یکی نیست.
5. Business Status با Workflow Status یکی نیست.
6. Historical Business Facts نباید silently بازنویسی شوند.
7. Configuration فقط در Business Policyهای صریح مجاز است.
8. Configuration حق شکستن Core Business Invariantها را ندارد.
9. Good-based Physical Fulfillment محور success path فعلی است.
10. Service Fulfillment از Scope این نسخه خارج است.
11. Management Information باید به Business Facts واقعی قابل Trace باشد.
12. Requirementهای این سند implementation-independent هستند.

**7\. Shared / Foundational Requirements**

**BREQ-SHARED-001 — Company-scoped Business Operations**

**Status:** Confirmed  
**Priority:** MVP Must

تمام Business Transactionهای عملیاتی Scope فعلی باید در Context Company مربوط مدیریت شوند.

در v0.1 هر ERP Instance برای یک Company مشخص استفاده می‌شود.

**Related Rules:** BR-SHARED-001

**BREQ-SHARED-002 — End-to-End Historical Traceability**

**Status:** Confirmed  
**Priority:** MVP Must

Hamgam باید Business Facts و Relationships مادی جریان End-to-End را به‌گونه‌ای حفظ کند که منشأ، execution و outcome یک Business Transaction در آینده قابل فهم باقی بماند.

**BREQ-SHARED-003 — Minimum Foundational Business Data**

**Status:** Confirmed  
**Priority:** MVP Must

Hamgam باید حداقل capability لازم برای ایجاد، مشاهده و نگهداری اطلاعات پایه ضروری جریان MVP را برای موارد زیر فراهم کند:

- Party / Customer Relationship؛
- Product؛
- Warehouse.

این Requirement به معنی CRM، Product Management یا Warehouse Administration جامع نیست.

ADR-011 (Confirmed): Goods require an authoritative UoM managed in Product master data.

ADR-010 (Confirmed): Goods require a current positive unit sales price in IRR; authorized users can maintain it as Product master data. Existing Goods with no configured price remain referenceable but cannot supply newly priced Sales Order lines.

ADR-012 (Confirmed): authorized users can search, create, view, edit and deactivate Product Bundles and view their current value when component prices are available.

ADR-013 (Confirmed): authorized users can search, create, view, edit and deactivate Formula Sets, maintain ordered inputs and formulas, and preview proposed Product and Product Bundle quantities using temporary inputs. Phase 1 is a standalone master-data workspace.

**BREQ-SHARED-004 — Human Business Reference**

**Status:** Confirmed  
**Priority:** MVP Must

Business Objectهایی که طبق Business Rules دارای Business Number هستند باید در فرآیندهای عملیاتی با همان Business Number قابل شناسایی، ارجاع و بازیابی باشند.

**BREQ-SHARED-005 — Historical Context Visibility**

**Status:** Confirmed  
**Priority:** MVP Must

کاربران مجاز باید بتوانند Material Context تاریخی یک Transaction را بر اساس اطلاعات همان زمان درک کنند.

Current Master Data نباید جای Transactional Snapshot گذشته را بگیرد.

Historical Integrity یکی از Core Invariantهای Business Rules است.

**8\. Company & Customer Relationship Requirements**

**BREQ-PARTY-001 — Customer Relationship Capability**

**Status:** Confirmed  
**Priority:** MVP Must

Hamgam باید رابطه پایدار یک Party با Company را در نقش Customer به‌صورت Customer Relationship مدیریت کند.

Customer، Party و Customer Relationship نباید مترادف تفسیر شوند.

**BREQ-PARTY-002 — Customer Relationship Lifecycle**

**Status:** Confirmed  
**Priority:** MVP Must

Customer Relationship باید حداقل وضعیت Active / Inactive و Reactivation همان Relationship پایدار را پشتیبانی کند.

برای همان Party + Company Relationship جدیدی به‌جای Relationship قبلی ایجاد نمی‌شود.

Customer Relationship جدید در Standard v0.1 با وضعیت **Active** آغاز می‌شود.

**BREQ-PARTY-003 — Commercial Eligibility Visibility**

**Status:** Confirmed  
**Priority:** MVP Must

Sales Actor باید بتواند تشخیص دهد Customer Relationship در حال حاضر برای Acceptance و ایجاد Effective Commitment واجد شرایط است یا خیر.

Inactive شدن Relationship نباید Commitmentها و Transactionهای تاریخی قبلی را بی‌اعتبار کند.

**BREQ-PARTY-004 — Customer Operational History**

**Status:** Confirmed  
**Priority:** MVP Must

کاربران مجاز باید بتوانند Business History اصلی یک Customer Relationship را در Scope فعلی دنبال کنند، حداقل شامل:

- Customer Orders؛
- Sales Orders؛
- execution progress؛
- Delivery outcome.

این Requirement Customer 360 یا Advanced CRM ایجاد نمی‌کند.

Customer Relationship semantics و lifecycle پایه در Domain Model تثبیت شده‌اند.

**Additional Customer Relationship Decisions**

Customer Order جدید برای Customer Relationship غیرفعال قابل ثبت است، زیرا Request خود Commitment نیست.

با این حال، Customer Order مربوط تا Reactivation نباید Accepted شود یا مبنای Effective Commitment قرار گیرد.

Inactivation و Reactivation باید حداقل با Actor و timestamp قابل Trace باشند.

Contact در MVP اختیاری است.

**9\. Product & Offering Requirements**

Product مورد استفاده در جریان MVP باید در Company Scope مربوط قرار داشته باشد.

Good و Service باید از نظر Business Meaning متمایز باقی بمانند.

Physical Fulfillment Requirements این نسخه فقط برای **Good** اعمال می‌شوند.

Service می‌تواند در Sales Order وجود داشته باشد، اما Service Fulfillment و Service Completion در Scope v0.1 تعریف نمی‌شوند.

Product و Item نیز نباید مترادف شوند.

Business Rules این Boundaries را صریحاً تثبیت کرده‌اند.

هیچ Requirement جدیدی درباره Variant، Product Composition یا Manufacturing در این نسخه ایجاد نمی‌شود.

**10\. Customer Order Requirements**

**BREQ-SALES-001 — Customer Request Semantics**

Hamgam باید Customer Order را به‌عنوان Customer Request مستقل از Company Commitment مدیریت کند.

**BREQ-SALES-003 — Customer Order Capture**

Customer Order باید حداقل:

- Customer Relationship؛
- حداقل یک valid Line برای Acceptance؛
- Product؛
- Quantity

را ثبت کند.

Price یا requested commercial amount در Customer Order قابل ثبت ولی optional است.

ADR-011 (Confirmed): the production-phase creation UI selects Customer first, then captures one or more Good lines using searchable name or reference-code selectors, then optionally captures multiline order notes before final review and explicit create confirmation. Quantity uses the Product-owned unit automatically. (Customer Order notes authorized by the Product Owner, 2026-12-24.)

ADR-012 (Confirmed): step two supports selected bundles and independent lines. Users can customize each selected group before submission. Review and saved detail preserve the groups, including repeated Products on distinct lines. Pricing and discount are captured at Acceptance.

ADR-013 Phase 2 (Confirmed): a user authorized to create Customer Orders can execute an active Formula Set in step two, preview quantities and explicitly append results as editable independent lines and bundle groups. Repeated Products and bundles remain separate.

**BREQ-SALES-004 — Customer Order Decision**

Sales Actor باید بتواند Customer Order واجد شرایط را به‌صورت نهایی:

- Accepted
- Rejected

ثبت کند.

**BREQ-SALES-005 — Customer Order Historical Integrity**

پس از Accepted یا Rejected شدن Customer Order، Material Data آن نباید مستقیماً overwrite شود.

**BREQ-SALES-007 — Acceptance Eligibility**

Acceptance فقط زمانی معتبر است که Business Ruleهای Eligibility برقرار باشند؛ از جمله Active بودن Customer Relationship و وجود حداقل یک Line معتبر با Quantity مثبت.

**BREQ-SALES-008 — Decision Attribution**

Acceptance و Rejection باید حداقل از نظر Actor و timestamp قابل Trace باشند.

**Open Customer Order Editing**

تا زمانی که Customer Order در وضعیت Open است، Material Data آن قابل اصلاح است.

Decision نهایی روی آخرین نسخه معتبر Request اعمال می‌شود.

**Rejection Reason**

Hamgam باید امکان ثبت Rejection Reason را فراهم کند، ولی Reason در Standard v0.1 mandatory نیست.

Business Rules lifecycle اصلی Customer Order و finality تصمیم Acceptance/Rejection را تثبیت کرده‌اند.

**11\. Sales Order & Commitment Requirements**

**BREQ-SALES-002 — Explicit Effective Commitment**

Hamgam باید Effective Sales Commitment را به‌صورت مستقل از صرف وجود Sales Order Document تشخیص دهد.

**BREQ-SALES-011 — Draft Sales Order Preparation**

Sales Actor باید بتواند Sales Order را پیش از Commitment به‌صورت Draft آماده کند.

Draft هنوز execution واقعی Commitment را مجاز نمی‌کند.

ADR-010 (Confirmed): each new direct Sales Order line automatically captures current Product SalesUnitPrice. New Customer Order Acceptance captures reviewed current unit prices and optional order-level discount atomically. Derived Sales Orders and Commitments preserve those accepted facts; legacy accepted orders without pricing evidence retain prior capture behavior for new derivation. Line amount is quantity × captured unit price; total is the sum of line amounts in the common currency. No manual order price operation or override is supported. Changing Product price only affects later line capture; quantity-only edits retain the saved price.

**BREQ-SALES-012 — Effective Commitment Action**

ایجاد Effective Commitment باید Business Action مستقل باشد.

Approval به‌تنهایی Commitment ایجاد نمی‌کند.

**BREQ-SALES-013 — Commitment Snapshot**

در هنگام Effective Commitment حداقل Material Context زیر باید تثبیت شود:

- Customer Relationship / Customer Context؛
- Product؛
- Committed Quantity؛
- Committed Price / Monetary Amount؛
- Currency.

**BREQ-SALES-014 — Commitment Execution Eligibility**

فقط Sales Order دارای Effective Commitment می‌تواند منشأ Fulfillment واقعی باشد.

**Monetary Commitment**

هر Committed Sales Order Line باید committed monetary information معتبر داشته باشد.

Monetary Amount بدون Currency کامل نیست.

تمام Monetary Amountهای Sales Order در v0.1 باید Currency مشترک داشته باشند.

**Draft Mutability**

Material Commitment Data تا زمانی که Sales Order Draft است قابل اصلاح است.

Effective Commitment آخرین Draft معتبر را تثبیت می‌کند.

**Post-Commit Immutability**

پس از Effective Commitment، Material Commitment Data نباید با direct edit تغییر کند.

Sales Order Amendment / Revision mechanism خارج از Scope v0.1 و Deferred است.

این اصول مستقیماً از Commitment Rules موجود مشتق شده‌اند.

**12\. Customer Order → Sales Order Traceability**

**BREQ-SALES-006 — Customer Order / Sales Order Provenance**

اگر Sales Order از Customer Order ایجاد شود، provenance میان آنها باید حفظ شود.

**BREQ-SALES-009 — Accepted Source**

Sales Order مشتق‌شده فقط از Customer Order با وضعیت Accepted ایجاد می‌شود.

**BREQ-SALES-010 — Single Derived Sales Order**

هر Customer Order حداکثر منشأ یک Sales Order مشتق‌شده است.

Cancellation آن Sales Order ظرفیت ایجاد Sales Order مشتق‌شده دوم را آزاد نمی‌کند.

**BREQ-SALES-015 — Request-to-Commitment Provenance**

کاربر مجاز باید بتواند Customer Order مبنای Sales Order مشتق‌شده را تشخیص دهد.

**BREQ-SALES-016 — Line-level Source Traceability**

هر Sales Order Line مشتق‌شده باید Source Customer Order Line خود را مشخص کند.

**BREQ-SALES-017 — Business-visible Provenance**

Traceability نباید فقط internal باشد؛ کاربران Business مربوط نیز باید Source Relationship را تشخیص دهند.

**BREQ-SALES-018 — Historical Provenance Integrity**

پس از Effective Commitment، Source Customer Order و Source Lineها نباید retrospectively بازتعریف شوند.

**Derived Sales Order Scope**

در v0.1، Sales Order مشتق‌شده باید Product و Quantityهای Scope پذیرفته‌شده Customer Order را کامل حفظ کند.

Partial Acceptance Deferred است.

Committed Price می‌تواند با Price موجود در Customer Order متفاوت باشد.

در صورت وجود Price در Customer Order، Requested/Recorded Price و Committed Price باید به‌عنوان Business Facts مستقل قابل مشاهده باشند.

**Accepted but Uncommitted Visibility**

Sales Actor و Manager/Supervisor باید بتوانند میان حالات زیر تفاوت را تشخیص دهند:

- Accepted / No Sales Order
- Accepted / Draft Sales Order
- Accepted / Effective Commitment

اینها Status جدید Customer Order نیستند.

Business Rules مربوط به Source، cardinality و line-level traceability در Source of Truth تثبیت شده‌اند.

**13\. Fulfillment Requirements**

**BREQ-FUL-001 — Commitment Execution**

Hamgam باید امکان اجرای تمام یا بخشی از یک Sales Commitment را از طریق Fulfillment فراهم کند.

**BREQ-FUL-002 — Fulfillment Planning**

Fulfillment/Operations Actor باید بتواند Remaining Executable Commitment را در یک یا چند Fulfillment برنامه‌ریزی کند.

**BREQ-FUL-003 — Fulfillment Line Allocation**

Fulfillment باید مشخص کند چه Quantity از کدام Sales Order Line را اجرا می‌کند.

هر Fulfillment فقط Lineهای همان Sales Order را پوشش می‌دهد.

**BREQ-FUL-004 — Planning without Stock**

کمبود Stock نباید اصل Fulfillment Planning را Block کند.

**BREQ-FUL-005 — Execution Context**

Physical Fulfillment باید Warehouse مشخص داشته باشد و Destination لازم را پیش از physical execution در اختیار فرآیند قرار دهد.

**BREQ-FUL-006 — Fulfillment Visibility**

Status، Quantity و ارتباط Fulfillment با Commitment باید برای Actorهای مرتبط قابل تشخیص باشد.

**BREQ-FUL-007 — Physical Execution Start**

اولین Stock Departure، Physical Fulfillment را وارد In Progress می‌کند.

Planning یا Reservation چنین اثری ندارند.

**BREQ-FUL-008 — Multi-stage Execution Visibility**

Actorهای مرتبط باید بتوانند execution چندمرحله‌ای و Quantityهای Fulfillmentهای مختلف را تشخیص دهند.

**BREQ-FUL-009 — Open Execution Resolution**

Sales Order دارای Fulfillment باز نباید Final Closure یا Cancellation ناسازگار داشته باشد.

**BREQ-FUL-010 — Fulfillment Cancellation**

Fulfillment/Operations Actor باید بتواند Fulfillment واجد شرایط را قبل از Stock Departure Cancel کند.

پس از Stock Departure همان Fulfillment مستقیماً Cancel نمی‌شود.

**Fulfillment Granularity**

یک Fulfillment می‌تواند چند Sales Order Line از همان Sales Order را پوشش دهد.

یک Sales Order Line می‌تواند در چند Fulfillment اجرا شود.

Partial Fulfillment capability رسمی MVP است.

Domain Model نیز هر Sales Order را دارای 0..N Fulfillment می‌داند.

**14\. Inventory & Reservation Requirements**

**BREQ-INV-001 — Controlled Physical Stock Execution**

Physical Stock execution باید constraints مربوط به On-hand Stock، Fulfillment Quantity، Warehouse و Reservation Policy را رعایت کند.

**BREQ-INV-002 — Stock Situation Visibility**

Actorهای مرتبط باید وضعیت Stock لازم برای Fulfillment را در Warehouse مربوط تشخیص دهند.

Stock shortage باید در Planning قابل مشاهده باشد ولی Planning را ممنوع نمی‌کند.

**BREQ-INV-003 — Stock Reservation Capability**

Hamgam باید امکان:

- ایجاد Reservation؛
- مشاهده Reservation؛
- Release؛
- Consumption

را فراهم کند.

**BREQ-INV-004 — Reservation Quantity Visibility**

برای Fulfillment باید حداقل موارد زیر قابل تشخیص باشند:

- Fulfillment Quantity؛
- Active Reserved Quantity؛
- Quantity مصرف‌شده/Departed؛
- Quantity هنوز بدون Reservation.

**BREQ-INV-005 — Reservation Traceability**

Lifecycle material Reservation و ارتباط آن با Fulfillment و Stock Departure باید قابل Trace باشد.

**Multiple Reservations**

یک Good در یک Fulfillment می‌تواند چند Reservation داشته باشد، مشروط بر اینکه تمام Reservationهای Active آن execution در Warehouse معتبر همان Fulfillment باشند.

**Available Stock Boundary**

Available Stock Concept معتبر است، ولی Formula دقیق آن در v0.1 تعریف نمی‌شود.

تصمیم‌های قطعی Inventory این نسخه باید بر Business Facts تثبیت‌شده مانند On-hand Stock و Active Reservation تکیه کنند.

Business Rules Stock و Reservation این semantics را تثبیت کرده‌اند.

**15\. Physical Stock Departure Requirements**

**BREQ-INV-006 — Physical Stock Departure Recording**

Hamgam باید Stock Departure را به‌عنوان Business Fact مستقل خروج واقعی Stock از Warehouse ثبت کند.

**BREQ-INV-007 — Departure Eligibility**

Stock Departure باید در محدوده موارد زیر انجام شود:

- Fulfillment Quantity؛
- On-hand Stock؛
- Warehouse مربوط؛
- Reservation Policy جاری.

**BREQ-INV-008 — Departure Traceability**

Departed Quantity باید به Fulfillment و Good/Line مربوط قابل Trace باشد.

**BREQ-INV-009 — Immutable Physical Execution Fact**

Stock Departure ثبت‌شده Historical Fact است و نباید direct edit/delete یا rollback شود.

Stock Reversal / Correction mechanism در v0.1 Deferred است.

**Partial Departure**

یک Fulfillment می‌تواند طی چند Stock Departure جزئی به Quantity کامل execution خود برسد.

مجموع Departure نباید از Fulfillment Quantity تجاوز کند.

**Reservation Policy at Departure**

اگر Policy شرکت Reservation Required باشد، Stock Departure فقط در محدوده Reservation معتبر مجاز است.

اگر Policy Reservation Optional باشد، Stock Departure بدون Reservation نیز می‌تواند معتبر باشد، ولی سایر Core Invariantها همچنان لازم‌اند.

**Destination Before Departure**

پیش از اولین Stock Departure:

- Destination باید مشخص باشد؛
- Destination باید Snapshot شده باشد؛
- Warehouse Actor باید بتواند آن Context را تشخیص دهد.

Stock Departure و Delivery دو Business Transaction مستقل‌اند.

**16\. Shipment Requirements**

**BREQ-SHIP-001 — Minimal Shipment Recording**

**Priority:** MVP Should

Hamgam باید امکان ثبت minimal Shipment واقعی پس از Stock Departure را فراهم کند.

**BREQ-SHIP-002 — Shipment Traceability**

**Priority:** MVP Should

Shipment باید به Fulfillment مربوط و در صورت وجود Delivery متناظر قابل Trace باشد.

**BREQ-SHIP-003 — Shipment Optionality**

**Priority:** MVP Must

Shipment برای Successful Delivery mandatory نیست.

Direct Pickup / Direct Delivery معتبر است.

**BREQ-SHIP-004 — Shipment Is Not Fulfillment Outcome**

**Priority:** MVP Must

Shipment به‌تنهایی نباید Fulfillment را Completed یا Sales Order را Fulfilled کند.

**Minimal Shipment Information**

Shipment در v0.1 باید حداقل:

- Business Identity؛
- Fulfillment مربوط؛
- وقوع حرکت واقعی؛
- context پایه قابل Trace

داشته باشد.

موارد زیر الزام MVP نیستند:

- Carrier؛
- Tracking Number؛
- Route؛
- detailed Dispatch statuses؛
- detailed Logistics lifecycle.

Actual Shipment فقط پس از Stock Departure متناظر معتبر است.

هر Fulfillment حداکثر یک Shipment دارد.

**17\. Delivery Requirements**

**BREQ-DEL-001 — Delivery-based Fulfillment**

Successful Delivery باید منبع Fulfilled Quantity فیزیکی Good باشد.

Stock Departure یا Shipment به‌تنهایی Fulfilled Quantity ایجاد نمی‌کنند.

**BREQ-DEL-002 — Successful Delivery Recording**

Hamgam باید Successful Delivery را به‌عنوان Business Fact مستقل ثبت کند.

**BREQ-DEL-003 — Delivery Eligibility**

Successful Delivery فقط پس از Stock Departure کامل و متناظر Quantity نهایی Fulfillment معتبر است.

**BREQ-DEL-004 — Actual Receiver Context**

Delivery باید Context قابل فهمی از دریافت‌کننده واقعی ثبت کند.

Receiver Authorization model در این نسخه تعریف نمی‌شود.

**BREQ-DEL-005 — Delivery Completion Effect**

Successful Delivery باید:

- Fulfillment را Completed کند؛
- Fulfilled Quantity مربوط به Sales Order Lineها را افزایش دهد.

**BREQ-DEL-006 — Delivery Historical Integrity**

Product، Fulfillment، Delivered Quantity، Receiver Context و سایر Material Delivery Facts نباید بعداً direct overwrite شوند.

**Full Delivery per Fulfillment**

Successful Delivery یک Fulfillment باید تمام Quantity نهایی همان Fulfillment را پوشش دهد.

Partial Delivery در سطح Sales Order با چند Fulfillment مستقل بیان می‌شود.

**Failed Delivery**

Failed Delivery Attempt در v0.1 Delivery محسوب نمی‌شود.

Business Rules مربوط به Delivery semantics این Boundaryها را صریحاً تعریف کرده‌اند.

**18\. Document & Identification Requirements**

**BREQ-DOC-001 — Operational Business Identification**

Business Objectهای الزام‌شده باید Business Number پایدار و قابل استفاده در عملیات داشته باشند.

در v0.1 حداقل موارد زیر Business Number اجباری دارند:

- Customer Order؛
- Sales Order؛
- Fulfillment؛
- Delivery Document.

**BREQ-DOC-002 — Historical Number Continuity**

Cancellation یا Closure نباید Business Number یا reference تاریخی معتبر آن را بی‌اعتبار کند.

**BREQ-DOC-003 — Document / Business Fact Separation**

Document lifecycle نباید Business Fact تاریخی مرتبط را silently ایجاد، حذف یا بازتعریف کند.

**BREQ-DOC-004 — Document Traceability**

Documentهای الزام‌شده باید به Business Object یا Business Fact مربوط قابل Trace باشند.

**Cross-Domain References**

Business Number یک Object باید بتواند در Contextهای مرتبط سایر Domainها به‌عنوان reference عملیاتی شناخته شود.

این Requirement یک Process Number سراسری جدید ایجاد نمی‌کند.

**Referenced Number Stability**

Business Numberی که در Business Records دیگر reference شده، نباید به‌عنوان عملیات عادی تغییر کند.

**Document Boundaries**

برای Shipment یا Stock Departure الزام Document جدیدی در v0.1 ایجاد نمی‌شود.

Business Number semantics و uniqueness scope در Business Rules تثبیت شده‌اند.

**19\. Workflow & Approval Requirements**

**BREQ-WF-001 — Optional Business Preconditions**

Workflow یا Approval می‌تواند prerequisite یک Business Action باشد.

**BREQ-WF-002 — Configurable Action Preconditions**

Company باید بتواند Workflow/Approval را برای Business Actionهای منتخب داخل Scope MVP prerequisite کند.

هیچ Action خاصی در Standard MVP به‌صورت پیش‌فرض approval-required نیست.

**BREQ-WF-003 — Approval Traceability**

Approval باید به:

- Business Object / Action مربوط؛
- Actor؛
- timestamp

قابل Trace باشد.

**BREQ-WF-004 — Approval Is Not the Business Action**

Approval مثبت فقط prerequisite را satisfy می‌کند.

Approval نباید خود Commitment، Cancellation، Delivery یا سایر Business Factها را ایجاد کند.

**BREQ-WF-005 — Workflow Historical Isolation**

تغییر، reset، deletion یا revocation Workflow/Approval نباید Business Facts گذشته را rollback یا reinterpret کند.

**Rejected Approval**

Rejected Approval فقط Business Action وابسته را Block می‌کند.

Rejected Approval به‌خودی‌خود Customer Order را Rejected، Sales Order را Cancelled یا Business Object را وارد lifecycle دیگری نمی‌کند.

**Workflow Status Visibility**

در Objectهایی که Workflow فعال دارند، Business Status و Workflow Status باید مستقل از یکدیگر قابل تشخیص باشند.

Business Rules Workflow/Approval این semantic separation را الزام کرده‌اند.

**20\. Information & Traceability Requirements**

**BREQ-HIST-001 — Historical Transaction Reconstruction**

Business Context مادی Commitment، Fulfillment، Stock Departure و Delivery گذشته باید قابل فهم و بازسازی باشد.

**BREQ-HIST-002 — Master Data Change Isolation**

تغییر Customer، Product، Address یا سایر Current Master Data نباید Transactional Snapshot گذشته را silently تغییر دهد.

**BREQ-HIST-003 — Material Business Fact Attribution**

Business Decisionها و Facts material باید حداقل Actor و timestamp داشته باشند.

حداقل دامنه این Requirement:

- Acceptance / Rejection؛
- Customer Relationship Inactivation / Reactivation؛
- Effective Commitment؛
- Fulfillment Cancellation؛
- Stock Departure؛
- Sales Order Cancellation / Termination؛
- Shipment recording؛
- Successful Delivery.

**BREQ-HIST-004 — Immutable Provenance**

Historical provenance میان Business Facts نباید retrospectively بازتعریف شود.

**BREQ-HIST-005 — Historical Identifier Continuity**

Historical Business Numbers و References باید در طول زمان معتبر و قابل فهم باقی بمانند.

**Correction Principle**

هر Amendment، Correction، Reversal یا Return آینده باید:

- Fact اصلی را حفظ کند؛
- mechanism مستقل داشته باشد؛
- قابل Trace باشد.

این اصل خود mechanism مربوط را وارد Scope v0.1 نمی‌کند.

Historical Integrity در Business Rules Cross-cutting Core Invariant است.

**21\. Operational Visibility Requirements**

**BREQ-VIS-001 — Commitment and Execution Visibility**

کاربران مجاز باید حداقل بتوانند Committed، Delivered، Terminated و Remaining Executable Quantity را تشخیص دهند.

**BREQ-VIS-002 — Role-relevant Business Information**

Business Information باید متناسب با مسئولیت Actor قابل دسترسی باشد.

**BREQ-VIS-003 — Sales Operational Visibility**

Sales Actor باید بتواند حداقل موارد زیر را دنبال کند:

- Customer Request state؛
- Acceptance/Rejection؛
- Sales Order creation؛
- Effective Commitment؛
- Fulfillment progress؛
- Stock Departure/Shipment در سطح مناسب Sales؛
- Successful Delivery؛
- Remaining Commitment؛
- Terminated Quantity.

**BREQ-VIS-004 — Fulfillment Operational Visibility**

Operations باید بتواند:

- Commitment قابل اجرا؛
- Fulfillmentهای موجود؛
- planned/in-progress quantities؛
- Warehouse؛
- Destination؛
- Reservation state؛
- physical execution progress

را تشخیص دهد.

**BREQ-VIS-005 — Inventory Operational Visibility**

Warehouse Actor باید بتواند:

- On-hand Stock؛
- Active Reservation؛
- Fulfillment Quantity؛
- Departed Quantity؛
- constraints مؤثر بر Departure

را تشخیص دهد.

**BREQ-VIS-006 — Delivery Operational Visibility**

Delivery Actor باید بتواند:

- Fulfillmentهای مرتبط؛
- Stock Departure state؛
- Shipment در صورت وجود؛
- Destination؛
- Receiver Context موردنیاز

را تشخیص دهد.

**BREQ-VIS-007 — Attention / Exception Visibility**

Actorهای عملیاتی باید بتوانند Business Items نیازمند اقدام خود را بر اساس Facts جاری تشخیص دهند.

این Requirement Task Inbox یا Notification mechanism خاصی تحمیل نمی‌کند.

**Blocked Action Reason**

اگر Business Action به‌علت Rule معتبر قابل انجام نیست، Actor مربوط باید Business reason اصلی را تشخیص دهد؛ برای مثال:

- insufficient On-hand Stock؛
- insufficient Remaining Executable Commitment؛
- missing Reservation under Required policy؛
- unresolved Workflow/Approval prerequisite.

Error wording یا validation implementation متعلق به Functional Specification است.

**22\. Management Visibility Requirements**

**BREQ-VIS-008 — Aggregated End-to-End Management Visibility**

Manager/Supervisor باید علاوه بر individual Business Objects، بتواند وضعیت مجموعه‌ای از Orderها و Commitments را در Company Scope تشخیص دهد.

**BREQ-VIS-009 — Commitment Outcome Visibility**

Management باید Committed، Successfully Delivered، Remaining Executable و Explicitly Terminated Quantity را از هم تفکیک کند.

**BREQ-VIS-010 — Pending Stage / Bottleneck Visibility**

Management باید بتواند business conditions منتظر ادامه را تشخیص دهد؛ از جمله:

- Customer Requestهای undecided؛
- Accepted-but-Uncommitted؛
- Committed-but-Unplanned؛
- Commitmentهای دارای open Fulfillment؛
- Planned with insufficient current stock؛
- Departed-but-Undelivered؛
- Partially Fulfilled؛
- Fully Fulfilled؛
- Cancelled؛
- Closed with Explicit Termination.

این موارد الزاماً Business Status جدید نیستند.

**BREQ-VIS-011 — Execution Stage Visibility**

Management باید بتواند مراحل زیر را از هم متمایز کند:

- Planning؛
- Reservation؛
- Stock Departure؛
- Shipment؛
- Successful Delivery.

Aggregate Management Information باید به Business Objects و Facts واقعی مبنا قابل Trace باشد.

Product Vision، Reliable Management Information و Management Visibility را از ارزش‌های اصلی Hamgam می‌داند.

**23\. Cross-Domain Requirements**

**BREQ-XDOM-001 — End-to-End Business Consistency**

Sales، Fulfillment، Inventory، Shipment و Delivery باید یک جریان Business منسجم تشکیل دهند.

هیچ Domain نباید outcomeای ایجاد کند که prerequisiteهای Business Domainهای upstream را نقض کند.

**BREQ-XDOM-002 — Cross-Domain Quantity Consistency**

Quantityهای زیر باید در execution chain با یکدیگر سازگار باقی بمانند:

- Committed Quantity؛
- Fulfillment Quantity؛
- Reserved Quantity؛
- Departed Quantity؛
- Successfully Delivered Quantity؛
- Explicitly Terminated Quantity.

**BREQ-XDOM-003 — Commitment Resolution**

Hamgam باید بتواند بر اساس Business Facts واقعی تشخیص دهد یک Good Commitment:

- هنوز قابل execution است؛
- Partially Fulfilled است؛
- Fully Fulfilled است؛
- یا remainder آن به‌طور معتبر Terminated شده است.

**BREQ-XDOM-004 — No Semantic Shortcut**

مفاهیم زیر نباید جای یکدیگر استفاده شوند:

**Reservation ≠ Stock Departure**

**Stock Departure ≠ Shipment**

**Shipment ≠ Delivery**

**Delivery ≠ Delivery Document**

**BREQ-XDOM-005 — Cross-Domain Readiness Visibility**

برای Business Actionهای اصلی باید قابل تشخیص باشد که prerequisiteهای Business مرحله بعد برقرار هستند یا خیر.

این Requirement Global Ready / Not Ready Status ایجاد نمی‌کند.

Business Rules ترتیب و semantic distinctions کل زنجیره را تثبیت کرده‌اند.

**24\. Configurable Business Requirements**

**BREQ-CFG-001 — Stock Reservation Requirement Policy**

Company باید بتواند یکی از این دو Policy را انتخاب کند:

- **Reservation Optional**
- **Reservation Required before physical Stock Departure**

Default استاندارد v0.1:

**Reservation Optional**

**BREQ-CFG-002 — Workflow / Approval Preconditions**

Company باید بتواند Workflow یا Approval را برای Business Actionهای منتخب prerequisite کند.

**BREQ-CFG-003 — Core Invariant Protection**

Configuration نباید:

- Core Business Invariant؛
- Historical Integrity؛
- Canonical Business Semantics

را نقض کند.

**BREQ-CFG-004 — Explicit Configuration Only**

رفتار فقط زمانی Configurable محسوب می‌شود که در Specification مربوط صریحاً به‌عنوان Configurable Business Policy تأیید شده باشد.

در v0.1 فقط دو Policy رسمی وجود دارند:

**CP-01 — Stock Reservation Requirement**

**CP-02 — Workflow / Approval Preconditions**

Business Rules همین دو Policy را به‌عنوان Configurable Policies اصلی Scope فعلی تثبیت کرده‌اند.

**25\. Sales Order Fulfillment, Termination & Final States**

**BREQ-SALES-019 — Remaining Executable Commitment Visibility**

برای هر Good Sales Order Line باید موارد زیر قابل تشخیص باشند:

- Committed Quantity؛
- Successfully Delivered Quantity؛
- Explicitly Terminated Quantity؛
- Remaining Executable Commitment.

**Remaining Executable Commitment = Committed Quantity − Successfully Delivered Quantity − Explicitly Terminated Quantity**

**BREQ-SALES-020 — Derived Line Fulfillment Status**

Good Line fulfillment status باید از Successful Delivery مشتق شود:

- Not Fulfilled؛
- Partially Fulfilled؛
- Fulfilled.

**BREQ-SALES-021 — Order Progress Visibility**

Sales Actor و Manager/Supervisor باید progress کل Sales Order را با حفظ distinction مراحل execution مشاهده کنند.

**BREQ-SALES-022 — Sales Order Cancellation**

Sales Actor باید بتواند Sales Order دارای Effective Commitment را در شرایط معتبر Cancel کند، مشروط به اینکه:

- Successful Delivery قبلی وجود نداشته باشد؛
- Fulfillment باز resolve شده باشد.

**BREQ-SALES-023 — Explicit Termination**

Sales Actor باید بتواند Remaining Commitment را در سطح:

**Sales Order Line + Quantity**

به‌صورت صریح terminate کند.

**BREQ-SALES-024 — Cancelled vs Closed**

Final State باید میان این دو معنا تفاوت بگذارد:

**Cancelled:** هیچ Successful Delivery رخ نداده و Commitment کنار گذاشته شده است.

**Closed:** execution و Commitmentها resolve شده‌اند، از جمله حالت Full Delivery یا Partial Delivery + Explicit Termination remainder.

**BREQ-SALES-025 — Termination Traceability**

Explicitly Terminated Quantity باید Historical Fact مستقل باشد.

Termination نباید Fulfilled Quantity را افزایش دهد.

**BREQ-SALES-026 — Explicit Sales Order Closure**

Eligibility برای Closure باید از Business Facts مشتق شود، اما Final Closure در v0.1 یک Business Action صریح توسط Sales Actor است.

Full Successful Delivery Sales Order را eligible for Closure می‌کند، ولی به‌خودی‌خود آن را Closed نمی‌کند.

**Open Execution Constraint**

Quantityی که در Fulfillment باز قرار دارد نمی‌تواند هم‌زمان Terminated شود.

Fulfillment مربوط ابتدا باید resolve شود.

Business Rules distinction میان Cancelled، Closed، Delivered و Terminated را تثبیت کرده‌اند.

**26\. Historical Integrity Requirements**

Material Historical Facts زیر باید از direct overwrite محافظت شوند:

- Committed Customer Context؛
- Committed Product Context؛
- Committed Quantity؛
- Committed Price / Currency؛
- Customer Order Decision؛
- Customer Order source provenance؛
- executed Fulfillment Facts؛
- Stock Departure Facts؛
- Destination Snapshot پس از Departure؛
- Successful Delivery Facts؛
- Explicitly Terminated Quantity؛
- referenced Business Numbers؛
- Historical Quantity UoM.

Closed یا Cancelled شدن Business Object نباید Historical References را از بین ببرد.

Full field-by-field audit history همه Master Dataها الزام Business این نسخه نیست.

**27\. Deferred Requirements**

موارد زیر عمداً در v0.1 نهایی نمی‌شوند:

- Partial Acceptance؛
- Sales Order Amendment / Revision؛
- Variant؛
- Product Composition؛
- Service Fulfillment / Completion؛
- Service Composition؛
- Available Stock Formula؛
- Location-level Reservation؛
- Detailed Stock Movement Taxonomy؛
- Stock Transfer؛
- Stock Reversal / Correction؛
- Detailed Shipment Lifecycle؛
- Shipment Document Classification؛
- Delivery Attempt؛
- Returns؛
- Delivery Reversal / Correction؛
- Receiver Authorization؛
- UoM Conversion؛
- Multi-currency Sales Order؛
- Detailed Authorization Model؛
- Identifier / Business Number Generation؛
- Business Number Formatting؛
- Detailed Workflow Transition Rules؛
- Multi-company ERP Instance.

Business Rules نیز این موضوعات را Deferred نگه داشته‌اند.

**28\. Out-of-Scope Requirements**

Domainها و capabilities زیر خارج از Scope Business Requirements v0.1 هستند:

- Procurement؛
- Supplier Relationship؛
- Manufacturing؛
- Finance & Accounting؛
- Payroll؛
- Advanced CRM؛
- Maintenance؛
- Quality Management؛
- Project Management؛
- Advanced Logistics؛
- Returns؛
- Customer Portal / Self-service؛
- full Service Fulfillment.

این موارد ممکن است در Vision بلندمدت Hamgam وجود داشته باشند، اما Vision Scope نباید به MVP Requirement تبدیل شود.

**29\. Refinement Candidates, Traceability & Decision Summary**

**29.1 Business Rule Refinement Candidates**

موارد زیر باید در revision آینده Business Rules بررسی و در صورت تأیید رسمی شوند:

**BRRC-01 — Customer Relationship Initial State**  
Standard Customer Relationship جدید = Active.

**BRRC-02 — Request under Inactive Relationship**  
Customer Order جدید برای inactive Relationship مجاز است، ولی Acceptance تا Reactivation مجاز نیست.

**BRRC-03 — Monetary Commitment Requirement**  
Line-level committed monetary information برای Effective Commitment لازم است.

**BRRC-04 — Explicit Sales Order Closure**  
Closure eligibility از Facts مشتق می‌شود، ولی Final Closure Business Action صریح است.

**BRRC-05 — Reservation Policy Default**  
Default استاندارد CP-01 = Reservation Optional.

**BRRC-06 — Partial Stock Departure**  
یک Fulfillment می‌تواند طی چند Stock Departure جزئی execute شود.

**29.2 Domain Model Refinement Candidates**

**DMR-BREQ-01 — Customer Relationship Initial-state Semantics**

**DMR-BREQ-02 — Fulfillment ↔ Stock Departure Cardinality**  
Domain Model آینده باید multiple partial Stock Departure facts برای یک Fulfillment را صریح کند.

**DMR-BREQ-03 — Explicit Sales Order Closure Action**

**DMR-BREQ-04 — Material Business Fact Attribution**  
مدل آینده باید شیوه مفهومی attribution Actor + timestamp را برای Business Facts material بررسی کند.

Refinementهای قبلی Domain Model و Business Rules همچنان معتبرند.

**29.3 Glossary Refinement Candidates**

**GRC-07 — Remaining Executable Commitment**

**GRC-08 — Explicitly Terminated Quantity**

**GRC-BREQ-09 — Effective Sales Commitment**

تعریف Canonical صریح Effective Sales Commitment در Glossary آینده توصیه می‌شود تا distinction میان Sales Order Document و Commitment در Vocabulary نیز مستقیماً قابل reference باشد.

Business Rules Remaining Executable Commitment و Explicitly Terminated Quantity را قبلاً تعریف کرده‌اند.

**29.4 Open Questions**

**هیچ Open Question بنیادی یا Blocking برای Business Requirements v0.1 باقی نمانده است.**

تنها Dependency مهم فعلی:

Closure/Completion کامل Mixed Sales Order دارای unresolved Service Commitment تا تعریف Service Fulfillment semantics قابل تعیین کامل نیست.

این Dependency در Business Rules نیز صریحاً Deferred است.

**29.5 Canonical Semantic Distinctions**

تمام Functional Specifications بعدی MUST distinctions زیر را حفظ کنند:

**Company ≠ Organization ≠ Organizational Unit**

**Party ≠ Customer ≠ Customer Relationship**

**Customer Order ≠ Sales Order**

**Request ≠ Acceptance ≠ Commitment**

**Commitment ≠ Execution**

**Fulfillment ≠ Stock Reservation**

**Stock Reservation ≠ Stock Departure**

**Stock Departure ≠ Shipment**

**Shipment ≠ Delivery**

**Delivery ≠ Delivery Document**

**Fulfillment ≠ Fulfilled Status**

**Termination ≠ Fulfillment**

**Closed ≠ Cancelled**

**Business Lifecycle ≠ Workflow**

**Business Status ≠ Workflow Status**

**Approval ≠ Commitment**

**Approval ≠ Authorization**

**Product ≠ Item**

**Good ≠ Service**

**Identifier ≠ Business Number**

**Document Number ⊂ Business Number**

**Address ≠ Warehouse Location**

**Historical Fact ≠ Current Master Data**

این distinctions در Business Rules به‌عنوان Canonical Semantic Distinctions تثبیت شده‌اند.

**29.6 End-to-End Acceptance Direction**

Business Requirements v0.1 از نظر سطح Business زمانی محقق شده‌اند که Hamgam بتواند بدون نقض Core Invariantها:

1. Customer Relationship موردنیاز را مدیریت کند.
2. Customer Request را به‌صورت Customer Order ثبت و درباره آن تصمیم Business بگیرد.
3. Request پذیرفته‌شده را بدون مخلوط‌کردن Acceptance و Commitment به Sales Order تبدیل کند.
4. Effective Commitment معتبر و Historical Snapshot آن را تثبیت کند.
5. تمام یا بخشی از Commitment را از طریق Fulfillment برنامه‌ریزی کند.
6. Reservation Policy انتخاب‌شده Company را رعایت کند.
7. physical Stock Departure معتبر را ثبت کند.
8. Shipment optional را در صورت استفاده مستقل از Departure و Delivery نگه دارد.
9. Successful Delivery را به‌عنوان تنها منبع Physical Fulfilled Quantity ثبت کند.
10. Partial Fulfillment و Remaining Executable Commitment را به‌درستی مدیریت کند.
11. Cancellation، Explicit Termination و Closure را بدون تحریف Historical Delivery Facts مدیریت کند.
12. End-to-End lineage و Historical Context را حفظ کند.
13. Operational Actors را از readiness، blocked conditions و actions موردنیاز آگاه کند.
14. Management را به اطلاعات aggregate اما traceable درباره progress، bottlenecks، fulfillment و termination مجهز کند.
15. Workflow/Approval را در صورت Configuration به‌عنوان prerequisite نگه دارد، نه جایگزین Business Action.
16. Configuration را به Policyهای رسمی محدود کند و Core Invariantها را قابل شکستن نکند.

**Decision Summary**

Business Requirements v0.1 یک Business Capability Baseline برای اولین End-to-End flow Hamgam ایجاد می‌کند که در آن:

- Customer Request از Company Commitment جداست.
- Acceptance خود Commitment نیست.
- Effective Commitment فقط از Sales Order ایجاد می‌شود.
- Commitment و execution مفاهیم مستقل‌اند.
- Physical execution می‌تواند چندمرحله‌ای باشد.
- Planning الزاماً به Stock availability وابسته نیست.
- Reservation allocation است، نه physical movement.
- Stock Departure یک Business Fact مستقل است.
- Shipment optional و مستقل از Delivery است.
- Successful Delivery تنها منبع Physical Fulfilled Quantity است.
- Partial Fulfillment با چند Fulfillment پشتیبانی می‌شود.
- Explicit Termination fulfillment جعل نمی‌کند.
- Closed و Fully Fulfilled یک معنا ندارند.
- Business Stateها تا حد ممکن از Business Facts واقعی مشتق می‌شوند.
- Historical Facts و Snapshots در برابر تغییرات آینده محافظت می‌شوند.
- Workflow و Approval ممکن است Action را محدود کنند ولی Business Fact را ایجاد نمی‌کنند.
- Operational Visibility بر actionability و Business readiness متمرکز است.
- Management Visibility aggregated ولی traceable است.
- Configuration در Core محدود، صریح و کنترل‌شده باقی می‌ماند.
- Domainهای آینده بدون Business Need واقعی وارد MVP نمی‌شوند.

**Business Requirements Discovery:** Completed  
**Business Requirements Decision Baseline:** Approved  
**Business Requirements v0.1:** Draft for Review
