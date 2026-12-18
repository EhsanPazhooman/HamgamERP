# Hamgam ERP — Development Execution Roadmap v0.2

| مشخصه | مقدار |
|---|---|
| Date | 2026-10-18 |
| Status | **Execution proposal / guided rollout**؛ هر Gate تنها پس از شواهد اجرا و تأیید کاربر بسته می‌شود |
| Goal | **MVP v0.1: Customer Order → Successful Delivery → linked Delivery Document** |
| Parent | `docs/planning/Implementation_Plan_v0.1.md`؛ تکمیل اجرایی، نه جایگزین تصمیم‌های کسب‌وکار |
| Sources | ۹ سند داخل `docs/baseline/`؛ با سلسله‌مراتب مرجع همان اسناد |
| Process | Codex Agent + GitHub Spec Kit + Specification → Plan → Tasks → Implementation → Verification |
| Target stack | ASP.NET Core/C# و SQL Server بر اساس ترجیح اعلام‌شده؛ نسخه دقیق .NET، EF Core، Frontend، API transport و ابزار تست هنوز نیازمند ADR هستند |
| Authoritative architecture | Domain-aligned Modular Monolith؛ Party, Product, Sales, Fulfillment, Inventory؛ foundationهای مشترک مصوب |

## A. قواعد اجرای این نقشه

اصلاحات فنی معمول و همگام‌سازی اسناد مرتبط طبق [GOV-002](../decisions/GOV-002-Evolutionary-Development.md) نیازمند مجوز جداگانه نیست. الزامات شواهد اجرا، پذیرش و حفظ معنای کسب‌وکار برقرارند. پیگیری UX-007 در [BUG-002-B](../decisions/BUG-002-B-Fulfillment-Command-Recovery.md) ثبت شده است.

1. **یک گام در هر نوبت:** راهبر فقط یک کار اجرایی جاری را با دستور، خروجی و Gate ارائه می‌دهد؛ کاربر نتیجه را گزارش می‌دهد؛ گام بعد صرفاً پس از بررسی شروع می‌شود. در صورت خطا مسیر اصلاحی همان گام ارائه می‌شود.
2. **Baseline دست‌نخورده:** هیچ تغییر بی‌اجازه به ۹ سند مرجع، Domain semantics، Lifecycle، BR یا Scope مجاز نیست. `AGENTS.md` و Constitution نمی‌توانند آن اسناد را Override کنند.
3. **Three-state tracking:** `Planned`، `In Progress`، `Verified`؛ گزارش/ادعای Agent به‌تنهایی `Verified` نیست. شواهد شامل artifact، اجرای command، test و review است.
4. **هر Slice با Traceability:** Source IDs از BREQ/BR/FSPEC/TAD/API/UI → feature spec → design/ADR → tasks → tests → implementation/commit. `Mapped`, `Implemented`, `Verified` جدا هستند.
5. **No speculative features:** نبودن Bootstrapping عملیاتی Party و On-hand، Service Fulfillment و Mixed Good/Service Closure با ساخت endpointهای ابداعی حل نمی‌شود. Test fixture فقط در محیط تست/دمو و با provenance کنترل‌شده مجاز است تا تصمیم رسمی گرفته شود.
6. **Security/Consistency/History from day one:** Company-scoped access، Material Command with authoritative action-time validation، expected version/idempotency، immutable historical facts/snapshots، no direct cross-module data writes؛ این‌ها کارهای «آخر پروژه» نیستند.
7. **No code without Ready Gate:** جزئیات لازم هر Slice درباره persistence، API binding، permissions و test باید قبل از همان implementation تأیید شوند؛ لازم نیست همه جزئیات ERP یک‌جا بسته شود.
8. **No timed promises:** پیشرفت Gate-based است، نه تقویم یا برآورد بدون اندازه‌گیری. پایان MVP زمانی است که Checkpoint B شواهد تست و پذیرش داشته باشد.

## B. وضعیت اولیه بر اساس گزارش Windows کاربر

- `specify version`: **1.0.10**؛ `specify check`: Codex CLI available.
- `specify integration status`: **OK**، integration = `codex`، zero modified/missing managed files در Manifest-check.
- `.agents/skills/` شامل `speckit-specify`, `speckit-plan`, `speckit-tasks`, `speckit-implement`, `speckit-converge`, `speckit-analyze`, `speckit-constitution` و سایر Skillها.
- در خروجی `git status` دو تغییر ثبت‌نشده دیده شده: `.specify/.gitignore` و `.specify/integrations/codex.manifest.json`؛ این مورد **با خطای integration متفاوت است** و باید diff در Git بررسی شود.
- محتوای نهایی `AGENTS.md`، `.specify/memory/constitution.md`، آخرین commit و وجود test/build هنوز با evidence مشاهده نشده است.

## C. نقشه اجرایی Gateها

| Gate | WP | کارِ قابل تحویل | شرط عبور |
|---|---|---|---|
| **G00 — اکنون** | WP-00 | SDD Foundation Audit: اعتبارسنجی `AGENTS.md`, Constitution، ۹ منبع و وضعیت Git؛ ثبت تناقض‌ها | گزارش مستند Pass/Gap؛ بدون تغییر ناخواسته Baseline؛ diffهای Git بررسی شده |
| G01 | WP-00 | Spec Index + traceability & issue/decision register؛ ثبت تفاوت Header status با Approved decision baseline | شناسه‌ها و قواعد تقدم معلوم؛ هیچ blocker پنهان نمانده |
| G02 | WP-00/01 | ADRهای فناوری: ASP.NET Core/C#, SQL Server, .NET/EF Core versions, Frontend candidate, test/CI tools, HTTP/API, migrations | انتخاب‌ها با معماری Approved تطبیق داده و جداگانه تأیید شده‌اند |
| G03 | WP-00/01 | Slice charter، تصمیم Controlled Fixture برای Party/Stock، Company/Auth حداقلی و physical contract plan | First-slice DoR قابل بررسی؛ Deferredها بی‌اجازه تغییر نکرده‌اند |
| G04 | WP-01 | Solution skeleton، module boundaries، build، SQL Server dev env، migrations اولیه، CI، test harness | `dotnet build`, `dotnet test` و boundary smoke-check سبز؛ code review |
| G05 | WP-01/02 | Identity/Company scope، typed IDs، Value Objects و reference data، Party/Customer Relationship | scope enforcement و business eligibility tests پاس |
| G06 | WP-02 | Product/Warehouse minimum + controlled fixture setup برای Good/On-hand | داده مرجع معتبر + Stock provenance تست‌پذیر |
| G07 | WP-03 | Customer Order Open / lines / edit / Accept / Reject و Decision Fact | `FSPEC-SALES-001..004`، `SAL-01..05`، tests روی inactive/empty/non-open |
| G08 | WP-04 | Derived Sales Order Draft، pricing & snapshots، explicit Commit، provenance؛ direct path مطابق Slice plan بعدی | no auto-commit/no duplicate-derive؛ commit snapshot invariant tests |
| G09 | WP-05 | Fulfillment planning/allocation + destination snapshot؛ no false stock prerequisite | Fulfillment فقط از Committed SO؛ plan با stock ناکافی مجاز |
| G10 | WP-06 | Physical Stock Departure واقعی، on-hand nonnegative و partial progress | stock atomicity، cap، destination، version/idempotency tests |
| G11 | WP-07 | Successful Delivery + exactly-one Delivery Document + history/trace | completed only after delivery، optional shipment غایب، idempotency و transaction tests |
| **G12 — Checkpoint A** | WP-07 | minimal Persian/RTL UI و E2E واقعی Good-only مسیر Customer Order→Document | پایگاه داده واقعی، REST/UI contract، positive + critical negative tests و trace pass؛ **not MVP complete** |
| G13 | WP-08/09 | Reservation و CP-01 Required/Optional + history/release/consumption | reserve≠depart؛ immutable fact/history; concurrent stock controls |
| G14 | WP-05/08 | Multi-Fulfillment و partial execution/remaining quantity | aggregate fulfilled derived only from Delivery؛ cap tests |
| G15 | WP-08 | Optional Shipment و Direct Sales Order secondary path | never require fabricated shipment/source CO؛ lifecycle tests |
| G16 | WP-08 | Cancel/Terminate/Close و Customer Relationship lifecycle | final-state matrix + never overwrite past material facts |
| G17 | WP-09 | CP-02 workflow/approval prerequisites و applicability/history | approval≠action؛ no generic workflow designer |
| G18 | WP-09 | Actor workspaces, blockers, operational visibility, management drill-through, historical reads | reporting≠command authority؛ UI-SCR/UI-AC mapped |
| G19 | WP-09/10 | Full UI quality: RTL, Jalali display/localization, a11y, error/stale/unknown-outcome recovery | API/UI contracts and G-01..G-08 closure evidence |
| **G20 — Checkpoint B** | WP-10 | End-to-end regression، 58/58 FSPEC closure، 98 BREQ trace، security/NFR, deployment, backup/restore, CI release | all Must in approved scope implemented or accepted non-exposure; verified evidence؛ Product acceptance |

**Cross-cutting note:** Shared invariants, Company/authorization, version/idempotency, history, concurrency و auditability با اولین Feature مربوط پیاده می‌شوند؛ G19/G20 برای پوشش جامع‌اند، نه اولین زمان اجرای آنها.

## D. روند استاندارد Spec Kit برای هر Feature/Work Item

`Source extraction + ID mapping → $speckit-specify → (if ambiguity) $speckit-clarify → $speckit-plan → $speckit-checklist → $speckit-tasks → $speckit-analyze → (human review) → $speckit-implement → tests/review → $speckit-converge → fix loop → commit/evidence`

- هر دستور `speckit-*` **درون Codex** اجرا می‌شود، نه در Windows CMD؛ دستورهای `git`, `dotnet`, `specify ...` در Terminal/Command Prompt هستند.
- `spec.md` درباره **what/why** است؛ ADR و `plan.md` درباره **how**. خود Spec Kit مجاز نیست بر اساس متن طبیعی Source ID جعلی یا Business Rule جدید بسازد.
- `converge` پس از یک دور `implement` روی همان `tasks.md` اجرا می‌شود؛ در صورت اضافه‌شدن Tasks، `implement` دوباره اجرا شده و سپس verification تکرار می‌شود.
- Feature directory از طریق workflowِ Spec Kit و روی وضعیت Git کنترل‌شده ساخته می‌شود؛ پوشه خالی `specs/001-customer-order-acceptance` را به‌صورت دستی به عنوان feature آماده تلقی نکنید. جلوگیری از collision/branch naming در Gate مربوط بررسی می‌شود.
- هر Feature دارای evidence مشخص: `FSPEC/API refs; spec plan tasks; tests command + result; diff; known gaps; commit/PR` است.

## E. چهار تصمیم/ریسک اصلی که نباید پنهان شوند

1. **Governance headers:** برخی Sourceها `Proposed for Approval` یا `Draft for Review` دارند، با این حال decision baseline تأیید شده است؛ بدون تغییر متن source، در G01 وضعیت authority ثبت گردد.
2. **Semantic vs Physical API:** API v0.1 یک قرارداد معنایی Approved است، نه OpenAPI/HTTP schema؛ نسخه فیزیکی باید per-Slice طراحی و با idempotency/error/version/auth مشخص شود.
3. **Production Party & Stock Bootstrap:** پوشش API/Business فعلی مسیر onboarding Party و موجودی اولیه را به طور کامل مشخص نکرده؛ صرف test seeding نمی‌تواند production capability قلمداد شود.
4. **Good vs Service:** اولین E2E فقط Good است. Mixed Good/Service finalization و Service Fulfillment به صورت Approved baseline کامل نشده‌اند؛ کد/UX نباید آن‌ها را حدس بزند.

## F. دستور اجرایی Gate G00 — فقط این Gate در نوبت جاری

**Target artifact:** `docs/planning/SDD_Foundation_Audit.md` (توسط Codex ساخته شود).

**Command Prompt (ریشه Repository):**

```bat
cd /d "D:\Programming_Lab\Hamgam ERP"
git status --short
git diff -- .specify/.gitignore .specify/integrations/codex.manifest.json
codex
```

**Codex prompt (متن داخل جلسه؛ نه دستور CMD):**

```text
Perform a READ-ONLY audit of the Hamgam ERP SDD foundation, except that you may create exactly one report file: docs/planning/SDD_Foundation_Audit.md.

Read AGENTS.md and .specify/memory/constitution.md completely. Inspect the nine exact Markdown files in docs/baseline/ and docs/planning/Implementation_Plan_v0.1.md as governing context, using targeted section/ID lookups where appropriate.

Verify that AGENTS.md and the constitution: (1) respect baseline source precedence, (2) preserve the approved modular monolith boundaries and one-Company instance, (3) separate Customer Request, Acceptance, Commitment, Fulfillment, Stock Departure, Shipment, Successful Delivery and Delivery Document, (4) require strong consistency, authoritative action-time validation, historical immutable facts/snapshots and module ownership, (5) prohibit invented deferred scope, (6) require traceability, version/idempotency, authorization and automated tests, and (7) distinguish open technical preferences from approved decisions.

Check the repository state. Examine and summarize any uncommitted changes, especially .specify/.gitignore and .specify/integrations/codex.manifest.json, and flag unexpected baseline document changes. Never auto-stage, commit, revert or overwrite any file. Never modify docs/baseline/, AGENTS.md, constitution.md, application source or Spec Kit managed files.

In the report, use a table with Check, PASS/PARTIAL/FAIL/OPEN, Evidence (file paths and precise headings/line references), Severity, and Proposed remedy. Include a separate section for conflicts, unresolved questions and Git diff summary. If an assertion cannot be verified, mark it OPEN rather than claim success. Do not create implementation code, ADRs, specs, plans or tasks now.

End with an explicit gate recommendation: READY TO REVIEW or BLOCKED, and print the path of the report.
```

**User handoff required:**

- متن یا فایل `docs/planning/SDD_Foundation_Audit.md`.
- خروجی `git status --short` و خلاصه diff دو فایل (اگر باقی مانده‌اند).
- اگر report به `AGENTS.md` یا Constitution ابهام مهمی نسبت دهد، متن آن بخش مرتبط نیز ارسال شود.

**Gate rule:** G00 تنها پس از بررسی گزارش و رفع خطاهای blocker به `Verified` می‌رود؛ سپس G01 مشخص می‌شود. وجود `specify integration status = OK` به تنهایی Gate را نمی‌بندد.

## G. دفتر کنترل

| Gate | Initial state | Evidence / next action |
|---|---|---|
| G00 | **In Progress — awaiting user audit report** | Codex foundation report + Git status/diff |
| G01..G20 | Planned | در زمان ورود به Gate، وظایف و acceptance دقیق از اسناد منبع استخراج و ارائه خواهد شد |

**Definition of MVP Complete:** تنها پس از Checkpoint B با تست‌های واقعی و ثبت وضعیت coverage؛ خروجی Agent، ساخت پوشه و یا عبور از single happy-path به‌تنهایی نشان‌دهنده پایان فاز توسعه نیست.
