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
