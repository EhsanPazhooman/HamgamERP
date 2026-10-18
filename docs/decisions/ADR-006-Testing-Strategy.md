# ADR-006 — Testing Strategy

- **Status:** ACCEPTED
- **Decision date:** 2026-10-18
- **Authority:** Hamgam ERP Project Owner
- **Approval provenance:** Explicit approval of the G02-R2 Technology Stack package in the project conversation dated 2026-10-18. Recorded here as repository evidence; no external signature is claimed.

## Context and controlling sources

TDP-006 addresses verification. Constitution Principle VII requires proportionate positive, negative and integration evidence and separates mapped, implemented and tested states. Technical Architecture §31 defines layered tests and architectural enforcement; API §§1, 5, 16–18 and Implementation Plan §9 call for contract, transaction, concurrency, idempotency, failure-recovery and end-to-end verification.

## Options considered

Unit-only testing; mock-heavy layers; real SQL Server integration; container-only integration; or layered automated testing across domain, application, architecture, API contracts and critical browser flows. The approved package explicitly selects xUnit and layered automated tests, including real SQL Server integration.

## Decision

Use xUnit as the approved test framework and implement a layered automated testing strategy covering:

1. Domain invariant and semantic-separation tests.
2. Application/use-case and module-contract tests, including action-time validation.
3. Architecture tests for dependency direction, cycles, ownership and forbidden persistence access.
4. Real SQL Server integration tests for material-action atomicity, rollback/failure, concurrency, idempotency, recovery and migrations.
5. API contract/provider-consumer tests against an approved physical binding.
6. Focused end-to-end and UI accessibility tests for critical workflows.

## Exclusions and decisions not approved

Exact xUnit major/version, auxiliary test libraries, browser driver, test data/bootstrap policy, CI provider, CI service edition, and test execution environment remain open unless separately approved. This ADR does not assert any tests exist or have run. EF InMemory is not evidence for relational transaction semantics.

## Consequences and tradeoffs

The layered strategy gives fast feedback at the domain level and realistic evidence at database and API/UI boundaries, at the cost of more setup and runtime. Real SQL Server integration is required for relational and atomicity claims; mocks or in-memory substitutes cannot establish those claims.

## Required verification and blocking future gate

At G03, plan the verification baseline, compatible auxiliary libraries, supported CI/test OS and isolated SQL Server test target. At G04 Engineering Foundation, establish CI/test harness and execute approved build, test-discovery and module-boundary smoke checks; verify the SQL test setup without claiming material-feature coverage. Before each later feature implements material API/persistence behavior, run its relevant positive, negative, atomicity, concurrency, idempotency and contract checks. An unexecuted test remains unverified.

## Related decisions

- Source proposal: TDP-006
- Open decisions: OD-01, OD-05, OD-06, OD-07, OD-11, OD-13

