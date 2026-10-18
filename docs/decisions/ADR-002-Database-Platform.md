# ADR-002 — Database Platform

- **Status:** ACCEPTED WITH VALIDATION CONDITIONS
- **Decision date:** 2026-10-18
- **Authority:** Hamgam ERP Project Owner
- **Approval provenance:** Explicit approval of the G02-R2 Technology Stack package in the project conversation dated 2026-10-18. Recorded here as repository evidence; no external signature is claimed.

## Context and controlling sources

TDP-002 addresses the SQL Server platform. SQL Server is a preference, not a previous selection. Technical Architecture §§15–18 requires exclusive module data ownership and atomic material actions while §§29, 32–33 leave database implementation, edition and deployment open. Constitution Principles II, IV and V preserve ownership, strong consistency and immutable history.

## Options considered

SQL Server 2025 (17.x), SQL Server 2022, or a constrained local Express/LocalDB setup. The approved package selected SQL Server 2025 as the engineering compatibility target.

## Decision

Use SQL Server 2025 (17.x) as the engineering compatibility target for design and future compatibility testing.

## Exclusions and decisions not approved

Production edition, licensing, hosting/topology, availability configuration and production operating system remain open. The existing local SQL Server 2025 Enterprise instance is not deemed compatible with the final production target merely by version: edition-specific behavior and license/use status remain unverified. This ADR does not authorize connecting to or altering that instance, nor does it approve Developer edition for production.

## Consequences and tradeoffs

Engineering designs and tests should target SQL Server 2025 semantics, while avoiding reliance on edition-specific features until production edition requirements are accepted. SQL Server 2022 may remain a comparison point but is not the selected target. Local Enterprise compatibility is a recorded risk rather than a resolved fact.

## Required verification and blocking future gate

At G03, decide the controlled Party/Stock bootstrap and plan the SQL development/test target, including how local Enterprise license/use and compatibility uncertainty will be handled. At G04 Engineering Foundation, establish the approved SQL development/test setup and verify basic connectivity/tooling only in an authorized isolated environment. Provider behavior, transaction and concurrency evidence is required before each affected later feature implementation; production edition/hosting remains a release/NFR decision. No database connection or technical validation is claimed.

## Related decisions

- Source proposal: TDP-002
- Open decisions: OD-01, OD-06, OD-07, OD-11, OD-12

