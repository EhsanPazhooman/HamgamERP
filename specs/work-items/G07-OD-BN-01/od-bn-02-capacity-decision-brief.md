# OD-BN-02 — Business Number length and capacity decision brief

**Status: OWNER DECISION PENDING.** Scope: prepare a length/capacity decision. No option, numeric maximum, physical design, production deployment or change to OD-BN-01 is approved here.

**Owner-selected directions, for continued design only:** Option A — Explicit Business-Visible Length Bound; Unicode Scalar Value count after NFC; and a shared default bound with separately reviewed and explicitly approved Business Object Type exceptions. For a valid Business Number candidate, the proposed measure is:

`BusinessLength = CountUnicodeScalars(NFC(DisplayValue))`

The expression measures an internal NFC copy of the accepted Display Value, not the Match Key; the original Display Value is not silently rewritten. Unicode scalar values differ from UTF-16 code units and grapheme clusters. Where the candidate input policy permits U+200C, it counts as one scalar value. Validation and rejection of malformed input are separate concerns; this direction does not establish a new validation stage, runtime implementation or lifecycle enforcement point. P0.2-RC2 equality remains NON-BINDING.

A shared default Business Number length bound is the selected design direction. An individual Business Object Type may have an exception only when separately reviewed and explicitly approved. No numeric default or type-specific exception is approved, and no automatic override is authorized. Exception criteria, approval process and lifecycle remain unresolved. This length direction does not change the approved Company + Business Object Type uniqueness scope.

**Still pending:** numeric shared and exception maxima, exact lifecycle enforcement point, physical capacity and indexing feasibility, exception governance and binding approval. Historical compatibility is **UNKNOWN**. A business bound does not automatically establish that a SQL unique index is feasible or correct. This selection authorizes no SQL experimentation, production implementation, EF persistence or lookup, migration, or physical uniqueness design.

## Authority and observed implementation

Under `AGENTS.md`, the constitution and GOV-001, approved decisions and confirmed content bind only within their approved scope. Domain Glossary §12.2 and Domain Model §21 distinguish a human-facing Business Number from technical identity. BR-SHARED-005/011 and FSPEC-SHARED-003 require a number at initial Customer Order creation and uniqueness within Company + Business Object Type. BR-SHARED-003/004/013 protect non-reuse after closure or cancellation, referenced numbers from silent change, and valid historical references. FSPEC-SALES-001 requires an initial number for an Open Customer Order. No approved source reviewed establishes a business-visible maximum.

P0.2-RC2 is an **owner-endorsed candidate**, not a binding equality/input policy. Its proposed NFC Match Key, limited Kaf/Yeh and digit mappings and preserved original Display Value are relevant to capacity analysis only. P-08 runtime-conformance direction is selected for continued design; OD-BN-01 binding approval remains pending. The existing `CustomerOrderBusinessNumber` rejects null/whitespace-only values, retains other strings and has no explicit length bound. The offline `CustomerOrderRow` serializes each UTF-16 code unit as two bytes with checked allocation; `SalesDbContext` maps Number to `varbinary(max)` without a complete scoped uniqueness constraint. Its EF write and Business Number lookup candidates remain blocked. These are implementation observations, not approved semantics or SQL runtime evidence.

## Measures that must not be conflated

| Measure | Decision or engineering concern |
| --- | --- |
| Business-visible length | A possible product rule needs an explicitly defined value, counting unit, input stage, user explanation and treatment of historical values. No such bound is selected here. |
| Raw UTF-16 code units | .NET strings use 16-bit units; a supplementary scalar uses two, and malformed surrogate units require separate input-policy treatment. A code-unit bound is not automatically a visible-character bound. |
| Unicode code points and grapheme clusters | Code-point count differs from UTF-16 units and may differ from user-perceived graphemes; combining sequences and ZWNJ can affect display and segmentation. Grapheme rules depend on a specified Unicode version and are not selected as the business counting unit. |
| Candidate NFC Match Key | Normalization can compose sequences, so original display length and resulting key length can differ. RC2's specific digit and Kaf/Yeh mappings operate on the key; do not generalize their behavior to all Unicode mappings. RC2 itself remains non-binding. |
| Serialized bytes | Byte count depends on exact representation, encoding and metadata. The present row uses two bytes per raw UTF-16 code unit, but that does not establish the future key encoding or cross-platform wire/storage format. |
| Database storage/index | A value may fit a large-value column yet not fit an index key; a scoped composite index also consumes capacity for its other key components. Column, index and transaction limits depend on the actual selected provider/design and require verification. |
| Transport and memory | Request/response framing and encodings can impose different byte limits; normalization, key construction, allocation and logging can create additional memory and processing costs. These safeguards require explicit handling and must not be disguised as a business rule. |

For illustration only, a composed character and its decomposed sequence can display similarly yet have different raw code-unit counts before NFC; no example here defines an approved limit. Raw length, displayed graphemes, key length and serialized bytes therefore cannot be substituted for one another without a defined conversion and policy.

## Owner question and options

**Question:** Should Business Numbers have an explicitly approved business-visible length bound, and what separately specified technical capacities and failure behavior must every supported path provide?

| Option | Business usability and consequences | Engineering tradeoff |
| --- | --- | --- |
| **A — explicit business bound** | An owner-approved bound with counting unit and measurement stage can give users predictable feedback and shorten references. It can also reject meaningful numbers or existing/imported values; historical compatibility and the effects on all affected object types need review. No value or unit is proposed. | A bound may make an exact scoped unique index feasible, but only if the full encoded key plus scope fits the selected database's index budget and the index's equality matches the final policy. A business character bound alone does not prove either condition. |
| **B — no new business-visible maximum** | Avoids introducing a new product limit; users may nevertheless encounter explicit technical capacity or resource failures. Interfaces must explain applicable technical failures without implying a guarantee of unbounded input. | Full-value storage remains finite, and exact lookup/uniqueness may require a more complex protocol or narrowing strategy. Long inputs can increase transaction, scanning, network, memory and log costs; limits and recovery need design and verification. |

**Recommendation, conditional:** Develop the owner-selected Option A direction by establishing realistic user/import needs, historical inventory and the OD-BN-01 equality/counting implications, then assess measured capacity, security and operational costs. Do not choose a numeric bound from an index limit. Explicitly decide unit, stage, value, scope, existing-data treatment and change control before binding approval; the alternative remains documented for review. Technical envelopes, diagnostics and operational safeguards require separate decisions.

## Physical design dependencies — candidates only

- **Exact scoped unique index:** An index must encode Company + Object Type + full effective equality key without truncation and with proven comparison semantics. A Customer Order table may make object type implicit only if the design explicitly preserves the required semantic scope. An index that cannot represent every value accepted by the chosen contract does not establish complete uniqueness.
- **Large-value column:** The present `varbinary(max)` candidate preserves sampled raw code units but does not itself implement RC2's proposed Match Key or scoped uniqueness. Large-value storage alone does not make a full-value index, exact lookup or unlimited capacity available.
- **Transactional serialization:** A non-approved candidate could serialize all relevant writers and perform a fresh exact full-value check before atomic insertion. A cooperative application lock is **not** a database uniqueness constraint; bypass controls, isolation, historical ownership and unknown commit outcomes require independent design and evidence. Long comparisons and coarse locks can increase contention.
- **Hash-assisted narrowing:** A hash can narrow a candidate set; exact full-key comparison and collision-safe atomic handling remain necessary. Equal hashes do not mean equal Business Numbers, and unequal colliding values must not be rejected as duplicates.
- **History and performance:** Any design must preserve ownership and valid historical references through closure/cancellation and govern deletion, repair, migration and all writers. Compare index cost, full-value scans, hash-bucket collisions, memory, log, throughput and contention under actual workload. Cross-platform normalization and byte representation require a versioned policy and conformance evidence; do not infer equivalence from Windows alone.

## Failure and boundary verification

An unsupported value must receive a clear, distinguishable result appropriate to the eventual contract; a technical capacity failure must not be mislabeled as a duplicate or silently converted to success. Do not silently truncate, normalize or rewrite the Display Value. Failed pre-commit work must not yield a successful creation; an uncertain commit must remain unknown until an independently approved recovery process establishes its outcome. No retry or issuer behavior is selected here.

After separate authorization and decisions, define boundary tests for raw/display, code-unit, scalar/grapheme where applicable, candidate normalized key, serialized bytes and transport/storage limits. Cover just-below/at/above each **approved or measured** boundary, Unicode composition and digit examples, malformed inputs under the final policy, exact round trip and no truncation, memory/transport failures, existing and historically retained values, duplicate races and bypass writers, rollback and uncertain commit. Verify actual SQL indexing/equality and contention only in a separately authorized disposable environment. No SQL test has been performed by this work item.

## Dependencies, sign-off and open status

OD-BN-01 must settle equality, allowed inputs, versioned normalization, cross-platform reproducibility and historical compatibility before a final key-count or exact comparison policy can be relied upon. OD-BN-03 must decide the physical uniqueness/lookup design and demonstrate its limits; OD-BN-04–07 remain independently pending for writer controls, historical ownership, issuance/recovery and SQL authorization. No decision here resolves those items.

Windows candidate golden checks passed in the previously recorded sample; Linux conformance is **UNTESTED**. **HISTORICAL COLLISION STATUS UNKNOWN.** OD-BN-01 binding approval is **PENDING**. SQL experimentation and production persistence are **NOT AUTHORIZED**.

**Owner decision (A / B / defer / other):** ____________________

**If A: bound, unit, measurement stage and scope:** ____________________

**If B: technical capacity and explicit failure policy:** ____________________

**Historical compatibility and conditions:** ____________________

**Owner / decision date:** ____________________
