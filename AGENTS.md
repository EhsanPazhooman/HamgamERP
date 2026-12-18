# Hamgam ERP — Agent Instructions

## Authoritative Sources
- `docs/baseline/` is the controlled nine-document product and specification source set. Apply its source precedence: Product Vision, Domain Glossary, Domain Model, Business Rules, Business Requirements, Functional Specifications, Technical Architecture, API, then UI. `docs/decisions/GOV-001-SDD-Foundation-Ratification.md` records the approved authority classification and ratification provenance.
- Under GOV-001, Domain Model v0.1 is the semantic baseline for the current MVP only within explicitly scoped, non-deferred decisions. Business Rules and Business Requirements decision baselines are binding to their approved extent. Their containing documents retain their stated Draft/Candidate/Issued/Approved publication status; approval of a decision baseline does not automatically approve every passage in a containing document.
- Use only approved decisions and content explicitly marked Confirmed within its scope. Proposed, Deferred, unconfirmed draft, candidate, and future-scope material is non-binding unless the responsible project authority explicitly approves that specific content. If status labels conflict, follow GOV-001 and record any unresolved content-level conflict; do not infer approval, silently promote content, or change business semantics.
- `docs/planning/Implementation_Plan_v0.1.md`
  is a proposed implementation roadmap,
  not an approved source of new business rules.

## Working Rules
Routine technical improvements may evolve implementation and living specifications under [GOV-002](docs/decisions/GOV-002-Evolutionary-Development.md). Record the decision and update affected sources. Escalate fundamental changes in business semantics or major scope, destructive data operations, and significant irreversible decisions.

1. Read the relevant source specifications before
   designing or implementing a feature.
2. Preserve approved domain semantics and business rules.
3. Synchronize affected `docs/baseline/` sections with recorded technical decisions. Preserve approved business semantics and publication history.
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
