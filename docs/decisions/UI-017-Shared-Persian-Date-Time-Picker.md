# UI-017 — Shared Persian date and time selection

- Decision date: 2026-12-18
- Authority: Product Owner authorization during paused FUL-10 manual acceptance, under GOV-002
- Status: implemented for verification; Product Owner manual acceptance remains pending

## Context and scope

FUL-10 acceptance exposed the Gregorian native `datetime-local` calendar, English labels and AM/PM clock. INV-04 used the same control. Shipment, reservation and reservation policy had editable ISO fields. Existing history generally used `BusinessTime`, with workspace-specific formatting and raw timestamp labels in some views. The React/TypeScript frontend uses npm and esbuild-wasm (ADR-007/008). No date-only or time-only inputs or date-range filters were identified in current business workspaces. The remaining `CheckpointHttpCommands` ISO field label is internal transport metadata without a corresponding business input.

## Decision and calendar engine

Use the browser-maintained ECMA-402 `Intl.DateTimeFormat` Persian calendar implementation. `persian-date-time.ts` inverts its conversion by searching Gregorian civil days and requiring an exact Persian year/month/day match. Both directions use the same calendar engine for month lengths and leap years. `PersianDateTimePicker` is a controlled React component with date, time and datetime modes, required/optional, disabled/read-only, externally supplied defaults, min/max and no-future constraints. It retains invalid drafts for validation. `BusinessTime` uses the same formatting and exposes the original timestamp on demand.

| Candidate | Evaluation |
|---|---|
| ECMA-402 Persian calendar (selected) | Browser-maintained locale/calendar data and time-zone handling, no npm dependency or license addition. Consistent leap dates with existing Intl formatting. Locally owned keyboard, RTL, focus and validation behavior. Browser support and calendar data are runtime dependencies. |
| jalaali-js | Small MIT conversion-only library with maintained TypeScript source and explicit leap-year coverage. Its Borkowski conversion agrees with Intl for 1800–2256 and diverges after that. Adds a second calendar engine and still requires an accessible RTL UI. |
| react-multi-date-picker | MIT React component with Persian localization, calendar support and time plugins. The inspected 4.5.2 manifest uses React 18 in development and a broad React peer range. Adds date-object and positioning dependencies and another calendar implementation. React 19 compatibility, keyboard accessibility, ongoing maintenance and draft validation integration would require additional verification. |

Sources: [ECMA-402](https://tc39.es/ecma402/), [jalaali-js implementation and documented comparison](https://github.com/jalaali/jalaali-js/blob/master/src/index.ts), [react-multi-date-picker](https://github.com/shahabyazdi/react-multi-date-picker), [package manifest](https://github.com/shahabyazdi/react-multi-date-picker/blob/master/package.json).

## Presentation and interaction

Use `۱۴۰۵/۰۹/۲۶ — ۲۰:۵۱`, with seconds and milliseconds when present in historical timestamps. Use Persian digits, Jalali month and weekday names, Saturday-first calendar, device-local time and 24-hour hour/minute lists. Manual entry accepts Persian, Arabic and Latin digits, optionally seconds and up to three fractional digits. Show inline Persian validation text. Month and year controls, today, now and optional clearing are available. Native buttons and selects allow Tab, Enter and Space; calendar days support directional keys in RTL and Escape returns focus to the trigger. Selected and current dates have separate visual and accessible states. Verify responsive layout and keyboard use during manual acceptance. Full screen-reader and supported-browser conformance remain to be verified.

## Time semantics and validation

Retain the device-local timezone presentation policy. Gregorian civil day conversion uses UTC for date-only values. For datetime entry, construct the local Gregorian wall time from date/time components, reject nonexistent local times, then serialize via `toISOString()` for the existing API. JavaScript selects the earlier instant for new selections in repeated wall times during a daylight-saving overlap, consistent with the earlier native-input behavior. For future forms editing an existing timestamp, supply `originalInstant` to validation so an identical displayed wall time retains the original offset, sub-millisecond precision and instant in a repeated hour. Existing read-only timestamp values retain their original string, offset and precision for inspection. Date-only canonical values are Gregorian `YYYY-MM-DD`; time-only values have no date or offset. New input supports millisecond precision, matching the existing client recovery contracts. Backend `DateTimeOffset` persistence and explicit ISO offsets remain authoritative.

INV-04 and FUL-10 require a value and prohibit future occurrence times. They check the live clock, disable later calendar days, reject invalid drafts and same-day future times, recheck at review and confirmation, and retain server-side validation. The picker permits future times when its consumer permits them. Shipment and reservation actions retain their prior timestamp admissibility rules; handlers convert the draft before building the existing command and recovery evidence. Future workspaces must pass their own chronological bounds and validation rules. Frozen review and pending request evidence retains its canonical UTC instant. A refresh to the same selection preserves drafts under the existing workspace logic; selecting a new target uses the existing reset policy.

## Verification and migration guidance

Use `validatePickerDraft` when constructing the request and when enabling review. Keep raw drafts in form state and canonical API values in review and pending evidence. Use `BusinessTime` for read-only occurrences, recording times and business tables. Technical wire data retains its original representation. No database or API schema change is required.

Automated acceptance covers known conversion (2026-12-17), Nowruz, leap days, invalid dates, digit normalization, UTC/local boundaries, DST gap, mode-specific bounds, required input, future allowance, RTL calendar, keyboard selection, disabled/read-only and INV-04/FUL-10 review preservation and request conversion. Run `npm run build`, `npm test` and the isolated read HTTP/JWT and operational regressions. Use no business commands against the preserved demo.

Product Owner manual acceptance: verify current Jalali month and Saturday-first week; navigate years and months, enter each digit set, select midnight and evening times, verify invalid and future times prevent review, select an allowed past time, review and return to edit, update the time and review again. Use isolated records for write acceptance. On the preserved demo, inspect past departure and delivery facts, display their original timestamps, and confirm the protected destination and existing delivery result. Leave Delivery Document acceptance and FUL-10 acceptance open until the Product Owner approves them.

## Verification evidence (2026-12-18)

- Frontend build and TypeScript check passed. The project has no standalone lint command. The full frontend regression passed 105 tests, including nine picker tests and updated mocked INV-04/FUL-10 review assertions. The two updated review tests were also exercised explicitly.
- Isolated HTTP, authenticated read and JWT regressions passed 87 tests. G09 foundation passed 98 cases with two SQL-only cases skipped in the default run. A separate run of the SQL fixture classes passed all three of its cases (including those two skipped cases) in uniquely named isolated databases. No business commands were sent to the preserved demo.
- Both real-browser fixture regressions passed after restoring the test-only read fixture banner and navigating to the current read workspace. Chrome used newly created isolated profiles. Separate picker layout checks passed at 960px and 360px, including RTL, contained calendar buttons, selected/today styles and disabled future days. Screenshots verified full weekday labels on desktop and compact labels with accessible full names on mobile.
- Restarted using `Stop-Demo.ps1` and `Start-Demo.ps1 -LocalDemo` without initialization or migrations. API and proxy liveness/readiness and `/app` returned HTTP 200. Authenticated read-only queries confirmed CO-000001 Accepted, SO-000001 Committed, FUL-000001 Completed, protected recorded destination, departure 50 EA (2026-12-17T11:25:00+00:00), delivery to محمد احمدی (2026-12-17T17:21:00+00:00), customer شرکت فناوری آریا, and DOC-000001 with 50 EA. The demo gateway was offline before restart, so an API before/after comparison was unavailable. Existing records were queried after restart and no stored timestamps were rewritten.
