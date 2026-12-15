# G07-OD-BN-01 — Business Number owner decision request

## Owner decision — automatic Customer Order numbering

**Status: APPROVED, limited to Customer Orders.** Provenance: explicit Project Owner instruction in the current project conversation; no external signature is claimed. This decision supersedes earlier pending or design-only descriptions below only where they conflict with the following Customer Order decisions:

1. The system generates Customer Order Business Numbers automatically; users cannot manually assign or modify them.
2. Numbers increase and are unique within Company + Business Object Type. Assigned numbers are never reused, including after cancellation.
3. Number allocation and Customer Order creation must be transactionally safe; concurrent requests must never produce duplicate Business Numbers. Gap-free numbering is not required.

This approval does not select a display format, equality or input policy for lookup, numeric bounds, historical compatibility procedure, SQL design, retry/recovery contract, or numbering policy for any other Business Object. Earlier pending statuses below remain applicable to those unresolved matters; in particular the prior statement that automatic issuance is only a design direction is historical for Customer Orders within the scope above. Implementation and production application remain conditional on the other applicable decisions and verification.

### Subsequent Owner approval — Customer Order format and lookup

**APPROVED for Customer Orders only**, explicitly in the current project conversation: system-generated `CO-000001`, `CO-000002`, ... starting at 1, with at least six zero-padded digits and expansion beyond six digits. Sequence capacity is SQL Server `BIGINT`; at its maximum, reject new allocations without wraparound or reuse. Users cannot manually assign or change numbers. Database-enforced uniqueness is scoped to Company + Business Object Type; allocation and order creation must be transactionally consistent and concurrency-safe, without a gap-free requirement. Lookup treats Persian, Arabic and English digits equivalently, normalizes leading zeros and surrounding whitespace, and matches the `CO-` prefix case-insensitively.

This approval supersedes the preceding paragraph's assertion that format, lookup normalization and capacity are unselected **for Customer Orders only**. It does not decide numbering of other object types, historic compatibility, detailed transaction/locking design, idempotency or unknown-outcome recovery. The remaining pending decision text below must be read in this limited chronological context.

### Subsequent Owner approval — Customer Order creation idempotency

**APPROVED for Customer Order creation only**, explicitly in the current project conversation. Scope is Company + CreateCustomerOrder operation. The same key and identical canonical request return the original committed result, including original Customer Order ID and Business Number; the same key with a different request is rejected with IdempotencyConflict. An in-progress request yields a distinct pending/conflict outcome without another order. An unknown outcome must support safe recovery using the original key. Retain records for at least 90 days and never silently execute an expired key as a new operation when duplicate creation cannot be ruled out.

This approval supersedes the preceding statement that Customer Order creation idempotency and safe recovery are entirely undecided, within the scope above. It does not select physical storage, canonicalization of every input, or policies for other operations. Prior pending descriptions below are historical where inconsistent with this bounded decision.

**Purpose:** Request separate owner decisions; this document makes none. All seven decisions below are pending. The proposed SQL experiment requires its own explicit authorization. Preparation of this request authorizes no implementation, database access, migration, or release.

**Owner-endorsed policy candidate:** The owner endorsed the P0.1-R1 policy direction and selected P-08 Option A — Versioned Policy with Runtime Conformance Verification — for continued design only. [P0.2-RC2](policy-appendix-p02-rc2.md) is the current review candidate; [P0.2-RC1](policy-appendix-p02-rc1.md) remains the unchanged prior draft. See the [version and history readiness assessment](version-and-history-readiness.md). Binding OD-BN-01 Governance Approval remains PENDING; Unicode and policy version pinning and historical compatibility and collision handling require explicit final review. Historical collision status is UNKNOWN. OD-BN-02 through OD-BN-07 remain pending. Neither SQL experimentation nor production persistence is authorized; physical Option B has not been selected for production.

## Basis and current evidence

- **Binding scope:** GOV-001 governs authority; confirmed or explicitly approved content applies only within its approved scope. Domain Glossary §12.2 and Domain Model §21 distinguish a human-facing Business Number from technical identity. BR-SHARED-005/011 and FSPEC-SHARED-003 require a number on initial creation and uniqueness within Company + Business Object Type; BR-SHARED-003 prohibits reuse after closure or cancellation, BR-SHARED-004 prohibits silently changing a referenced number, and BR-SHARED-013 preserves valid historical references. FSPEC-SALES-001 requires a number for a newly created Customer Order. API-D005/006/007 and SAL-01/02 separate stable technical identity from owner-specific, typed number lookup.
- **Current implementation, not a business decision:** `CustomerOrderBusinessNumber` rejects null or whitespace-only strings and currently uses .NET string equality; it has no explicit business length limit. The Sales row encodes UTF-16 code units as bytes and maps the number to `varbinary(max)`. The candidate has no complete scoped uniqueness guarantee: EF Customer Order writes and Business Number lookup are blocked. This encoding and equality are implementation observations, not an approved equality policy.
- **Candidate evidence:** G07-SPIKE-01/02 compare physical approaches and test a model, not SQL Server. ADR-002 selects SQL Server 2025 as an engineering compatibility target; ADR-003 selects EF Core with the Microsoft SQL Server provider as the default while leaving physical schema, isolation and locking open. Existing G07 checkpoint evidence records partial implementation and pending formal acceptance.
- **Finite capacity:** SQL Server and application resources are finite even without a business-visible limit. A capacity failure must be explicit; silent truncation, normalization or reformatting is not a substitute for a decision.

## OD-BN-01 — Business Number equality

**Source authority:** Domain Model §21; BR-SHARED-011; FSPEC-SHARED-003; API-D006/007. These define scope and lookup, not a complete equality policy.

**Question:** Which values represent the same Business Number, and which inputs are valid for users and integrations?

**Options and consequences:** (1) Exact ordinal UTF-16 code-unit equality preserves case, whitespace, distinct Unicode normalization forms and, where allowed, unpaired surrogates; visually similar values can be distinct and some tools cannot safely display or interchange invalid code units. (2) An explicitly specified normalization or business-oriented policy can improve human matching but must define case, leading/trailing/internal whitespace, Unicode normalization, invalid code units, display, stored original values, versioning and collision handling; distinct inputs could become equivalent. Rejecting unsupported input is a separate explicit policy choice.

**Recommendation and tradeoff:** Review the owner-endorsed P0.2-RC2 candidate for equality and allowed inputs before choosing physical keys; compare human usability and interoperability against exact preservation. Endorsement of this direction is not a binding decision.

**Required verification:** Owner-reviewed examples for case, spaces, embedded nulls, composed/decomposed Unicode, supplementary characters and unpaired surrogates; interoperability and exact comparison tests for the selected policy.

**Status:** OWNER DECISION PENDING

**Owner decision:** ____________________

**Approval date:** ____________________

## OD-BN-02 — Length and capacity

**Owner-selected design directions:** Option A — Explicit Business-Visible Length Bound — is selected for continued design only. For a valid candidate, `BusinessLength = CountUnicodeScalars(NFC(DisplayValue))`: count Unicode scalar values in an internal NFC copy of the accepted Display Value, not the Match Key; do not silently rewrite the original. Scalars differ from UTF-16 code units and grapheme clusters; U+200C counts as one scalar where permitted by the candidate policy. Malformed-input validation remains separate; no new validation stage or implementation is selected. P0.2-RC2 equality remains NON-BINDING.

A shared default Business Number length bound is the selected design direction. An individual Business Object Type may have an exception only when separately reviewed and explicitly approved. No numeric default or type-specific exception is approved, and no automatic override is authorized. Exception criteria, approval process and lifecycle remain unresolved. The approved Company + Business Object Type uniqueness scope is unchanged. See the [capacity decision brief](od-bn-02-capacity-decision-brief.md).

**MVP capacity-design assumption, owner-selected for continued design only:** For Customer Order, Sales Order, Fulfillment and Delivery Document, consider internal Hamgam use and already-approved domain-specific API lookup. No NEW external integration, import, printing or partner-numbering commitment is introduced. This does not prohibit all external-facing behavior or weaken approved API, document, reference or history semantics. Numeric maximum and enforcement point remain PENDING; binding OD-BN-02 approval remains PENDING.

Shared and exception numeric maxima, exact lifecycle enforcement point, physical capacity and index feasibility, historical compatibility treatment, and binding approval remain unresolved; historical compatibility status is UNKNOWN. The owner decision and date fields below are reserved for binding sign-off. This direction does not approve a SQL unique index, SQL experimentation or production persistence.

**Source authority:** BR-SHARED-005/011; FSPEC-SHARED-003; Domain Model §21. No business-visible maximum is established by this request.

**Question:** Should a business-visible maximum or input restriction be specified, and how should unavoidable physical capacity failures be reported?

**Options and consequences:** (1) An explicitly approved business bound may make an exact index practical, but rejects otherwise usable inputs and needs a measured unit and interoperability policy. (2) No new business bound preserves the current broad input space, but finite database, index, memory and transport capacity can still reject values. In either case, values that cannot be represented must fail explicitly; never silently truncate.

**Recommendation and tradeoff:** Decide business constraints separately from physical limits; measure actual end-to-end capacity before assigning any number. No maximum is proposed.

**Required verification:** Boundary and oversized input tests through domain, encoding, database, lookup and interfaces, including explicit failure and absence of truncation.

**Status:** OWNER DECISION PENDING

**Owner decision:** ____________________

**Approval date:** ____________________

## OD-BN-03 — Physical uniqueness design

**Source authority:** BR-SHARED-003/011/013; ADR-002/003; FSPEC-SHARED-003. Spikes 01/02 are non-binding technical evidence.

**Question:** Subject to equality, capacity and writer controls, which owner-store design should enforce scoped uniqueness and support exact lookup?

**Options and consequences:** **A:** An owner-approved bounded value and exact scoped unique index can provide database enforcement, subject to index key capacity, representation and equality verification; it requires an acceptable bound. **B:** Store full values, serialize cooperating scoped writers transactionally, then compare exact complete values; this avoids requiring an index-sized business bound but depends on fresh reads, isolation, all-writer controls and may cause contention. **C:** Use a hash to narrow candidates, then compare complete values exactly and atomically handle collisions; it may reduce search cost but adds collision-bucket synchronization and hash-version complexity. A hash is never equality. All designs retain finite physical limits and require historical ownership controls.

**Recommendation and tradeoff:** If separately authorized, investigate B first in a disposable experiment; coarse scope locking is easier to reason about but may reduce throughput. This is not a production selection or approval; A or C may be preferable after decisions and measurements.

**Required verification:** SQL equality and capacity, concurrent duplicate attempts, rollback, history, bypass, lookup and isolation; for C, deliberate hash collisions and hash-version changes.

**Status:** OWNER DECISION PENDING

**Owner decision:** ____________________

**Approval date:** ____________________

## OD-BN-04 — All-writer enforcement

**Source authority:** ADR-003 module ownership; BR-SHARED-003/004/011/013. A cooperative application lock alone is not a database uniqueness constraint.

**Question:** Which entry points and permissions may create, change, delete, import, repair or migrate number ownership, and how are bypasses prevented, detected and handled?

**Options and consequences:** (1) Restrict writes to approved owner-controlled entry points with least-privilege database permissions and governed repair/migration paths; operational access becomes more constrained. (2) Permit specified direct SQL or bulk paths only if they enforce the same chosen invariants and are separately controlled and verified; each additional writer increases bypass risk. Determine whether violations block writes, raise an integrity incident or trigger another explicitly authorized response.

**Recommendation and tradeoff:** Define and review every writer and exceptional procedure before a cooperative design can be considered for production. Restrictive access reduces bypass risk but requires workable recovery and operations procedures.

**Required verification:** Permission and bypass tests for application, direct SQL, bulk, administrative, repair and migration paths; lock-acquisition failure and protocol-violation behavior.

**Status:** OWNER DECISION PENDING

**Owner decision:** ____________________

**Approval date:** ____________________

## OD-BN-05 — Historical number ownership

**Source authority:** BR-SHARED-003/004/013; FSPEC-SHARED-003. Non-reuse after closure or cancellation and valid historical references are already required.

**Question:** What durable ownership and deletion controls preserve those requirements through archival, correction, repair and any permitted deletion?

**Options and consequences:** (1) Retain durable ownership evidence independently of the current object, potentially including a tombstone; this adds retention and consistency obligations. (2) Protect and retain the authoritative object and its number through controlled lifecycle and deletion rules; this reduces separate ownership data but makes deletion/archival controls critical. Neither option specifies an approved schema or overrides other retention obligations.

**Recommendation and tradeoff:** Choose enforceable retention and repair controls with the physical design; preserve ownership and valid historical references regardless of the mechanism.

**Required verification:** Closure, cancellation, archival, attempted deletion, repair and rollback tests demonstrating no reuse and preserved references under the chosen policy.

**Status:** OWNER DECISION PENDING

**Owner decision:** ____________________

**Approval date:** ____________________

## OD-BN-06 — Issuance and unknown outcomes

**Owner-selected OD-BN-06 Option A:** Owner selected Hamgam-generated Business Numbers for continued MVP design only, for Customer Order, Sales Order, Fulfillment and Delivery Document. No Actor-supplied Business Number is proposed in this MVP candidate direction; no future override policy is selected. No NEW third-party numbering integration requirement follows. This is not binding OD-BN-06 approval and does not approve a central cross-module issuer service.

**OWNER DESIGN DIRECTION — NON-BINDING:** Logical Business Number assignment ownership belongs to the module owning each Business Object: Customer Order and Sales Order — Sales; Fulfillment — Fulfillment; Delivery Document — Fulfillment/Delivery. Foundation MAY provide common technical capabilities, without transferring logical business ownership or authorizing a central cross-module issuer. Physical issuer placement and interfaces remain open. This direction is selected for continued design only, not binding OD-BN-06 approval.

**APPROVED BASELINE:** Creation-time numbering remains unchanged for all four object types (FSPEC-SHARED-003, FSPEC-SALES-001/005/006, FSPEC-FUL-001, FSPEC-DOC-002). Uniqueness remains Company + Business Object Type and stable technical IDs remain independent. Successful creation requires an assigned, durable, referenceable Business Number. Known non-commit and unknown commit outcomes require separate handling. Numbers must not be reused after closure/cancellation. No gapless sequence, format or algorithm is selected.

| Operation | Approved class | Numbered creation/result |
| --- | --- | --- |
| SAL-01 | C-R | Open Customer Order. |
| SAL-06 | C-R | Direct Sales Order Draft. |
| SAL-08 | C-M | Derived Sales Order Draft. |
| FUL-01 | C-R | Planned Fulfillment. |
| FUL-10 | C-M | Successful Delivery and corresponding Delivery Document in one business result. |

**APPROVED BASELINE — C-M replay:** API-D015/016/024 require scoped idempotency for material commands: same key and same canonical request replays the original outcome; same key with a different request conflicts; in-progress is identifiable. Retry after an uncertain outcome uses the same key. Retention, in-progress recovery and physical binding remain deferred. The full C-M replay protocol is not automatically extended to C-R operations; their correlation and retry/recovery semantics remain open.

**OWNER DESIGN DIRECTION — NON-BINDING, C-R correlation Option A:** For continued OD-BN-06 design, evaluate durable Request Correlation as a candidate for recovering uncertain outcomes of SAL-01, SAL-06 and FUL-01. Evaluate a durable, verifiable relation between a Create Intent and its committed Business Object; no store, physical mechanism, atomic implementation, retry algorithm or retention period is selected. This is not an approved replay or idempotency protocol.

**APPROVED BASELINE — scope tension requiring review:** API §5.3 and API-D015 require an idempotency key for material business commands, and API-D016 specifies original-outcome replay for that contract. API-D024 describes explicit known/unknown recovery and refers to timeout handling via an idempotency key without explicitly resolving its scope for C-R. API §5.6 distinguishes technical failure and known/unknown outcomes. The catalog classifies these three creates as C-R, while §5.3 speaks of material commands; neither the general timeout wording nor this candidate resolves the C-R key/replay contract. Obtain explicit owner/contract clarification rather than silently imposing C-M replay on C-R or weakening the approved C-M rules.

**Identity distinctions for review:**

| Concept | Meaning and boundary |
| --- | --- |
| Technical Resource ID | Stable opaque typed resource identity, independent of the human number (API-D005/007). |
| Business Number | Human operational reference, scoped by Company + Business Object Type; owner-specific lookup is described by API-D006. |
| C-M Idempotency Key | Approved scoped material-command key governing same-request original-outcome replay and different-request conflict; retention and binding remain open. |
| Candidate C-R Request Correlation | Proposed identity for relating a Create Intent to an outcome. The Owner selected Company + Operation + Correlation Value as its scope for continued design only; this direction is non-binding and binding approval remains pending. Actor is excluded from the identity key, not from authentication, authorization or audit. Its creator, detailed semantics and durability mechanism remain unapproved, and it is not automatically a C-M key. |

| C-R operation | Approved creation and owner query | Uncertain-outcome risk for review |
| --- | --- | --- |
| SAL-01 | Open Customer Order with number; SAL-02 owner read by ID/number. | A lost response may leave the caller without either reference; a similar request is not proof of the original intent or its outcome. |
| SAL-06 | Direct Sales Order Draft with number; SAL-09 owner read by ID/number. | A repeated-looking Draft may reflect a distinct legitimate intent; payload matching alone cannot establish identity of the original create. |
| FUL-01 | Planned Fulfillment with number; FUL-02 owner read by reference/number. | A lost response may obscure whether planning occurred; current allocations and similar payloads cannot alone prove request identity or authorize retry. |

Two requests with identical payloads can represent separate legitimate business intentions; similarity alone must not be treated as proof of a duplicate. Existing ID/number queries do not by themselves establish a durable relationship to a Create Intent when the caller lacks those values.

**PROPOSED ACCEPTANCE CRITERIA — questions for owner review, not approved behavior:**

| Situation | Candidate question / evidence needed |
| --- | --- |
| Known successful commit | Can an authorized caller obtain verifiable evidence relating the intent to the committed typed resource and number, without selecting a response or storage mechanism here? |
| Known pre-commit failure | Can the contract distinguish a known non-commit from an uncertain outcome and describe the applicable next step? |
| Known rollback | Can it establish that the business result did not commit, while leaving rolled-back number treatment to a separate decision? |
| Lost commit acknowledgment | Can it preserve unknown status until a durable, authoritative relation or other approved evidence establishes the outcome? |
| Still in progress | Can the caller distinguish unresolved work from a completed result without assuming that another execution is safe? |
| Concurrent same-correlation attempt | What behavior preserves intent identity and owner invariants under concurrency, and what evidence would verify it? |
| Correlation reused with different data | What request binding and response, if any, should apply? No C-M conflict protocol is automatically imported. |
| Missing or expired correlation evidence | How is the uncertainty communicated and reconciled without declaring NotFound, non-commit or safe retry merely from missing evidence? |

**OWNER DESIGN DIRECTION — NON-BINDING, Recovery Option B:** For continued OD-BN-06 design, C-R Create Identity Recovery for SAL-01, SAL-06 and FUL-01 should, when a committed outcome is authoritatively confirmed, recover confirmed success, the original stable Technical Resource ID and original Business Number, identifying the originally created Business Object. This is identity recovery, not full C-M Original Outcome Replay, and does not require replaying the original HTTP response. It does not guarantee that every uncertain outcome can be resolved immediately. The approved C-M idempotency and original-outcome replay contract remains unchanged.

**OWNER DESIGN DIRECTION — NON-BINDING, correlation identity scope Option A:** For continued C-R design, `Create Intent Identity = Company + Operation + Correlation Value`. Company is the trusted authenticated effective Company context, not a free-form caller-selected Company. Actor is excluded only from the correlation identity key; Actor remains relevant to authentication, authorization and audit. A different Actor does not automatically gain permission to recover another Actor's request. This direction selects no key creator, key format, storage or authorization policy.

**APPROVED BASELINE:** API §§5.2/5.6 require authenticated Actor and Company context, independent authorization and protection from cross-company disclosure; API-D005/006/007 preserve typed technical identity and owner-specific number lookup. API-D015/016 and §5.3 preserve C-M idempotency and original-outcome replay. API-D024's timeout wording and its C-R scope remain the open issue described above; the selected C-R scope does not alter approved C-M semantics.

| C-R operation | Candidate identity scope | Recovery context for review |
| --- | --- | --- |
| SAL-01 | Trusted Company + SAL-01 + Correlation Value | Customer Order; confirmed success may identify its original technical ID and Business Number under Recovery Option B. |
| SAL-06 | Trusted Company + SAL-06 + Correlation Value | Direct Sales Order; confirmed success may identify its original technical ID and Business Number under Recovery Option B. |
| FUL-01 | Trusted Company + FUL-01 + Correlation Value | Planned Fulfillment; confirmed success may identify its original technical ID and Business Number under Recovery Option B. |

Equal payloads do not necessarily represent the same Create Intent. A durable, verifiable relationship between the scoped Create Intent and its committed object must be evaluated; no physical mechanism for establishing it is selected. Same correlation values in different Company or Operation scopes are distinct candidate identities, not permission to access another Company's data.

**PROPOSED ACCEPTANCE CRITERIA — concurrency and disclosure scenarios; NON-BINDING:**

| Scenario | Question or desired property for separate review |
| --- | --- |
| Same Company/Operation/correlation, same payload | How is one Create Intent distinguished from a concurrent attempt, without assuming a selected retry or replay protocol? |
| Same Company/Operation/correlation, different payload | What separately approved request-binding and conflict behavior prevents conflation? Canonicalization and fingerprints remain open. |
| Same value, different Company | Treat as distinct candidate identities; do not disclose another Company's existence or result. |
| Same value, different Operation | Treat as distinct candidate identities; preserve operation and resource type. |
| Different Actor, same scope/key | Treat the identity key as the same while independently authenticating and authorizing the Actor; no automatic recovery permission follows. |
| Original request still in progress | How is in-progress distinguished from success, failure and UNKNOWN without granting automatic retry? |
| Unauthorized Actor or cross-Company access | Deny disclosure under the applicable separately approved authorization contract. |
| Correlation guessing or enumeration | Review disclosure, error and abuse-resistance behavior without selecting an API surface or security policy here. |
| Another Actor requests valid recovery | Permit recovery only if that Actor is separately authorized under the eventual policy; retain applicable audit context. |

**OWNER DESIGN DIRECTION — NON-BINDING, client-semantic binding boundary:** For SAL-01, SAL-06 and FUL-01, continued design should base Request Binding primarily on validated semantic Client Create input plus ONLY defaults explicitly approved in a versioned binding contract. Mutable server-side authoritative facts are evaluated separately for business validation and must not silently redefine the identity of an earlier Create Intent. No exact field-equivalence policy, canonicalization algorithm, SQL design, production implementation or binding approval is selected.

| Category | Boundary for design review; not an approved binding field set |
| --- | --- |
| Client-supplied semantic input | Candidate basis for the Create Intent after validation; exact inclusion, absence and equivalence rules remain open. |
| Approved versioned defaults | Only defaults explicitly approved in a versioned binding contract may supplement that basis; no default is approved here. |
| Server-generated identity and number | Outputs with their own technical and business identities; their treatment in binding and recovery is not selected by this direction. |
| Mutable authoritative source facts | Current owner facts such as eligibility or allocation are evaluated separately; changes must not silently redefine an earlier intent. |
| Business validation context | Current facts and applicable invariants remain relevant before a newly authorized execution; equal binding alone does not bypass validation. |
| Authorization and audit context | Authentication, Company scope, operation authorization and audit remain independent of binding; Actor-dependent semantic questions remain open. |

**FIELD CATEGORY ANALYSIS — candidate classifications are for review only:**

| Operation | APPROVED INPUT FACT / AUTHORITATIVE VALIDATION CONTEXT | PROPOSED BINDING CATEGORY | OPEN EQUIVALENCE QUESTION |
| --- | --- | --- | --- |
| SAL-01 | Customer Relationship and optional initial lines with Product, Quantity and UoM; repeated Product lines have independent line identity (FSPEC-SALES-001, SAL-01). | Client-supplied relationship and line concepts are candidates for analysis; no exact binding field list is selected. | How should referenced IDs, omitted/empty lines, line order and repeated Product lines be represented without losing independent identity? |
| SAL-06 | Direct Sales Order Draft, Customer Relationship, optional lines and potentially incomplete commercial data (FSPEC-SALES-005, SAL-06). | Client Draft and commercial concepts, and only explicitly approved versioned defaults, are candidates for analysis. | How should absent, null, explicit and default values compare, including incomplete commercial data and server-derived values? |
| FUL-01 | Conceptual client input: source committed Sales Order, selected Good lines and quantities, Warehouse and optional destination as applicable (FSPEC-FUL-001, FUL-01). Authoritative validation context: current allocation constraints, remaining executable commitment and other mutable owner-side business facts. | Client-supplied references, selections and quantities are candidates for analysis; current allocation and source facts are separate validation context. | How should referenced identifiers, destination/defaults, source changes and selection order affect intent without embedding mutable allocation state? |

**APPROVED BASELINE:** API §§5.2/5.6 require appropriate current authoritative validation, independent authorization and meaningful technical-failure distinctions. API-D015/016 and §5.3 preserve C-M same-key/same-request original-outcome replay and different-request conflict. No full C-M replay contract is added to C-R. When commit cannot be proven, the outcome remains UNKNOWN. The request-binding policy is distinct from the non-binding P0.2-RC2 Business Number equality candidate.

**PROPOSED ACCEPTANCE CRITERION — NON-BINDING C-R IDENTITY RECOVERY:** For proposed SAL-01, SAL-06 and FUL-01 recovery, recovery of an existing committed Create must not be replaced by re-execution against current facts. This does not assert a currently approved C-R original-outcome replay guarantee, change approved C-M behavior or authorize automatic retry.

**PROPOSED ACCEPTANCE SCENARIOS — NON-BINDING:**

| Scenario | Review question / intended boundary |
| --- | --- |
| Lost response after commit | Can authorized identity recovery identify the original committed object and number without re-executing it? |
| Same correlation, changed client input | How should a separately approved binding contract detect and handle a changed intent? |
| Serialization differences | Which differences, if any, preserve semantic input under the binding version? No equivalence is selected here. |
| Mutable source facts change | Can earlier intent remain identifiable while current facts are independently validated for a newly authorized execution? |
| Concurrent same-correlation creates | How can one intent and owner invariants be protected without assuming locking or atomicity from binding alone? |
| Invalid input | How is invalid input distinguished without creating a business result or inventing a new validation stage? |
| Unauthorized recovery | How is resource identity protected across Actor and Company boundaries under a separately approved authorization policy? |
| Cross-version recovery | How can historical binding evidence and compatibility be evaluated without silently redefining the earlier intent? |

**OPEN EQUIVALENCE QUESTIONS:** Absent versus null versus explicit value; empty versus omitted collections; line ordering and duplicate lines; explicit versus approved defaults; referenced resource identifiers; server-derived values; Actor-dependent semantics; version compatibility and lifecycle; retention and historical binding evidence; and mutable source facts after commit all remain unresolved. No normalization, hash, version identifier format, physical store, retention period, retry policy, recovery endpoint, issuer design, number format or numeric maximum is approved.

**OWNER DESIGN DIRECTION — NON-BINDING, request binding Option A:** For SAL-01, SAL-06 and FUL-01, evaluate a stable, versioned semantic representation of C-R Create input for Request Binding. Its intended subject is semantic Create Intent rather than raw serialization bytes. No policy identifier structure, canonicalization algorithm, encoding, fingerprint/hash, exact equivalence rule, API protocol, persistence or locking mechanism is selected. This is a design direction only and does not approve a replay protocol or binding API requirement.

**APPROVED BASELINE versus candidate concepts:** Correlation Identity is the non-binding Company + Operation + Correlation Value direction, identifying an intended create; Request Binding is the separate proposed evaluation of the semantic input associated with that identity. Authentication and authorization independently govern whether an Actor can create or recover information and are not replaced by either concept. Business Number equality is a separate policy question; P0.2-RC2 is a non-binding Business Number candidate, not the proposed request-binding policy. The C-M Idempotency Key and its approved original-outcome replay semantics remain distinct and unchanged; the full C-M protocol is not automatically imposed on C-R.

| Operation | APPROVED BASELINE — conceptual input and constraints | PROPOSED binding analysis, not selected fields |
| --- | --- | --- |
| SAL-01 | Existing Customer Relationship and optional initial lines with Product, positive quantity and UoM; repeated Product lines have independent identities. | Which references, line attributes and intent distinctions belong in a versioned binding? How should repeated lines and their independent identities be represented without inventing ordering or equivalence rules? |
| SAL-06 | Direct Sales Order Draft, Customer Relationship, optional lines and potentially incomplete commercial input. | Which supplied or absent Draft and commercial values affect intent, and which defaults or later-derived values must remain distinct? No field set is approved. |
| FUL-01 | Source committed Sales Order, selected Good lines and positive quantities, Warehouse and optional destination; same-source, non-empty and allocation constraints apply. | Which source references, quantities, Warehouse and destination input should be considered, and how should mutable source facts and allocation checks relate to the binding? No field set or snapshot policy is selected. |

**PROPOSED ACCEPTANCE CRITERIA — concurrency and recovery review; NON-BINDING:**

| Scenario | Review question, not an approved outcome protocol |
| --- | --- |
| Same key, equivalent semantic input | How is equivalence defined under the applicable binding version without treating raw bytes as the intent? |
| Same key, changed semantic input | What separately approved conflict or recovery behavior prevents conflation? |
| Same key, different serialization | Which serialization differences, if any, preserve the same semantic intent? |
| Two concurrent Create attempts | How are one intent's outcomes and owner invariants protected without assuming a locking or transaction design? |
| Different key, identical payload | How can distinct legitimate intentions remain distinct rather than being automatically merged? |
| Create committed but response lost | How can confirmed identity recovery return the original typed ID and Business Number without inventing full C-M replay? |
| Source facts changed after commit | How are original intent, current authoritative facts and the committed result distinguished without representing current state as the original outcome? |

**PROPOSED ACCEPTANCE CRITERIA — security review; NON-BINDING:** Review unauthorized recovery, cross-Company access, separately authorized cross-Actor recovery, correlation guessing/enumeration, and minimization and protection of sensitive data in any retained binding. Actor exclusion from the correlation identity does not grant access. Missing correlation or binding evidence does not establish that Create failed. Request Binding alone does not prove atomicity, uniqueness, durable ownership or safe retry.

**OPEN OWNER DECISION — binding semantics and lifecycle:** Field inclusion/exclusion; line ordering and duplicate-line treatment; null versus absent versus default; number/text normalization; optional and server-derived values; mutable source-data references; Actor-dependent semantics; semantic policy-version lifecycle and cross-version compatibility; request-binding retention; sensitive-data minimization; and physical representation remain pending. Correlation creator and generation method, canonicalization/fingerprint, authorization policy and recovery API surface, automatic retry, physical correlation store, locking/transaction protocol, issuer placement, number format and numeric maximum also remain pending. No new Business Number rule or binding approval is granted.

**OWNER DESIGN DIRECTION — NON-BINDING, G07-OD-BN-23 Option A:** Absent, null and default may be considered semantically equivalent only when an explicit, versioned, operation-specific Request Binding policy authorizes that particular equivalence. No implicit equivalence is approved. Where the approved input contract is silent, none of equality, inequality, validity or invalidity follows automatically. This selects no concrete equivalence rule or API protocol.

**APPROVED INPUT REQUIREMENT / OWNER DESIGN DIRECTION — distinctions:** Input validity is determined by the applicable approved input contract; semantic equivalence is a separate proposed binding question. Correlation identity remains the selected Company + Operation + Correlation Value direction, with trusted Company; it does not determine input validity or equivalence. Authorization and Actor audit remain independently applicable. Current authoritative business validation is separate from identity recovery and remains required before a newly authorized execution. The proposed client-semantic boundary and explicitly approved versioned defaults do not silently turn mutable source facts into the identity of an earlier Create Intent. Confirmed committed identity recovery is not re-execution; an unproven outcome remains UNKNOWN. Approved C-M original-outcome replay remains unchanged and is not extended automatically to C-R.

**PROPOSED REVIEW SCENARIO / OPEN OWNER DECISION — operation-specific input boundaries:** These review questions do not select field representations or outcomes for unspecified states.

| Operation | APPROVED INPUT REQUIREMENT | PROPOSED REVIEW SCENARIO / OPEN OWNER DECISION |
| --- | --- | --- |
| SAL-01 | Customer Relationship; optional initial lines with Product, positive quantity and UoM; an empty Open Order is valid; repeated Product lines have independent identities. | Review omitted Lines versus an empty collection, explicit null Lines, optional initial-line details and repeated Product lines. Which representations are valid and which, if any, are equivalent under an explicit versioned SAL-01 policy? |
| SAL-06 | Direct Sales Order Draft with Customer Relationship, optional lines and potentially incomplete commercial data; missing lines or price are permitted before Commit. | Review omitted versus explicit null commercial data, zero versus missing values, and the scope of incomplete Draft data. Validity and any specific equivalence remain open where the approved contract is silent. |
| FUL-01 | Committed Sales Order, selected Good lines with positive quantities, required Warehouse and optional destination; at least one line is required. | Review representations of Warehouse, line selection and quantities and omitted/null/default destination. Separately examine mutable allocation and commitment facts as current validation context, not an automatically changing earlier intent; exact input and equivalence treatment remains open. |

**PROPOSED REVIEW SCENARIO — acceptance analysis only; NON-BINDING:**

| Scenario | Question for the future operation-specific contract |
| --- | --- |
| Same correlation, semantically equal input | How would explicitly authorized equivalence be established without bypassing authorization or applicable current validation for a new execution? |
| Same correlation, changed input | How should a change be identified and handled, subject to a separately approved binding and conflict rule? |
| Equivalence undetermined | How should the operation avoid assuming either equality or inequality until the applicable policy resolves it? |
| Invalid input | How is invalidity distinguished from an equivalence decision, using the applicable approved input contract? |
| Default policy version changes | How is historical binding evidence evaluated under the correct policy, and is cross-version compatibility available? |
| Successful Create response lost | How can authorized recovery confirm the original typed ID and Business Number without re-executing Create or assuming all outcomes are immediately resolvable? |
| Source facts change after commit | How is the original intent and committed identity preserved without replaying current state as the original outcome? |
| Concurrent same-correlation attempts | How could duplicate successful Create intents be prevented without selecting a transaction or locking mechanism here? |
| Unauthorized recovery | How is identity disclosure prevented while keeping Actor authentication, authorization and audit separate from the correlation key? |

**OPEN OWNER DECISION — absent/null/default:** Exact field validity and equivalence, allowed defaults, line ordering and duplicate-line treatment, semantic policy versions and cross-version compatibility remain unresolved. No canonicalization or hash algorithm, binding representation, storage schema, transaction or locking strategy, retention period, retry policy, recovery endpoint, issuer implementation or Business Number numeric maximum is selected. Business Number equality remains a distinct policy.

Recovery must not create another Business Object merely because the original response was lost. If no authoritative determination is possible, the outcome remains UNKNOWN; a missing or expired correlation record alone does not prove that the original Create failed. A current resource projection must not be represented as the original command outcome. Authorization, Company scope and typed resource identity must be preserved, and later state changes must not obscure the stable identity of the originally created object. These are proposed C-R design criteria, not an approved API contract or physical protocol.

**PROPOSED ACCEPTANCE CRITERIA — Given/When/Then for owner review; NON-BINDING:**

| Given | When | Then proposed for review |
| --- | --- | --- |
| A commit is confirmed and its response was lost | An authorized caller recovers the Create Intent | Return confirmed success with the original typed Resource ID and Business Number, without creating another object. |
| A pre-commit failure is confirmed | Recovery is requested | Do not report successful creation. |
| The outcome remains uncertain | Recovery is requested | Report UNKNOWN without a blind retry. |
| Concurrent requests share one correlation | They attempt the same Create Intent | Prevent duplicate successful Create intents in the proposed contract; concurrency mechanism remains undecided. |
| A correlation is reused with different payload | The request is evaluated | Flag a proposed conflict rule for review; it is not an approved C-R policy. |
| Correlation evidence is missing or expired | Recovery is requested | Do not infer non-commit solely from absence of evidence. |
| The created resource later changes state | Recovery is requested | Preserve the original stable identity and number; do not replay current state as the original command outcome. |
| Recovery is cross-company or unauthorized | Identity is requested | Prevent disclosure of the resource identity. |

**OPEN OWNER DECISIONS — C-R correlation:** Correlation creator and scope; request binding/canonicalization; recovery API surface and permissions; retention and expiration; durable linkage and ownership; transaction, atomic persistence and locking mechanism; retry authorization; physical issuer placement; and treatment of rolled-back number candidates. Number format, algorithm and numeric maximum remain pending. The relation's physical enforcement is undecided. All binding approvals remain pending; acceptance criteria, authorization and operational reconciliation need a separate approved contract and verification.

**PROPOSED CONTRACT — review scenarios, not a selected protocol:**

- Issuer failure before commit: how is non-success reported and what evidence proves no business result was committed?
- Known rollback: how are the business result and any candidate number treated, and what handling of a rolled-back candidate is authorized?
- Successful commit: how is the assigned number returned as part of the durable, referenceable result?
- Lost commit acknowledgment: how is an unknown outcome distinguished from known non-commit, and how is it reconciled?
- Concurrent create: how are owner invariants and scoped number uniqueness maintained without assuming a specific lock or database design?
- Retry with the same or a different request: how are approved C-M replay/conflict semantics upheld, and what separately approved correlation and recovery semantics, if any, apply to C-R?
- Duplicate derived Sales Order: how are the lifetime max-one source invariant and C-M replay/conflict distinguished from a new material action?
- Duplicate Delivery Document: how is the one-document-per-Delivery result preserved while replaying an original C-M outcome?
- Post-commit publication failure: how is the committed result preserved and selected publication recovered without silently losing an event? The publication mechanism remains open.

**OPEN OWNER DECISION:** Physical issuer placement; durable ownership representation; transaction/locking protocol; C-R recovery and correlation; idempotency-key retention and reconciliation; treatment of rolled-back candidates; numeric length, format, generation algorithm and sequence/reset/gap behavior. No automatic safe C-R retry or gapless numbering is selected, and no technical recovery protocol is invented here.

**Source authority:** FSPEC-SHARED-003; FSPEC-SALES-001; SAL-01 (C-R); API action semantics. The number must exist on successful initial creation; SAL-01 is not automatically subject to the complete C-M replay protocol.

**Question:** Who issues numbers, when is ownership durable, and how are failed or uncertain creation outcomes reconciled?

**Options and consequences:** (1) A separately specified issuer and durable ownership/reconciliation mechanism can support controlled recovery but requires operational and transactional design. (2) A more limited issuer and explicit manual reconciliation could defer automation but requires procedures for uncertain results and possible unused numbers. (3) Defer issuance and production creation until these contracts are resolved. None defines a sequence, format, reset rule, gap guarantee or automatic retry.

**Recommendation and tradeoff:** Decide issuance authority and an explicit recovery contract together, preserving the distinctions between issuance, known persistence success, known non-commit and unknown commit outcome. Durable idempotency, retention and recovery need separate authorization and evidence; a lost response is not proof of failure or permission to retry safely.

**Required verification:** Issuer failure, collision, rollback, commit acknowledgment loss, reconciliation and any separately approved recovery behavior; successful creation only after known persistence.

**Status:** OWNER DECISION PENDING

**Owner decision:** ____________________

**Approval date:** ____________________

## OD-BN-07 — Isolated SQL verification

**Source authority:** ADR-002/003; G07-SPIKE-01/02 external-verification backlog. Provider-free model tests establish no SQL concurrency property.

**Question:** Will the owner separately authorize a bounded disposable SQL Server experiment, and under what target, access, cleanup and reporting conditions?

**Options and consequences:** (1) Authorize a separately reviewed disposable-only experiment with defined scope and safeguards; it can produce runtime evidence but cannot approve a production design. (2) Defer experimentation; production persistence remains blocked and SQL behavior remains unverified.

**Recommendation and tradeoff:** Seek explicit authorization for an isolated experiment after equality examples and a candidate protocol are reviewable. No harness is created or run by this request.

**Required verification and proposed boundary:** A verified disposable SQL Server database only; no production connection or credentials, no application migration, controlled least-privilege permissions, explicit target validation and cleanup. Test exact value/capacity behavior, concurrent writers, locks and transaction failures, isolation and stale snapshots, bypass writers, historical ownership and rollback, uncertain commit simulation, and contention. Report test configuration and failures; never infer production readiness from the experiment alone.

**Status:** OWNER DECISION PENDING

**Owner decision:** ____________________

**Approval date:** ____________________

## Release stop/go boundaries

| Action | Current status | Necessary prerequisites before a separate go decision |
| --- | --- | --- |
| Disposable SQL experimentation | BLOCKED | Explicit authorization of target, isolation, permissions, scope, cleanup and no-production boundary. |
| Select production physical design | BLOCKED | Owner decisions on equality, capacity, enforcement, history and recovery; reviewed design and relevant external evidence. |
| Enable EF Create | BLOCKED | Approved issuance, physical uniqueness, writer controls, atomicity and outcome contracts; implementation review and applicable SQL evidence. |
| Enable Business Number lookup | BLOCKED | Approved equality and owner-scoped exact lookup design; capacity and SQL comparison evidence. |
| Apply production migrations | BLOCKED | Approved physical design, independently reviewed migration and rollback/operations plan, environment-specific authorization and verification. |
| Formal G07 gate acceptance | BLOCKED | All applicable gate criteria, decisions, implementation and verification completed and formally reviewed by the responsible authority. |

These are necessary prerequisites, not automatic authorization. Complete SAL-01/SAL-02 behavior, production security and durable recovery remain outside this decision request.
