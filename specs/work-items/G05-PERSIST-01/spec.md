# G05-PERSIST-01 — Customer Relationship persistence readiness

**Status: DESIGN ONLY / AWAITING APPROVAL.** No implementation or operation is authorized by this work item. G04 remains UNACCEPTED; formal G05 entry remains unauthorized.

## Authority and scope

GOV-001 controls source status and precedence. The approved scoped Domain Model and decision baselines, confirmed functional requirements, approved Technical Architecture and logical API semantics govern. The implementation plan and roadmap are proposals, not sources of new business rules. Operation identifiers below are logical, not routes.

## Scenarios and requirements

1. **FND-01**: an authorized use case looks up an existing Person or Company through an authoritative source in the effective Company scope; a syntactically valid ID alone proves neither existence nor access (FSPEC-SHARED-001/002, BREQ-SHARED-001/003).
2. **PTY-01**: create one stable relationship for an existing Party and effective Company, initially Active. Reject an existing pair irrespective of its state, including under concurrent attempts (BR-PARTY-001/005, FSPEC-PARTY-001).
3. **PTY-02**: read relationships from Party's authoritative state, scoped to the established Company and subject to authorization; distinguish Party from relationship (FSPEC-PARTY-001/003).
4. **PTY-03/04**: explicitly inactivate Active or reactivate Inactive, retaining ID and participants. Reject other transitions, require an expected target version and scoped idempotency key, preserve immutable actor/time facts, and atomically record effects and replay outcome (BR-PARTY-004/005, FSPEC-PARTY-002; API-D013–016).
5. **PTY-05**: show current eligibility and Party-owned lifecycle facts with their provenance. Inactive prevents new Acceptance and new Effective Commitment, but does not prevent Open request capture, invalidate prior commitments, reject Open orders or rewrite history (BR-PARTY-002/003/006, BR-SHARED-002/009; FSPEC-PARTY-003/004). Actual cross-module operational history is deferred until owner contracts and actual facts exist; no synthetic history.

## Boundaries and success criteria

Authentication, authorization, workflow approval and business eligibility are distinct. Scope and references must be revalidated at action time; readiness is advisory. No public binding, identity provider, Party onboarding, SQL target or deployment is selected. Success requires approved decisions, explicit implementation authorization and passing unit, application, SQL integration and architecture tests in `test-matrix.md`; this design alone is not test evidence.
