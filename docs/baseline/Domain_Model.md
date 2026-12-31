**Hamgam ERP — Domain Model Decision Baseline**

**Baseline Version:** 0.1 Candidate  
**Status:** Proposed for Approval  
**Source of Truth:** Product Vision v0.1 + Domain Glossary v0.1 + Domain Model Discovery Rounds 01–23

**1\. Purpose**

این Baseline مجموعه تصمیم‌های تأییدشده‌ای است که باید مبنای تدوین Domain Model v0.1 قرار گیرد.

این سند هنوز Domain Model نهایی نیست و وارد Database Schema، API، Class Design، ORM، Microservice Design یا سایر تصمیم‌های Implementation نمی‌شود.

**2\. Modeling Scope**

**Confirmed**

Domain Model v0.1 دو لایه را پوشش می‌دهد:

1. **Shared / Foundational Concepts**
2. **MVP Flow: Customer Order → Delivery**

Domainهای دورتر فقط برای تعیین Boundary در نظر گرفته می‌شوند.

**Current ERP Instance Scope**

در مدل فعلی:

- هر ERP Instance برای **یک Company مشخص** استفاده می‌شود.
- Business Transactionهای عملیاتی در Scope همان Company قرار دارند.
- Multi-company instance modeling فعلاً خارج از Scope v0.1 است.

این تصمیم محدودیت Vision بلندمدت Hamgam نیست.

**3\. Core Modeling Principles**

**Confirmed**

- Domain Model بر **Business Meaning** استوار است، نه Persistence.
- Entity، Document و Business Transaction مفاهیم مترادف نیستند.
- Business Lifecycle از Workflow Lifecycle مستقل است.
- Business Status از Workflow Status مستقل است.
- Domain Event یک Business Fact است، نه الزام معماری Event-driven.
- Role با Entity پایه اشتباه گرفته نمی‌شود.
- Historical Business Facts نباید با overwrite معنای گذشته تغییر داده شوند.
- Transactional Snapshot باید از تغییرات بعدی Master Data مستقل بماند.

**4\. Context / Domain Boundaries**

نام دقیق Bounded Contextها هنوز الزام معماری ایجاد نمی‌کند، اما مسئولیت‌های مفهومی زیر از تصمیم‌های Discovery حاصل شده‌اند:

**Enterprise Structure**

مسئول:

- Company
- Organization
- Organizational Unit
- Job
- Position

**Business Parties**

مسئول:

- Person
- Party abstraction
- Customer role
- Customer Relationship
- Contact role
- Employee role
- Supplier boundary

**Product & Offering**

مسئول:

- Product
- Good
- Service
- Item boundary

**Sales**

مسئول:

- Customer Order
- Customer Order Line
- Sales Order
- Sales Order Line
- Business commitment

**Fulfillment**

مسئول:

- Fulfillment
- Fulfillment Line
- execution of Sales Order commitments
- Shipment در حد MVP
- Delivery

**Inventory & Warehouse**

مسئول:

- Warehouse
- Location
- Stock
- Stock Reservation
- minimal Stock Movement semantics

**Shared Documents & Workflow**

مسئول مفاهیم مشترک:

- Document
- Business Status
- Workflow Status
- Workflow
- Approval

**Shared Reference & Identification**

مسئول مفاهیم مشترک:

- Master Data classification
- Reference Data classification
- Identifier
- Business Number
- Document Number
- Quantity
- Monetary Amount
- Address

**5\. Foundational Entities and Concepts**

**Company — Entity**

Company یک مفهوم عمومی برای موجودیت حقوقی/اقتصادی است.

«تحت مدیریت Hamgam بودن» جزء Definition ذاتی Company نیست و توسط System Scope تعیین می‌شود.

در Scope فعلی، یک Company موضوع اصلی مدیریت هر ERP Instance است.

**Person — Entity**

Person دارای Identity مستقل از Roleهای خود است.

یک Person می‌تواند در Contextهای مختلف Employee، Contact یا Party باشد و ممکن است با User مرتبط شود.

**Party — Domain Abstraction**

Party Entity مستقل با Identity جداگانه نیست.

Party شکل عمومی اشاره به:

- Person
- Company

در یک Business Relationship است.

**User — Entity**

User یک Product-level Entity مستقل است.

رابطه User با Person اختیاری است.

جزئیات Authentication و Authorization خارج از این Baseline است.

**6\. Business Roles**

**Customer**

Customer یک Business Role یک Party نسبت به Company است.

Customer خود Person یا Company نیست.

**Customer Relationship — Entity**

رابطه مشتری Entity صریح بین:

**Party ↔ Company**

است.

قواعد:

- دارای Identity و Lifecycle است.
- برای هر Party + Company حداکثر یک Customer Relationship پایدار وجود دارد.
- می‌تواند Active، Inactive و دوباره Active شود.
- Transactionهای تاریخی با غیرفعال‌شدن آن از بین نمی‌روند.

**Customer master data (Product Owner authorized, 2026-12-24)**

Customer Relationship owns the Company-scoped customer code and current display name, phone, address and national identifier. Customer code is user-editable, case-insensitively unique within Company across active and inactive relationships, and independent of stable relationship identity. Person/Company comes from the existing typed Party reference. A relationship's Party participant is immutable. Optional contact information remains absent when unknown. Historical transaction facts retain their original meaning.

**Employee**

Employee همچنان Role یک Person در رابطه کاری با Company است.

وجود Relationship Entity برای رابطه کاری Confirmed است، اما نام Canonical آن تا HR Specification Deferred است.

**Contact**

Contact Role یک Person نسبت به Party یا Business Relationship مشخص است.

وجود Relationship صریح Confirmed است، اما نام Canonical آن تا CRM Specification Deferred است.

**Supplier**

Supplier به‌عنوان Business Role حفظ می‌شود.

Supplier Relationship و Procurement Model در v0.1 مدل‌سازی نمی‌شوند.

**7\. Organization Model**

**Organization — Entity**

- متعلق به Company است.
- برای فعالیت Company در Hamgam الزامی نیست.
- یک Company می‌تواند در آینده بیش از یک Organization داشته باشد.

**Organizational Unit — Dependent Entity**

- دقیقاً متعلق به یک Organization است.
- می‌تواند Parent Organizational Unit در همان Organization داشته باشد.
- خارج از Organization مالک خود معنای مستقل ندارد.

**Job — Master Data Entity**

Job یک تعریف قابل‌استفاده مجدد از نوع/ماهیت شغلی است.

**Position — Dependent Entity**

- متعلق به Organization است.
- می‌تواند به Organizational Unit متصل باشد.
- می‌تواند به Job مرتبط شود.
- Assignment اشخاص/Employeeها به Position فعلاً Deferred است.

Organizational Unit مالک Business Transactionهای Company نیست.

**8\. Product Model**

**Product — Entity**

هر Product:

- متعلق به یک Company است؛
- در Scope همان Company تعریف و مدیریت می‌شود؛
- در Baseline دقیقاً یکی از دو semantic kind زیر است:
  - Good
  - Service

**SalesUnitPrice — current Good attribute**

Confirmed by ADR-011: Product owns the current authoritative UoM for each Good. Existing Goods remain unconfigured until a compatible unit is explicitly assigned. Historical line units remain captured on each transaction.

Confirmed by ADR-010 for the first production release. Product owns one positive IRR monetary unit price per Good. Existing Goods may have an unconfigured price until explicitly maintained. Direct Sales Order lines capture the current price on creation or Product replacement and retain that captured price through quantity-only edits and Commitment. New Customer Order Acceptance captures current unit prices and order discount, both of which are inherited by derived Sales Orders and their Commitment. Historical missing acceptance pricing remains absent. Existing historical prices remain intact.

**Good / Service**

Good و Service Entity مستقل از Product نیستند؛ نوع معنایی Product هستند.

**Product name and code — Product master data (Product Owner authorized, 2026-12-31)**

Product owns a user-editable display name and code. Names are required when creating a Product or saving its details and may be shared by multiple Products. The required code is case-insensitively unique within the Company. ProductId remains the stable identity used by orders, inventory, bundle components and formula bindings. Changing the current name or code preserves historical facts and snapshots.

**Product Bundle — Product master data (ADR-012, Confirmed)**

Owned by Product within one Company, a bundle holds a unique code, name, optional description, active status and one or more Product references with positive quantities. UoM and indicative value are resolved from the components.

**Formula Set — Product master data (ADR-013, Confirmed)**

A company-scoped Formula Set has a unique code, name, optional description and active status. It owns ordered variables and ordered formulas. A formula can bind to a Product or Product Bundle by stable identity. The Phase 1 preview produces temporary proposed quantities.

**Item**

Product و Item همچنان دو مفهوم مجزا هستند.

Product Composition و Manufacturing semantics فعلاً Deferred هستند.

**Service**

Sales Order می‌تواند Service داشته باشد، اما Service Fulfillment در v0.1 مدل کامل نمی‌شود.

**9\. Sales Model**

**Customer Order — Document / Aggregate Candidate**

Customer Order درخواست Customer است، نه تعهد Company.

قواعد:

- دقیقاً به یک Customer Relationship متعلق است.
- Lifecycle سطح بالا:
  - Open
  - Accepted
  - Rejected
- Accept/Reject یک Business Decision مستقل است.
- Partial Acceptance فعلاً Deferred است.
- پس از ایجاد Commitment مبتنی بر آن، اطلاعات مادی مبنای تعهد نباید مستقیماً بازنویسی شود.

**Customer Order Line — Dependent Entity**

- دقیقاً متعلق به Customer Order است.
- Lifecycle مستقل ندارد.
- به Product اشاره می‌کند.
- ADR-012 (Confirmed): A line may carry a Customer Order group ID and the selected bundle's captured name and code. Independent lines have no group. Master changes never rewrite this snapshot.

**Sales Order — Document / Aggregate Candidate**

Sales Order نماینده Commitment پذیرفته‌شده Company است.

اما:

**وجود Sales Order Document ≠ Effective Sales Commitment**

Lifecycle سطح بالا:

- Draft
- Committed
- Closed
- Cancelled

قواعد:

- دقیقاً به یک Customer Relationship متعلق است.
- Customer Order برای ایجاد آن الزامی نیست.
- Fulfillment فقط پس از Effective Commitment مجاز است.
- تغییرات مادی پس از Commitment باید از Business Mechanism قابل ردیابی انجام شوند.
- Mechanism دقیق Amendment/Revision فعلاً Deferred است.

**Customer Order → Sales Order**

- هر Customer Order حداکثر به یک Sales Order منتهی می‌شود.
- ممکن است هیچ Sales Order ایجاد نشود.
- Sales Order مستقیم بدون Customer Order نیز معتبر است.

اگر Sales Order از Customer Order ایجاد شود:

- Line-level traceability باید حفظ شود.
- Sales Order Line باید منشأ Customer Order Line خود را مشخص کند.
- Product جدید خارج از Customer Order مبنا قابل اضافه‌شدن نیست.

Partial Acceptance همچنان Deferred است.

**10\. Sales Order Fulfillment Status**

Fulfillment Status خود Sales Order یک State مستقل قابل تغییر دستی نیست.

برای Goodها، وضعیت‌هایی مانند:

- Not Fulfilled
- Partially Fulfilled
- Fulfilled

از Business Facts واقعی استخراج می‌شوند.

**Fulfilled Quantity = Successfully Delivered Quantity**

Shipment یا خروج Stock به‌تنهایی Sales Order را Fulfilled نمی‌کند.

**11\. Fulfillment Model**

**Fulfillment — Entity / Aggregate Candidate**

Fulfillment واحد اجرای تمام یا بخشی از تعهد یک Sales Order است.

هر Sales Order می‌تواند:

**0..N Fulfillment**

داشته باشد.

Fulfillment:

- فقط پس از Commitment Sales Order ایجاد می‌شود؛
- دقیقاً به یک Sales Order مربوط است؛
- می‌تواند چند Sales Order Line را پوشش دهد؛
- می‌تواند چند Good متفاوت را پوشش دهد؛
- در Fulfillment فیزیکی دقیقاً از یک Warehouse استفاده می‌کند؛
- مقصد Transactional خود را Own می‌کند.

Lifecycle سطح بالا:

- Planned
- In Progress
- Completed
- Cancelled

Successful Delivery باعث Completed شدن Fulfillment فیزیکی می‌شود.

**Fulfillment Line — Dependent Entity**

Fulfillment Line مشخص می‌کند:

چه مقدار از کدام Sales Order Line در یک Fulfillment مشخص اجرا می‌شود.

یک Sales Order Line می‌تواند در چند Fulfillment Line مختلف اجرا شود.

**Quantity Invariant**

برای هر Sales Order Line:

**مجموع Quantity Fulfillmentهای فعال ≤ Committed Quantity**

Over-fulfillment در Baseline مجاز نیست.

Fulfillment لغوشده Quantity تعهد را مصرف نمی‌کند و مقدار آن دوباره قابل برنامه‌ریزی است.

**12\. Fulfillment Cancellation**

Sales Order و Fulfillment Cancellation مستقل دارند.

اما:

- Sales Order با Fulfillment باز نمی‌تواند Cancellation نهایی شود.
- Fulfillmentهای باز باید ابتدا طبق Lifecycle خود خاتمه یابند.
- لغو یک Fulfillment الزاماً به معنای لغو Sales Order نیست.

پس از Partial Delivery، remainder تعهد می‌تواند با Business Decision صریح خاتمه یابد.

Transactionهای Delivered گذشته همچنان معتبر باقی می‌مانند.

**13\. Warehouse & Inventory Model**

**Warehouse — Entity / Aggregate Candidate**

هر Warehouse:

- دقیقاً متعلق به یک Company است.
- می‌تواند چند Location داشته باشد.
- برای معتبر بودن به Organization یا Organizational Unit نیاز ندارد.

**Location — Dependent Entity**

- دقیقاً متعلق به یک Warehouse است.
- Identity دارد.
- خارج از Warehouse خود معنای مستقل ندارد.

Stock الزاماً Location-level نیست.

**14\. Stock**

Stock یک Entity مستقل نیست.

Stock یک **Quantitative Domain Concept** درباره مقدار فیزیکی Product/Item در یک Inventory Context مشخص است.

در v0.1:

- Warehouse-level Stock معتبر است.
- Location برای تمام Stockها mandatory نیست.
- Sales Fulfillment فقط Good را مستقیماً Reserve می‌کند.
- Item Reservation مربوط به Manufacturing یا Domainهای آینده است.

**15\. Stock Reservation**

**Stock Reservation — Entity**

Stock Reservation یک Inventory Entity مستقل با Identity و Lifecycle است.

در MVP، Reservation برای یک Fulfillment مشخص انجام می‌شود و حداقل شامل معنای:

- Good
- Warehouse
- Quantity
- Fulfillment

است.

Fulfillment می‌تواند چند Stock Reservation داشته باشد.

**Reservation Policy**

وجود Reservation برای هر Fulfillment mandatory نیست.

اگر Reservation استفاده شود:

- execution باید با Reservation معتبر سازگار باشد؛
- substitution یا تغییر منبع نباید silently انجام شود.

Lifecycle حداقلی:

- Active
- Released
- Consumed

Released ≠ Consumed

Reservation هنگام **خروج واقعی Stock از Warehouse** Consumed می‌شود.

**16\. Stock Movement**

Stock Movement در v0.1 فقط در حد Minimal Concept Confirmed است:

Business Transactionی در Inventory Domain که تغییر فیزیکی Stock در Inventory Context، از جمله ورود، خروج یا جابه‌جایی Stock را بیان می‌کند.

خروج فیزیکی Stock از Warehouse یک Business Transaction مستقل است.

موارد زیر Deferred هستند:

- taxonomy کامل Movementها؛
- Receipt / Issue semantics؛
- Transfer rules؛
- Location movement rules؛
- reversal rules؛
- Documents مربوط به Movement.

**17\. Shipment**

**Shipment — Entity**

Shipment:

- Entity دارای Identity و Lifecycle مستقل است؛
- با Delivery یکی نیست؛
- در Scope v0.1 فقط Shipment مربوط به Fulfillment فروش مدل می‌شود.

هر Fulfillment:

**0..1 Shipment**

دارد.

چند Shipment برای یک execution باید با چند Fulfillment بیان شود.

**Deferred**

- Lifecycle دقیق Shipment
- Shipment status set
- Shipment Dispatched Domain Event
- اینکه Shipment ذاتاً Document است یا خیر
- Logistics-specific semantics

**18\. Delivery**

**Delivery — Entity + Business Transaction**

Delivery خودِ واقعیت تحویل موفق فیزیکی کالا است.

Delivery:

- با Shipment یکی نیست؛
- با Delivery Document یکی نیست؛
- Identity مستقل دارد؛
- فقط هنگام تحویل موفق وجود دارد.

Failed Delivery Attempt، Delivery محسوب نمی‌شود.

هر Fulfillment:

**0..1 Delivery**

دارد.

هر Delivery:

- دقیقاً متعلق به یک Fulfillment است؛
- ممکن است با Shipment مرتبط همان Fulfillment نیز Trace شود.

Shipment برای Delivery mandatory نیست؛ Direct Pickup/Delivery معتبر است.

**Delivery Completion**

Successful Delivery:

- Fulfillment را Completed می‌کند؛
- Fulfilled Quantity مربوط به Sales Order را افزایش می‌دهد.

**19\. Delivery Document**

Delivery Document یک Document برای ثبت رسمی Delivery است و خود Delivery نیست.

قواعد:

- هر Delivery ثبت‌شده در Hamgam باید Delivery Document داشته باشد.
- هر Delivery Document دقیقاً یک Delivery را ثبت می‌کند.
- Lifecycle یا Workflow سند نباید واقعیت تاریخی Delivery را بازنویسی کند.

Document states و Business Fact دو مفهوم مستقل هستند.

**20\. Delivery Destination**

**Address — Shared Value Object**

Address از Warehouse Location کاملاً جدا است.

**Address ≠ Location**

Fulfillment مقصد عملیاتی خودش را به‌صورت Transactional Snapshot نگه می‌دارد.

تغییر بعدی Address در Customer/Party نباید مقصد Fulfillment موجود را silently تغییر دهد.

Delivery باید Context دریافت‌کننده واقعی را ثبت کند.

جزئیات Authorization دریافت‌کننده Deferred است.

**21\. Shared Value Objects**

**Quantity**

Quantity Value Object شامل:

- Amount
- Unit of Measure

است.

Quantity فقط numeric value نیست.

**Monetary Amount**

Monetary Amount Value Object شامل:

- Amount
- Currency

است.

**Identifier**

Identifier یک Identity Value / Value Object است، نه Entity مستقل.

**Business Number**

Business Number یک Value Object با Business Semantics است.

Uniqueness Scope:

**Company + Business Object Type**

Business Number فقط برای Business Objectهایی لازم است که نیاز واقعی به ارجاع عملیاتی انسانی دارند.

**Document Number**

Document Number نوع تخصصی Business Number برای Document است.

**22\. Status**

Status Entity سراسری برای ERP وجود ندارد.

Business Status و Workflow Status Value Conceptهای وابسته به Context خود هستند.

هر Domain/Lifecycle Status Set مناسب خودش را دارد.

**23\. Workflow**

Workflow:

- optional است؛
- orthogonal به Business Lifecycle است؛
- Business Lifecycle را ایجاد یا جایگزین نمی‌کند.

Business Object بدون Custom Workflow همچنان Lifecycle کسب‌وکاری معتبر خود را دارد.

**24\. Approval**

Approval یک Business Decision Record قابل ردیابی است.

Approval:

- با Authorization یکی نیست؛
- فقط تغییر Workflow Status نیست؛
- توسط User یا Role مجاز انجام می‌شود.

Identity/Aggregate classification دقیق Approval در این Baseline نهایی نشده و می‌تواند در Workflow Specification تکمیل شود.

**25\. Master Data / Reference Data**

Master Data و Reference Data Entity نیستند.

آنها Semantic Classification هستند.

نمونه:

- Product → Master Data Entity
- Warehouse → Master Data Entity
- Job → Master Data Entity
- Currency → Reference Data
- Unit of Measure → Reference Data

**26\. Current Aggregate / Consistency Boundary Candidates**

**Confirmed Candidates**

**Customer Order**

- Customer Order Lines

**Sales Order**

- Sales Order Lines

**Fulfillment**

- Fulfillment Lines

**Customer Relationship**

- Lifecycle و rules مربوط به رابطه Customer
- Orders جزء داخلی آن نیستند.

**Warehouse**

- Locations
- Stock/Reservations/Movements جزء داخلی Aggregate Warehouse نیستند.

**Organization**

- Organizational Units
- Position dependency در همان Organization scope

اینها Business Consistency Boundary هستند و هیچ تصمیمی درباره Class، Table یا Service ایجاد نمی‌کنند.

**27\. Important Business Invariants**

1. هر Business Transaction عملیاتی در Scope فعلی متعلق به یک Company است.
2. Product متعلق به Company است.
3. Customer Order و Sales Order بدون Customer Relationship معتبر نیستند.
4. برای هر Party + Company حداکثر یک Customer Relationship پایدار وجود دارد.
5. Customer Order حداکثر یک Sales Order ایجاد می‌کند.
6. Sales Order مستقیم بدون Customer Order مجاز است.
7. Sales Order مشتق‌شده از Customer Order باید line-level traceability داشته باشد.
8. Draft Sales Order منشأ Fulfillment واقعی نیست.
9. Material modification تعهد Committed نباید بدون mechanism قابل ردیابی انجام شود.
10. هر Fulfillment فقط به یک Sales Order مربوط است.
11. Fulfillment Line فقط Sales Order Line همان Order را اجرا می‌کند.
12. Active Fulfillment Quantity نباید Committed Quantity را تجاوز کند.
13. Fulfillment فیزیکی دقیقاً یک Warehouse دارد.
14. یک Fulfillment حداکثر یک Shipment دارد.
15. یک Fulfillment حداکثر یک Delivery دارد.
16. Shipment و Delivery مترادف نیستند.
17. Shipment برای Delivery الزامی نیست.
18. Successful Delivery Fulfillment فیزیکی را تکمیل می‌کند.
19. Sales Order Fulfilled Quantity بر اساس Successful Delivery محاسبه می‌شود.
20. Sales Order با Fulfillment باز قابل Cancellation نهایی نیست.
21. Reservation optional است.
22. در صورت وجود Reservation، Stock execution باید با آن سازگار باشد.
23. Reservation Consumed فقط با خروج واقعی Stock رخ می‌دهد.
24. Stock Departure با Delivery یکی نیست.
25. Delivery فقط تحویل موفق است.
26. Delivery ثبت‌شده باید Delivery Document متناظر داشته باشد.
27. هر Delivery Document دقیقاً یک Delivery را ثبت می‌کند.
28. Workflow Status نباید Business Status را جایگزین کند.
29. Domain Event تاریخی نباید با overwrite بازتعریف شود.
30. تغییر Master Data نباید Transactional Snapshot تاریخی را silently تغییر دهد.

**28\. Important Domain Events**

**Confirmed**

- Customer Order Accepted
- Sales Order Committed
- Fulfillment Planned / Created
- Stock Departed / Stock Issued — canonical name TBD
- Goods Delivered / Delivery Completed — canonical name TBD
- Sales Order Cancelled
- Fulfillment Cancelled
- Stock Reservation Released

**Deferred**

- Shipment Dispatched

تا زمان تعریف Logistics Lifecycle.

**29\. Glossary Refinements Required**

**GR-01 — Company**

Definition باید اصلاح شود:

Company مفهوم عمومی یک موجودیت اقتصادی/حقوقی است.

«Managed by Hamgam» جزء معنای ذاتی Company نیست و توسط System Scope تعیین می‌شود.

**GR-02 — Customer Relationship**

Canonical Term جدید:

**رابطه مشتری — Customer Relationship**

Entity رابطه‌ای میان Party و Company که Party در Context آن نقش Customer دارد.

**GR-03 — Fulfillment Line**

Canonical Term جدید:

**ردیف اجرای سفارش — Fulfillment Line**

مفهوم وابسته به Fulfillment که مقدار اجرای یک Sales Order Line را بیان می‌کند.

**GR-04 — Stock Movement**

از حالت کاملاً Deferred خارج شود و Minimal Definition کسب‌وکاری آن Confirm شود.

**GR-05 — Address**

Canonical Shared Value Object جدید.

صریحاً:

**Address ≠ Warehouse Location**

**GR-06 — Monetary Amount**

Canonical Shared Value Object جدید شامل:

**Amount + Currency**

**30\. Deferred Decisions**

موارد زیر عمداً برای Domain Model v0.1 نهایی نمی‌شوند:

- Partial Acceptance Customer Order
- Variant
- Product Composition
- Service Fulfillment
- Service Composition
- Multi-company ERP Instance
- Shared Product Catalog across Companies
- Available Stock Formula
- detailed Stock Movement taxonomy
- Stock transfer semantics
- Shipment Lifecycle
- Shipment Document classification
- Shipment-specific events
- Sales Order Amendment/Revision mechanism
- Delivery Attempt modeling
- Returns
- Delivery reversal/correction model
- receiver authorization model
- Employment Relationship canonical naming
- Contact Relationship canonical naming
- Person/Employee assignment to Position
- Supplier Relationship
- Procurement Model
- complete Authorization Model
- Identifier generation
- Business Number formatting/generation
- detailed Workflow Transition rules
- Finance/Accounting effects
- Manufacturing concepts

**31\. Open Questions**

در پایان Discovery Round 23، **Open Question بنیادی و blocking برای Domain Model v0.1 باقی نمانده است**.

موارد حل‌نشده بالا عمداً Deferred شده‌اند و برای تدوین Domain Model v0.1 مانع محسوب نمی‌شوند.

**32\. Decision Summary**

ساختار مفهومی MVP اکنون بر زنجیره زیر استوار است:

**Party**  
→ **Customer Relationship**  
→ **Customer Order (optional)**  
→ **Sales Order Commitment**  
→ **Fulfillment**  
→ **optional Stock Reservation**  
→ **Stock Departure**  
→ **optional Shipment**  
→ **Successful Delivery**

با این اصول:

- Request ≠ Commitment
- Commitment ≠ Execution
- Execution ≠ Shipment
- Shipment ≠ Delivery
- Delivery ≠ Delivery Document
- Party ≠ Customer
- Customer ≠ Customer Relationship
- Product ≠ Item
- Stock ≠ Stock Reservation
- Business Lifecycle ≠ Workflow
- Business Status ≠ Workflow Status
- Identifier ≠ Business Number
- Address ≠ Warehouse Location

این Baseline، در صورت تأیید، مبنای تدوین **Domain Model v0.1** خواهد بود.
