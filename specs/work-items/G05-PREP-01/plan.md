# Plan: G05-PREP-01

## Technical context and design

C# 14 / net10.0 and existing centrally selected xUnit packages; no new package versions. The standalone tests stay outside the nine-project solution. Foundation provides validated opaque typed identifiers and immutable values. Application exposes only a read-only trusted context contract, without a provider. Party owns immutable relationship state, lifecycle facts and eligibility; the reader contract is authoritative only when implemented by an approved boundary. A supplied TimeProvider provides server-side time; its provenance remains a future integration responsibility.

## Constitution and boundaries

Maintain approved semantics, domain ownership, history and security separation. No persistence, HTTP, auth provider or G04 gate change. Pair uniqueness cannot be guaranteed by an aggregate: test-only duplicate detection demonstrates intent, while atomic enforcement and action-time revalidation remain future work. No identity format, storage precision or catalogs are established. Host guard is untouched.

## Project structure

Only `src/Foundation/Hamgam.Foundation.Contracts/`, `src/Application/Hamgam.Application/Security/`, `src/Modules/Party/Hamgam.Party/{Domain,Contracts}/`, `tests/Hamgam.G05Preparation.Tests/`, and this work-item directory are in scope. Existing project graph and centrally pinned versions remain unchanged.

## Analysis

Spec, plan and task coverage agree on scoped behavior; future enforcement and current historical transaction reads are explicitly gaps. The exact pinned SDK is missing, blocking executable validation. No test or transaction-safety claim follows from static design. Spec Kit templates were adapted to the owner-specified paths; scripts, hooks, generated feature metadata and extra artifacts are outside authorization.
