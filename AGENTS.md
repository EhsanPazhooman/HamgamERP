# Hamgam ERP — Agent Instructions

## Authoritative Sources
- `docs/baseline/` contains the nine product,
  business, functional, architecture, API and UI
  specification documents.
- `docs/planning/Implementation_Plan_v0.1.md`
  is a proposed implementation roadmap,
  not an approved source of new business rules.

## Working Rules
1. Read the relevant source specifications before
   designing or implementing a feature.
2. Preserve approved domain semantics and business rules.
3. Do not silently modify documents in `docs/baseline/`.
4. If specifications conflict or omit a blocking detail,
   report it and propose a decision.
5. Follow the approved Domain-aligned Modular
   Monolith architecture.
6. Respect module ownership and published contracts.
7. Do not invent new business operations, lifecycle
   states, permissions or configuration policies.
8. Preserve historical business facts and snapshots.
9. Every material business action must enforce its
   relevant invariants and be tested.
10. Maintain traceability from source specifications
    through tests and implementation.
11. Do not start implementation unless the user has
    explicitly authorized that phase.
12. Do not assume that an unexecuted test has passed.

## Technology
- Backend preference: ASP.NET Core / C#.
- Database preference: SQL Server.
- Coding agent: Codex.
- SDD workflow: GitHub Spec Kit.
- Other implementation choices remain open until
  explicitly recorded and accepted.
