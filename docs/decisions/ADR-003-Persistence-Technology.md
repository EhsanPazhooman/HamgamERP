# ADR-003 — Persistence Technology

- **Status:** ACCEPTED WITH VALIDATION CONDITIONS
- **Decision date:** 2026-10-18
- **Authority:** Hamgam ERP Project Owner
- **Approval provenance:** Explicit approval of the G02-R2 Technology Stack package in the project conversation dated 2026-10-18. Recorded here as repository evidence; no external signature is claimed.

## Context and controlling sources

TDP-003 evaluates persistence. Technical Architecture §§14–18 and §32 require infrastructure to implement, not define, domain semantics; logical state and write authority remain module-owned even with a shared physical database. Constitution Principles II, IV and V require exclusive ownership, atomic material actions and immutable historical facts/snapshots. Architecture §§32–33 leave ORM, schema and transaction implementation open.

## Options considered

EF Core 10 with Microsoft's SQL Server provider; direct ADO.NET; Dapper; or a mixed approach. The accepted package chose EF Core 10 and the Microsoft provider as the default.

## Decision

Use EF Core 10 with Microsoft's SQL Server provider as the default persistence technology.

Preserve module-owned persistence contexts/namespaces, data ownership and migrations. Modules remain the only writers of their logical state. A shared physical database does not permit cross-module SQL, repository access, shared internal repositories or downstream writes.

## Exclusions and decisions not approved

The schema, context boundaries, migration project/orchestration, isolation and locking strategies, snapshot representation, and exact transaction mechanism are not finalized. Cross-module atomic transaction coordination remains open pending a design spike. ADO.NET or Dapper is not approved as an alternate write path. No migration or application code is created by this ADR.

## Consequences and tradeoffs

EF Core supplies the default object-relational mapping and migration mechanism, but does not itself enforce modular ownership. Multiple module contexts may make one application-level atomic unit of work harder to implement. The design must preserve owner contracts and strongly consistent material results without cross-module data access.

## Required verification and blocking future gate

At G03, plan persistence dependencies and identify which first-slice actions require coordinated writes. At G04 Engineering Foundation, establish module-owned persistence/migration boundaries and verify the foundation without claiming feature-level transactional behavior. Before any later feature implements a persisted cross-module material action, complete and review the design spike proving one atomic business result, owner-invariant enforcement, rollback/no partial facts, relevant concurrency behavior and historical snapshot integrity on SQL Server 2025. Failure requires revisiting the implementation design, not relaxing the approved architecture.

## Related decisions

- Source proposal: TDP-003
- Open decisions: OD-01, OD-06, OD-07, OD-17

