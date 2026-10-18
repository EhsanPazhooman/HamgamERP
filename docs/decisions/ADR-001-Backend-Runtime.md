# ADR-001 — Backend Runtime

- **Status:** ACCEPTED
- **Decision date:** 2026-10-18
- **Authority:** Hamgam ERP Project Owner
- **Approval provenance:** Explicit approval of the G02-R2 Technology Stack package in the project conversation dated 2026-10-18. Recorded here as repository evidence; no external signature is claimed.

## Context and controlling sources

TDP-001 recommended a supported .NET platform. The Constitution's Technology section marks ASP.NET Core/C# as a preference, not a prior selection. Technical Architecture §§1, 8, 32–33 leaves language/framework open and requires technology neutrality at the architecture level. GOV-001 §2 confirms technology choices remain open until accepted.

## Options considered

.NET 10 LTS with C# 14; .NET 11 preview/RC; or another supported backend platform. The approved package selected the first option.

## Decision

Adopt ASP.NET Core 10 on .NET 10 LTS, using C# 14, as the backend runtime/framework/language baseline.

## Exclusions and decisions not approved

This does not select an exact .NET SDK servicing patch, hosting model, deployment OS, authentication provider, database edition/hosting, or physical API binding. It does not approve implementation or claim that tools have been updated. The environment assessment records SDK 10.0.100 and an older Windows host; those risks remain.

## Consequences and tradeoffs

The backend and API host use the .NET 10 line and C# 14. Supported servicing updates must be applied through normal project controls. The team accepts the stated support horizon and environment validation risk; that is not evidence of a current build.

## Required verification and blocking future gate

At G03, plan the supported build host/CI and verify the proposed SDK servicing level and Rider compatibility as readiness inputs. At G04 Engineering Foundation, verify the selected SDK on the approved host with clean restore/build evidence. Feature builds remain subject to their later feature gates. No such verification is claimed here.

## Related decisions

- Source proposal: TDP-001
- Open decisions: OD-01, OD-11

