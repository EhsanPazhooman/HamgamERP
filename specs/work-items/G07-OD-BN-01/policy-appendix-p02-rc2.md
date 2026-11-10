# Hamgam ERP — OD-BN-01: برگه تصمیم و پیوست سیاست Business Number (P0.2-RC2، نسخهٔ قابل امضا)

- **شناسهٔ سند:** `G07-OD-BN-01 / APP-A / P0.2-RC2`
- **تاریخ تهیه:** 2026-11-10
- **وضعیت:** `OWNER-ENDORSED POLICY CANDIDATE — BINDING GOVERNANCE APPROVAL PENDING`
- **مبنای تصمیم:** پیوست `P0.1-R1` و تأیید «تأیید است. ادامه بده» توسط Owner در گفتگو.
- **دامنه:** Business Number در محدودهٔ `Company + Business Object Type`
**مراجع:** `GOV-001`، `BR-SHARED-003/004/005/011/013`، `FSPEC-SHARED-003`، `FSPEC-SALES-001`، `API-D005/006/007` و `G07-SPIKE-01/02`.

> **حد اختیار تأیید:** تأیید تازه به منزلهٔ موافقت با **جهت‌گیری و گزینه‌های پروفایل P0.1-R1 برای تهیه نسخهٔ قابل امضا** تفسیر می‌شود. این عبارت مجوز اجرای SQL، تغییر Source، Migration، تصویب طراحی فیزیکی یا پذیرش رسمی G07 نیست. تا نهایی‌شدن نسخهٔ هنجاری Unicode، رویهٔ سازگاری تاریخی و ثبت صریح Governance، وضعیت **Binding Approval Pending** باقی می‌ماند. هیچ تصمیمی به جای Owner امضا نشده است.

## 1. صورت‌جلسهٔ جمع‌بندی انتخاب‌ها برای تأیید نهایی

| کد | انتخاب برای پیش‌نویس قابل امضا | وضعیت |
|---|---|---|
| P-01 | NFC پس از بررسی Whitelist خام؛ مقدار اصلی برای نمایش بدون تغییر محفوظ | تأیید جهت‌گیری؛ تصویب نهایی Pending |
| P-02 | یکسان‌سازی فقط `A–Z` با `a–z` در Match Key | تأیید جهت‌گیری؛ تصویب نهایی Pending |
| P-03 | `ك→ک` و `ي→ی`؛ نگاشت سایر حروف شبیه ممنوع مگر با تصمیم جدید | تأیید جهت‌گیری؛ تصویب نهایی Pending |
| P-04 | ارقام لاتین، فارسی و عربی بر پایهٔ ارزش رقمی به `0–9` در Match Key | تأیید جهت‌گیری؛ تصویب نهایی Pending |
| P-05a | `U+200C` فقط بین دو حرف مجاز فارسی/عربی؛ فعلاً همان قاعدهٔ فنی قابل آزمون، نه تحلیل صرفی پیچیده | تأیید جهت‌گیری؛ تصویب نهایی Pending |
| P-05b | ZWNJ در Match Key **باقی بماند**؛ «می‌روم» و «میروم» متمایز | تأیید جهت‌گیری؛ تصویب نهایی Pending |
| P-06 | محدودهٔ اولیهٔ ورودی: حروف فارسی/عربی انتخاب‌شده و ASCII؛ توسعهٔ بعدی نیازمند نسخهٔ جدید | تأیید جهت‌گیری؛ تصویب نهایی Pending |
| P-07 | تنها یک Space داخلی؛ جداکننده‌های داخلی `- _ / .`؛ بدون Trim خودکار | تأیید جهت‌گیری؛ تصویب نهایی Pending |
| P-08 | Option A — Versioned Policy with Runtime Conformance Verification؛ انتخاب Owner فقط برای ادامهٔ طراحی. نسخهٔ داده و الگوریتم Unicode، نگاشت و قواعد ورودی/ZWNJ، شناسهٔ نهایی، محیط‌ها و آزمون‌های انطباق و سازگاری تاریخی باید مشخص شوند | **جهت طراحی انتخاب شده؛ تصویب Binding و جزئیات Pending** |

**توضیح P-05:** شرط دو حرف، حداقل شرط فنی برای پذیرش ZWNJ است و صحت زبانی تمام واژه‌ها را تضمین نمی‌کند. این تصمیم همچنین مجوز حذف یا نادیده‌گرفتن ZWNJ در Equality نیست.

**تفکیک:** «ورودی معتبر است؟» با «دو ورودی معتبر معادل‌اند؟» دو پرسش مستقل‌اند؛ برای ورودی نامعتبر Match Key تولید نمی‌شود.

**P-08 — محدوده انتخاب Owner:** Option A — Versioned Policy with Runtime Conformance Verification — فقط برای ادامهٔ طراحی انتخاب شده است؛ Binding Approval مربوط به OD-BN-01 همچنان Pending است. پس از تصویب نهایی، شناسهٔ immutable سیاست باید نسخهٔ داده و الگوریتم نرمال‌سازی و قواعد نگاشت، ورودی و ZWNJ را مشخص کند. مجموعهٔ انطباق باید از Golden Test Vectorهای مصوب تعریف و محیط‌های runtime/globalization هدف مشخص و بررسی شوند؛ محیط نامنطبق نباید برای پردازش شماره‌های Production مجاز شود. این‌ها طرح Candidate هستند، نه کنترل Production پیاده‌سازی‌شده. تغییر سیاست نیازمند بررسی سازگاری و Collision تاریخی است. نسخهٔ دقیق Unicode، runtime، ماتریس محیط، هش Artifactها و شناسهٔ سیاست نهایی هنوز انتخاب یا تأیید نشده‌اند. وضعیت Collision تاریخی UNKNOWN است؛ SQL و Production مجاز نشده‌اند.

## 2. تعریف قابل پیاده‌سازیِ Candidate Equality

1. ورودی `null`، خالی یا دارای UTF-16 نامعتبر رد شود.
2. اعتبار همهٔ Code Pointهای خام با Allowed-Input Whitelist و استثنای محدود Combining Mark بررسی شود؛ **هیچ تغییر خاموشی** برای پذیرفتن ورودی نامعتبر انجام نشود.
3. روی کپی رشته، NFC اعمال شود؛ نسخهٔ دادهٔ Unicode برای پیاده‌سازی نهایی باید مشخص و تثبیت شود.
4. نتیجهٔ NFC از نظر کاراکتر، ابتدا/انتها، Space و ZWNJ دوباره اعتبارسنجی شود.
5. فقط در `MatchKey` و به ترتیب مشخص، نگاشت ASCII case، دو حرف عربی/فارسی و سه مجموعهٔ رقم اعمال شود؛ باقی کاراکترها از جمله `U+200C` حفظ شوند.
6. دو `MatchKey` معتبر به‌صورت دقیق و غیر Culture-based و **فقط در Company و Business Object Type یکسان** مقایسه شوند.
7. `DisplayValue` اولیه بدون نرمال‌سازی یا بازنویسی خاموش باقی بماند. تغییر آیندهٔ Policy Version مستلزم بررسی Collision، سازگاری Historical References و تصمیم Owner است.

**تعریف Candidate:** `Duplicate ⇔ SameCompany ∧ SameBusinessObjectType ∧ Valid(A) ∧ Valid(B) ∧ Equal(MatchKey(A), MatchKey(B))`؛ Duplicate مستلزم رد Create جدید طبق قرارداد مالکیت شماره است.

این تعریف **فقط قرارداد پیشنهادی** است؛ تصویب نحوهٔ ذخیرهٔ کلید، Unique Enforcement و Transaction Protocol به تصمیم‌های `OD-BN-02…07` وابسته است.

## 3. مشخصات مجموعه کاراکترها و قاعدهٔ نیم‌فاصله

متن زیر از پیوست P0.1-R1 منتقل شده و تا تصویب نهایی همچنان Candidate است.

### B1. مجموعهٔ مجاز ورودی خام و خروجی NFC

| دسته | کاراکتر / Code Point | رفتار Candidate |
|---|---|---|
| حروف لاتین ASCII | `U+0041–U+005A`, `U+0061–U+007A` | مجاز؛ `A–Z` در Match Key به `a–z` تبدیل می‌شود |
| ارقام ASCII | `U+0030–U+0039` | مجاز؛ نمایندهٔ مشترک رقم در Match Key |
| ارقام Arabic-Indic | `U+0660–U+0669` (`٠١٢٣٤٥٦٧٨٩`) | مجاز؛ بر اساس ارزش رقم به `0–9` نگاشت می‌شود |
| ارقام فارسی | `U+06F0–U+06F9` (`۰۱۲۳۴۵۶۷۸۹`) | مجاز؛ بر اساس ارزش رقم به `0–9` نگاشت می‌شود |
| حروف عربی پایه | `U+0621–U+063A`, `U+0641–U+064A` | مجاز؛ فقط دو نگاشت خاص زیر اعمال می‌شود |
| حروف تکمیلی فارسی | `U+067E` پ، `U+0686` چ، `U+0698` ژ، `U+06A9` ک، `U+06AF` گ، `U+06CC` ی | مجاز |
| نگاشت محدود کاف | `U+0643` `ك` → `U+06A9` `ک` | فقط در Match Key؛ `ك` و `ک` معادل پیشنهادی‌اند |
| نگاشت محدود یاء | `U+064A` `ي` → `U+06CC` `ی` | فقط در Match Key؛ `ي` و `ی` معادل پیشنهادی‌اند |
| نیم‌فاصله | `U+200C` (ZWNJ) | فقط با **Context Rule بند B3**؛ در Match Key **حفظ** می‌شود |
| جداکننده‌ها | `U+002D` `-`، `U+005F` `_`، `U+002F` `/`، `U+002E` `.` | فقط داخلی؛ تعیین‌کنندهٔ قالب شماره‌گذاری نیستند |
| فاصله | `U+0020` | فقط یک Space داخلی؛ نه ابتدا/انتها و نه متوالی |
| نشانه‌های ترکیبی استثنایی | `U+0653`, `U+0654`, `U+0655` | فقط در ورودی خام و فقط اگر **پس از NFC کاملاً** در حرف مجاز ادغام شوند |

نگاشت‌های **تعریف‌نشده** باید تعریف‌نشده باقی بمانند؛ مثلاً `U+0649` (`ى`) با `ی` معادل *نیست*، `O` لاتین با صفر `0` معادل *نیست*، و سایر حروف شبیه یکدیگر بدون تصویب مستقل معادل نخواهند شد. `NFKC` یا Unicode-wide case-folding استفاده نمی‌شود.

### B2. قواعد ساختاری و رد صریح

1. ورودی نباید `null`، خالی یا فقط فاصله باشد. UTF-16 باید well-formed باشد؛ هر Surrogate جفت‌نشده رد شود.
2. اولین و آخرین **Code Point** پس از NFC باید حرف یا رقم مجاز باشند؛ `-`, `/`, `_`, `.`, Space یا ZWNJ در ابتدا/انتها مجاز نیستند.
3. Space فقط `U+0020`، تک و داخلی است؛ Leading/Trailing Space یا دو Space پی‌درپی صریحاً نامعتبرند. **Trim خودکار ممنوع است.**
4. `NUL`, `TAB`, `CR`, `LF`، سایر C0/C1 Controls، `U+007F`، `U+200B`، `U+200D`، `U+00A0`، `U+FEFF`، Bidi Formatting Controls از جمله `U+202E`، Tatweel `U+0640`، Arabic Presentation Forms، Emoji و همهٔ کاراکترهای خارج از Whitelist رد شوند.
5. سه Combining Mark استثنایی بند B1 فقط وقتی در ورودی خام پذیرفته می‌شوند که NFC آن‌ها را در یک حرف مجاز ادغام کند؛ هیچ Combining Mark باقی‌مانده‌ای مجاز نیست.
6. تکرار جداکننده‌های مجاز در این Candidate به‌طور کلی ممنوع نشده است؛ هر محدودیت قالبی دیگر به تصمیم جداگانه نیاز دارد.

### B3. قاعدهٔ موقعیت‌دارِ پیشنهادی برای `U+200C`

**تعریف عملیاتی قابل تستِ P0.2-RC2:** هر نیم‌فاصله فقط وقتی معتبر است که **بلافاصله در دو طرف آن، دو حرف از مجموعهٔ حروف عربی/فارسی مجاز در B1** قرار داشته باشند (پس از NFC و با نگاشت محدود کاف/یاء برای تشخیص دستهٔ حرف). شرایط زیر نیز برقرار باشند:

- نیم‌فاصله در ابتدا یا انتهای رشته نباشد.
- بلافاصله کنار Space، عدد، حرف لاتین، جداکننده، Combining Mark یا ZWNJ دیگر نباشد.
- دو نیم‌فاصلهٔ متوالی رد شوند.
- نیم‌فاصله هنگام ساخت Match Key **حذف، جابه‌جا یا به Space تبدیل نشود**.
- دو شماره که تنها در **وجود یا نبود** نیم‌فاصله تفاوت دارند، در این Candidate **متمایز** باقی بمانند؛ دربارهٔ این رفتار باید Owner به‌صورت صریح تصمیم بگیرد.

**مرز این قاعده:** قرارگرفتن بین دو حرف عربی/فارسی، صرفاً یک **شرط فنی حداقلی** است؛ لزوماً صحت زبانیِ نیم‌فاصله را در همهٔ واژه‌های فارسی ثابت نمی‌کند. اگر Owner «درستی زبان‌شناختی یا Joining-Type» بخواهد، جدول/الگوریتم موقعیت‌دار دقیق‌تر و Test Vectorهای مستقل لازم است. این بخش **فعلاً جهت‌گیری قابل بررسی** است و الزام نهایی محسوب نمی‌شود.

### B4. ترتیب دقیقِ پیشنهادی Validation و Match Key

1. **Input guard:** `null`/رشتهٔ خالی و UTF-16 نامعتبر (Surrogate جفت‌نشده) رد شود.
2. **Raw whitelist guard:** همهٔ کاراکترهای خام باید از مجموعهٔ B1 باشند؛ سه Combining Mark فقط به شرط ادغام کامل پس از NFC پذیرفته می‌شوند. این مرحله قبل از Normalization، مانع پذیرش ناخواستهٔ بعضی کاراکترها می‌شود که NFC ظاهری مجاز به آن‌ها می‌دهد (برای مثال Kelvin Sign `U+212A`).
3. **NFC:** مقدار فقط برای اعتبارسنجی و محاسبهٔ Match Key به NFC تبدیل شود. مقدار اصلی کاربر بدون تغییر خاموش محفوظ بماند.
4. **Post-NFC validation:** Whitelist، قیود ابتدا/انتها، Space، و موقعیت ZWNJ طبق B2/B3 روی نتیجهٔ NFC اعمال شود. هر Combining Mark باقی‌مانده رد شود.
5. **Limited canonical mappings، فقط روی کپی Match Key:**
   - `A–Z → a–z` فقط در ASCII.
   - `ك (U+0643) → ک (U+06A9)`.
   - `ي (U+064A) → ی (U+06CC)`.
   - هر رقم `U+0660–U+0669` و `U+06F0–U+06F9` به رقم هم‌ارزش ASCII `U+0030–U+0039`.
   - سایر Code Pointها، از جمله `U+200C`، **بدون تغییر**.
6. **Canonical key:** توالی حاصل با مقایسهٔ دقیق و غیر Culture-based تحت شناسهٔ Policy `P0.2-RC2` سنجیده شود. برای رشتهٔ معتبر، برابری ترتیب Code Pointها معادل برابری Ordinal توالی UTF-16 کلید است؛ **نوع ذخیره‌سازی و SQL Equality هنوز انتخاب نشده‌اند**.
7. **Scope:** دو شماره فقط در یک `Company + Business Object Type` واحد، و تحت یک سیاست تطبیق مشخص، ممکن است Duplicate محسوب شوند. اعمال سیاست جدید روی داده‌های با نسخهٔ قدیمی بدون تحلیل Collision و طرح سازگاری تاریخی مجاز نیست.
8. **Display Value:** شمارهٔ پذیرفته‌شدهٔ اولیه برای نمایش و Historical Reference حفظ شود. هیچ Trim، Unicode-normalization یا بازنویسی خاموشِ Display Value مجاز نیست. Lookup و Duplicate Check باید در طراحی نهایی از سیاست مشترک استفاده کنند.

**نتیجهٔ پیشنهادی:** `Valid(A) ∧ Valid(B) ∧ SameScope(A,B) ∧ CanonicalKey(A)==CanonicalKey(B) → EQUAL/DUPLICATE`. ورودی نامعتبر کلید معتبر ندارد و باید با خطای روشن رد شود. این نتیجه صرفاً Candidate است.

### B5. پیامدها و ریسک‌های باز

- نگاشت‌ها سبب می‌شوند شماره‌های ظاهراً متفاوت، مانند `ك-١٢` و `ک-۱۲`، یک Match Key بسازند؛ **Collision تاریخی** باید قبل از پیاده‌سازی بررسی شود.
- نگه‌داشتن ZWNJ در Match Key از حذف بی‌صدای تفاوت جلوگیری می‌کند، ولی دو شمارهٔ بسیار مشابه ممکن است معادل نباشند. نمایش قابل تشخیص/هشدار UI، Copy/Paste، Logging و جست‌وجو نیازمند طراحی جداگانه است.
- تغییر نسخهٔ Unicode، جدول نگاشت، Allowed Input یا Context Rule در آینده می‌تواند تعارض تاریخی ایجاد کند. نسخهٔ سیاست و برنامهٔ انتقال داده باید قبل از Production تصویب شود.
- وجود سقف فیزیکی SQL Server به معنی تصویب سقف طول کسب‌وکاری نیست. مقدار خارج از ظرفیت باید با Failure واضح رد شود؛ Truncation ممنوع است.
- Hash-only یا App Lock به‌تنهایی تضمین Unique بودن نیست؛ بحث طراحی فیزیکی در `OD-BN-03/04` و آزمایش SQL در `OD-BN-07` جداگانه Pending می‌ماند.

## C. Test Vectors — انتظارات پیشنهادی P0.2-RC2

**روش خواندن:** `VALID / EQUAL` و `VALID / DISTINCT` دربارهٔ دو ورودیِ معتبرند؛ `INVALID` دربارهٔ همان ورودی است؛ `DUPLICATE / REJECT CREATE` نیازمند وجود مالکیت قبلی معتبر است. نمایش `\uXXXX` در جدول برای **Code Point واقعی** است، نه رشتهٔ چاپیِ شامل بک‌اسلش. مگر خلاف آن مشخص باشد، Company=`C1` و ObjectType=`CustomerOrder` است. تمام Expected Resultها **Candidate** هستند و هنوز به تست مصوب تبدیل نشده‌اند.

| ID | ورودی A | ورودی B یا وضعیت | انتظار P0.2-RC2 | دلیل |
|---|---|---|---|---|
| TV-01 | `CO-Ab12` | `co-aB12` | VALID / EQUAL | ASCII case-fold |
| TV-02 | `CO-001` | `CO-002` | VALID / DISTINCT | رقم متفاوت |
| TV-03 | `CO/2026-001` | — | VALID | جداکنندهٔ داخلی |
| TV-04 | `آ` (`U+0622`) | `ا\u0653` | VALID / EQUAL | NFC و Maddah |
| TV-05 | `أ` (`U+0623`) | `ا\u0654` | VALID / EQUAL | NFC و Hamza |
| TV-06 | `ک-۱` | `ك-۱` | **VALID / EQUAL** | نگاشت `ك→ک` |
| TV-07 | `ی-۱` | `ي-۱` | **VALID / EQUAL** | نگاشت `ي→ی` |
| TV-08 | `CO-۱۲۳` | `CO-123` | **VALID / EQUAL** | نگاشت ارقام فارسی |
| TV-09 | `CO-١٢٣` | `CO-۱۲۳` | **VALID / EQUAL** | نگاشت ارقام Arabic-Indic |
| TV-10 | `CO-O1` | `CO-01` | VALID / DISTINCT | `O` حرف است، صفر رقم |
| TV-11 | `CO 12` | — | VALID | یک Space داخلی |
| TV-12 | ` CO-12` | — | INVALID | Space ابتدایی |
| TV-13 | `CO-12 ` | — | INVALID | Space انتهایی، بدون Trim |
| TV-14 | `CO  12` | — | INVALID | دو Space متوالی |
| TV-15 | `CO\u000012` | — | INVALID | NUL |
| TV-16 | `CO\u000912` | — | INVALID | TAB |
| TV-17 | `CO\u200B12` | — | INVALID | Zero-width Space |
| TV-18 | `CO\u00A012` | — | INVALID | NBSP |
| TV-19 | `CO\u200C12` | — | **INVALID** | نیم‌فاصله کنار لاتین/عدد است، Context Rule برقرار نیست |
| TV-20 | `CO\u200D12` | — | INVALID | ZWJ |
| TV-21 | `CO\u202E12` | — | INVALID | Bidi Override |
| TV-22 | `CO\uD80012` | — | INVALID | High Surrogate جفت‌نشده |
| TV-23 | `CO\uDC0012` | — | INVALID | Low Surrogate جفت‌نشده |
| TV-24 | `CO-é` | — | INVALID | Latin accented خارج از Whitelist |
| TV-25 | `CO-e\u0301` | — | INVALID | رد U+0301 در Whitelist ورودی خام پیش از NFC |
| TV-26 | `CO-K` (`U+212A`) | — | INVALID | Raw Guard قبل از NFC |
| TV-27 | `CO-Ａ` (`U+FF21`) | — | INVALID | U+FF21 در Whitelist ورودی خام رد می‌شود؛ NFKC اعمال نمی‌شود |
| TV-28 | `CO-ـ12` (`U+0640`) | — | INVALID | Tatweel |
| TV-29 | `CO-۱۲` در `C1` | `CO-١٢` در `C2` | دو VALID؛ Scope مستقل | Cross-company، با وجود Key یکسان |
| TV-30 | `CO-۱۲` در `CustomerOrder` | `CO-12` در `SalesOrder` | دو VALID؛ Scope مستقل | Cross-object-type |
| TV-31 | `CO-۱۲` (مالکیت تاریخی Closed) | `co-١٢` (Create جدید در همان Scope) | **DUPLICATE / REJECT CREATE** | عدم Reuse تحت Key جدید پیشنهادی |
| TV-32 | `CO-۱۲` (مالکیت تاریخی Cancelled) | `co-١٢` (Create جدید در همان Scope) | **DUPLICATE / REJECT CREATE** | عدم Reuse پس از Cancellation با Key هم‌ارز |
| TV-33 | `می\u200Cروم` | — | **VALID** | ZWNJ بین دو حرف فارسی/عربی |
| TV-34 | `مي\u200Cروم` | `می\u200Cروم` | **VALID / EQUAL** | نگاشت `ي→ی` و حفظ ZWNJ |
| TV-35 | `می\u200Cروم` | `میروم` | **VALID / DISTINCT** | حضور ZWNJ در Match Key معنادار می‌ماند |
| TV-36 | `\u200Cمیروم` | — | INVALID | ZWNJ ابتدایی |
| TV-37 | `میروم\u200C` | — | INVALID | ZWNJ انتهایی |
| TV-38 | `می\u200C\u200Cروم` | — | INVALID | نیم‌فاصلهٔ متوالی |
| TV-39 | `می\u200C-روم` | — | INVALID | ZWNJ کنار جداکننده |
| TV-40 | `می \u200Cروم` | — | INVALID | ZWNJ کنار Space |
| TV-41 | `می\u200C1` | — | INVALID | ZWNJ کنار رقم |
| TV-42 | `A\u200Cب` | — | INVALID | ZWNJ کنار لاتین |
| TV-43 | `ك-١٢٣` | `ک-۱۲۳` | **VALID / EQUAL** | نگاشت حرف و رقم توأمان |
| TV-44 | `CO-123` | `co-١٢٣` | **VALID / EQUAL** | ASCII case و نگاشت رقم |
| TV-45 | `ى-۱` (`U+0649`) | `ی-۱` | VALID / DISTINCT | `ى→ی` تصویب نشده |
| TV-46 | `ک-١٢` | `ك-۱۲` | VALID / EQUAL | چند نگاشت همزمان |
| TV-47 | `می\u200Cروم` در `C1` | `مي\u200Cروم` در `C2` | دو VALID؛ Scope مستقل | Cross-company حتی با Key معادل |
| TV-48 | `ک-۱۲` (مالکیت تاریخی Cancelled) | `ك-١٢` (Create جدید همان Scope) | **DUPLICATE / REJECT CREATE** | عدم Reuse تحت نگاشت‌های پیشنهادی |
| TV-49 | `ک-۱۲` در همان Scope | `ك-١٢` (Create هم‌زمان) | **AT MOST ONE OWNERSHIP COMMIT** | Result/Unknown Outcome و SQL Concurrency نیازمند آزمون مستقل؛ **نه Provider-free PASS** |
| TV-50 | `می\u200Cروم` | `مي‌روم` (ZWNJ واقعی) | VALID / EQUAL | نگاشت ي→ی و یکسان‌بودن U+200C واقعی پس از تفسیر Escape |

**نکته دربارهٔ TV-31/32/48:** در هر سه مورد، مالکیت تاریخی همان Match Key در همان Scope باقی می‌ماند؛ Closure یا Cancellation مجوز استفادهٔ مجدد از شمارهٔ هم‌ارز نیست. این انتظارات حاصل Baseline عدم استفادهٔ مجدد و **Candidate Equality** این نسخه‌اند، نه شواهد اجرای SQL.

**سناریوهای نیازمند آزمون جداگانه:** ورودی بسیار طولانی و Capacity Error بدون Truncation؛ Unicode/Normalization-Version Drift؛ Migration Collision در دادهٔ تاریخی؛ Isolation و Stale Read پس از Lock؛ Direct/Bypass Writer؛ Rollback و Crash/Unknown Commit؛ Hash Collision؛ Preservation of Ownership. **هیچ‌یک با این جدول به‌عنوان SQL PASS ثبت نمی‌شوند.**


## 4. مرز شواهد و Test Vectorها

- `TV-01…TV-50`، **نتیجهٔ مورد انتظارِ پیشنهادی** هستند و نیاز به تصویب Owner و سپس پیاده‌سازی/آزمون روی کد واقعی دارند.
- `TV-29/30/47` نیازمند اثبات Scope Isolation در Persistence هستند؛ صرفاً از مدل رشته نمی‌توان آن را نتیجه گرفت.
- `TV-31/32/48` ترکیب الزام مصوب Historical Non-Reuse با Equality پیشنهادی است؛ تا تحقق Durable Ownership در پایگاه داده اثبات نشده است.
- `TV-49` فقط یک **شرط لازمِ Concurrency** را توصیف می‌کند؛ Provider-free PASS یا SQL PASS محسوب نمی‌شود.
- باید موارد Migration Collision، Version Drift، Capacity، stale read، write bypass، rollback و unknown commit جداگانه آزموده شوند.

## 5. مواردی که برای تصمیم Binding باید تکمیل شوند

1. **P-08 — Runtime/Unicode version pin:** نسخهٔ دادهٔ Unicode، فایل‌های جدول نگاشت، شناسهٔ immutable سیاست نهایی و Test Vectorهای دقیق پس از اجرای همین نسخه باید تثبیت شوند. نام `P0.2-RC2` فقط شناسهٔ پیش‌نویس است.
2. **Historical compatibility:** داده‌های موجود، واردشده یا شماره‌های سیاست‌های قبلی باید از نظر هم‌ارزی‌های جدید و Collision بررسی شوند؛ حل تعارض تاریخی نباید خودکار باشد.
3. **Scope of approval:** مسئول تصمیم باید ثبت کند که این سیاست فقط Business Number است، نه Reference/Identifier فنی، شماره‌های سایر سامانه‌ها یا قالب/Issuer.
4. **Binding acceptance:** متن و Test Vectorهای نهایی باید توسط Owner با نسخهٔ قطعی، تاریخ، شناسهٔ تصمیم و شروط تأیید شوند؛ قبل از این مرحله کد و Schema تغییر نکند.
5. **OD-BN-02…07:** طول و ظرفیت، Physical Uniqueness، all-writer controls، حفظ تاریخچه، صدور و recovery، و مجوز SQL همچنان مستقل و Pending هستند.

## 6. فرم امضای تصمیم هنجاری

| فیلد | ثبت نهایی |
|---|---|
| Decision ID | `OD-BN-01` |
| Selected policy | `P0.2-RC2` به‌عنوان مبنای بررسی؛ نسخهٔ هنجاری نهایی: __________ |
| Unicode data version / implementation binding | __________ |
| Test Vector set version/hash | __________ |
| Historical collision assessment / migration reference | __________ |
| Equality & Allowed Input status | `BINDING APPROVAL PENDING` |
| Owner decision (Approve / Change / Defer / Reject) | __________ |
| Rationale and conditions | __________ |
| Approved scope | __________ |
| Owner / Approver | __________ |
| Decision date | __________ |
| Formal governance registration | __________ |

**فعلاً صریحاً غیرمجاز:** تغییر Production Domain Validation، فعال‌سازی EF Create/Number Lookup، تصویب گزینهٔ B برای Production، اجرای Migration، اتصال به SQL Server، و ادعای Formal G07 Acceptance.

## 7. مرحلهٔ اجرایی مجاز بعدی

مجاز است **صرفاً اسناد پیش‌نویس** در مسیر `specs/work-items/G07-OD-BN-01/` ثبت شوند و با Decision Request موجود لینک داده شوند؛ بدون تبدیل Status به Approved، بدون تغییر Baseline و بدون Commit خودکار. پس از تأیید هنجاری، یک Batch مستقل برای Traceability و Test Vectorهای اجرایی صادر شود. مجوز SQL نیز تصمیم جداگانهٔ `OD-BN-07` است.
