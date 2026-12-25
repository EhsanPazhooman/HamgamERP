# Hamgam ERP — Implementation Plan v0.1

| مشخصه | مقدار |
|---|---|
| Product | Hamgam ERP |
| Document Type | Implementation Plan / Delivery Roadmap |
| Version | 0.1 |
| Prepared on | 2026-10-12 |
| Status | **DRAFT FOR REVIEW — Proposed execution plan; not approved** |
| Scope | MVP: Customer Order → Successful Delivery → linked Delivery Document |
| Primary Development Method | **Spec-Driven Development (SDD)** با Verification و Traceability اجباری |
| Authority | نه Business Rule جدید، نه اصلاح معماری مصوب؛ صرفاً برنامه پیشنهادی اجرای Specificationهای موجود |

> **قاعده خواندن:** بخش‌های با برچسب **[Baseline]** از ۹ سند مرجع استخراج شده‌اند؛ بخش‌های با برچسب **[Proposal]** تصمیم یا ترتیب اجرایی پیشنهادی‌اند و تا تأیید، تعهد پروژه محسوب نمی‌شوند؛ بخش‌های با برچسب **[Open]** نیازمند تصمیم یا Specification مستقل هستند. این برنامه هیچ مورد Deferred را خودکار Confirm نمی‌کند.

## 1. Executive Decision

برای ادامهٔ UX-007، قابلیت بازیابی و بستن درخواست بی‌نتیجهٔ برنامه‌ریزی به‌صورت افزایشی پیاده شده است. وضعیت UAT عملی پس از اجرای مسیر توسط مالک محصول ثبت می‌شود. تعمیم الگو به سایر فرمان‌ها به شواهد و بازبینی تراکنش مالک آن‌ها وابسته است. [تصمیم و شواهد](../decisions/BUG-002-B-Fulfillment-Command-Recovery.md)

**[Proposal] توسعه می‌تواند به‌صورت کنترل‌شده آغاز شود.** ابتدا Engineering Foundation و اولین Slice را به‌اندازه لازم مشخص می‌کنیم؛ سپس یک End-to-End قابل اجرا می‌سازیم و بعد قابلیت‌های تکمیلی و سناریوهای منفی MVP را تکمیل می‌کنیم. انجام تمام Detailed Designها پیش از اولین کدنویسی لازم نیست؛ هیچ Slice بدون Specification و Acceptance Criteria کافی وارد Implementation نمی‌شود.

**اولین خروجی اجرایی هدف:** مسیر Good-only با یک Customer Relationship فعال، Customer Order معتبر، Acceptance مستقل، Sales Order Draft مشتق‌شده، Commit مستقل، یک Fulfillment، Stock Departure معتبر، Successful Delivery و Delivery Document متناظر؛ در مسیر اولیه با CP-01 = Optional و بدون Shipment. این مسیر تنها **اولین checkpoint** است، نه تعریف کامل MVP.

**[Baseline] مرز کسب‌وکاری رسمی:**

`Customer Relationship → Customer Order → Sales Order / Effective Commitment → Fulfillment → optional Stock Reservation → Stock Departure → optional Shipment → Successful Delivery → linked Delivery Document`

- Direct Sales Order بدون Customer Order مسیر ثانویه معتبر است.
- در v0.1 هر ERP Instance به یک Company اختصاص دارد.
- Product و Item متفاوت‌اند؛ Physical Fulfillment برای Good تعریف شده؛ Service Fulfillment تعریف نشده است.
- Request ≠ Acceptance ≠ Commitment؛ Reservation ≠ Stock Departure؛ Shipment ≠ Delivery؛ Delivery ≠ Delivery Document؛ Approval ≠ Business Action.
- Fulfilled Quantity برای Good فقط از Successful Delivery محاسبه می‌شود.
- Material Business Facts و Transactional Snapshots تاریخی باید حفظ شوند.

## 2. Source of Truth و محدوده اختیار

### 2.1 اسناد ورودی (۹ فایل)

1. `Product_Vision.md` — Product principles، Vision، MVP relation.
2. `Domain_Glossary.md` — canonical terms؛ با Refinementهای مصوب Domain Model تفسیر می‌شود.
3. `Domain_Model.md` — domain concepts، lifecycles، identities و boundaries؛ Header آن هنوز Candidate/Proposed است و نیاز به Governance reconciliation دارد.
4. `Business_Rules.md` — core invariants، CP-01/CP-02، Historical Integrity؛ Header آن Draft for Review است.
5. `Business_Requirements.md` — ۹۸ BREQ در Scope MVP؛ Header آن Draft for Review است.
6. `Hamgam_ERP_Functional_Specifications_v0.1.md` — ۵۸ FSPEC، نگاشت ۹۸/۹۸ BREQ، بر پایه Decision Baseline تأییدشده.
7. `Technical_Architecture.md` — Approved، ۴۰ تصمیم TAD، پوشش ۵۸/۵۸ FSPEC.
8. `Hamgam_ERP_API_Specifications_v0.1_Approved.md` — Approved Semantic Contract و ۳۶ تصمیم API؛ هنوز Physical/Wire Binding نیست.
9. `Hamgam_ERP_UI_Specifications_v0.1.md` — Issued بر اساس ۳۷ تصمیم تأییدشده UI؛ ۲۷ خانواده View و G-01…G-08 به‌عنوان Follow-up باز.

**[Baseline]** سلسله‌مراتب و precedence مطابق اسناد مصوب باقی می‌ماند. اگر Detailed Design یا Code با معنای سند بالادستی تعارض پیدا کرد، تغییر ضمنی در Business Semantics مجاز نیست؛ Issue و در صورت نیاز یک Decision/Revision صریح ثبت می‌شود.

**[Open: Governance]** اختلاف Labelهای Approval اسناد میانی باید اصلاح شود، بدون دست‌کاری مفاد تصمیم‌ها. تا آن زمان Decision Baselineهای موجود بر تفسیر آنها حاکم‌اند؛ این برنامه جای Approval رسمی آن اسناد نیست.

### 2.2 تعهدهای غیرقابل مذاکره معماری [Baseline]

- **Domain-aligned Modular Monolith**، با مالکیت منطقی مستقل Party، Product، Sales، Fulfillment و Inventory.
- Shipment و Delivery به‌عنوان Capability در Fulfillment Module نسخه فعلی.
- Foundationهای مستقل و حداقلی: Company Context، Identification، Shared Values، Configuration، Workflow/Approval، Documents، Security/Identity.
- تعامل Cross-module فقط از طریق Published Internal Contracts؛ بدون direct read/write به persistence داخلی Module دیگر، به‌خصوص write.
- Cross-module Material Action با Application-level Coordinator و Strong/Atomic Business Result؛ owner Module مالک Invariant خود باقی می‌ماند.
- Historical Facts + purpose-specific Snapshots؛ Full Event Sourcing به‌عنوان معماری نسخه فعلی انتخاب نشده است.
- Read Model/Dashboard منبع تصمیم نهایی برای Command نیست؛ Action-time revalidation بر حقایق authoritative لازم است.
- Integration Events فقط برای Event Typeهای منتشرشده، پس از Commit و با مکانیزم تحویل قابل بازیابی.
- Extension فقط با Published/Allowlisted Contracts؛ نه تغییر Core یا دسترسی مستقیم به persistence.
- API و UI فقط Entry Point برای Application Use Cases هستند، نه مالک Business Rules موازی.
- Core از قراردادهای locale مستقل است؛ UI در نسخه اولیه فارسی/RTL است.

### 2.3 موارد عمداً خارج از Scope [Baseline]

Procurement، Manufacturing، Accounting/Finance effects، Multi-company Instance، CRM جامع، Service Fulfillment، Partial Customer Order Acceptance، Sales Order Amendment/Revision، Returns و Reversals، Stock Transfer/Correction، detailed Warehouse Location-level Execution، UoM Conversion، Multi-currency Sales Order، Product Variant/Composition، General Workflow Designer، Universal Document CRUD، generic Dashboard Builder، و Extension SDK/Runtime کامل در Scope این برنامه نیستند. **Mixed Good+Service Closure** به‌صورت کامل قابل تصمیم‌گیری بر مبنای Physical Delivery نیست و Deferred می‌ماند.

## 3. Delivery Strategy و مرز بین Checkpointها

**[Proposal]** تحویل بر اساس Vertical Slice و ریسکِ Business Fact انجام می‌شود؛ نه ساختن تمام CRUD یک Module و رفتن به Module بعدی. برنامه دو Checkpoint اصلی دارد:

- **Checkpoint A — First Executable End-to-End:** یک مسیر کوچک ولی واقعی Good-only با persisted facts، API و حداقل UI لازم، تست مثبت/منفی کلیدی، و قابلیت بازسازی Trace از Order تا Document؛ یک Product demo/technical validation، **نه** MVP acceptance یا production release.
- **Checkpoint B — MVP v0.1 Candidate:** تمام ۵۸ FSPEC یا مطابق معادل Guard/Non-exposure مصوب پوشش و Trace شوند؛ تمامی رفتارهای Must مصوب، مسیرهای Secondary و Optional، تنظیمات CP-01/CP-02، History، Visibility و Negative/Concurrency tests مربوط در Scope تأییدشده بررسی شوند؛ Release Gateها پاس شوند.

**[Proposal]** برای برنامه‌ریزی از Work Packageهای WP-00 تا WP-10 استفاده می‌کنیم. این شناسه‌ها شناسه Business Feature نیستند، مستقل از FSPEC/API/UI هستند و تنها برای مدیریت اجرا به کار می‌روند. WPها امکان هم‌پوشانی زمانی دارند؛ ترتیب زیر ترتیب وابستگی منطقی است، نه وعده زمان‌بندی.

## 4. Work Packages / Sequence

| ID | موضوع | تحویل قابل مشاهده | FSPECهای اصلی یا مرتبط | خروجی Gate |
|---|---|---|---|---|
| **WP-00** | Baseline و SDD governance | Spec index، Traceability، Decision/Issue log، Change control، first-slice charter | همه، cross-cutting | Scope freeze برای Slice اول؛ unresolved blocker ثبت‌شده |
| **WP-01** | Engineering Foundation | repo/build/CI؛ module skeleton؛ Company Context؛ minimum Security Boundary؛ Value primitives؛ تست معماری | `FSPEC-SHARED-001`, `FSPEC-SHARED-003` | Build + test + boundary checks موفق |
| **WP-02** | Business master & Customer relationship | Party reference/bootstrap تصمیم‌گیری‌شده، Product/Warehouse، Customer Relationship فعال و معتبر | `FSPEC-SHARED-002`, `FSPEC-PARTY-001..004` | valid master references و customer lifecycle قابل تست |
| **WP-03** | Customer Order و Decisions | Create/Edit Open، Accept/Reject مجزا، Actor/time و source line identities | `FSPEC-SALES-001..004` | Accepted فقط Request Decision است؛ Commit ایجاد نشده |
| **WP-04** | Sales Order & Commitment | Derived Draft، Direct Draft contract، Commit و snapshots، provenance | `FSPEC-SALES-005..010` | Commit مستقل، line trace و immutable snapshots |
| **WP-05** | Fulfillment Planning | Plan/modify Planned، allocation per Sales Order Line، Warehouse، destination snapshot | `FSPEC-FUL-001..006` | پلان معتبر بدون الزام Stock؛ constraints خطی و Warehouse درست |
| **WP-06** | Inventory physical execution | On-hand، Physical Stock Departure، progress/history؛ minimal policy Optional | `FSPEC-INV-002..004`, `FSPEC-XDOM-001..002` | stock non-negative، one-step یا چندمرحله‌ای Departure معتبر |
| **WP-07** | Successful Delivery و Document | Delivery با receiver واقعی و exactly one linked Document؛ historical trace | `FSPEC-DEL-001..002`, `FSPEC-DOC-001..003`, `FSPEC-SHARED-004..005`, `FSPEC-HIST-001..003` | **Checkpoint A**: عبور موفق Good-only E2E + Negative tests |
| **WP-08** | Alternative/advanced operational paths | Reservation create/release/partial consumption، Required policy، Shipment اختیاری، Direct SO، multi-stage Fulfillment، Termination/Cancel/Close | `FSPEC-INV-001`, `FSPEC-SHIP-001..002`, `FSPEC-SALES-011..015` + full `FSPEC-FUL-002..004` | Quantity/Final-State matrix و optional paths پاس |
| **WP-09** | Workflow, Configuration, Visibility | CP-01/CP-02، approval applicability/history، actor workspaces، management aggregates/drill-through، action blockers | `FSPEC-WF-001..003`, `FSPEC-CFG-001..003`, `FSPEC-VIS-001..005`, `FSPEC-XDOM-003` | material blockers، approvals، policies و visibility مطابق source |
| **WP-10** | MVP Verification & Release | پوشش ۵۸/۵۸ FSPEC، ۹۸/۹۸ BREQ trace، Security/NFR، E2E/UI/Contract، regression، deployment/rollback docs | تمام FSPECها و UI/API contracts | **Checkpoint B** فقط پس از Gateهای مصوب |

**راهنمای جدول:** عبارت `001..004` به تمام شناسه‌های پیاپی همان خانواده اشاره دارد؛ یک شناسه ممکن است در چند WP تکمیل شود. در WP-02 Party bootstrap و در WP-06 stock initialization همچنان **[Open]** هستند؛ جدول به‌تنهایی قابلیت کسب‌وکاری جدید تأیید نمی‌کند. برخی پوشش‌ها به صورت Shared Guard در چند Work Package باید اعمال شوند، نه endpoint یا صفحه مستقل.

### 4.1 مسیر Critical Dependency

`Approved baseline → WP-01 → valid master/context (WP-02) → Customer Request (WP-03) → Commitment (WP-04) → Fulfillment (WP-05) → On-hand/Departure (WP-06) → Delivery + Document (WP-07)`

پس از Checkpoint A می‌توان WP-08/09 را به‌صورت Sliceهای کوچک‌تر اجرا کرد. تکمیل الزام‌های cross-cutting امنیت، Company Scope، History، Error و Idempotency برای هر Action مربوط **از همان نخستین implementation** لازم است و نباید صرفاً تا WP-09/10 عقب بیفتد.

## 5. Implementation Readiness / Blocker Register

| ID | وضعیت | موضوع و تصمیم لازم | Gate | مجاز بدون آن؟ |
|---|---|---|---|---|
| IR-01 | **[Open]** | Language/Framework/DBMS/ORM/Test tooling/Repo strategy؛ انتخاب با ADR و معیارهای آزمون معماری | WP-01 | فقط Spec work |
| IR-02 | **[Open]** | Database Schema، Domain-to-persistence mapping، migrations، immutable fact tables/records، snapshot strategy؛ scoped per module | پیش از کد persisted هر Slice | Domain tests بدون persistence بله؛ persisted feature خیر |
| IR-03 | **[Open]** | API physical binding: transport، operations، request/response fields و types، errors/reasons، version token، idempotency replay/recovery، query allowlists | قبل از اتصال FE/BE و انتشار هر Contract | فقط semantic/domain tests |
| IR-04 | **[Open]** | Actor identity، authentication implementation، per-operation authorization/field visibility و Company Context enforcement | پیش از دسترسی واقعی به APIs/UI | Unit tests با Fake identity بله؛ release خیر |
| IR-05 | **[Open]** | Party bootstrap: API `FND-01` بر reference به Party موجود اتکا می‌کند؛ منبع ایجاد/import Party اولیه برای محیط واقعی باید مصوب شود | WP-02 | Test fixture موقت بله؛ production capability جدید بدون spec خیر |
| IR-06 | **[Open]** | Initial On-hand Stock/bootstrap: stock و Departure در MVP آمده‌اند، ولی intake/receipt کامل Deferred است؛ روش ورود موجودی اولیه عملیاتی یا seed کنترل‌شده باید روشن شود | WP-06 | Test fixture موقت بله؛ ادعای live inventory readiness خیر |
| IR-07 | **[Open]** | Initial CP-01 default و CP-02 supported-action allowlist؛ CP-01 Optional مصوب است؛ برای مسیر اول CP-02 بدون prerequisites سفارشی | پیش از Actionهای وابسته | CP-02 configured feature خیر |
| IR-08 | **[Open]** | NFR minimum: latency، concurrency، data retention/backup، recoverability، security baseline، observability، environment support و accessibility targets | قبل از Release Gate | Early MVP demo با برچسب غیرProduction بله |
| IR-09 | **[Open]** | UI detailed wireframes/field validations/confirmation matrix، فارسی/RTL/تقویم/locale، error recovery، device/accessibility test scope | پیش از تحویل UI مربوط | Backend contracts و UI prototype محدود بله |
| IR-10 | **[Open]** | Durable post-commit publication mechanism؛ Event Catalog external فقط پس از Approval؛ consumer reconciliation و duplicate handling | پیش از publish واقعی integration events | internal business facts بله؛ external events بدون catalog خیر |
| IR-11 | **[Open]** | Mixed Good+Service Closure: مشخص‌کردن unavailable UI و رفتار مجاز بدون invention؛ Service Fulfillment همچنان Deferred | قبل از mixed SO finalization | Good-only E2E بله |
| IR-12 | **[Open]** | Source Header Approval governance؛ هم‌ترازی Labelها با Decision Baselineها بدون تغییر semantics | قبل از final baseline release | Engineering با authority مستند بله |
| IR-13 | **[Open]** | Revision و partial reservation consumption representation؛ preserving original/consumed/released/activeRemaining | قبل از Reservation/Departure concrete model | first path بدون Reservation بله |

**قاعده Gate:** تصمیم فنی فقط برای Slice مربوط باید به‌موقع قطعی شود. هیچ مورد `IR-*` صرفاً به دلیل وجود در این برنامه Approved محسوب نمی‌شود. درباره IR-05/06، Fixture یا Seed در محیط تست یک ابزار آماده‌سازی سناریو است و نباید به عملیات Business کاربر یا داده تاریخی تولیدی جعل‌شده تبدیل شود.

## 6. SDD Delivery Protocol (برای هر Slice)

### 6.1 State Machine کار توسعه [Proposal]

`Proposed → Spec Ready → Plan Ready → Test Specified → In Implementation → Verified → Accepted`

بازگشت از هر مرحله در صورت کشف ناسازگاری مجاز است؛ «Verified» به معنی Approval رسمی محصول نیست. **وضعیت Code Merge** و **وضعیت Product Acceptance** مستقل نگه داشته می‌شوند.

### 6.2 بسته استاندارد یک Slice

در مسیر پیشنهادی `specs/work-items/<WORK_ITEM_ID>/` موارد زیر نگهداری شوند:

- `spec.md`: why/scope؛ source FSPEC/BR/API/UI؛ actors؛ positive/negative outcomes؛ exclusions؛ open decisions؛ Given/When/Then.
- `plan.md`: Module owners؛ consistency boundaries؛ dependency graph؛ persistence/API/UI detail؛ atomicity؛ version/idempotency؛ observability؛ testing strategy.
- `tasks.md`: taskهای کوچک قابل اجرا با dependency و DoD.
- `tests/` یا Test Mapping داخل `spec.md`: references به automated domain/module/integration/contract/E2E cases.
- `evidence.md`: test run/result، لینک Commit/PR، deviations، issues، approval state.

**[Proposal] Traceability Row قالب حداقلی:**

`WorkItemID | FSPEC ID(s) | BR/BREQ ID(s) | Logical API ID(s) | UI-SCR ID(s) | Design/ADR | Test IDs | Code/PR | Status`

هیچ Work Item نباید بدون حداقل یک source reference معتبر ساخته شود. استثناهای engineering-only (مثل CI) باید به TAD/Quality Gate ارجاع داشته باشند، نه Feature Business جدید.

### 6.3 Definition of Ready — آغاز Implementation

- [ ] Scope کوچک و outcome واقعی قابل مشاهده؛ مرتبط با FSPEC/TAD/API/UI مشخص.
- [ ] همه Business Preconditions و Invariantهای مؤثر در همان Slice شناخته شده‌اند.
- [ ] هر تصمیم Deferred **مؤثر بر Slice** یا مصوب شده یا راه‌حل موقت test-only روشن دارد.
- [ ] Company Scope، owner Module، Transaction/Consistency Boundary معلوم است.
- [ ] API/DB/UI physical contract لازم برای همان Slice آماده یا در Taskهای پیش‌نیاز همان Slice قرار دارد.
- [ ] سناریوهای Positive، Negative، Concurrency/Idempotency در صورت کاربرد قابل تست نوشته شده‌اند.
- [ ] Missing Authorization/Failure/History رفتار تعریف‌شده دارد.
- [ ] وابستگی به Scope آینده به‌عنوان پیاده‌سازی فعلی جعل نمی‌شود.

### 6.4 Definition of Done — Verified Work Item

- [ ] اجرا/نتیجه Business قابل مشاهده مطابق Specification است.
- [ ] Domain invariant و negative path tests پاس؛ داده نامعتبر Business Fact ایجاد نمی‌کند.
- [ ] Contract tests برای API مورد انتشار پاس؛ client/backend روی یک schema مشخص توافق دارند.
- [ ] Version و Idempotency برای Material Command مربوط اعمال؛ stale/replay/unknown outcome پوشش داده می‌شود.
- [ ] Snapshot، actual actor/time، provenance و Business Numbers معتبر پایدار می‌مانند.
- [ ] Module boundary و no cross-module write توسط تست معماری/بازبینی رعایت شده است.
- [ ] اگر UI دارد: RTL/validation/accessibility basics، loading/error/recovery و role-appropriate visibility بررسی شده است.
- [ ] Evidence از CI یا Test Run ذخیره شده؛ Traceability به FSPEC، Test و PR به‌روزرسانی شده است.
- [ ] Deviations با ADR/Issue ثبت و در صورت نیاز به سند مالک upstream ارجاع شده‌اند.

## 7. First Slice Charter — `SLICE-E2E-001`

**Status:** **[Proposal]** آماده تعریف Work Items؛ هنوز Spec Ready نیست.

**Goal:** اثبات این‌که سلسله Business Facts مستقل و قابل ردیابی از Customer Request تا Delivery/Document بدون شکستن قواعد اصلی اجرا می‌شود.

**Actors (Business):** Sales Actor؛ Fulfillment/Operations Actor؛ Warehouse/Inventory Actor؛ Delivery-related Actor. **[Proposal]** Actorهای تست قابل تشخیص باشند، اما اجرای واقعی پس از Security Gate نیازمند Authentication/Authorization مستقل است.

**Test Data:** یک Company در Instance؛ Party معتبر، Customer Relationship فعال، Good Product، Warehouse معتبر، یک Customer Order Line با Quantity و UoM مثبت، Sales Order Line با Price و Currency معتبر، Stock فیزیکی کافی که از مسیر Test Fixture یا Bootstrap مصوب قابل توضیح باشد.

### 7.1 Happy path — Required facts

1. **Foundation:** Product، Warehouse، Party/Customer Relationship سازگار با Company موجودند؛ Relationship فعال است. (`FND-01..05`, `PTY-01..02`)
2. **Request:** Customer Order در `Open` ثبت شده، حداقل یک Line معتبر دارد، Business Number می‌گیرد. (`SAL-01..03`; `FSPEC-SALES-001..002`)
3. **Acceptance:** `SAL-04` به‌صورت Named Action، `Accepted` با Actor/time ثبت می‌کند؛ **هنوز** Sales Order و Commitment خودکار نداریم. (`FSPEC-SALES-003`)
4. **Source Draft:** `SAL-08` یک Draft SO مشتق‌شده می‌سازد؛ Line Mapping منشأ واقعی را نگه می‌دارد؛ دوباره‌سازی دوم مجاز نیست. (`FSPEC-SALES-006`, `FSPEC-SALES-009`)
5. **Commit:** Draft با Material Data معتبر به‌وسیله `SAL-10` به Effective Commitment تبدیل می‌شود؛ historical Party/Product/Quantity/Price/Currency snapshots محافظت می‌شوند. (`FSPEC-SALES-007..008`)
6. **Plan:** `FUL-01` یک Planned Fulfillment برای همان Sales Order/Good Line و Warehouse می‌سازد؛ Destination با `FUL-06` پیش از Departure به Value Snapshot تبدیل می‌شود. (`FSPEC-FUL-001`, `FSPEC-FUL-005..006`)
7. **Departure:** با `CP-01 Optional` و Stock کافی، `INV-04` خروج واقعی را ثبت می‌کند؛ On-hand منفی نمی‌شود؛ Fulfillment با نخستین Departure به In Progress می‌رود؛ بدون Reservation مصنوعی و بدون Delivery خودکار. (`FSPEC-INV-002..004`)
8. **Delivery:** پس از full departure همان Fulfillment، `FUL-10` Successful Delivery را همراه با Receiver و داده لازم سند ثبت می‌کند؛ این Action به‌صورت Atomic باعث ایجاد **یک Delivery و دقیقاً یک linked Delivery Document** و Completed شدن Fulfillment می‌شود. Shipment اجباری نیست. (`FSPEC-DEL-001..002`, `FSPEC-DOC-002`, `FSPEC-SHIP-002`)
9. **Read/Trace:** `DOC-01` سند را read-only برمی‌گرداند و `HIS-02` مسیر واقعی `CO → SO → Fulfillment → Departure → Delivery → Document` را قابل پیمایش می‌کند؛ هیچ Shipment جعلی نمایش داده نمی‌شود. (`FSPEC-SHARED-004..005`, `FSPEC-HIST-001..003`)

**محدوده UI پیشنهادی برای Demo:** حداقل Viewهای لازم از `UI-SCR-009..011` (referenceهای لازم)، `UI-SCR-012`, `UI-SCR-013`, `UI-SCR-014`, `UI-SCR-016`, `UI-SCR-018`, `UI-SCR-019`, به‌همراه Action Context/Trace مرتبط از `UI-SCR-023..024`. این فهرست معادل الزام ایجاد هر route یا تمامی View Familyها نیست.

### 7.2 Critical negative/consistency acceptance scenarios

| Test Case پیشنهادی | Given/When | Then قابل آزمون | Reference |
|---|---|---|---|
| `E2E-001` | Relationship غیرفعال است؛ Accept درخواست می‌شود | Blocked؛ Order Decision یا Commitment معتبر جدیدی خلق نمی‌شود | `SAL-04`, `BR-SALES-012` |
| `E2E-002` | Open CO فاقد Line معتبر است؛ Accept اجرا می‌شود | Reject/Block با reason؛ همان Open می‌تواند اصلاح یا مستقل Reject شود | `FSPEC-SALES-001..004` |
| `E2E-003` | CO پذیرفته‌شده قبلاً source یک derived SO بوده است | درخواست Derive دوباره رد می‌شود، حتی اگر SO قبلی Cancel شده باشد | `SAL-08`, `BR-SALES-026` |
| `E2E-004` | Draft SO ناقص (مثلاً committed price/currency)؛ Commit | هیچ Effective Commitment جزئی ساخته نمی‌شود | `SAL-10`, `BR-SALES-036` |
| `E2E-005` | فقط Planned Fulfillment و Stock کافی نیست | Planning به‌خودی‌خود Block نمی‌شود؛ Departure با Stock ناکافی Block می‌شود | `FUL-01`, `INV-04` |
| `E2E-006` | قبل از Departure مقصد مشخص/Snapshot نشده است | Stock Departure مجاز نیست | `FUL-06`, `BR-FUL-011` |
| `E2E-007` | Departure بیش از On-hand یا Quantity همان Fulfillment Line است | Reject، بدون stock منفی یا departure fact جزئی | `INV-04`, `FSPEC-XDOM-002` |
| `E2E-008` | Partial departure اتفاق افتاده، Delivery درخواست می‌شود | Delivery تا کامل‌شدن Departure همان Fulfillment رد می‌شود | `FUL-10`, `BR-DEL-003` |
| `E2E-009` | Full departure و Shipment وجود ندارد | Successful Delivery امکان‌پذیر است؛ fake Shipment ساخته نمی‌شود | `FUL-10`, `FSPEC-SHIP-002` |
| `E2E-010` | Delivery با idempotency key یکسان/درخواست یکسان دوباره ارسال می‌شود | Original Outcome بازگردانده می‌شود؛ Delivery/Document دوم ایجاد نمی‌شود | `API-D015..016`, `FUL-10` |
| `E2E-011` | Same key + request متفاوت؛ یا targetVersion قدیمی | Conflict مشخص؛ Business Fact جدیدی commit نمی‌شود | `API-D013..016` |
| `E2E-012` | تغییر Master Data پس از Commitment/Delivery | Historical Snapshot همان زمان حفظ می‌شود | `HIS-01`, `BR-SHARED-002` |
| `E2E-013` | کاربر بدون Permission عملیاتی یا cross-company reference | Business Action اجرا نمی‌شود؛ اطلاعات Company دیگر افشا نمی‌شود | `API-D033`, `FSPEC-SHARED-001` |
| `E2E-014` | شکست در میانه Business Action یا پس از commit هنگام publish | پیش از commit: هیچ Partial Business Fact؛ بعد از commit: Fact محفوظ، publication/recovery جدا | `TAD-D016..020`, `API-D024` |

**[Open]** باید هنگام Detailed Design مشخص شود چه تست‌هایی در اولین Slice اتوماتیک End-to-End، چه تست‌هایی Contract و چه تست‌هایی Transactional Integration خواهند بود؛ جدول فوق «اجرای انجام‌شده» نیست.

### 7.3 Checkpoint A — Acceptance Gate

- [ ] مسیر Good-only با persisted Customer Order, Sales Order, Fulfillment, Stock Departure, Delivery و Document به پایان رسیده است.
- [ ] Named Actions هیچ‌گاه با PATCH مستقیم Status جایگزین نشده‌اند.
- [ ] Business Numberهای لازم ساخته، unique per Company+ObjectType و بعد از پایان lifecycle reusable نیستند.
- [ ] Company، Warehouse، Product، UoM، Money و historical snapshot rules معتبرند.
- [ ] Tests مثبت E2E + negative cases مؤثر بر مسیر + idempotency/stale/atomicity عبور کرده‌اند.
- [ ] Trace و historical UI/API read واقعی است و مراحل Optional غایب را جعل نمی‌کند.
- [ ] موجودی اولیه و Party bootstrap برای محیط Demo provenance مشخص و غیرProduction claim دارند.
- [ ] محدودیت‌های Demo، موارد خارج از Scope و Defectهای باز ثبت شده‌اند.

**مهم:** Checkpoint A تأیید MVP نیست؛ مثال‌های Partial Delivery در سطح چند Fulfillment، Reservation Required، Approval، Direct Sales Order، Shipment و مدیریت نهایی Sales Order هنوز می‌توانند در مراحل بعد باشند.

## 8. Follow-up Slice Design و Backlog پیشنهادی

پس از Checkpoint A، Backlog را به Sliceهای مستقل و آزمون‌پذیر خرد می‌کنیم؛ هر Slice دارای Contract و تست‌های خود است:

1. `SLICE-INV-RES-001`: Reservation ایجاد/مصرف/Release و partial-consumption representation؛ Quantity و Warehouse Consistency در Required/Optional.
2. `SLICE-INV-CFG-001`: CP-01 change + history + اثر تغییر Policy فقط بر Departureهای آینده.
3. `SLICE-FUL-PART-001`: چند Fulfillment و Partial Fulfillment برای یک Sales Order، Allocation ظرفیت و over-fulfillment/over-departure checks؛ هر Fulfillment تحویل موفق مستقل حداکثر یک‌بار دارد.
4. `SLICE-SHIP-001`: Shipment واقعی و اختیاری **پس از full Departure**، حداکثر یک Shipment برای هر Fulfillment، عدم ایجاد Completion با Shipment.
5. `SLICE-SALES-DIRECT-001`: Direct Sales Order Draft → Commitment → Delivery، بدون Source CO مصنوعی.
6. `SLICE-SALES-FINAL-001`: Remaining Executable Commitment، Explicit Termination، Cancelled/Closed final states و Action Readiness؛ Delivered و Terminated مستقل‌اند.
7. `SLICE-PARTY-LC-001`: Inactivate/Reactivate Customer Relationship و حفاظت از existing commitments/history.
8. `SLICE-WF-001`: CP-02 supported-action prerequisites، Approval Decisions، Revocation، current applicability و immutable approval history؛ Approval هرگز Business Action نیست.
9. `SLICE-HISTORY-001`: Historical Context/typed provenance/actor-time برای مجموعه حالات Partial، Cancellation و Config change.
10. `SLICE-VIS-001`: Actor Workspaces، Action blockers، management aggregates و bottleneck drill-through، همراه با freshness و read-model authority semantics.
11. `SLICE-UI-QUALITY-001`: Responsive/RTL، keyboard/a11y، confirm/cancel UX و Unknown Outcome recovery مطابق UI Specification.

**[Proposal]** پذیرش ترتیب دقیق Backlog باید بعد از اولین ارزیابی Engineering و Dependency Graph انجام شود؛ عدم وجود تاریخ و تخمین در این نسخه عمدی است.

## 9. Verification Strategy [Baseline + Proposal]

### 9.1 Test Pyramid مطابق Technical Architecture [Baseline]

- **Domain invariant tests:** lifecycle، eligibility، quantity، semantics و Snapshot.
- **Module tests:** owning-module writes، persistence invariants، lifecycle history.
- **Application/use-case tests:** Coordination با source Modules و Action-time checks.
- **Transactional integration tests:** atomic commit، no partial state، concurrency، idempotency، failure recovery.
- **Module contract tests:** no direct persistence writes؛ shape و ownership contracts.
- **Critical E2E tests:** مسیر کامل Customer Order تا Document و branchهای معتبر.
- **UI/Consumer Contract tests:** wire schema، error/unknown state، typed actions/readiness، accessibility basics.
- **Architecture tests:** direction، cycle-free dependency، forbidden imports/data writes.

### 9.2 حداکثر ریسک‌های تست و حداقل evidence

| Risk | Minimum Evidence |
|---|---|
| Duplicate Commitment/Delivery از Retry | idempotency original-outcome replay + same-key different-request conflict |
| Lost updates / stale actions | expected version + dependency revalidation |
| Quantity over-execution | concurrent reservation/departure/termination tests و per-line caps |
| Cross-company leakage | negative authorization and reference validation tests |
| Historical rewrite | snapshot value preservation after master changes |
| Lost post-commit integration events | durable retry/recovery test در صورت انتخاب publication |
| Invalid downstream business state after partial failure | transactional atomicity + fault injection |
| Misleading Management report | derived values compared to real Business Facts و freshness visibility |
| Core/module coupling | dependency tests + code review blocking gate |

### 9.3 Traceability closure

**[Proposal]** یک Coverage Matrix ماشینی نگه داشته شود که ۵۸ FSPEC را به حداقل یکی از Work Item/Guard/Test/Accepted Non-exposureها وصل کند. «Mapped» با «Implemented» و «Test Passed» سه وضعیت متفاوت هستند. همین تفکیک برای ۹۸ BREQ و UI/API Decisionها رعایت شود.

## 10. MVP Release Acceptance — Checkpoint B

### 10.1 Business outcomes

- [ ] Scope مصوب: Primary CO-originated E2E و Secondary Direct SO مطابق semantics.
- [ ] Customer Relationship lifecycle، Customer Order Capture/Decision و Sales Commitment جداسازی صحیح دارند.
- [ ] Fulfillment می‌تواند در چند مرحله اجرا شود؛ برنامه‌ریزی بدون Stock کافی مجاز و Actual Departure محدود به Stock واقعی است.
- [ ] Reservation Optional/Required مطابق CP-01؛ Stock Departure مستقل و Immutable است.
- [ ] Shipment optional واقعی است؛ full physical departure پیش‌نیاز Shipment/Delivery متناظر؛ Delivery success Fullfillment را Completed و fulfilled quantity را derived می‌کند.
- [ ] برای Delivery واقعی exactly one linked Delivery Document وجود دارد؛ Document خودش Business Fact نیست.
- [ ] Cancellation، Termination، Closure و Remaining Execution با قواعد final state و quantity هم‌خوانی دارند.
- [ ] CP-02/Approval prerequisite فقط برای supported actions اعمال و history آن جداست.
- [ ] Actorها blockers و history واقعی را تشخیص می‌دهند؛ Management aggregateها traceable هستند.

### 10.2 Technical & quality outcomes

- [ ] ۵۸/۵۸ FSPEC با وضعیت Verified/Test evidence یا Non-exposure justification معتبر؛ هیچ شکاف Must در Scope MVP باقی نمانده است.
- [ ] Contract و negative scenario coverage ثبت شده؛ Idempotency، Concurrency، Atomicity، Company و historical tests پاس شده‌اند.
- [ ] Permission model و Backend enforcement حداقلی مصوب برای Actionهای واقعی وجود دارد؛ Authentication و Approval خلط نشده‌اند.
- [ ] Physical API binding منتشر و Consumer/Provider contract tests گذرانده شده است.
- [ ] UI Gateهای G-01..G-08 به میزان مرتبط با v0.1 resolved یا با Product-Approved unavailable boundary ثبت شده‌اند؛ workaround پنهان ندارند.
- [ ] NFR/observability/backups/recovery/release environment با targetهای قابل اندازه‌گیری مصوب و تست شده‌اند.
- [ ] Migration, rollback/recovery، runbook و security checks برای مدل Deployment منتخب موجود است.
- [ ] Production Readiness فقط زمانی claim می‌شود که Test evidence و تصمیم‌های Release واقعی تأیید شوند.

## 11. Decision Process، Change Control و Role Handoffs

**[Proposal] حداقل گردش‌کار تصمیم:**

1. Feature/Work Item را از source شناسه‌دار انتخاب کن.
2. اگر Requirement معنی جدید یا تعارض دارد → **Domain/Business/FSPEC Owner** به مرجع بالادستی بازگرداند؛ implementation حق حل ضمنی ندارد.
3. اگر انتخاب Technical است (DBMS، framework، lock، transaction، wire schema، auth) → ADR/Technical Design تهیه و با TAD/API semantics تطبیق داده شود.
4. اگر انتخاب UX است → UI Decision/Interaction Contract از source به Detailed UI Design تبدیل شود؛ API یا Business behavior جدید اختراع نشود.
5. Test cases با source IDs قبل از پیاده‌سازی پذیرفته شوند.
6. PR شامل Code + Tests + trace update + changes/issues باشد؛ پس از pass Gateها merge شود.

**[Proposal] نقش‌های مسئولیتی، نه فرض درباره ساختار تیم موجود:** Product/Business Decision Owner؛ Technical Lead/Architecture Custodian؛ Backend/Module Owner؛ Frontend/UI Owner؛ QA/Test Owner؛ Release Owner. در تیم کوچک یک نفر می‌تواند چند نقش را انجام دهد، ولی تصمیم و Review باید قابل Trace باشد.

**Change Classification:**

- `Clarification`: رفع ابهام بدون تغییر رفتار؛ با source note.
- `Technical ADR`: choice اجرایی در محدوده TAD و semantic API.
- `Contract Revision`: تغییر public field/behavior با versioning/compatibility controls.
- `Business Change`: تغییر Rule/FSPEC/Scope با Approval مرجع upstream؛ نیازمند impact analysis و regression tests.

## 12. First Execution Backlog — اولین فعالیت‌های ملموس

ترتیب پیشنهادی **بدون تخمین زمان**:

| Order | Task | Artifact/Output | Done when |
|---|---|---|---|
| 01 | این Implementation Plan را Review و approve/revise کن | `Implementation_Plan_v0.1.md` | Proposal/Baseline/Open labels تأیید شده‌اند |
| 02 | Source index و approval-status reconciliation تهیه کن | `Spec_Index.md` و Decision/Issue Register | هیچ source ambiguity مخفی باقی نماند |
| 03 | `SLICE-E2E-001` را به چند Work Item کوچک بشکن | `specs/work-items/.../spec.md` | All step guards و source mapping مشخص‌اند |
| 04 | Technology options را ارزیابی و ADR تهیه کن | `ADR-TECH-001`, `ADR-PERSIST-001`, `ADR-API-001` (شناسه پیشنهادی) | constraints TAD و test/deploy reality پوشش دارد |
| 05 | Party / Initial Stock Bootstrap را تصمیم‌گیری کن | `DEC-BOOTSTRAP-*` (پیشنهادی) | demo fixture در برابر operational capability مرزبندی شده |
| 06 | Repository، CI، module skeleton، dependency tests را آماده کن | Runnable skeleton + CI | build/test/dependency gating موفق |
| 07 | Contract و Test design برای CO Acceptance را freeze کن | First Work Item + logical→wire mapping + tests | `SAL-04` به actor/version/key/error/trace متصل است |
| 08 | پیاده‌سازی و verify اولین Work Item | Code + tests + PR | DoD پاس و trace ثبت شده |
| 09 | تکرار تا Checkpoint A | E2E runnable and verified | Happy path + critical negatives پاس |

## 13. Pending Decisions برای تأیید این Plan

این موارد هنگام Review باید آگاهانه پذیرفته یا اصلاح شوند (تصمیم فنی نهایی در این سند انتخاب نشده است):

- **P-01:** اولویت دادن به First Executable End-to-End پیش از پیاده‌سازی کامل تمام Variationهای MVP.
- **P-02:** استفاده از Work Item/Traceability/DoR/DoD به‌عنوان پروتکل رسمی SDD.
- **P-03:** Good-only + CP-01 Optional + no Shipment به‌عنوان Happy Path اول؛ نه تغییر Scope نهایی.
- **P-04:** تفاوت شفاف Test Fixture و operational bootstrap برای Party/On-hand.
- **P-05:** انتخاب Tech Stack و Detailed Designs از طریق ADRهای کوچک و وابسته به Slice؛ بدون قفل‌کردن premature deployment.
- **P-06:** کامل‌کردن UI/API Binding و Verification هر Slice پیش از ادعای آن Slice؛ نه لزوماً تمام Bindingها قبل از اولین Unit Test.

## 14. Acceptance / Approval Record

| Field | Value |
|---|---|
| Plan authoring state | **Draft for Review** |
| User/Product approval | **Not yet recorded** |
| Implemented software | **Not asserted** |
| Executed automated tests | **Not asserted** |
| Architecture/source modifications | **None made** |
| Next immediate action | Review این Plan؛ سپس Engineering Technology ADR + First Slice Spec |

---

## Appendix A — Source Reference Index

**Product & Domain:** `Product_Vision.md` §§9, 17, 22–23؛ `Domain_Glossary.md` §§4–13؛ `Domain_Model.md` §§2–4, 9–21, 26–32.

**Rules & Requirements:** `Business_Rules.md` §§3–5, 9–30, 34–35؛ `Business_Requirements.md` §§2–3, 7–26, 29.

**Functional Specifications:** `Hamgam_ERP_Functional_Specifications_v0.1.md` §§1–11 و تمام `FSPEC-*`.

**Architecture:** `Technical_Architecture.md` §§8–18, 20–25, 31–37 و `TAD-D001..TAD-D040`.

**API:** `Hamgam_ERP_API_Specifications_v0.1_Approved.md` §§4–7, 9, 11, 13–18 و `API-D001..API-D036`؛ شناسه‌های logical `FND/PTY/SAL/FUL/INV/DOC/WF/CFG/HIS/VIS`.

**UI:** `Hamgam_ERP_UI_Specifications_v0.1.md` §§4–9, 16–26 و `UI-SCR-001..027`, `UI-AC-001..024`, `G-01..G-08`.

## Appendix B — Specification Coverage Checklist by Work Package

> این ماتریس **Implementation Assignment Proposed** است؛ Source Analytical Coverage ۵۸/۵۸ یک چیز است و Test-passed Implementation Coverage چیز دیگر. هر FSPEC در اولین نقطه مسئولیت اصلی زیر آمده و ممکن است در WPهای دیگر نیز مصرف شود.

- **WP-01 / Shared Foundation:** `FSPEC-SHARED-001`, `FSPEC-SHARED-003`.
- **WP-02 / Foundation & Party:** `FSPEC-SHARED-002`, `FSPEC-PARTY-001`, `FSPEC-PARTY-002`, `FSPEC-PARTY-003`, `FSPEC-PARTY-004`.
- **WP-03 / Customer Request:** `FSPEC-SALES-001`, `FSPEC-SALES-002`, `FSPEC-SALES-003`, `FSPEC-SALES-004`.
- **WP-04 / Commitment:** `FSPEC-SALES-005`, `FSPEC-SALES-006`, `FSPEC-SALES-007`, `FSPEC-SALES-008`, `FSPEC-SALES-009`, `FSPEC-SALES-010`.
- **WP-05 / Fulfillment:** `FSPEC-FUL-001`, `FSPEC-FUL-002`, `FSPEC-FUL-003`, `FSPEC-FUL-004`, `FSPEC-FUL-005`, `FSPEC-FUL-006`.
- **WP-06 / Inventory:** `FSPEC-INV-002`, `FSPEC-INV-003`, `FSPEC-INV-004`.
- **WP-07 / Delivery, Docs & History:** `FSPEC-DEL-001`, `FSPEC-DEL-002`, `FSPEC-DOC-001`, `FSPEC-DOC-002`, `FSPEC-DOC-003`, `FSPEC-SHARED-004`, `FSPEC-SHARED-005`, `FSPEC-HIST-001`, `FSPEC-HIST-002`, `FSPEC-HIST-003`.
- **WP-08 / Extended Operations:** `FSPEC-INV-001`, `FSPEC-SHIP-001`, `FSPEC-SHIP-002`, `FSPEC-SALES-011`, `FSPEC-SALES-012`, `FSPEC-SALES-013`, `FSPEC-SALES-014`, `FSPEC-SALES-015`.
- **WP-09 / Workflow, Config, Visibility, Cross-domain:** `FSPEC-WF-001`, `FSPEC-WF-002`, `FSPEC-WF-003`, `FSPEC-CFG-001`, `FSPEC-CFG-002`, `FSPEC-CFG-003`, `FSPEC-VIS-001`, `FSPEC-VIS-002`, `FSPEC-VIS-003`, `FSPEC-VIS-004`, `FSPEC-VIS-005`, `FSPEC-XDOM-001`, `FSPEC-XDOM-002`, `FSPEC-XDOM-003`.

**Important:** Cross-domain FSPECها از اولین applicable Work Item به‌صورت Guard اجرا می‌شوند؛ WP-09 فقط محل Closure/Verification جامع آنهاست و نباید به معنی تعویق اعمال Invariant تا آخر توسعه باشد.


### ADR-010 release-scope revision (2026-12-23)

WP-02 and WP-04 now require Product-owned Good unit price, automatic transactional capture for Sales lines, and retirement of manual Sales Order price mutation. The affected baseline clauses and verification are linked in the Traceability Matrix. Existing operational history is preserved; persistent deployment requires explicit migration and price configuration authorization.
