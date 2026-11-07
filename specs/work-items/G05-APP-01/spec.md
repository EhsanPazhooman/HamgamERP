# G05-APP-01 — Party application foundation

Non-production internal orchestration only. GOV-001 and the controlled sources retain their authority; logical operation names are not routes. No production trust, reference or persistence adapter is selected.

| Sources | Implementation | Limits |
| --- | --- | --- |
| FSPEC-SHARED-001/002, BR-SHARED-001, API-D002/005/007, FND-01 | PartyApplicationService.LookupReferenceAsync; typed PartyReference; IPartyReferenceReader | Reader must establish current existence and Company accessibility; production source OD-08 remains open. |
| FSPEC-PARTY-001, BR-PARTY-001/004/005, PTY-01 | CreateAsync and ICustomerRelationshipStore atomic create | All-state uniqueness is a store obligation; no SQL adapter or durable retry contract is supplied. |
| PTY-02, API-D002/005/007 | ReadAsync and ListAsync; Company scoped store contract | Ordinal ID ordering and state filter with bounded first window; continuation/cursor representation remains open. |
| BR-SHARED-002/009 | Existing immutable domain history remains unchanged | No Sales/Fulfillment facts created or rewritten in this batch. |

Effective context and authorization precede business lookup. Missing and inaccessible references return the same result. Store and reference consistency across owners, production authentication, error disclosure policy, and material-command idempotency remain subject to decisions OD-04/05/06/07/08. In particular the created operation is not production ready and does not provide idempotent replay.
