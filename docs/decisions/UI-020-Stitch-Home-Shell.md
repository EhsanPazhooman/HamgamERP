# UI-020 — Approved Stitch Home and Application Shell

Date: 2026-12-24. Authority: Product Owner explicitly requested implementation in this session under GOV-002.

The repository references are in `docs/design/stich/` (HTML and JPG, despite the requested stitch/WebP paths). Reproduce the teal RTL shell, welcome panel, eight capability-filtered workspace cards and four-stage explanatory journey. Reuse the logo SVG present in the approved repository HTML. Bundle Vazirmatn with its OFL license and inline SVG icons; use plain CSS tokens without CDN dependencies or a new framework.

Preserve existing navigation state, capability checks, authenticated company/actor identity, logout, contextual help, typed lookup and workflow recovery. Cards describe existing destinations and remain filtered by existing grants. The journey is explanatory and creates no lifecycle or command. No internal workspace redesign, backend or database changes.

Validation: frontend TypeScript/build; isolated authenticated browser navigation through eight cards, desktop collapse, mobile menu and overflow checks at 1440, 1024, 768 and 390 pixels. Browser checks block business writes. Deployment uses the existing gateway's compiled frontend directory; served bundle hashes are compared against build output. Evidence and screenshots are retained under ignored `deploy/demo/.runtime/stitch-home-*`.
