# BUG-003 — Authoritative acceptance recovery and scoped blocking

Status: Deployed, accepted by the Product Owner, and final post-acceptance verification completed on 2026-12-21. The original CO-000004 acceptance request was closed without recording acceptance. See [decision](../../../docs/decisions/BUG-003-Command-Recovery-and-Scoped-Blocking.md) and [verification](verification.md).

- R1. SAL-04 exact retry retains original target, version and key. Original result lookup never executes acceptance.
- R2. Explicit unused-key closure is fenced against concurrent or delayed acceptance. A committed result takes precedence. Receipt absence is non-terminal. Actor and Company are trusted and permissions preserved.
- R3. Pending records survive navigation, reload, sign-in, technical failure and multiple independent operations. Only authoritative terminal outcomes release the relevant restrictions.
- R4. Dependency classification uses typed owner reads and conservative unknown/shared-resource rules. Independent Customer Order creation and authorized read-only navigation remain possible.
- R5. Persian recovery UX presents business reference, original timestamp, state and explicit recovery options. Existing historical data, Help Center and UI-019 are preserved.
- R6. Isolated SQL tests cover migration compatibility and both fencing races. Frontend and backend regression results are recorded; deployment and incident recovery are separately authorized actions.
