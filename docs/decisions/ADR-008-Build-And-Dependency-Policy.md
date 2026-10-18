# ADR-008 — Build and Dependency Policy

- **Status:** ACCEPTED WITH VALIDATION CONDITIONS
- **Decision date:** 2026-10-18
- **Authority:** Hamgam ERP Project Owner
- **Approval provenance:** Explicit approval of the G02-R2 Technology Stack package in the project conversation dated 2026-10-18. Recorded here as repository evidence; no external signature is claimed.

## Context and controlling sources

TDP-008 addresses reproducibility and safe schema evolution. Implementation Plan §4 WP-01 and §9 proposes build/CI and evidence practices but is a proposed roadmap, not new business authority. Technical Architecture §§15–16 and 32–33 requires module ownership and leaves migration implementation open.

## Options considered

Unpinned tool/package versions or controlled SDK/package versions with reproducible restore/builds; automatic production startup migrations or reviewed migrations explicitly applied as a release step. The approved package selects controlled versions, reproducible builds, reviewed migrations and no automatic production migration at startup.

## Decision

Adopt a controlled SDK/package version policy and reproducible builds. Require schema migrations to be reviewed before application. Production schema migrations MUST NOT run automatically at application startup.

## Exclusions and decisions not approved

Exact .NET SDK servicing patch, Node servicing version, package manager/tool versions, lockfile/central package management details, CI provider, build hosting, migration ownership/orchestration, deployment process and rollback mechanics remain open. Per-module migration ownership remains mandatory under ADR-003. This policy does not authorize installing/updating tools or running migrations.

## Consequences and tradeoffs

Pinned inputs improve reproducibility and controlled upgrades but require planned servicing. Reviewed migrations reduce accidental production schema changes while requiring release coordination and a recovery plan. CI implementation is not selected.

## Required verification and blocking future gate

At G03, plan SDK/package pinning, deterministic build checks, supported build OS and migration ownership/orchestration. At G04 Engineering Foundation, establish and verify the controlled build/CI foundation, approved SQL development/test setup and initial migration conventions on an authorized disposable database, with recovery expectations documented. For each later schema-changing feature, review and verify its migration before that feature is applied; define feature-specific recovery/rollback as needed. Production startup must not silently mutate schema.

## Related decisions

- Source proposal: TDP-008
- Open decisions: OD-01, OD-06, OD-07, OD-08, OD-09, OD-11, OD-12

