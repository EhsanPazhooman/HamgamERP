# ADR-009 — Security Boundary

- **Status:** ACCEPTED WITH VALIDATION CONDITIONS
- **Decision date:** 2026-10-18
- **Authority:** Hamgam ERP Project Owner
- **Approval provenance:** Explicit approval of the G02-R2 Technology Stack package in the project conversation dated 2026-10-18. Recorded here as repository evidence; no external signature is claimed.

## Context and controlling sources

TDP-009 addresses the minimum boundary before protected operations. Constitution Principles II, IV and VI; Technical Architecture §§25–26 and 32–34; and API §§2–5, 12 and 14 require exclusive module ownership, current Company scope, action-time validation and a separation among Authentication, Authorization, Workflow/Approval and business eligibility. UI G-03 and API-D033 leave detailed RBAC/identity implementation open.

## Options considered

Defer security until later; rely on local identity conventions; or enforce an explicit actor identity, Company-scope and authorization boundary before protected operational endpoints. The approved package selects the explicit boundary without selecting its provider or permission model.

## Decision

Before exposing protected operational endpoints, enforce an explicit identity, server-resolved Company-scope and authorization boundary. Authorization is evaluated independently from Workflow/Approval and business eligibility. Company context is system-established for the single-Company-per-instance model; callers cannot choose a transaction's Company or bypass owner-module checks.

## Exclusions and decisions not approved

No authentication provider/protocol deployment, permission catalog, role matrix, detailed RBAC, field-level permission model, production security configuration or generic permission-discovery API is selected. This does not add permissions or change Company/business semantics. Authentication is not Approval; authorization is not business eligibility.

## Consequences and tradeoffs

Security and Company isolation must be integrated before protected endpoint exposure, not retrofitted after operational access exists. The boundary is approved, while exact identity and authorization implementation remains open. Local stubs must not be represented as production security.

## Required verification and blocking future gate

At G03, define the minimum Company/identity requirements for the slice and plan the physical authentication, Company-resolution and authorization contracts. G04 may establish security-boundary extension points but must not expose protected operational endpoints without their approved controls. Before each later feature exposes a protected endpoint, approve and implement the actor authentication and Company-resolution contract and operation authorization enforcement sufficient for that feature; test denied/unauthenticated requests, cross-Company references, information leakage and owner checks. Detailed RBAC and provider selection require separate accepted decisions before production use.

## Related decisions

- Source proposal: TDP-009
- Open decisions: OD-04, OD-11, OD-12
- UI follow-up: G-03

