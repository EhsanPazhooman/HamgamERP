# ADR-005 — Modular Solution Structure

- **Status:** ACCEPTED
- **Decision date:** 2026-10-18
- **Authority:** Hamgam ERP Project Owner
- **Approval provenance:** Explicit approval of the G02-R2 Technology Stack package in the project conversation dated 2026-10-18. Recorded here as repository evidence; no external signature is claimed.

## Context and controlling sources

TDP-005 records solution organization under the mandatory Domain-aligned Modular Monolith. Constitution Principle II and Technical Architecture §§8–18 define modules, ownership, directed/cycle-free contracts and application-level cross-domain coordination. Foundation capabilities remain minimal.

## Options considered

A single project with namespaces; one deployable solution with compile-time module boundaries; separate services/deployments per domain; or a broad shared kernel. The approved package selected one deployable Modular Monolith with explicit module boundaries.

## Decision

Use one deployable Domain-aligned Modular Monolith organized around these owner modules:

- Party
- Product
- Sales
- Fulfillment, including Shipment and Delivery capabilities
- Inventory

Keep Foundation capabilities minimal and separate from domain ownership. Application orchestration coordinates published module contracts for cross-domain use cases and owns neither independent business state nor duplicated domain semantics. Enforce exclusive logical state ownership.

## Exclusions and decisions not approved

This does not prescribe an exact project/assembly tree, database-per-module arrangement, separate deployment per module, generic shared domain model, or infrastructure topology. It does not approve microservices, full Event Sourcing, cross-module SQL/repositories, downstream mutation, a shared god module, or deferred features.

## Consequences and tradeoffs

Compile-time boundaries add project and dependency-management overhead, but make ownership and cycle constraints more testable while retaining one deployment. Cross-domain operations must coordinate owner contracts without taking over owner invariants.

## Required verification and blocking future gate

At G03, plan the solution/dependency graph and module-contract boundaries for review. At G04 Engineering Foundation, establish the solution skeleton and execute boundary checks that detect cycles and forbidden cross-module persistence dependencies/writes. Later feature gates must retain these checks as the solution evolves. No project or test is created by this record.

## Related decisions

- Source proposal: TDP-005
- Open decisions: OD-01, OD-06, OD-07, OD-08, OD-09, OD-10

