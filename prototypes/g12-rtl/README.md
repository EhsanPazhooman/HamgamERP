# نمونهٔ مستقل RTL برای G12

**READY FOR OWNER REVIEW — OWNER APPROVAL PENDING.** نمونه صرفاً از fixture محلی استفاده می‌کند؛ API، احراز هویت، مجوز، ذخیره‌سازی یا دادهٔ عملیاتی به آن متصل نیست. استفاده از ابزار و نسخه‌های این پوشه تصمیم عمومی پروژه نیست.

از این پوشه با Node.js 24 اجرا کنید:

```powershell
npm ci
npm run dev
```

صفحه در `http://127.0.0.1:4173` در دسترس است. برای پایان، Ctrl+C را در همان terminal بزنید. `npm run build` و `npm test` جداگانه قابل اجرا هستند.

صفحه‌ها: سفارش مشتری/فروش، برنامهٔ Fulfillment، خروج، تحویل و سند فقط‌خواندنی. سناریوی نمایشی امکان برنامه‌ریزی صریح، مانع مقصد، خروج جزئی/کامل، مانع تحویل، تحویل صریح، نمایش سند و وضعیت‌های خطا، نسخهٔ کهنه و نتیجهٔ نامشخص را دارد. هیچ حرکت بین صفحه‌ها یک عمل کسب‌وکار را خودکار اجرا نمی‌کند.

شواهد اجرای محلی: build موفق؛ ۵ آزمون Node/DOM موفق؛ پاسخ HTTP محلی ۲۰۰. آزمون‌ها محاسبات سناریو، عدم تحویل خودکار، کنترل‌های برچسب‌دار، focus در DOM، `dir`، ایزوله‌سازی شناسه، وضعیت‌های خطا و مشاهدهٔ سند فقط‌خواندنی را بررسی می‌کنند. وجود breakpoint و `:focus-visible` به‌صورت ایستا بررسی شده است.

**بازبینی باقی‌مانده:** تست دستی در مرورگر واقعی و اندازه‌های desktop/mobile، پیمایش کامل با صفحه‌کلید، صفحه‌خوان و بررسی دیداری RTL/LTR اجرا نشده‌اند. این شواهد گواهی دسترس‌پذیری یا تأیید prototype طبق ADR-007 نیستند. وضعیت pending/retry و idempotency در این نمونه فقط نمایش/مدل آزمایشی است و بازیابی durable انجام نمی‌دهد. نسخه‌ها، اطلاعات مقصد و داده‌های سند fixture هستند. اتصال production منوط به قراردادهای مصوب API و امنیت، سیاست مقصد و owner binding، و تصمیم‌های باز RG-01..06 است. هیچ Gate رسمی پذیرفته نشده است.

## ادامهٔ همگرایی UI/API

`contracts.ts` مرز معنایی و `fixture-client.ts` پیاده‌سازی صرفاً آزمایشی آن است؛ هیچ HTTP binding وجود ندارد. نتیجهٔ unknown واقعی adapter، اقدام بعدی و reset نمایشی را تا زمان تعیین سازوکار بازیابی قفل می‌کند. نسخه، scope کلید و replay این fixture سیاست یا مدرک durable نیستند. [ماتریس فیزیکی پیشنهادی](API-PROPOSAL.md) به تصویب نرسیده است.

شواهد جدید جایگزین شمارش قدیمی بالا برای این اجرا می‌شوند: `npm ci`، `npm run build` و ۱۲ آزمون `npm test` موفق. آزمون Chrome headless با CDP در viewportهای ۳۹۰×۸۴۴ و ۱۴۴۰×۹۰۰، RTL/LTR، نبود overflow افقی صفحه، اولین Tab و focus، label، حالت‌های stale/unknown و نبود ورودی ویرایشی سند را بررسی کرد. تصاویر نمونهٔ [باریک](evidence/mobile.png) و [desktop](evidence/desktop.png) ثبت شده‌اند. اسکریپت `node tests/browser-check.mjs` نیاز به server محلی روی پورت 43718 و Chrome headless با CDP روی 43819 دارد؛ این دو پیش‌نیاز را به‌طور خودکار اجرا نمی‌کند. پیمایش کامل صفحه‌کلید، screen reader و ممیزی رسمی accessibility اجرا نشده و پذیرش ADR-007 هنوز در انتظار مالک است.

## ادامهٔ قرارداد پیشنهادی

[`candidate.openapi.json`](contract/candidate.openapi.json) یک **CANDIDATE — NOT APPROVED FOR PRODUCTION** است؛ از `contract/generate.mjs` بازتولید می‌شود. آزمون‌ها ساختار را با `@apidevtools/swagger-parser`، نگاشت خطا/نسخه/مقدار و یک harness درون‌پردازهٔ صرفاً آزمایشی بررسی می‌کنند. harness هیچ listener، controller یا owner binding واقعی ندارد و نتیجهٔ آن مدرک production نیست. مقدارهای اعشاری در قرارداد پیشنهادی رشتهٔ دقیق‌اند؛ mapper نمونه برای جلوگیری از گردشدن، فقط اعداد صحیح امن UI را تبدیل می‌کند؛ سیاست اعشار همچنان باز است.

شواهد اجرای جدید: `npm ci` و build موفق و ۱۹ آزمون موفق؛ Chrome headless با Tab/Enter از پنج صفحه عبور کرد و ورودی فرم، مانع و focus را آزمود. screen reader در محیط تأیید/اجرا نشده است. [تصمیم‌های A/B/C](API-PROPOSAL.md#بستهٔ-تصمیم-مالک--pending) و تمام routeها، headerها، نگاشت خطاها و امنیت **PENDING** هستند؛ ADR-007 و G12 پذیرفته نشده‌اند.

## زنجیرهٔ HTTP صرفاً آزمایشی

میزبان مستقل [`g12-http-fixture`](../g12-http-fixture/Program.cs) فقط با `--fixture-only` و فقط روی loopback با پورت موقت اجرا می‌شود. owner، context، آدرس، CP-01 و idempotency آن fixture حافظه‌ای‌اند؛ این‌ها مجوز یا binding تولیدی نیستند. نتیجه‌ها با `X-Hamgam-Fixture: TEST-ONLY-NON-AUTHORITATIVE` مشخص‌اند. routeهای candidate در Host تولیدی ثبت نشده‌اند. UI آزمایشی HTTP فقط با فعال‌سازی صریح `HAMGAM_FIXTURE_UI=1` در همین میزبان مستقل قابل بارگذاری است.

از ریشهٔ مخزن: `dotnet restore prototypes/g12-http-fixture/Hamgam.G12HttpFixture.csproj` و سپس `dotnet build prototypes/g12-http-fixture/Hamgam.G12HttpFixture.csproj --no-restore`. سپس در پوشهٔ حاضر `npm ci`، `npm run build`، `npm test` و `npm run test:http` را اجرا کنید. آزمون آخر میزبان را به‌عنوان فرایند جداگانه شروع و متوقف می‌کند. برای Chrome، ابتدا Chrome headless اختصاصی با CDP روی 43819 را شروع و بعد `npm run test:http:browser` را اجرا کنید؛ این آزمون میزبان را خودش شروع و متوقف می‌کند.

`TestHttpOperationalClient` فقط برای fixture و با تنظیمات صریح و تولیدکنندهٔ کلید تزریقی استفاده می‌شود. داده‌های کمکی stock و مقصد از endpoint تشخیصی صرفاً آزمایشی می‌آیند، نه قرارداد production. مقدار عددی UI فقط به اعداد صحیح امن محدود است؛ نمونهٔ HTTP اعشار را با رشتهٔ دقیق حمل می‌کند. replay در fixture اثبات دوام یا ایزولاسیون نیست. [تصویر اجرای HTTP](evidence/http-chain.png) یک سند آزمایشی با snapshot opaque را نشان می‌دهد؛ قالب و معنای Address همچنان تصویب نشده‌اند. هیچ ADR یا Gate پذیرفته نشده است.

شواهد این اجرا: `npm ci` و build موفق؛ `npm test` تعداد ۱۹ موفق، `npm run test:http` تعداد ۷ موفق؛ Chrome headless رابط اصلی React را از طریق client آزمایشی و میزبان جداگانه تا برنامه، دو خروج، تحویل و سند اجرا کرد. build میزبان مستقل با صفر خطا و ۷ هشدار NU1900 و build solution با صفر خطا و ۸ هشدار NU1900؛ آزمون زنجیرهٔ G09–G11 تعداد ۳۴ و معماری ۶ موفق. هیچ آزمون SQL اجرا نشد. fixture فقط یک خط و یک Fulfillment را مدل می‌کند؛ پذیرش CO و Commit اولیه مستقیماً در Domain fixture ساخته می‌شوند و production concurrency، امنیت، snapshot کامل آدرس و بازیابی پایدار آزمایش نشده‌اند.
