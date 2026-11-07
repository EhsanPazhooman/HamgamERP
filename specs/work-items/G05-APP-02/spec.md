# G05-APP-02 specification

Repository-only internal PTY-03/04 commands and PTY-05 relationship-state eligibility and Party history. Sources: GOV-001; Constitution; ADR-005/009; BR-PARTY-001..006; FSPEC-PARTY-002..004; API-D009..016 and PTY-03..05. G05-APP-01 and G05-PREP-01 remain in force; G05-PERSIST-01 rowversion is a candidate adapter concern. No public token or HTTP binding is selected.

`PartyLifecycleService` resolves trusted context, authorizes each request including replay, requires version and key, delegates atomic changes to `IPartyLifecycleTransaction`, and returns typed semantic outcomes. Domain transitions preserve identity, parties and earlier actor/time facts. Inactivation has no order, draft or commitment absence condition. Party eligibility is advisory and only evaluates relationship-state rules; other domain guards still apply. Operational history requires future Sales/Fulfillment integration and is explicitly unavailable.

Transaction implementations must coordinate idempotency, conditional version/state check, state update, fact append and original outcome atomically. The sole implementation here is a test fake. Company plus key and typed request equality are fake-only choices. Production scope, canonicalization, retention, timeout recovery and durable storage remain OD-05 decisions. No durable implementation is claimed.
