# پیشنهاد مرز فیزیکی API — مسیر Good-only

**پیشنهادی؛ تصویب‌نشده و غیرفعال.** مراجع: ADR-004، ADR-007، ADR-009 و جدول عملیات API مصوب §6 و API-D013..017. `ResourceRef` زیر مفهومی و Company مؤثر از زیرساخت trusted است. DTO، نام فیلد، route، verb، status، envelope، header، قالب token/key، سازوکار احراز هویت، مجوزهای عملیاتی، policy تطبیق شماره و retention/recovery تصویب نشده‌اند. نگاشت پایین قرارداد سیمی یا مجوز انتشار نیست.

| عملیات معنایی / مالک تصمیم و مجوز | هدف و دادهٔ مورد نیاز پیشنهادی | نسخه / idempotency | نتیجهٔ authoritative و نگاشت خطا |
|---|---|---|---|
| SAL-02؛ Sales / امنیت | مرجع تایپ‌شدهٔ Customer Order، شناسه یا شماره و پارامترهای مجاز | نسخهٔ منبع در resource view؛ بدون کلید فرمان | وضعیت، خطوط و تصمیم واقعی؛ نبودن، عدم مجوز و خطای provider متمایز |
| SAL-04/05؛ Sales / امنیت | مرجع CO و تصمیم صریح، دلیل مطابق قرارداد | نسخهٔ مورد انتظار + کلید فرمان مادی | تصمیم تاریخی و نسخهٔ مالک؛ precondition، stale، replay/conflict و unknown متمایز |
| SAL-08؛ Sales / امنیت | مرجع CO پذیرفته‌شده | نسخهٔ مورد انتظار CO + کلید | Draft مشتق، نگاشت خطوط و نسخهٔ SO جدید؛ duplicate، stale و unknown متمایز |
| SAL-07/09؛ Sales / امنیت | SO و دادهٔ قیمت Draft یا مرجع خواندن | نسخهٔ مورد انتظار در ویرایش؛ نسخهٔ مالک در نتیجهٔ ویرایش/خواندن | Draft یا snapshot متعهد تاریخی؛ NotFound و provider ناموجود متمایز |
| SAL-10/11؛ Sales / امنیت و CP-02 | SO برای Commit؛ CO/SO برای provenance | Commit: نسخهٔ هدف + کلید؛ query بدون mutation | snapshot تعهد و نسخهٔ مالک یا پیوندهای واقعی؛ عدم صلاحیت، stale، replay/conflict و unknown متمایز |
| FUL-01/02/07؛ Fulfillment / امنیت | SO متعهد، خطوط و مقدار، Warehouse؛ یا مرجع Fulfillment/SO برای read | نسخهٔ منبع هنگام plan طبق coordinator موجود؛ نسخهٔ مالک در resource view؛ سیاست فیزیکی کلید ایجاد باز | Planned و ظرفیت/پیشرفت واقعی؛ planning و departure به‌جای delivery گزارش نشوند |
| INV-04/05؛ Inventory + Fulfillment / امنیت و CP-01 | Fulfillment/line، مقدار، Warehouse، نگاشت reservation و زمان؛ یا مرجع تاریخچه | نسخهٔ هدف + کلید برای خروج | fact خروج، اثر موجودی و وضعیت؛ ناکافی بودن، stale، replay/conflict و unknown متمایز |
| FUL-10/11؛ Fulfillment / امنیت | مرجع Fulfillment، دریافت‌کننده و اطلاعات لازم سند؛ یا مرجع Fulfillment/Delivery | نسخهٔ هدف + کلید برای تحویل | Delivery + یک Document + Completed به‌عنوان یک outcome؛ query فقط fact واقعی؛ عدم مجوز، blocker، stale و unknown متمایز |
| DOC-01؛ Fulfillment / امنیت | مرجع Delivery، ID سند یا Business Number تایپ‌شدهٔ سند | query؛ بدون فرمان | snapshot تاریخی و ارجاع دوطرفه؛ NotFound از خطای binding مجزا؛ matching شماره نیازمند تصمیم RG-01 |

**تصمیم‌های لازم مالک:** binding فیزیکی و قرارداد OpenAPI هر عملیات؛ authentication و Company/authorization؛ issuer و تطبیق شماره؛ transaction/version و idempotency/recovery؛ providerهای CP-01/02 و محتوای تاریخی مقصد. SQL و محیط راستی‌آزمایی به مجوز مستقل RG-06 نیاز دارند. نتیجهٔ نامشخص هرگز معادل موفقیت یا شکست قطعی نیست. این پیشنهاد هیچ Gate یا ADR-007 را نمی‌پذیرد.

## بستهٔ تصمیم مالک — PENDING

**A — نمونهٔ RTL، VERIFIED TEST-ONLY:** Chrome headless جهت، محدودهٔ desktop/mobile، focus، Tab/Enter برای ناوبری پنج صفحه و ورود فرم/نمایش مانع، وضعیت‌های stale/unknown و سند فقط‌خواندنی را بررسی کرده است. آزمون screen reader و ارزیابی جامع دستی اجرا نشده‌اند. پیشنهاد: بازبینی نمونه و تکمیل بررسی screen reader پیش از تصمیم پذیرش ADR-007. تأیید مالک: **PENDING**.

**B — قرارداد فیزیکی Good-only، PROPOSED:** [OpenAPI candidate](contract/candidate.openapi.json) ‏۲۰ عملیات نمونه با `GET`/`POST`/`PATCH` پیشنهاد می‌کند. دو GET خواندن با شناسه فقط برای توسعه و آزمون ایزوله مجاز شده‌اند؛ بقیهٔ قرارداد فیزیکی و جزئیات activation بازند. Keycloak انتخاب شده ولی تنظیمات، نقش و مجوزها انتخاب نشده‌اند. Company و Actor از context قابل‌اعتماد server می‌آیند؛ key scope، canonicalization، retention و recovery نیز بازند. Controllerهای خواندن در محیط HTTP ایزوله آزموده شده‌اند؛ هیچ endpoint عملیاتی فعال نشده است. تأیید activation مالک: **PENDING**.

**C — پیش‌نیازهای production، UNBOUND:** تصمیم‌های RG-01..05، منبع و قرارداد snapshot مقصد، CP-01/02، transaction بین مالک‌ها و امنیت واقعی بازند. RG-06 برای SQL و محیط disposable **NOT AUTHORIZED** است. پیش از activation، آزمون مجاز واقعی برای isolation/uniqueness/concurrency، replay و recovery، snapshot تاریخی، Company و امنیت لازم است. این پیشنهاد پذیرش هیچ Gate نیست.
# Consolidated Owner decision request — PENDING

**Owner authorization, 2026-11-17 — scoped development only:** implementation and isolated verification of Customer Order and Sales Order read-by-ID, including provider-independent OIDC-compatible security boundaries and authoritative read contracts, are authorized. The existing two GET candidate route/verb/DTO conventions are the scoped development target; the remaining physical API choices remain proposed. Claims mapping, Company membership policy and durable Sales readers remain unselected or unbound. Production activation still requires approved security and Company/Actor resolution, authorization, authoritative owner readers, contract/security evidence and its Ready Gate. SQL, RG-01..06 closure, deployment and ADR/Gate acceptance are not authorized by this decision.

**Owner decision, 2026-11-17 — Keycloak selected:** Keycloak selection and implementation of compatible authentication are approved for the two read-by-ID slices; Sales reader code preparation without SQL is authorized. Realm/issuer, audience/client, access-token profile, subject-to-Actor mapping, Company membership, permissions and production reader binding remain **PENDING**. Production activation, SQL and RG-06 are **NOT AUTHORIZED**; this selection does not accept an ADR or Gate.

This is one request for decisions, not approval to activate production. The HTTP fixture is test-only; no production route, security provider, persistence or Gate is approved.

| Decision | Recommendation for Owner review | Unknown / impact / required approval |
|---|---|---|
| A. ADR-007 | Review the React/TypeScript RTL prototype and recorded browser checks. | Screen-reader evidence and final acceptance remain pending; Owner approval is required before treating the prototype choice as accepted. |
| B. Physical API | Review the existing OpenAPI candidate routes, verbs, exact-decimal DTOs, typed references, `If-Match`, `Idempotency-Key` and error/replay envelopes as a single proposal. | Wire conventions and error/status mapping are not approved; Owner must approve or revise before a production HTTP binding. |
| C. Security | Derive Company and Actor from a trusted server-side security boundary and enforce owner authorization independently. | Authentication provider, authorization policies and deployment boundary are undecided; Owner approval is required before integration. |
| D. Persistence and transactions | Bind owner-managed durable stores and owner-issued versions with atomic business outcomes and recorded original replay; keep unknown outcomes unresolved until recovered. | Issuer, transaction boundaries, idempotency scope, canonicalization, retention and recovery remain undecided. RG-02–04 require Owner decisions and verification before activation. |
| E. Business prerequisites | Retain current Party/Product and CP-01/CP-02 owner checks at action time; require an owner-verified historical Address snapshot. | Address completeness, current prerequisite bindings, Business Number equality and historical collision handling remain open. Historical collisions are **UNKNOWN**; RG-01 and RG-05 require Owner decisions. |
| F. SQL verification | Separately consider a disposable environment with approved access, cleanup and rollback, plus uniqueness/concurrency, stale-version, replay/recovery, security and historical rehydration tests. | RG-06 is **NOT AUTHORIZED**; explicit Owner authorization and environment details are required before any SQL verification. |

Recommended sequencing: decide historical number evidence and equality/issuer policy alongside security and Address/prerequisite ownership; settle durable transaction and idempotency decisions before implementation; authorize SQL verification separately. The production-binding and activation decisions above remain **PENDING**, notwithstanding the scoped read development authorization. G07–G12 formal acceptance is not granted.
