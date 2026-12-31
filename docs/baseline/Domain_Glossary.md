**Hamgam ERP — Domain Glossary**

**Version:** 0.1  
**Status:** Approved Baseline / Initial Glossary  
**Document Type:** Domain Glossary  
**Product:** Hamgam ERP

**1\. Purpose**

این سند واژگان مرجع و مشترک Hamgam ERP را تعریف می‌کند تا تیم محصول، تحلیل، طراحی، توسعه، تست و ابزارهای AI از مفاهیم کسب‌وکاری با معنای یکسان استفاده کنند.

Domain Glossary مرجع معنایی اصطلاحات است و نباید به‌عنوان Data Model، Database Schema یا Class Model تفسیر شود.

هدف اصلی سند:

- حذف ابهام از اصطلاحات Domain؛
- جلوگیری از استفاده چند واژه متفاوت برای یک مفهوم؛
- تفکیک مفاهیمی که در زبان روزمره ممکن است مشابه به نظر برسند؛
- ایجاد Canonical Vocabulary برای Specificationهای بعدی؛
- فراهم‌کردن زبان مشترک میان Business و Technical Teams.

**2\. Scope**

**2.1 Included**

نسخه v0.1 شامل:

- Shared ERP Vocabulary
- Shared Product Vocabulary
- Organization & Parties
- Product & Offering
- Sales & Order Management
- Fulfillment & Delivery
- Inventory & Warehouse
- Documents & Workflow
- Master / Reference / Transaction Concepts

است.

همچنین واژگان موردنیاز فرآیند فعلی MVP:

**Customer Order → Delivery**

را پوشش می‌دهد.

**2.2 Excluded for Now**

واژگان تخصصی Domainهای زیر در نسخه‌های آینده و هنگام تحلیل همان Domainها اضافه خواهند شد:

- Manufacturing
- Accounting & Finance
- Payroll
- Human Resources Details
- CRM Details
- Quality Management
- Maintenance
- Project Management
- Asset Management
- Advanced Supply Chain

**3\. Terminology Policy**

**3.1 Canonical Terms**

هر مفهوم دارای یک زوج Canonical است:

**Persian Term — English Term**

مثال:

**سفارش فروش — Sales Order**

هر دو واژه به یک مفهوم اشاره می‌کنند.

**3.2 Synonyms**

اگر چند واژه فقط نام‌های مختلف یک مفهوم باشند:

- یک واژه Canonical انتخاب می‌شود؛
- سایر واژه‌ها در Synonyms ثبت می‌شوند.

اگر تفاوت معنایی واقعی وجود داشته باشد، مفاهیم باید به‌صورت Termهای مستقل تعریف شوند.

**3.3 Context-specific Terms**

اگر یک مفهوم عمومی در Domainهای مختلف معنای تخصصی متفاوت داشته باشد:

1. ابتدا مفهوم عمومی تعریف می‌شود؛
2. در صورت نیاز Termهای Domain-specific تعریف خواهند شد.

**3.4 Business vs Technical Vocabulary**

این Glossary شامل:

- Business Terms
- Shared Product Terms

است.

اصطلاحات صرفاً فنی مانند:

- Database Transaction
- API Endpoint
- Message Broker
- Database Table

خارج از Scope این سند هستند.

**4\. Organization & Identity**

**4.1 شرکت — Company**

**Definition**

یک موجودیت اقتصادی یا حقوقی که فعالیت‌های کسب‌وکاری آن در Hamgam مدیریت می‌شود.

**Context**

Organization / Shared

**Distinguished From**

- Organization
- Organizational Unit

**Notes**

Company مرز اصلی اقتصادی/حقوقی فعالیت در ERP است.

وجود چند Organization درون یک Company به معنی وجود چند موجودیت حقوقی مستقل نیست.

**Status:** Confirmed

**4.2 سازمان — Organization**

**Definition**

یک ساختار سازمانی مشخص درون یک Company که برای سازمان‌دهی واحدها، جایگاه‌ها و روابط داخلی مورد استفاده قرار می‌گیرد.

**Context**

Organization

**Distinguished From**

- Company
- Organizational Unit

**Notes**

یک Company می‌تواند دارای بیش از یک Organization باشد.

Organization به‌خودی‌خود یک موجودیت حقوقی مستقل محسوب نمی‌شود.

**Status:** Confirmed

**4.3 واحد سازمانی — Organizational Unit**

**Definition**

یک جزء سلسله‌مراتبی درون Organization که بخشی از ساختار داخلی سازمان را نمایش می‌دهد.

**Context**

Organization

**Examples**

- Division
- Department
- Team

**Distinguished From**

- Organization
- Position

**Notes**

نوع و عمق سلسله‌مراتب Organizational Unitها به ساختار ثابت خاصی محدود نیست.

**Status:** Confirmed

**4.4 شخص — Person**

**Definition**

یک انسان حقیقی، مستقل از نقش‌ها یا روابطی که در سازمان یا کسب‌وکار دارد.

**Context**

Shared / Parties

**Distinguished From**

- Employee
- User
- Contact
- Customer
- Supplier

**Notes**

یک Person می‌تواند هم‌زمان چند نقش متفاوت داشته باشد.

**Status:** Confirmed

**4.5 کارمند — Employee**

**Definition**

نقش یک Person در نتیجه داشتن رابطه کاری با یک Company.

**Context**

Organization / HR

**Distinguished From**

- Person
- User

**Notes**

هر Employee الزاماً User سیستم نیست.

**Status:** Confirmed

**4.6 کاربر — User**

**Definition**

هویتی که مجاز به دسترسی و تعامل با Hamgam ERP است.

**Context**

Shared Product

**Distinguished From**

- Person
- Employee

**Notes**

User الزاماً Employee نیست و Employee نیز الزاماً User نیست.

رابطه User با Authentication و Authorization در Specificationهای مربوطه تعریف خواهد شد.

**Status:** Confirmed

**4.7 شغل — Job**

**Definition**

نوع، ماهیت یا عنوان یک فعالیت شغلی که می‌تواند میان چند Position یا چند Person مشترک باشد.

**Context**

Organization / HR

**Example**

کارشناس فروش

**Distinguished From**

Position

**Status:** Confirmed

**4.8 جایگاه سازمانی — Position**

**Definition**

یک جایگاه مشخص در ساختار یک Organization که می‌تواند به یک Job مرتبط باشد.

**Context**

Organization / HR

**Distinguished From**

- Job
- Organizational Unit

**Notes**

چند Position می‌توانند Job یکسان داشته باشند.

**Status:** Confirmed

**5\. Business Parties**

**5.1 طرف تعامل — Party**

**Definition**

مفهوم عمومی Domain برای یک Person یا Company که در یک رابطه کسب‌وکاری مشارکت دارد و می‌تواند در آن Context نقش‌هایی مانند Customer یا Supplier داشته باشد.

**Context**

Shared / Business Parties

**Distinguished From**

- Customer
- Supplier

**Notes**

Party یک مفهوم Domain-level است و استفاده مستقیم از این اصطلاح در UI الزامی نیست.

**Status:** Confirmed

**5.2 مشتری — Customer**

**Definition**

نقش یک Party در یک رابطه تجاری مشخص که در آن طرف مذکور خریدار کالا یا خدمت از یک Company است.

**Context**

Sales / CRM

**Distinguished From**

- Person
- Company
- Party
- Supplier

**Notes**

Customer یک نوع ذاتی Person یا Company نیست؛ یک **Business Role** است.

یک Company می‌تواند در یک Context مشتری Company دیگری باشد و در Context دیگری نقش متفاوتی داشته باشد.

**Status:** Confirmed

**5.3 تأمین‌کننده — Supplier**

**Definition**

نقش یک Party در یک رابطه تجاری مشخص که در آن طرف مذکور کالا یا خدمت را برای یک Company تأمین می‌کند.

**Context**

Procurement

**Distinguished From**

- Customer
- Party

**Notes**

یک Party می‌تواند نسبت به یک Company هم Customer و هم Supplier باشد.

**Status:** Confirmed

**5.4 شخص تماس — Contact**

**Definition**

نقش یک Person به‌عنوان نقطه تماس برای یک Party یا رابطه کسب‌وکاری مشخص.

**Context**

Shared / CRM

**Distinguished From**

Person

**Notes**

Contact موجودیت انسانی مستقلی از Person نیست.

یک Person می‌تواند در Contextهای مختلف Contact چند Party باشد.

**Status:** Confirmed

**6\. Product & Offering**

**6.1 محصول — Product**

**Definition**

عرضه نهایی یک کسب‌وکار که می‌تواند به Customer ارائه یا فروخته شود.

**Context**

Product / Sales

**Types**

- Good
- Service

**Distinguished From**

Item

**Notes**

Product و Item مترادف نیستند.

یک Product فیزیکی می‌تواند از یک یا چند Item تشکیل شود.

**Status:** Confirmed

**پکیج کالا — Product Bundle (ADR-012, Confirmed)**

A reusable company-scoped collection of Products and quantities. A Product Bundle has no inventory, price, UoM, or independent sellable identity. A selected order group captures its name and code with the resulting Product lines.

**مجموعه فرمول — Formula Set (ADR-013, Confirmed)**

An ordered set of named numeric inputs and formulas belonging to one company. A result can be intermediate or propose a quantity of a Product or Product Bundle.

**6.2 کالا — Good**

**Definition**

نوعی Product با ماهیت فیزیکی که می‌تواند نگهداری، جابه‌جا و تحویل فیزیکی شود.

**Context**

Product / Inventory / Sales

**Distinguished From**

Service

**Notes**

یک Good ممکن است از یک یا چند Item تشکیل شده باشد.

Good می‌تواند Stock داشته باشد.

**Status:** Confirmed

**6.3 خدمت — Service**

**Definition**

نوعی Product غیرکالایی که از طریق انجام فعالیت یا ارائه ارزش غیر فیزیکی به Customer ارائه می‌شود.

**Context**

Product / Sales

**Distinguished From**

Good

**Notes**

Service الزاماً از Item تشکیل نمی‌شود.

رابطه دقیق Service با Resource یا Activity در Specificationهای آینده تعریف خواهد شد.

**Status:** Confirmed for current baseline

**6.4 قلم — Item**

**Definition**

یک جزء تشکیل‌دهنده که می‌تواند در ساخت یا تشکیل یک Good یا Product مورد استفاده قرار گیرد.

**Context**

Product / Inventory

**Distinguished From**

Product

**Notes**

Item خودبه‌خود به معنی Product نهایی قابل فروش نیست.

Item می‌تواند دارای Stock مستقل باشد.

روابط Manufacturing میان Item و Product خارج از Scope این نسخه است.

**Status:** Confirmed

**6.5 گونه محصول — Variant**

**Definition**

مفهومی برای نمایش شکل یا ترکیب مشخصی از یک Product بر اساس ویژگی‌هایی مانند اندازه، رنگ یا سایر Characteristics.

**Context**

Product

**Notes**

تعریف دقیق Variant و رابطه آن با Product هنوز مشخص نشده است.

**Status:** Deferred

**7\. Sales & Orders**

**7.1 سفارش مشتری — Customer Order**

**Definition**

درخواست تجاری دریافت‌شده از Customer برای خرید یک یا چند Product.

**Context**

Sales

**Distinguished From**

Sales Order

**Notes**

Customer Order بیانگر درخواست Customer است و الزاماً به معنی پذیرش یا تعهد Company برای اجرای سفارش نیست.

**Status:** Confirmed

**7.2 سفارش فروش — Sales Order**

**Definition**

تعهد یا سند داخلی Company برای اجرای فروش پذیرفته‌شده به Customer.

**Context**

Sales

**Distinguished From**

Customer Order

**Notes**

Sales Order معمولاً پس از بررسی و پذیرش درخواست Customer شکل می‌گیرد.

Customer Order و Sales Order مترادف نیستند.

**Status:** Confirmed

**7.3 ردیف سفارش — Order Line**

**Definition**

بخش مستقلی از Customer Order یا Sales Order که به یک Product مشخص و اطلاعات مربوط به سفارش آن Product اشاره می‌کند.

**Context**

Sales

**Typical Information**

- Product
- Quantity
- Price

ADR-011: a Good has a current authoritative Product-owned UoM. Transaction quantities retain their captured unit.

SalesUnitPrice is the current positive IRR unit sales price owned by Good master data. The captured Sales Order line unit price is a distinct transactional value (ADR-010).

**Notes**

در Vocabulary فعلی Order Line به Product اشاره می‌کند، نه مستقیماً به Item.

**Status:** Confirmed

**8\. Fulfillment & Delivery**

**8.1 اجرای سفارش — Fulfillment**

**Definition**

فرآیند عمومی انجام تعهدات ناشی از Sales Order.

**Context**

Sales / Operations

**May Include**

- Preparation
- Allocation
- Packing
- Shipment
- Delivery
- Service Execution

**Distinguished From**

Delivery

**Status:** Confirmed

**8.2 اجرای جزئی سفارش — Partial Fulfillment**

**Definition**

انجام بخشی از تعهدات یک Sales Order بدون تکمیل تمام تعهدات آن.

**Context**

Sales / Operations

**Notes**

یک Sales Order می‌تواند در چند مرحله Fulfill شود.

**Status:** Confirmed

**8.3 ارسال — Shipment**

**Definition**

حرکت یا ارسال فیزیکی کالا از مبدأ به سمت مقصد.

**Context**

Logistics / Fulfillment

**Distinguished From**

Delivery

**Notes**

Shipment به خروج و حرکت کالا مربوط است و لزوماً به معنی تحویل موفق آن به Customer نیست.

**Status:** Confirmed

**8.4 تحویل — Delivery**

**Definition**

تحویل فیزیکی کالا به Customer یا نماینده مجاز او.

**Context**

Sales / Logistics / Fulfillment

**Distinguished From**

- Shipment
- Fulfillment

**Notes**

Delivery یکی از شکل‌های Fulfillment است.

این Term در Glossary فعلی برای اجرای Service استفاده نمی‌شود.

**Status:** Confirmed

**8.5 تحویل جزئی — Partial Delivery**

**Definition**

تحویل بخشی از کالاهای یک Sales Order بدون تکمیل کل تعهد تحویل.

**Context**

Logistics / Fulfillment

**Status:** Confirmed

**9\. Inventory & Warehouse**

**9.1 انبار — Warehouse**

**Definition**

محل عملیاتی برای نگهداری و مدیریت Stock.

**Context**

Inventory

**Distinguished From**

Location

**Notes**

یک Warehouse می‌تواند شامل چند Location باشد.

**Status:** Confirmed

**9.2 موقعیت انبار — Location**

**Definition**

محل مشخصی درون یک Warehouse که Stock می‌تواند در آن نگهداری یا مدیریت شود.

**Context**

Inventory

**Examples**

- Storage Area
- Shelf
- Receiving Area
- Dispatch Area

**Notes**

ساختار سلسله‌مراتبی احتمالی Locationها فعلاً تعریف نشده است.

**Status:** Confirmed

**9.3 مدیریت موجودی — Inventory**

**Definition**

Domain مربوط به نگهداری، کنترل، وضعیت، تخصیص و جابه‌جایی Stock.

**Context**

Inventory

**Distinguished From**

Stock

**Notes**

Inventory نام Domain گسترده‌تر است و صرفاً به مقدار موجودی اشاره نمی‌کند.

**Status:** Confirmed

**9.4 موجودی — Stock**

**Definition**

کمیت فیزیکی Product یا Item که در یک زمان و Context مشخص موجود است.

**Context**

Inventory

**Distinguished From**

Inventory

**Notes**

هم Product و هم Item می‌توانند در شرایط مناسب Stock داشته باشند.

**Status:** Confirmed

**9.5 موجودی فیزیکی — On-hand Stock**

**Definition**

مقدار فیزیکی Product یا Item که در زمان مشخص واقعاً در Stock وجود دارد.

**Context**

Inventory

**Distinguished From**

- Reserved Stock
- Available Stock

**Status:** Confirmed

**9.6 موجودی رزروشده — Reserved Stock**

**Definition**

بخشی از Stock که به یک نیاز یا تعهد مشخص اختصاص داده شده ولی هنوز از موجودی فیزیکی خارج نشده است.

**Context**

Inventory / Fulfillment

**Distinguished From**

Available Stock

**Status:** Confirmed

**9.7 موجودی در دسترس — Available Stock**

**Definition**

بخشی از Stock که برای پاسخ‌گویی به نیاز یا تعهد جدید قابل استفاده است.

**Context**

Inventory

**Notes**

فرمول دقیق Available Stock هنوز تعریف نشده و ممکن است علاوه بر Reservation تحت تأثیر عوامل دیگری قرار گیرد.

**Status:** Confirmed Concept / Formula Deferred

**9.8 رزرو موجودی — Stock Reservation**

**Definition**

اختصاص مقدار مشخصی از Stock به یک نیاز یا تعهد مشخص بدون خروج فیزیکی آن از Warehouse.

**Context**

Inventory / Fulfillment

**Examples**

رزرو Stock برای Sales Order.

**Notes**

Stock Reservation به Sales Order محدود نیست و می‌تواند در Domainهای دیگر نیز استفاده شود.

**Status:** Confirmed

**9.9 جابه‌جایی موجودی — Stock Movement**

**Definition**

مفهومی احتمالی برای تغییر محل، وضعیت یا Context موجودی.

**Context**

Inventory

**Notes**

تعریف دقیق این مفهوم هنوز بررسی نشده است.

**Status:** Deferred

**10\. Documents & Process Concepts**

**10.1 سند — Document**

**Definition**

رکورد ساخت‌یافته و تراکنشی در ERP که یک Business Transaction یا اطلاعات مرتبط با آن را ثبت می‌کند.

**Context**

Shared

**Examples**

- Sales Order
- Delivery Document
- Invoice
- Stock Transfer Document

**Distinguished From**

- Master Data
- Business Transaction

**Notes**

هر رکورد ERP Document محسوب نمی‌شود.

Customer، Product و Warehouse صرفاً به دلیل داشتن رکورد در سیستم Document نیستند.

**Status:** Confirmed

**10.2 وضعیت — Status**

**Definition**

بیان وضعیت یک Business Object یا Document در Context مشخص.

**Context**

Shared

**Notes**

Status یک مفهوم عمومی است، اما مقادیر Status باید متناسب با Domain تعریف شوند.

یک Status Set جهانی برای تمام Objects وجود نخواهد داشت مگر در مواردی که معنای واقعاً مشترک وجود داشته باشد.

**Status:** Confirmed

**10.3 وضعیت کسب‌وکاری — Business Status**

**Definition**

وضعیت یک Business Object یا Document در چرخه واقعی فرآیند کسب‌وکار.

**Context**

Shared / Domain-specific

**Example**

Sales Order:

- Not Fulfilled
- Partially Fulfilled
- Fulfilled

**Distinguished From**

Workflow Status

**Status:** Confirmed

**10.4 وضعیت گردش‌کار — Workflow Status**

**Definition**

وضعیت یک Business Object یا Document در Workflow تعریف‌شده.

**Context**

Shared

**Example**

- Pending Approval
- Approved

**Distinguished From**

Business Status

**Notes**

Business Status و Workflow Status می‌توانند هم‌زمان مقادیر متفاوتی داشته باشند.

**Status:** Confirmed

**10.5 گردش‌کار — Workflow**

**Definition**

توالی تعریف‌شده‌ای از مراحل و Transitionها که یک Business Object یا Document می‌تواند از آنها عبور کند.

**Context**

Shared Product

**Distinguished From**

Approval

**Notes**

Approval فقط یکی از کاربردهای Workflow است.

**Status:** Confirmed

**10.6 انتقال — Transition**

**Definition**

تغییر از یک مرحله یا State در Workflow به مرحله یا State دیگر.

**Context**

Workflow

**Notes**

قواعد دقیق Transition هنوز تعریف نشده‌اند.

**Status:** Proposed

**10.7 تأیید — Approval**

**Definition**

تصمیم کسب‌وکاری یک User یا Role مجاز برای پذیرفتن یک Document یا Transition مشخص.

**Context**

Workflow / Business Process

**Distinguished From**

Authorization

**Notes**

Approval خود Permission نیست؛ User یا Role ابتدا باید Authorization لازم برای انجام Approval را داشته باشد.

**Status:** Confirmed

**10.8 مجوز — Authorization**

**Definition**

اختیار یک User، Role یا Actor برای انجام یک Action مشخص در سیستم.

**Context**

Shared Product / Access Control

**Distinguished From**

Approval

**Notes**

تعریف کامل Authorization در Permission & Access Control Specification انجام خواهد شد.

**Status:** Proposed

**11\. Data & Transaction Concepts**

**11.1 داده پایه — Master Data**

**Definition**

اطلاعات نسبتاً پایدار درباره مفاهیم اصلی کسب‌وکار که در چندین Business Transaction و Process مورد استفاده قرار می‌گیرند.

**Context**

Shared

**Examples**

- Customer
- Supplier
- Product
- Warehouse

**Distinguished From**

- Reference Data
- Document
- Transactional Data

**Notes**

Master Data با شخص یا Role ایجادکننده آن تعریف نمی‌شود.

**Status:** Confirmed

**11.2 داده مرجع — Reference Data**

**Definition**

داده‌ای نسبتاً پایدار و عمومی که برای طبقه‌بندی، استانداردسازی یا اعتباردهی سایر داده‌ها استفاده می‌شود.

**Context**

Shared

**Examples**

- Country
- Currency
- Unit of Measure
- Tax Category

**Distinguished From**

Master Data

**Status:** Confirmed

**11.3 تراکنش کسب‌وکاری — Business Transaction**

**Definition**

وقوع یا ثبت یک عملیات یا رویداد کسب‌وکاری که بر یک یا چند Business Object اثر دارد.

**Context**

Shared

**Examples**

- ثبت سفارش
- تحویل کالا
- انتقال موجودی

**Distinguished From**

- Document
- Database Transaction

**Notes**

Database Transaction یک مفهوم فنی و خارج از Scope این Glossary است.

**Status:** Confirmed

**12\. Identification Concepts**

**12.1 شناسه — Identifier**

**Definition**

شناسه یکتایی که برای تشخیص یک Business Object در سیستم استفاده می‌شود.

**Context**

Shared

**Distinguished From**

Business Number

**Notes**

نحوه تولید یا فرمت Identifier در این سند تعریف نمی‌شود.

**Status:** Confirmed

**12.2 شماره کسب‌وکاری — Business Number**

**Definition**

شماره‌ای که برای شناسایی و ارجاع به یک Business Object در فرآیندهای عملیاتی کسب‌وکار استفاده می‌شود.

**Context**

Shared

**Distinguished From**

Identifier

**Notes**

Business Number می‌تواند برای کاربران قابل مشاهده و قابل استفاده در ارتباطات عملیاتی باشد.

**Status:** Confirmed

**12.3 شماره سند — Document Number**

**Definition**

نوعی Business Number که برای شناسایی و ارجاع به یک Document استفاده می‌شود.

**Context**

Shared / Documents

**Distinguished From**

Identifier

**Status:** Confirmed

**13\. Core Semantic Distinctions**

تمایزهای زیر باید در تمام Specificationهای Hamgam حفظ شوند:

- Company ≠ Organization ≠ Organizational Unit
- Person ≠ Employee ≠ User
- Job ≠ Position
- Party ≠ Customer ≠ Supplier
- Person ≠ Contact
- Product ≠ Item
- Good ≠ Service
- Customer Order ≠ Sales Order
- Fulfillment ≠ Shipment ≠ Delivery
- Warehouse ≠ Location
- Inventory ≠ Stock
- On-hand Stock ≠ Reserved Stock ≠ Available Stock
- Document ≠ Business Transaction
- Master Data ≠ Reference Data
- Business Status ≠ Workflow Status
- Workflow ≠ Approval
- Approval ≠ Authorization
- Identifier ≠ Business Number

**14\. Deferred Terms & Decisions**

موارد زیر عمداً در نسخه v0.1 نهایی نشده‌اند:

**Variant**

تعریف دقیق Variant و رابطه آن با Product.

**Product Composition**

قواعد دقیق تشکیل Product از Itemها.

**Service Composition**

رابطه Service با Item، Resource یا Activity.

**Stock Movement**

تعریف دقیق انواع و قواعد Stock Movement.

**Available Stock Formula**

فرمول دقیق محاسبه Available Stock.

**Workflow Transition**

قواعد و انواع Transition.

**Authorization Model**

تعریف کامل Permission، Role و Authorization.

**Identifier Generation**

فرمت و نحوه تولید Identifier و Business Number.

**Manufacturing Terminology**

BOM، Raw Material، Work Order، Production Order و سایر مفاهیم Manufacturing.

**15\. Glossary Maintenance Rules**

Domain Glossary یک سند زنده است.

هنگام تحلیل هر Domain جدید:

1. ابتدا بررسی شود آیا Term موردنظر قبلاً وجود دارد.
2. از ایجاد Synonym غیرضروری جلوگیری شود.
3. اگر مفهوم جدید معنای متفاوتی دارد، Term مستقل تعریف شود.
4. تغییر معنای یک Term موجود باید به‌صورت Explicit ثبت شود.
5. Definitionها نباید شامل تصمیم‌های Implementation باشند.
6. واژه‌های جدید باید در Specification همان Domain به Glossary ارجاع داده شوند.
7. Termهای Proposed یا Deferred نباید بدون تصمیم صریح به‌عنوان Requirement قطعی استفاده شوند.

**16\. Current Coverage**

**Shared Vocabulary:** Established  
**Organization & Parties:** Established  
**Product & Offering:** Initial Baseline  
**Sales & Orders:** Established for MVP scope  
**Fulfillment & Delivery:** Established for MVP scope  
**Inventory & Warehouse:** Initial Baseline  
**Workflow & Document Concepts:** Initial Baseline  
**Master / Reference / Transaction Concepts:** Established

**Approval State**

**Domain Glossary Discovery:** Completed  
**Decision Baseline:** Approved  
**Domain Glossary v0.1:** Initial canonical glossary based on approved decisions
