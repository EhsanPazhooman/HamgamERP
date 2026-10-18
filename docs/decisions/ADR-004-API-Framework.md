# ADR-004 — API Framework and OpenAPI Delivery

- **Status:** ACCEPTED WITH VALIDATION CONDITIONS
- **Decision date:** 2026-10-18
- **Authority:** Hamgam ERP Project Owner
- **Approval provenance:** Explicit approval of the G02-R2 Technology Stack package in the project conversation dated 2026-10-18. Recorded here as repository evidence; no external signature is claimed.

## Context and controlling sources

TDP-004 recommends a physical delivery approach. The approved API Specification §§1–6 and 14–18 is transport-agnostic and logical. It requires application-use-case entry, named material actions, Company scope, authoritative action-time validation, typed outcomes, version protection and idempotency semantics, but explicitly leaves physical binding open. UI G-01/G-02 and API §§14–16 identify follow-up contract details.

## Options considered

ASP.NET Core Controllers; Minimal APIs; a hybrid; or contract-first OpenAPI authoring. The Project Owner accepted ASP.NET Core Controllers and OpenAPI as the physical delivery approach, bounded by the semantic API.

## Decision

Use ASP.NET Core Controllers for the API delivery approach and OpenAPI for documenting/verifying the subsequently approved physical contract. Controllers and OpenAPI artifacts are adapters/contracts over Application Use Cases; they do not own business rules or module state.

## Exclusions and decisions not approved

No specific routes, HTTP verbs, request/response wire schemas, error codes/envelopes, HTTP status mappings, concurrency-token encoding, idempotency-key binding, retention/recovery details, or version notation are approved by this ADR. No one-logical-operation-per-endpoint rule is introduced. API semantics and source precedence remain controlling.

## Consequences and tradeoffs

A controller-oriented adapter and OpenAPI contract provide an explicit place to bind operations and consumer/provider expectations. Generated or authored OpenAPI must not be mistaken for an approved contract until reviewed against API semantics and relevant source identifiers. This does not establish an implemented or published API.

## Required verification and blocking future gate

At G03, produce the physical API contract plan and identify bindings needed by the first slice. Before a later feature implements an affected API operation, approve its routes/verbs, wire schemas, error mapping, version/idempotency placement and Company/auth boundary; then verify its OpenAPI document and contract tests against that approved binding. G04 may establish API-host scaffolding and contract-tooling checks, but does not itself close feature wire bindings. Until approved per feature, physical contract details remain open.

## Related decisions

- Source proposal: TDP-004
- Open decisions: OD-03, OD-04, OD-05, OD-13, OD-18
- UI follow-up: G-01, G-02, G-03

