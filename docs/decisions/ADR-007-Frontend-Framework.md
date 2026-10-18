# ADR-007 — Frontend Framework

- **Status:** ACCEPTED WITH VALIDATION CONDITIONS
- **Decision date:** 2026-10-18
- **Authority:** Hamgam ERP Project Owner
- **Approval provenance:** Explicit approval of the G02-R2 Technology Stack package in the project conversation dated 2026-10-18. Recorded here as repository evidence; no external signature is claimed.

## Context and controlling sources

TDP-007 compares React + TypeScript and Blazor. Constitution Principle VIII requires a Persian RTL initial UI and locale-independent domain core. UI §§3–9 and 18–26 specify conceptual screen families, named actions, authoritative outcomes, history, keyboard accessibility and deferred detailed visual/locale/tooling choices. UI §24 leaves framework and component implementation open; G-05/G-06 require refinements.

## Options considered

React + TypeScript; Blazor Web App; server-rendered Razor/MVC; or hybrid. The Project Owner conditionally accepted React + TypeScript.

## Decision

Use React + TypeScript as the frontend framework for the Hamgam UI, subject to a Persian RTL and accessibility prototype before broad UI development. Organize the conceptual 27 screen families as reusable views/workspaces, not as a requirement for 27 independent pages.

## Exclusions and decisions not approved

This does not select a component library, design system, routing/state-management library, build tool, CSS strategy, browser support matrix, or detailed localization/accessibility thresholds. It does not approve physical API bindings, authorization policy, service fulfillment, mixed Good/Service completion, or other deferred behavior.

## Consequences and tradeoffs

React + TypeScript provides a distinct client/API boundary and a typed frontend toolchain but adds Node/npm dependency and security maintenance. RTL quality is library- and component-specific and cannot be assumed from framework selection. Domain money, quantity, identifier and time semantics remain locale-independent; Persian/Jalali conventions apply only at the presentation edge.

## Required verification and blocking future gate

The RTL/accessibility prototype is a blocking condition before broad UI development. It must exercise representative complex operational forms/actions, mixed RTL/LTR identifiers and values, keyboard focus, validation/blocker presentation, unknown-outcome recovery and historical snapshots. Select component library/design system only after that prototype and owner review.

## Related decisions

- Source proposal: TDP-007
- Open decisions: OD-02, OD-03, OD-04, OD-14, OD-15
- UI follow-ups: G-01, G-03–G-06, G-08

