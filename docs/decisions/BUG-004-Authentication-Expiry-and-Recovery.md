# BUG-004 Authentication expiry and Customer Order recovery

**Status** — Accepted by the Product Owner and closed for the local demo. Acceptance recorded on 2026-12-30.

The browser entry dated 2026-12-25 identifies relationship `b8021f23c6e04759882d5b77b1066843` and creation key `edc1ab26-c100-413d-ad53-0e76680cd3c6` under HAMGAM-DEMO and DEMO-ACTOR. The entry contains a request fingerprint. At the initial investigation, SQL found no matching creation receipt, guarded intent, or order for that relationship in the demo company. The available API log starts after submission and records an authenticated key lookup returning `UnknownOutcome`. The trigger for the original interruption remains unverified.

The command client previously collapsed a pre-execution authentication rejection into an unknown creation result. The browser retained only a fingerprint. Receipt lookup correctly preserved uncertainty on a missing receipt, but the client lacked the original request for exact retry.

Under GOV-002, Customer Order creation now saves the reviewed request with its exact key in the existing Actor and Company registry. The API compares the supplied scope precondition to the authenticated context before invoking the command. A marked pre-execution 401 on the initial attempt permits an explicit retry and restricts only another creation for the same relationship. A lost response or later failed lookup keeps the original outcome uncertain. Read-only receipt lookup and explicit same-key replay use the existing Sales contracts. On confirmed success, the workspace offers acceptance for the recovered order. Legacy entries with a fingerprint alone remain eligible for receipt lookup.

The loopback Development issuer issues 30-minute access tokens. The active demo uses this issuer. Optional Keycloak deployments manage their lifetime separately. The implementation uses the existing token provider and sign-in paths.

Initial verification covered simulated pre-execution and in-flight expiry, scope isolation, SQL replay without a duplicate order, and BUG-003 acceptance closure and target selection. Live checks verified the signed token lifespan, the admission status codes, and receipt recovery for CO-000008. At that stage, the incident entry remained pending because the stored fingerprint could not reconstruct the request and receipt absence supplied no terminal recovery response.

## Confirmed abandonment for legacy creation keys

The Product Owner authorized explicit closure of the exact creation key, including fingerprint-only browser entries. Both creation paths and Prepare already take the existing intent-store key lock. Closure takes that same serializable lock, gives a matching committed receipt precedence, and returns `NotApplied` only after a durable actor-attributed fence exists. A prepared guarded intent, conflicting evidence, or an uncertain transaction retains the pending entry. The existing intent table stores legacy fences with no guarded environment generation. Guarded environment activation and restore procedures retain their existing gates.

The workspace confirms before closing. A matching receipt restores the order for acceptance. A confirmed fence releases that browser entry and reopens the creation form. A subsequent lookup can read the fence after a lost response. An unused legacy key has no server-side initiating actor evidence, so the single-user demo grant supplies authority to close it. Existing receipts and fences remain isolated by trusted Company and recorded Actor.

On 2026-12-27 local time, the authenticated demo endpoint reconciled the incident key as `NotApplied`. SQL verified exactly one committed fence under HAMGAM-DEMO and DEMO-ACTOR, zero creation receipts for the key, and eight Customer Orders before and after the operation. Independent lookup returned the same terminal result. Focused UI and SQL tests covered confirmation, unrelated pending records, both lock orderings, replay, and scope isolation.

## Local demo UAT acceptance

The Product Owner confirmed that all four manual checks passed:

- Safely abandoned the original stuck creation request.
- Created a new multi-item Customer Order.
- Successfully accepted the Customer Order.
- Completed the normal workflow without recurrence of the recovery deadlock.

The pre-execution and in-flight expiry scenarios were simulated in automated tests. The manual UAT evidence covers the recovery action and the normal creation-to-acceptance workflow.

## Deployment configuration

Start the verified single-user local demo with `deploy/demo/Start-Demo.ps1 -LocalDemo -EnableCustomerCreateClosure` to enable the separate reconciliation grant and closure action. Stop any previous Sales writers before enabling it.

Production creation-key closure requires a separately approved reconciliation grant and verified enforcement of the same key lock across all Sales writers. The current binding is limited to the loopback Development demo and its verified local SQL target.
