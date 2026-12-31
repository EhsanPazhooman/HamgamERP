**Hamgam ERP — Business Rules**

**Version:** 0.1  
**Status:** Draft for Review  
**Product:** Hamgam ERP  
**Specification Type:** Business Rules  
**Discovery State:** Completed  
**Decision Baseline:** Approved

**1\. Purpose & Scope**

این سند Business Ruleهای پایه Hamgam ERP را برای Scope فعلی محصول تعریف می‌کند.

Business Rule در این سند مشخص می‌کند چه چیزی در Business Domain باید درست بماند، چه عملی تحت چه شرایطی مجاز یا غیرمجاز است، چه مقادیری از Business Facts مشتق می‌شوند، و چه محدودیت‌هایی مستقل از UI و Implementation باید رعایت شوند.

Business Rules حلقه میان موارد زیر هستند:

**Product Vision → Domain Vocabulary → Domain Model → Business Rules → Functional Specifications → Architecture**

این سند درباره Screen، Form، Button، API، Database Schema، ORM، Class Design، Framework، Permission Implementation، Validation Implementation یا Error Message تصمیم‌گیری نمی‌کند.

**2\. Source Documents & Authority**

Source of Truth این نسخه عبارت است از:

**Product Vision v0.1**  
**Domain Glossary v0.1**  
**Domain Model v0.1**  
**Approved Business Rules Decision Baseline**

Product Vision، Hamgam را بر اصل **Standard-first, Configurable where needed** بنا می‌کند و MVP را بر فرآیند End-to-End Customer Order → Delivery متمرکز می‌داند.

Domain Model نیز Scope فعلی را در دو لایه Shared / Foundational Concepts و MVP Flow تعریف کرده و Multi-company Instance را خارج از Scope v0.1 قرار داده است.

Refinementهای GR-01..GR-06 ثبت‌شده در Domain Model بر نسخه اولیه Glossary حاکم محسوب می‌شوند.

**3\. Business Rule Principles**

تمام Ruleهای این سند باید مستقل از Implementation تفسیر شوند.

MUST یا MUST NOT نشان‌دهنده Core Business Constraint است.

MAY یک رفتار معتبر Domain را نشان می‌دهد و لزوماً به معنی Configuration نیست.

رفتاری فقط زمانی Configurable محسوب می‌شود که صریحاً به‌عنوان **Configurable Business Policy** ثبت شده باشد.

Configuration نباید Core Invariant، Historical Integrity یا Canonical Business Semantics را نقض کند.

Business Status و Workflow Status مستقل هستند.

Business Fact و Document مستقل هستند.

Historical Fact نباید با تغییر بعدی Master Data، Workflow یا Document silently بازنویسی شود.

**4\. Rule Classification**

Ruleهای این نسخه در Categoryهای زیر استفاده می‌شوند:

**Structural**, **Cardinality**, **Eligibility**, **Lifecycle**, **Quantity**, **Consistency**, **Derivation**, **Historical Integrity**, **Uniqueness**, **Temporal**, **Decision**, **Snapshot** و **Cross-Domain Consistency**.

از نظر قابلیت Configuration نیز Ruleها یکی از سه حالت دارند:

**Core Invariant** — Configuration نباید آن را بشکند.  
**Configurable Business Policy** — Company می‌تواند میان چند رفتار معتبر انتخاب کند.  
**Deferred Domain Policy** — تصمیم‌گیری تا Specification مربوط به Domain آینده به تعویق افتاده است.

تمام Ruleهای این سند Confirmed هستند مگر آنکه صریحاً Deferred ذکر شوند.

**5\. Shared / Foundational Rules**

**BR-SHARED-001 — Company Scope**

هر Business Transaction عملیاتی در Scope فعلی MUST متعلق به Company همان ERP Instance باشد.

**BR-SHARED-002 — Historical Integrity**

Historical Business Facts و Transactional Snapshots MUST NOT در اثر تغییر Master Data، Workflow یا سایر اطلاعات جاری silently بازنویسی شوند.

این اصل مستقیماً با اصول پایه Domain Model درباره Historical Business Facts و Transactional Snapshot هم‌راستا است.

**BR-SHARED-003 — Business Number Reuse**

Business Number یک Business Object پس از Cancellation یا Closure MUST NOT برای Business Object دیگری reuse شود.

**BR-SHARED-004 — Referenced Business Number**

Business Numberی که در Business Records دیگر مورد reference قرار گرفته است MUST NOT silently تغییر کند.

**BR-SHARED-005 — Required Business Numbers**

در v0.1 حداقل Customer Order، Sales Order، Fulfillment و Delivery Document MUST دارای Business Number باشند.

**BR-SHARED-006 — Quantity UoM Compatibility**

تا زمانی که UoM Conversion Specification تعریف نشده است، Quantityهایی که در یک execution chain باید جمع یا مقایسه شوند MUST دارای Unit of Measure یکسان باشند.

**BR-SHARED-007 — Product Snapshot**

اطلاعات مادی Product مورد استفاده در یک Commitment MUST مستقل از تغییرات بعدی Product Master Data قابل بازسازی و فهم تاریخی باقی بماند.

**BR-SHARED-008 — Customer Snapshot**

اطلاعات مادی Customer مورد استفاده در Commitment MUST به‌گونه‌ای حفظ شود که تغییرات بعدی Party یا Customer Master Data معنای Commitment گذشته را تغییر ندهد.

**BR-SHARED-009 — Historical Master Data References**

Master Data دارای Business History MUST NOT به شکلی حذف شود که Historical Referenceهای معتبر شکسته شوند.

Inactive یا retired شدن آن نباید Identity تاریخی را حذف کند.

**BR-SHARED-010 — Historical UoM**

Unit of Measure ثبت‌شده در Quantity تاریخی بخشی از معنای همان Quantity است و MUST NOT در اثر تغییرات بعدی Reference Data بازتفسیر شود.

**BR-SHARED-011 — Business Number Uniqueness**

Business Number MUST در Scope زیر یکتا باشد:

**Company + Business Object Type**

یک شماره یکسان MAY در دو Business Object Type متفاوت در همان Company وجود داشته باشد.

Domain Model همین scope یکتایی را برای Business Number تثبیت کرده است.

**BR-SHARED-012 — Document Number**

Document Number specialization از Business Number برای Document است و MUST NOT یک Business Identity شماره‌ای مستقل و موازی ایجاد کند.

**BR-SHARED-013 — Historical Number References**

Closed یا Cancelled شدن یک Business Object MUST NOT Business Number یا reference تاریخی معتبر آن را بی‌اعتبار کند.

**BR-SHARED-014 — Positive Operational Quantity**

Quantity عملیاتی Customer Order Line، Committed Sales Order Line، Fulfillment Line، Stock Reservation، Stock Departure و Delivery MUST بزرگ‌تر از صفر باشد.

Zero یا Negative Quantity MUST NOT برای بیان Cancellation، Return یا Reversal استفاده شود.

**6\. Company & Organization Rules**

Company مرز اقتصادی/حقوقی اصلی Business Activity در Scope فعلی است.

Organization یا Organizational Unit مالک Business Transactionهای Company محسوب نمی‌شوند مگر Specification آینده Domain مربوطه صریحاً چنین معنایی تعریف کند.

در Scope v0.1 هر ERP Instance برای یک Company مشخص استفاده می‌شود؛ Multi-company Instance همچنان Deferred است.

**7\. Party & Customer Relationship Rules**

**BR-PARTY-001 — Customer Relationship Uniqueness**

برای هر ترکیب Party + Company حداکثر یک Customer Relationship پایدار MAY وجود داشته باشد.

**BR-PARTY-002 — Commitment Eligibility**

Effective Sales Commitment برای Customer Relationship غیرفعال MUST NOT ایجاد شود.

ثبت Customer Order یا آماده‌سازی Draft Sales Order به‌خودی‌خود Commitment محسوب نمی‌شود.

**BR-PARTY-003 — Existing Commitments after Inactivation**

Inactive شدن Customer Relationship MUST NOT Commitmentهای معتبر قبلی را از بین ببرد یا execution آنها را متوقف کند.

**BR-PARTY-004 — Reactivation Identity**

اگر همان Party دوباره Customer همان Company شود، همان Customer Relationship قبلی MUST Reactivate شود.

**BR-PARTY-005 — Relationship Parties**

Party و Company تشکیل‌دهنده یک Customer Relationship MUST NOT با طرف‌های دیگری جایگزین شوند.

**BR-PARTY-006 — Open Orders after Inactivation**

Inactive شدن Customer Relationship MUST NOT به‌تنهایی Customer Orderهای Open را Rejected کند.

Customer Relationship در Domain Model Entity مستقلی با Identity و Lifecycle است و برای هر Party + Company حداکثر یک Relationship پایدار وجود دارد.

**8\. Product & Offering Rules**

**BR-PROD-001 — Product Company Scope**

Product مورد استفاده در Customer Order، Sales Order، Fulfillment و Inventory execution MUST متعلق به همان Company باشد.

ADR-011 (Confirmed): each newly created Good MUST have a Product-owned authoritative UoM from the approved reference catalog. New Customer Order lines MUST use that unit. Existing Goods require compatible explicit configuration; assignment or change MUST preserve historical transaction units and MUST reject unsafe changes after recorded use.

ADR-010 (Confirmed): newly created sellable Goods MUST have one positive IRR SalesUnitPrice. Authorized Product maintenance MAY change the current price under an expected version. Existing Goods with no configured price cannot supply new Sales Order lines.

ADR-012 (Confirmed): Product Bundle codes MUST be unique within the Company. A bundle MUST contain at least one existing same-company Product with positive quantity. Its indicative value is unavailable if any current component price is missing. Deactivation excludes it from new order selection. Saved order groups retain the original name, code and customized line grouping.

ADR-013 (Confirmed): Formula Set codes MUST be unique within the Company. Bound results MUST resolve to an eligible Good with its current Product-owned UoM or to an active same-company Product Bundle. Bound quantities are nonnegative and bundle quantities are whole. Zero emits no proposed item. Any calculation or binding error rejects the entire preview.

ADR-013 Phase 2 (Confirmed): order transfer requires a current preview and eligible same-company Products, including each Product in a proposed bundle. A failed transfer MUST leave the draft intact. Previously added items retain their quantities and grouping if the Formula Set changes.

**BR-PROD-002 — Physical Fulfillment Scope**

Physical Fulfillment rules در v0.1 فقط برای Good معتبر هستند.

Service MAY در Sales Order وجود داشته باشد، اما Service Execution و Service Fulfillment همچنان Deferred هستند.

Domain Model Product را در Baseline به دو semantic kind یعنی Good و Service تقسیم کرده و Service Fulfillment را Deferred کرده است.

**9\. Customer Order Rules**

**BR-SALES-001 — Request Is Not Commitment**

Customer Order یک Customer Request است و MUST NOT به‌خودی‌خود Effective Sales Commitment محسوب شود.

**BR-SALES-012 — Acceptance Eligibility**

Customer Order فقط در صورت Active بودن Customer Relationship MAY به Accepted برسد.

**BR-SALES-013 — Acceptance / Rejection Finality**

در v0.1، Accepted و Rejected Business Decisions نهایی Customer Order هستند.

تغییر مستقیم میان Accepted و Rejected یا بازگشت مستقیم آنها به Open مجاز نیست.

**BR-SALES-014 — Customer Order Material Data**

پس از Accepted یا Rejected شدن Customer Order، Material Data آن MUST NOT مستقیماً overwrite شود.

**BR-SALES-036 — Non-empty Accepted Order**

Customer Order فقط زمانی MAY Accepted شود که حداقل یک Customer Order Line معتبر با Quantity مثبت داشته باشد.

Customer Order Open MAY پیش از آن ناقص باشد.

Domain Model lifecycle سطح بالای Customer Order را Open / Accepted / Rejected تعریف کرده و Accept/Reject را Business Decision مستقل می‌داند.

**10\. Customer Order → Sales Order Rules**

**BR-SALES-003 — Line-level Traceability**

اگر Sales Order از Customer Order ایجاد شود، Line-level traceability MUST حفظ شود.

Product خارج از Customer Order مبنا MUST NOT به Sales Order مشتق‌شده اضافه شود.

**BR-SALES-010 — Partial Acceptance Boundary**

تا زمانی که Partial Acceptance مدل نشده است، Productها و Quantityهای پذیرفته‌شده در Sales Order مشتق‌شده MUST با Customer Order مبنا سازگار و کامل باشند.

**BR-SALES-015 — Accepted Source**

Sales Order مشتق‌شده فقط MAY از Customer Order با وضعیت Accepted ایجاد شود.

**BR-SALES-025 — Historical Provenance**

Sales Order مستقیمی که Effective Commitment ایجاد کرده است MUST NOT بعداً به‌صورت retrospective به Customer Order منسوب و «مشتق‌شده» از آن تلقی شود.

**BR-SALES-026 — Single Derived Sales Order**

Cancellation یک Sales Order مشتق‌شده MUST NOT ظرفیت ایجاد Sales Order دوم از همان Customer Order را آزاد کند.

**BR-SALES-027 — Single Customer Order Source**

در v0.1 هر Sales Order مشتق‌شده MUST حداکثر یک Customer Order مبنا داشته باشد.

Aggregation چند Customer Order در یک Sales Order Deferred است.

**BR-SALES-028 — Source Line Immutability**

در Draft، source Customer Order Line MAY فقط در محدوده همان Customer Order مبنا اصلاح شود.

پس از Effective Commitment، source line MUST NOT تغییر کند.

Domain Model نیز هر Customer Order را حداکثر منشأ یک Sales Order دانسته و line-level traceability را الزامی کرده است.

**11\. Sales Order Commitment Rules**

**BR-SALES-002 — Effective Commitment Required for Fulfillment**

Fulfillment واقعی فقط برای Sales Order دارای Effective Commitment MAY ایجاد شود.

Draft Sales Order MUST NOT منشأ execution واقعی تعهد باشد.

**BR-SALES-004 — Document Is Not Commitment**

وجود Sales Order Document به‌تنهایی MUST NOT به معنی Effective Sales Commitment باشد.

**BR-SALES-007 — Customer Order Acceptance Is Not Commitment**

Accepted شدن Customer Order MUST NOT به‌خودی‌خود Effective Sales Commitment ایجاد کند.

**BR-SALES-011 — Committed Price Snapshot**

Price نهایی Sales Commitment MAY با Price ثبت‌شده در Customer Order متفاوت باشد.

Committed Price MUST به‌صورت Transactional Snapshot در Sales Order حفظ شود.

ADR-010 (Confirmed): Sales MUST capture Product SalesUnitPrice when creating a direct line and when its Product changes. For Customer Orders accepted under the 2026-12-24 pricing decision, Acceptance MUST atomically capture valid current IRR unit prices and a non-negative order discount no greater than the exact gross total, after review of those prices. A change to a reviewed price MUST require renewed review. Derivation and Commitment MUST preserve the accepted prices and discount. Legacy Accepted orders without that snapshot retain the prior derivation-time capture rule for newly created Sales Orders; no historical amounts are backfilled. Quantity-only maintenance MUST retain the captured price. Missing current prices MUST reject the affected creation atomically. Manual Sales Order price override is retired. Commitment remains an explicit action; existing captured historical prices MUST be preserved.

**BR-SALES-016 — Material Commitment Data**

حداقل موارد زیر Material Commitment Data هستند:

**Customer Relationship**  
**Product**  
**Committed Quantity**  
**Committed Price / Monetary Amount**

پس از Effective Commitment، این داده‌ها MUST NOT مستقیماً overwrite شوند.

تغییر آنها نیازمند Amendment/Revision mechanism مستقل و قابل‌ردیابی است.

**BR-SALES-022 — Single Currency Commitment**

Committed Monetary Amountهای یک Sales Order در v0.1 MUST Currency مشترک داشته باشند.

Multi-currency Sales Order Deferred است.

**BR-SALES-024 — Draft under Inactive Relationship**

Draft Sales Order MAY برای Customer Relationship غیرفعال وجود داشته باشد، اما MUST NOT به Effective Commitment برسد تا Relationship دوباره Active شود.

**BR-SALES-036 — Minimum Commitment Content**

Sales Order فقط زمانی MAY Effective Commitment ایجاد کند که حداقل یک Sales Order Line معتبر با Quantity مثبت داشته باشد.

Domain Model وجود Sales Order Document را از Effective Commitment متمایز کرده و material modification پس از Commitment را نیازمند mechanism قابل‌ردیابی دانسته است.

**12\. Sales Order Lifecycle & Cancellation Rules**

**BR-SALES-005 — Open Fulfillment Blocks Cancellation**

Sales Order دارای Fulfillment باز MUST NOT Final Cancellation شود.

**BR-SALES-008 — Cancellation before Execution Resolution**

Sales Order دارای Effective Commitment، در صورت نبود Fulfillment باز، MAY با Business Decision صریح Cancel شود.

Cancellation فقط remaining unexecuted commitment را خاتمه می‌دهد و MUST NOT Historical Business Facts را تغییر دهد.

**BR-SALES-020 — Partial Delivery Prevents Cancelled State**

Sales Order دارای Successful Delivery قبلی MUST NOT به وضعیت Cancelled برسد.

Remaining Commitment آن MAY terminate شود و Order در نهایت Closed شود.

**BR-SALES-029 — Cancelled Is Final**

Cancelled Sales Order MUST NOT دوباره Draft یا Committed شود.

**BR-SALES-030 — Closed Is Final**

Closed Sales Order MUST NOT مستقیماً reopen شود.

**BR-SALES-031 — Open Fulfillment Blocks Closure**

Sales Order دارای Fulfillment Planned یا In Progress MUST NOT به Closed برسد.

**BR-SALES-037 — Cancelled vs Closed**

اگر هیچ Successful Delivery رخ نداده باشد و کل Commitment کنار گذاشته شود، Sales Order MUST Cancelled محسوب شود، نه Closed.

اگر Successful Delivery قبلاً رخ داده باشد و remainder با Business Decision معتبر خاتمه یابد، Sales Order MAY پس از resolve شدن تمام executionها Closed شود.

Domain Model نیز Sales Order و Fulfillment Cancellation را مستقل دانسته و Sales Order دارای Fulfillment باز را غیرقابل Cancellation نهایی می‌داند.

**13\. Remaining Commitment Rules**

**BR-SALES-032 — Remaining Executable Commitment**

برای Good Line:

**Remaining Executable Commitment = Committed Quantity − Successfully Delivered Quantity − Explicitly Terminated Quantity**

**BR-SALES-033 — Termination Historical Integrity**

Explicitly Terminated Quantity یک Historical Business Fact است و MUST NOT مستقیماً overwrite شود.

**BR-SALES-034 — No Termination of Active Execution**

Commitmentی که Quantity آن در Fulfillment باز قرار دارد MUST NOT هم‌زمان terminate شود.

Fulfillment مربوط ابتدا باید به شکل معتبر resolve شود.

**BR-SALES-019 — Termination Is Not Fulfillment**

Termination باقی‌مانده Commitment MUST NOT Fulfilled Quantity را افزایش دهد.

**14\. Fulfillment Structural Rules**

**BR-FUL-001 — Sales Order Ownership**

هر Fulfillment MUST دقیقاً متعلق به یک Sales Order باشد.

هر Fulfillment Line MUST فقط Sales Order Line متعلق به همان Sales Order را اجرا کند.

**BR-FUL-018 — Non-empty Fulfillment**

Fulfillment معتبر MUST حداقل یک Fulfillment Line با Quantity مثبت داشته باشد.

Empty Fulfillment به‌عنوان Business Execution Object معتبر نیست.

**BR-FUL-012 — One Fulfillment Line per Sales Order Line**

در یک Fulfillment، هر Sales Order Line MUST حداکثر یک Fulfillment Line داشته باشد.

همان Sales Order Line MAY در Fulfillmentهای مختلف اجرا شود.

**BR-FUL-016 — Final Sales Order**

Fulfillment جدید MUST NOT برای Sales Order Closed یا Cancelled ایجاد شود.

**15\. Fulfillment Quantity Rules**

**BR-FUL-002 — No Over-fulfillment**

Active Fulfillment Quantity MUST NOT از Committed Quantity مربوط به Sales Order Line تجاوز کند.

**BR-FUL-017 — Remaining Commitment Cap**

مجموع Quantity Fulfillmentهای باز MUST NOT از Remaining Executable Commitment مربوط تجاوز کند.

**BR-DEL-010 — Delivered Quantity Cap**

مجموع Successfully Delivered Quantity یک Sales Order Line MUST NOT از Effective Committed Quantity آن تجاوز کند.

**16\. Fulfillment Lifecycle Rules**

**BR-FUL-004 — Planning without Stock**

Fulfillment MAY حتی بدون وجود Stock کافی Planned شود.

Stock availability constraint در Reservation و Stock Departure اعمال می‌شود، نه صرف Planning.

**BR-FUL-007 — In Progress Derivation**

Fulfillment با اولین physical execution fact وارد In Progress می‌شود.

Planning یا Reservation به‌تنهایی MUST NOT آن را In Progress کند.

در Scope فعلی، اولین Stock Departure حداقل یک physical execution fact قطعی است.

**BR-FUL-008 — Cancellation after Stock Departure**

پس از وقوع Stock Departure، همان Fulfillment MUST NOT مستقیماً Cancel شود.

Reversal، Return یا Exception mechanism مرتبط Deferred است.

**BR-FUL-009 — Executed Facts Are Immutable**

پس از شروع Stock Departure، Product، Sales Order Line و Quantity اجراشده MUST NOT بازنویسی شوند.

اصلاح remainder فقط زمانی مجاز است که Historical Facts اجراشده را تغییر ندهد و Reservation consistency حفظ شود.

**BR-FUL-010 — Completion**

Physical Fulfillment فقط با Successful Delivery متناظر MAY Completed شود.

Stock Departure یا Shipment به‌تنهایی Completion ایجاد نمی‌کنند.

**BR-FUL-014 — Cancelled Fulfillment Finality**

Cancelled Fulfillment MUST NOT Reactivate شود.

**BR-FUL-015 — Completed Fulfillment Finality**

Completed Fulfillment MUST NOT دوباره به Planned یا In Progress برگردد.

Domain Model lifecycle Fulfillment را Planned / In Progress / Completed / Cancelled معرفی کرده و Successful Delivery را عامل Completion می‌داند.

**17\. Warehouse & Destination Rules**

**BR-FUL-005 — Fulfillment Warehouse Change**

Warehouse یک Fulfillment MAY تا پیش از Stock Departure با Business Change قابل‌ردیابی تغییر کند.

Reservationهای ناسازگار Warehouse قبلی MUST ابتدا Released شوند.

پس از Stock Departure، Warehouse همان Fulfillment MUST NOT تغییر کند.

**BR-INV-009 — Warehouse Company Scope**

Warehouse Fulfillment MUST متعلق به همان Company مربوط به Sales Order باشد.

**BR-INV-012 — Single Active Reservation Warehouse**

یک Fulfillment MUST NOT هم‌زمان Active Reservation در بیش از یک Warehouse داشته باشد.

**BR-FUL-011 — Destination Required before Departure**

Destination یک physical Fulfillment MUST پیش از اولین Stock Departure مشخص و Snapshot شده باشد.

**BR-FUL-006 — Destination Immutability after Departure**

Destination Snapshot MAY تا قبل از Stock Departure با Business Change قابل‌ردیابی اصلاح شود.

پس از Stock Departure، Destination همان execution MUST NOT بازنویسی شود.

**BR-FUL-013 — Address Snapshot**

Destination Address باید به‌صورت Value Snapshot نگه‌داری شود.

تغییر Address در Customer یا Party MUST NOT Destination Fulfillment موجود را silently تغییر دهد.

Domain Model Fulfillment را مالک Transactional Destination می‌داند و Address را از Warehouse Location کاملاً متمایز می‌کند.

**18\. Stock & Stock Reservation Rules**

**BR-INV-002 — Non-negative On-hand**

On-hand Stock MUST NOT منفی شود.

Stock Departure Quantity MUST NOT از On-hand Stock موجود در Inventory Context مربوط بیشتر باشد.

**BR-INV-010 — Reservation Scope**

در v0.1 Stock Reservation در حد:

**Good + Warehouse + Quantity + Fulfillment**

تعریف می‌شود.

Location-level Reservation Deferred است.

**BR-INV-003 — Reservation vs Fulfillment Quantity**

مجموع Active Reservationهای یک Good در Fulfillment MUST NOT از Quantity همان Good در Fulfillment تجاوز کند.

**BR-INV-004 — No Over-reservation**

Active Reservations در یک Inventory Context MUST NOT مجموعاً از On-hand Stock مربوط تجاوز کنند.

**BR-INV-005 — Reservation Adjustment**

اگر Fulfillment Quantity کاهش یابد، Reservation مازاد MUST Released شود.

**BR-INV-007 — Cancellation Releases Reservation**

Cancellation یک Fulfillment MUST تمام Active Reservationهای مصرف‌نشده آن را Released کند.

**BR-INV-008 — Partial Consumption**

Stock Reservation باید متناسب با Quantity واقعی Stock Departure Consumed شود.

اگر بخشی از Reservation هنوز Stock Departure نشده باشد، remainder MAY Active باقی بماند مگر اینکه Released شود.

**BR-INV-011 — Multiple Reservations**

یک Good در یک Fulfillment MAY چند Stock Reservation داشته باشد، مشروط بر اینکه تمام Quantity Invariantهای مربوط رعایت شوند.

**BR-INV-013 — No Active Reservation after Completion**

Completed Fulfillment MUST NOT Active Stock Reservation باقی‌مانده داشته باشد.

Domain Model Reservation را Entity مستقل با lifecycle Active / Released / Consumed تعریف کرده و Consumed شدن را به Stock Departure واقعی متصل کرده است.

**19\. Configurable Stock Reservation Policy**

**BR-INV-001 — Reservation Requirement Policy**

**Classification: Configurable Business Policy**

Company MAY یکی از دو Policy زیر را انتخاب کند:

**Reservation Optional**

یا

**Reservation Required before physical Stock Departure**

اگر Reservation ایجاد شده باشد، execution MUST در هر دو Policy با Reservation معتبر سازگار باشد.

Configuration MUST NOT Rules مربوط به On-hand، Quantity، Warehouse consistency یا Historical Traceability را نقض کند.

**20\. Stock Departure Rules**

**BR-INV-006 — Stock Departure Quantity**

Stock Departure مرتبط با Fulfillment MUST با Quantity physical execution سازگار باشد.

Over-departure مجاز نیست.

Stock Departure کمتر از Quantity نهایی Fulfillment، آن Fulfillment را برای Successful Delivery کامل آماده نمی‌کند.

**BR-DEL-003 — Departure before Delivery**

Successful Delivery یک physical Fulfillment فقط پس از Stock Departure کامل و متناظر معتبر است.

**BR-DEL-004 — Direct Delivery**

Direct Pickup یا Direct Delivery نیز MUST دارای Stock Departure مستقل و قبلی باشد.

Delivery MUST NOT به‌خودی‌خود Stock Departure محسوب شود.

Domain Model Stock Departure را Business Transaction مستقل از Delivery می‌داند.

**21\. Shipment Rules**

**BR-SHIP-001 — Actual Shipment after Stock Departure**

Shipment واقعی یک Fulfillment MUST NOT پیش از Stock Departure متناظر رخ دهد.

**BR-SHIP-002 — Shipment Optionality**

Shipment برای Delivery mandatory نیست.

Shipment MAY پس از Stock Departure برای همان execution ایجاد یا مرتبط شود.

Direct Pickup / Delivery معتبر است.

**BR-SHIP-003 — Shipment Is Not Fulfillment Completion**

Shipment بدون Successful Delivery MUST NOT باعث Completed شدن Fulfillment یا Fulfilled شدن Sales Order Line شود.

در v0.1 هر Fulfillment حداکثر یک Shipment دارد؛ execution نیازمند چند Shipment باید با چند Fulfillment بیان شود. Detailed Shipment Lifecycle همچنان Deferred است.

**22\. Delivery Rules**

**BR-DEL-001 — Delivery-based Fulfillment**

Fulfilled Quantity برای Good MUST از Successful Delivery مشتق شود.

Shipment یا Stock Departure MUST NOT به‌تنهایی Fulfilled Quantity را افزایش دهد.

**BR-DEL-002 — Full Delivery of a Fulfillment**

Successful Delivery یک Fulfillment MUST Quantity نهایی همان Fulfillment را کامل پوشش دهد.

Partial Delivery در سطح Sales Order با چند Fulfillment بیان می‌شود.

**BR-DEL-006 — Actual Receiver Context**

Successful Delivery MUST Business Context دریافت‌کننده واقعی را ثبت کند.

Receiver Authorization model همچنان Deferred است.

**BR-DEL-009 — Delivery Historical Integrity**

Product، Fulfillment، Delivered Quantity، Receiver Context و سایر اطلاعات مادی Successful Delivery پس از ثبت MUST NOT مستقیماً overwrite شوند.

Correction یا Reversal آینده باید mechanism مستقل و traceable داشته باشد.

Domain Model Delivery را خود Business Fact تحویل موفق فیزیکی می‌داند و Failed Delivery Attempt را Delivery محسوب نمی‌کند.

**23\. Delivery Document Rules**

**BR-DEL-005 — Required Delivery Document**

هر Delivery ثبت‌شده MUST دارای Delivery Document متناظر باشد.

حالت پایدار Delivery بدون Delivery Document معتبر نیست.

**BR-DEL-007 — Document Consistency**

Business-critical information در Delivery Document MUST با Delivery Fact متناظر سازگار باشد.

**BR-DEL-008 — Document Lifecycle Does Not Rewrite Delivery**

Void، Correction یا lifecycle change مربوط به Delivery Document MUST NOT به‌خودی‌خود Delivery Business Fact را حذف یا باطل کند.

Historical Trace باید حفظ شود.

Domain Model هر Delivery ثبت‌شده را ملزم به Delivery Document کرده و هر Delivery Document را ثبت‌کننده دقیقاً یک Delivery می‌داند.

**24\. Fulfilled Quantity & Status Derivation**

**BR-SALES-017 — Fulfilled Quantity**

Fulfilled Quantity هر Sales Order Line برابر مجموع Successfully Delivered Quantityهای مرتبط با همان Line است.

**BR-SALES-018 — Line Fulfillment Status**

برای Good Line:

**Not Fulfilled** اگر Fulfilled Quantity = 0

**Partially Fulfilled** اگر:

0 < Fulfilled Quantity < Effective Committed Quantity

**Fulfilled** اگر:

Fulfilled Quantity = Effective Committed Quantity

**BR-SALES-035 — Overall Good Fulfillment Status**

Overall physical fulfillment status Sales Order نیز MUST از Successful Delivery Facts مربوط به Good Lines مشتق شود.

Termination باقی‌مانده Commitment MUST NOT به‌عنوان Fulfillment محسوب شود.

Domain Model نیز Fulfilled Quantity را صریحاً بر Successful Delivery بنا کرده است.

**25\. Mixed Good + Service Sales Orders**

**BR-SALES-021 — Mixed Sales Order**

Sales Order MAY هم Good و هم Service داشته باشد.

تکمیل Good Lines MUST NOT به‌تنهایی unresolved Service Commitment را resolve کند.

تا زمان تعریف Service Fulfillment semantics، Closure کامل Sales Order دارای unresolved Service Commitment قابل استنتاج صرف از Physical Delivery Rules نیست.

**26\. Workflow & Approval Rules**

**BR-WF-001 — Configurable Preconditions**

**Classification: Configurable Business Policy**

Company MAY Workflow یا Approval را precondition یک Business Action قرار دهد.

Workflow یا Approval MUST NOT به‌خودی‌خود Business Fact متناظر را ایجاد کند.

**BR-WF-002 — Approval Is Not Commitment**

Approval و Business Action دو Business Facts متمایز هستند.

Approval MUST NOT به‌خودی‌خود Effective Commitment محسوب شود.

**BR-WF-003 — Workflow Historical Isolation**

تغییر، reset یا حذف Workflow MUST NOT Business Facts قبلی را rollback یا بازنویسی کند.

**BR-APP-001 — Approval Revocation**

Revocation یا invalidation بعدی Approval MUST NOT Business Fact حاصل از Action قبلی را خودکار حذف کند.

اصلاح آن Business Fact نیازمند Business Mechanism مستقل است.

Workflow در Domain Model optional و orthogonal به Business Lifecycle است؛ Approval نیز Business Decision Record و مستقل از Authorization تعریف شده است.

**27\. Monetary & Quantity Value Rules**

Quantity یک Value Concept شامل:

**Amount + Unit of Measure**

است.

Monetary Amount یک Value Concept شامل:

**Amount + Currency**

است.

مقدار عددی بدون UoM نباید به‌عنوان Quantity کامل تفسیر شود.

مقدار پولی بدون Currency نباید Monetary Amount کامل محسوب شود.

**28\. Cross-Domain Consistency Rules**

ترتیب مفهومی جریان فیزیکی MVP عبارت است از:

**Customer Relationship  
→ Customer Order (optional)  
→ Sales Order Effective Commitment  
→ Fulfillment  
→ optional Stock Reservation  
→ Stock Departure  
→ optional Shipment  
→ Successful Delivery**

قواعد Cross-Domain حاکم بر این زنجیره عبارت‌اند از:

Active Customer Relationship prerequisite ایجاد Commitment جدید است.

Effective Commitment prerequisite Fulfillment است.

Remaining Executable Commitment سقف Fulfillment Planning است.

Stock availability prerequisite Planning نیست، اما Stock Departure را محدود می‌کند.

Reservation allocation است، نه Stock Departure.

Stock Departure خروج واقعی Stock است، نه Delivery.

Shipment حرکت کالا است، نه Successful Delivery.

Successful Delivery physical Fulfillment را Completed می‌کند و Fulfilled Quantity را افزایش می‌دهد.

Open Fulfillment مانع Final Closure و Final Cancellation ناسازگار Sales Order است.

Historical Delivery Facts با termination یا cancellation بعدی از بین نمی‌روند.

Workflow MAY prerequisite باشد ولی Business Fact متناظر را تولید نمی‌کند.

Master Data changes MUST NOT معنای Transaction گذشته را تغییر دهند.

این زنجیره و Semantic Distinctionهای اصلی در Domain Model نیز تثبیت شده‌اند.

**29\. Confirmed Configurable Business Policies**

فقط دو Policy بنیادی در Scope فعلی به‌عنوان Configurable تثبیت شده‌اند.

**CP-01 — Stock Reservation Requirement**

Company می‌تواند Reservation را برای physical Stock Departure اختیاری یا اجباری کند.

**CP-02 — Workflow / Approval Preconditions**

Company می‌تواند Workflow یا Approval را prerequisite Business Actionهای مشخص قرار دهد.

هیچ‌کدام از این Policyها اجازه شکستن Core Invariantهای این سند را نمی‌دهند.

**30\. Historical Integrity Rules**

Historical Integrity یک Cross-cutting Core Invariant است.

به‌طور خاص، موارد زیر MUST از overwrite مستقیم محافظت شوند:

Committed Product Context  
Committed Customer Context  
Committed Quantity  
Committed Price / Currency  
Customer Order Decision  
Customer Order source provenance  
Executed Fulfillment Facts  
Stock Departure Facts  
Destination Snapshot پس از Departure  
Successful Delivery Facts  
Explicitly Terminated Quantity  
Referenced Business Numbers  
Historical Quantity UoM

Correction، Amendment، Return و Reversal در آینده باید با Business Mechanismهای مستقل و traceable مدل شوند، نه با بازنویسی Fact گذشته.

**31\. Deferred Rules & Boundaries**

Business Rules v0.1 عمداً Rule کامل برای موارد زیر ارائه نمی‌کند:

**Partial Acceptance**  
**Sales Order Amendment / Revision**  
**Variant**  
**Product Composition**  
**Service Fulfillment / Service Completion**  
**Available Stock Formula**  
**Location-level Reservation / Execution**  
**Detailed Stock Movement Taxonomy**  
**Stock Transfer / Reversal**  
**Shipment Detailed Lifecycle**  
**Delivery Attempt**  
**Returns**  
**Delivery Reversal / Correction**  
**Receiver Authorization**  
**Supplier Relationship**  
**Procurement**  
**Manufacturing**  
**Finance / Accounting effects**  
**UoM Conversion**  
**Multi-currency Sales Order**  
**Detailed Authorization Model**  
**Identifier / Business Number Generation**  
**Business Number Formatting**

این موارد هنگام تحلیل Domain مربوطه باز خواهند شد و نباید با inference یا workaround ضمنی در Functional Specification حل شوند.

**32\. Domain Model Refinement Candidates**

**DMR-01 — Sales Order Source Cardinality**

در v0.1:

**Sales Order → 0..1 Customer Order Source**

Aggregation چند Customer Order به یک Sales Order Deferred است.

**DMR-02 — Fulfillment Line Uniqueness**

در یک Fulfillment، یک Sales Order Line حداکثر یک Fulfillment Line دارد.

**DMR-03 — Partial Reservation Consumption**

Business Rules اجازه Quantity-based partial consumption Stock Reservation را می‌دهند.

Domain Model آینده باید بررسی کند آیا lifecycle فعلی Active / Released / Consumed برای نمایش partially-consumed Reservation کافی است یا refinement لازم دارد.

**DMR-04 — Sales Order Final-state Semantics**

Sales Order lifecycle documentation باید semantics دقیق زیر را منعکس کند:

**Cancelled:** هیچ Successful Delivery رخ نداده و Commitment کنار گذاشته شده است.

**Closed:** Business execution/commitmentها resolve شده‌اند؛ از جمله حالت full delivery یا partial delivery + explicit termination remainder.

**33\. Glossary Refinement Candidates**

**GRC-07 — Remaining Executable Commitment**

**مقدار تعهد قابل اجرای باقی‌مانده — Remaining Executable Commitment**

Derived Business Concept:

**Committed Quantity − Successfully Delivered Quantity − Explicitly Terminated Quantity**

**GRC-08 — Explicitly Terminated Quantity**

**مقدار تعهد خاتمه‌یافته — Explicitly Terminated Quantity**

بخشی از Commitment که با Business Decision صریح و بدون Successful Fulfillment خاتمه یافته است.

این مفهوم MUST از Delivered Quantity، Fulfilled Quantity و Cancelled Fulfillment Quantity متمایز بماند.

**34\. Open Questions**

در پایان Business Rules Discovery هیچ Open Question بنیادی و Blocking برای Scope فعلی Business Rules v0.1 باقی نمانده است.

موضوعات حل‌نشده این سند عمداً Deferred هستند.

تنها Deferred Dependency قابل توجه این است که Closure کامل Mixed Sales Order دارای Service Line تا زمان تعریف Service Fulfillment semantics قابل تعیین کامل نیست.

**35\. Canonical Semantic Distinctions**

Business Rules و Specificationهای بعدی MUST تمایزهای زیر را حفظ کنند:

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

Domain Glossary و Domain Model نیز مجموعه اصلی این Semantic Distinctionها را به‌عنوان Vocabulary پایه تثبیت کرده‌اند.

**36\. Decision Summary**

Business Rules v0.1 یک مدل Standard-first برای جریان MVP ایجاد می‌کند که در آن:

Customer Request از Company Commitment جداست.

Commitment فقط از Sales Order معتبر ایجاد می‌شود.

Execution فقط در محدوده Commitment باقی‌مانده مجاز است.

Physical Stock Factها از Logistics و Delivery Factها جدا هستند.

Successful Delivery تنها منبع Fulfilled Quantity برای Good است.

Termination فقط remaining obligation را خاتمه می‌دهد و Delivery جعل نمی‌کند.

Business Stateها تا حد امکان از Business Facts مشتق می‌شوند.

Workflow و Approval می‌توانند رفتار را محدود کنند، ولی معنای Business Fact را جایگزین نمی‌کنند.

Historical Facts و Transactional Snapshots در برابر تغییرات بعدی محافظت می‌شوند.

Configuration فقط در Policyهای مشخص مجاز است و Core Invariantهای Domain را تغییر نمی‌دهد.

**Approval State**

**Product Vision v0.1:** Approved Source  
**Domain Glossary v0.1:** Approved Source with Confirmed Refinements  
**Domain Model v0.1:** Approved Source  
**Business Rules Discovery:** Completed  
**Business Rules Decision Baseline:** Approved  
**Business Rules v0.1:** Draft for Review
