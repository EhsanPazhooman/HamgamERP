# G05-PREP-01: Foundation and Party preparation

Status: bounded preparation; not a production feature or G05 entry. Source authority follows GOV-001; this document does not approve draft or deferred material.

## User scenarios and acceptance

1. A future Party use case can represent a Person or Company reference and a stable Customer Relationship with immutable participants. A new relationship is Active; reactivation preserves identity. An existing pair, including an inactive one, must not be replaced (FSPEC-PARTY-001/002, BR-PARTY-001/004/005, PTY-01/03/04).
2. Inactivation and reactivation reject repeated transitions and retain attributed lifecycle facts. Inactive blocks new acceptance and effective commitment, but not Open request capture or execution of existing commitments; existing Open orders and historical facts are not rewritten (FSPEC-PARTY-002/003/004, BR-PARTY-002/003/006, BR-SHARED-002/009, PTY-05).
3. Future use cases receive established Actor and Company context and validate Party references and Company scope through authoritative boundaries. An identifier alone proves neither access nor existence (FSPEC-SHARED-001/002, BREQ-SHARED-001/003, FND-01, PTY-02).
4. Quantity and monetary values preserve their unit and currency; no conversion or global positivity rule is inferred (Domain Model shared values).

## Requirements and scope

BREQ-PARTY-001..004 and BR-SHARED-001 apply to their approved extent. API-D005..008 prescribe semantic identity/reference and history distinctions, not a selected wire format. Party owns lifecycle and eligibility. Authentication, authorization, approval and eligibility remain independent. Uniqueness, current references, authorization, action-time validation, concurrency and idempotency require future authoritative integration; an isolated model cannot establish them.

## Success criteria

The eleven requested G05-T01..T11 cases have test methods; T08 observes a prior relationship snapshot and does not test actual commitment execution. Provisional fake-store assumptions are labeled. The existing solution and architecture tests build and pass on the pinned SDK, and all excluded files remain unchanged. Until executed, no test is treated as passed.

## Assumptions and exclusions

Only the owner's explicitly authorized preparation choices apply. No database, endpoint, production identity, bootstrap, schema, API binding or release contract is selected. G04 acceptance and formal G05 entry remain outside scope.
