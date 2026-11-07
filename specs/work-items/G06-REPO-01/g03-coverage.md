# G03 controlled fixture coverage — G06-REPO-03

The table distinguishes isolated test-assembly evidence from the approved future disposable SQL approach. No production bootstrap is provided.

| G03 item | Status | Evidence and remaining scope |
|---|---|---|
| Company context | Implemented, tested | ControlledFixtureRun holds one Company; foreign references rejected; trusted runtime context remains externally deferred. |
| Existing Party reference | Existing G05 capability, tested separately | ConvergenceTests constructs a typed Party reference in memory; no fixture orchestrator provisioner or production Party onboarding. |
| Active Customer Relationship | Existing G05 capability, tested separately | ConvergenceTests validates active eligibility; not integrated into the G06 fixture setup. |
| Inactive Customer Relationship | Existing G05 capability, tested separately | ConvergenceTests uses the actual Party Inactivate transition with a real in-memory history fact; no synthetic history or integrated setup. |
| Good Product | Implemented, tested | Read-only test Product adapter validates Good and Company; persisted reference verification deferred. |
| Valid UoM | Implemented, tested, decision blocked | Explicit test catalog and scenario compatibility only; authoritative Product/UoM association and reference validity remain undecided. |
| Same-Company Warehouse | Implemented, tested | Inventory-owned reference adapter; G03 wording remains unresolved. |
| Sufficient / insufficient on-hand | Implemented, tested | Numeric starting conditions only in isolated memory, not relational stock or an operational decision. |
| CP-01 Optional | Metadata only | Fixture records a declaration; policy configuration/evaluation not implemented or tested. |
| CP-02 default | Metadata only | Fixture records a declaration; policy configuration/evaluation not implemented or tested. |
| Optional Destination | Later-gate dependent | No destination fixture or Fulfillment behavior in this slice. |
| Provenance | Implemented, tested | In-memory scenario/run metadata and reset times, not business history; failure attempts are not logged as provenance entries. |
| Isolation / cleanup | Implemented, tested, externally deferred | Per-instance in-memory isolation and handle-bound reset; concurrent identical setups and resets tested; physical SQL teardown remains undecided and untested. |
| Production exclusion | Implemented, tested | Source/project checks and test-only assembly; full deployment artifact and runtime security review deferred. |

Product/Warehouse persistence remains a non-production candidate. These rows do not imply G03 fixture acceptance or verify G04/G05/G06 gates.

G06-DEC-01 clarification: “Warehouse wording remains unresolved” refers to a proposed correction to the lower-authority G03 table, not uncertainty authorizing a transfer of Warehouse master ownership. The Inventory boundary in this batch is explicitly authorized; see owner-decision-brief.md for source precedence and proposed wording.
