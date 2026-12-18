# UI-018 — Order Journey user guide

Date: 2026-12-18. Authority: explicit Product Owner task; routine presentation/content update under GOV-002. Status: accepted by the Product Owner on 2026-12-18. No other pending acceptance is completed by this change.

The in-app #help route reads docs/user-guide/راهنمای-کاربری-همگام.md as its single content source. Markdown level two headings define chapters 1, 2 and 10; level three headings define the nine independently selectable Journey subsections. Preserve glossary number 10. Chapter 2 has a separate overview and collapse control. Sequential navigation visits overview, all subsections, then glossary. Search indexes each page's title and body, including glossary, and retains Persian/Arabic yeh and kaf normalization. Results identify the parent Journey chapter and open the matching subsection. Contextual help links use the revised sequence. Shell, permissions, picker, contracts and business behavior are unchanged.

Operational corrections to the proposed text: creation currently takes one item; pricing is saved per row with unit price and transaction currency, and supports clearing an existing price; acceptance and commitment include current approval prerequisites; planning confirmation uses «تأیید و ایجاد برنامه اجرا»; destination uses «زمینهٔ مقصد» and all three address fields. Departure may require reservation consumption review. No independent Delivery Document instructions are published pending its manual acceptance. The old first-order walkthrough now links to the shared guide rather than duplicating obsolete technical forms.

Sources reviewed: GOV-001/002, Domain Glossary, Business Rules allocation/stock/departure invariants, functional/UI specifications, FUL-06, INV-04, FUL-10, UI-017 and the corresponding implemented React workspaces. Candidate decision publication statuses and existing acceptance records remain unchanged.

Verification: tests/help.test.mjs covers hierarchy and selector parity, collapse/expand, each subsection, selection highlight, sequential traversal, overview/glossary, normalized search and result navigation, obsolete content exclusion, RTL and existing shell navigation. npm test, npm run build and git diff --check are the release checks. No database or business commands are needed. The existing static server reads dist on every request; a frontend build makes this change available without restarting the Host, changing identity or applying migrations.

Manual acceptance at http://127.0.0.1:4173/app#help:

- Verify only ۱، ۲، ۱۰ at top level; expand/collapse ۲ and compare nine titles with the action selector.
- Read overview and each subsection; review Persian wording, validation guidance and distinction between review and registration.
- Navigate previous/next through introduction, overview, nine actions and glossary.
- Search for «قیمت»، «قيمت»، «دریافت‌کننده» and glossary terms; open results and check the matching content. Search for obsolete «گذرواژه» should have no result.
- Check RTL, current selection, keyboard use and narrow-screen layout; leave Help and return using the existing menu.
- Do not register any business operation as part of guide acceptance. Delivery Document and other pending acceptance remain separate.

Executed verification: frontend npm test passed 106/106 with zero failures; the two focused Help tests also passed after adding explicit glossary search coverage. npm run build passed (TypeScript and esbuild). git diff --check passed. Existing http://127.0.0.1:4173/app and /app.js returned HTTP 200; the served JavaScript contains the new nested Help navigation. No restart was needed. At verification time, browser visual acceptance remained pending; see the subsequent acceptance below. The initial working tree was clean. No staging, commit, push, database access or business commands were performed.

## Product Owner acceptance

On 2026-12-18, following the implementation report and manual acceptance handoff, the Product Owner explicitly stated: "I accept". This records acceptance of the UI-018 in-app user-guide restructuring and content update. It does not assert separately observed execution of every checklist item, approve Delivery Document or other pending acceptance, or authorize a subsequent development task. No commit or push was requested.
