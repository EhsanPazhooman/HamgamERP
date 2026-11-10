# G07-OD-BN-03 — Unicode version and historical readiness

**Status: TECHNICAL READINESS ASSESSMENT — BINDING POLICY APPROVAL PENDING.** This analysis does not approve a policy, select a production design, authorize SQL, or establish that any historical data exists or is absent.

**Owner-selected P-08 direction:** Option A — Versioned Policy with Runtime Conformance Verification — Selected for continued design only. This is a candidate operational design, not an implemented production safety control and not binding OD-BN-01 approval. After final policy approval the combined policy requires its own immutable identifier; Unicode normalization data and algorithm dependencies, project mappings, allowed inputs and contextual ZWNJ rules require explicit versioning. A conformance suite must be defined from approved Golden Test Vectors, with target runtimes and globalization environments enumerated and verified. A nonconforming environment must not be authorized to process production numbers. Policy upgrades require historical collision and compatibility review. Exact Unicode versions, runtime versions, deployment matrix and artifact hashes have not been selected or verified. Historical collision status is UNKNOWN: no complete authoritative inventory has been verified. SQL and production are not authorized.

## 1. Source and version inventory

| Source | Status and relevant observation |
| --- | --- |
| `AGENTS.md`, `.specify/memory/constitution.md`, `docs/decisions/GOV-001-SDD-Foundation-Ratification.md` | Approved authority is limited to explicitly approved or confirmed scope; candidates are not binding. Module ownership and historical integrity apply. |
| Domain Model §21; BR-SHARED-003/004/005/011/013; FSPEC-SHARED-003 and FSPEC-SALES-001 | Numbers are distinct from technical identity, required on initial Customer Order creation and unique within Company + Business Object Type. Referenced values must not silently change; closure/cancellation does not permit reuse or invalidate valid historical references. |
| `owner-decision-request.md` | OD-BN-01 through OD-BN-07 remain pending, with blank owner and date fields. The owner endorsed a direction for a signable draft, not binding approval. |
| [P0.2-RC1 appendix](policy-appendix-p02-rc1.md) | Owner-endorsed sign-off draft, SHA-256 `B10AE5D70F1AC9D60A7620914458F97531183C8EC9DE44B398178FDE97E106D5`; not a final immutable policy identifier. Unicode data and historical compatibility remain unresolved. |
| G07-SPIKE-01/02 evidence | Provider-free feasibility and a deterministic test model; neither establishes SQL concurrency, durable ownership, or approved equality. Option B remains unapproved. |
| `CustomerOrderBusinessNumber`, `CustomerOrderRow` at HEAD `21453d61f9aabdd6cd5325abe0364635db75e6c5` | Current value rejects null/whitespace-only and otherwise retains the string; record equality uses current .NET string equality. The row preserves UTF-16 code units in bytes, including unpaired surrogates. These observations are not P0.2-RC1 validation or an approved business equality policy. |

The draft proposes raw whitelist validation, NFC, limited ASCII case conversion, Kaf/Yeh and three-digit-script mapping in a separate Match Key, contextual ZWNJ retained in equality, original Display Value preservation and Company/type scope. Its candidate validation rejects malformed UTF-16; that differs from the current row's lossless code-unit encoding. The existing code does not implement the draft.

## 2. Reproducibility alternatives and version inventory

The following require separately recorded identifiers and authoritative artifacts, not a single runtime label:

1. **Normalization data:** exact Unicode data version, distribution and integrity hashes; specify how unassigned or newly assigned characters are treated.
2. **Normalization algorithm:** NFC algorithm specification/conformance version, implementation identity, source or binary hash, build dependencies and error behavior. Unicode normalization stability does not itself establish that every runtime/globalization configuration implements this complete project policy identically.
3. **Project mappings:** version and exact table for ASCII A–Z, Kaf, Yeh and digit mappings, including what remains unmapped.
4. **Validation rules:** independently version the raw and post-NFC allowed sets, combining-mark exceptions, UTF-16 validity, space/separator and contextual ZWNJ rules, and their execution order.
5. **Combined policy identifier:** an immutable identifier binding all above artifacts, supported execution environment, vector set and expected outputs. A new implementation must not silently reuse it for changed behavior. `P0.2-RC1` is a draft label, not a pinned production policy.

| Candidate approach | Strengths | Costs and unresolved verification |
| --- | --- | --- |
| Frozen implementation with pinned normalization data and project tables | Reproducible artifact can be retained for old policy versions, independent of future platform defaults. | Requires maintained, reviewable and licensed data/implementation artifacts, security updates, conformance evidence, supported platforms and a deliberate upgrade process. Freezing alone does not prove correctness. |
| Runtime normalization with controlled environment and verification | Uses platform support and can reduce implementation maintenance. | Runtime version alone does not pin OS, globalization mode, ICU/NLS or available normalization data. Record actual provider/data where determinable, deployment image/OS and .NET versions, configuration and hashes; verify all supported environments and fail closed when the approved profile cannot be established. A finite vector suite cannot prove equality for every allowed input. |

Both approaches need cross-OS and globalization-mode conformance tests, independent expected code-point outputs, reproducible builds, restart/upgrade checks, and a controlled old/new policy compatibility assessment. A future policy migration needs versioned evaluation, collision and invalid-value inventory, owner-approved resolution, rollback/recovery planning and no silent rewriting. The owner selected the runtime-conformance direction for continued design only; no Unicode version is pinned by current evidence.

## 3. Review of candidate TV-01 through TV-50

All 50 table IDs occur exactly once. The appendix specifies that `\uXXXX` in vectors denotes an actual code point (or UTF-16 code unit for malformed-surrogate cases), not literal backslash text; a future machine-readable fixture must explicitly encode this distinction. No vector was executed in this documentation review.

| Vector group | Review against draft rules |
| --- | --- |
| TV-01–03, 10–11 | ASCII case, distinct digits, internal separators and single internal space align with the described candidate. |
| TV-04–05 | Proposed raw combining-mark exceptions and NFC composition align, conditional on a specified, verified normalization implementation and data. |
| TV-06–09, 43–46 | Kaf/Yeh and digit-script mappings and deliberately unmapped `U+0649` are consistent with the candidate; equality concerns Match Keys, not rewritten display values. |
| TV-12–24, 26–28 | Invalid examples are consistent with draft guards, including invalid surrogates, controls and raw whitelist restrictions. |
| TV-29–32, 47–49 | Scope and historical non-reuse examples are consistent as proposed expectations; TV-49 explicitly describes an unverified concurrency requirement, not a test pass or SQL proof. |
| TV-33–42, 50 | ZWNJ placement and retention expectations are consistent with the candidate; the between-two-letters rule is technical and does not establish linguistic correctness. |

**Confirmed explanation ambiguities, with proposed corrections for a future separately authorized appendix revision:**

- **TV-25:** The shown raw `U+0301` is outside B1's raw whitelist, so the prescribed rejection occurs before NFC. Replace the explanation that focuses on the post-NFC outcome with “rejected by raw whitelist before NFC”; the INVALID result need not change.
- **TV-27:** Fullwidth `U+FF21` is rejected by the raw whitelist before any normalization. “NFKC is not applied” is true but does not identify the decisive guard. State both, with raw rejection first; retain INVALID.
- **TV-50:** A contains Persian Yeh `U+06CC` plus the escaped ZWNJ notation; B contains Arabic Yeh `U+064A` plus an actual `U+200C`. The EQUAL result depends on both the Yeh mapping and identical ZWNJ code point, so its explanation attributing equality only to escape versus actual code point is incomplete. State both dependencies, or change one input in a separately approved vector revision to isolate escape notation.

The table's proposed outputs do not assert that the candidate is implemented or verified. Before binding approval, review exact scalar/code-unit sequences and expected Match Key sequences in an immutable machine-readable fixture, including literal backslashes, Display Value preservation, malformed input, boundary combinations and concurrent ownership as separate integration scenarios.

## 4. Historical compatibility — non-destructive assessment proposal

**HISTORICAL COLLISION STATUS UNKNOWN.** Repository source and provider-free evidence do not establish an authoritative production or legacy data inventory, existence of a production database, or absence of records. No external data was accessed.

Only after separate authorization and an agreed read-only access, privacy and consistency plan:

1. Identify all authoritative owner stores and retained, archived or imported number-ownership sources, coverage periods and Company/object-type boundaries. Record inaccessible, missing or uncertain sources and legacy policy versions. Capture provenance and a consistent assessment point under an explicitly chosen method.
2. Read without mutation. Preserve exact existing Display Value, technical owner identity, Company, object type, lifecycle/retention state and source provenance. Include closed, cancelled and other historically retained ownership; do not infer that absent current rows mean absent historical ownership.
3. Evaluate each value using an identified, reproducibly verified candidate policy version. Report invalid legacy values and evaluation errors separately; do not generate a valid Match Key for invalid input.
4. Group valid records by exact Company + Business Object Type + candidate Match Key; identify groups with multiple distinct owners, while distinguishing repeated references to the same owner from multiple ownership. Record source identities and original values without exposing them beyond authorized reviewers.
5. Produce a read-only collision, invalid-value and incomplete-inventory report. Never auto-rename, merge, discard or rewrite values. Every collision and invalid legacy case requires an explicit owner-approved disposition and independently authorized execution plan.

A defensible “no historical collisions detected” statement requires an authorized assessment with a complete, reconciled inventory of relevant authoritative and retained sources, a defined consistent cut and scope, demonstrably reproducible policy and full-key comparison, no unresolved extraction/evaluation failures or unknown relevant ownership, and reviewed evidence showing zero multi-owner groups. It applies only to the covered data, policy and assessment point; any incomplete coverage or unknown legacy ownership prevents an unqualified claim.

## 5. Owner choices, dependencies and recommendation

**P-08 direction and remaining choices:** The Owner selected P-08 Option A — Versioned Policy with Runtime Conformance Verification — for continued design only. This selection does not constitute binding OD-BN-01 approval. Exact Unicode and globalization versions, policy artifact identifiers, the verified runtime deployment matrix, and operational conformance controls remain pending. Select normalization data and algorithm/implementation provenance; versions and hashes for mapping and validation tables; an immutable combined policy ID and vector fixture; supported environments and verification criteria; and how upgrades, legacy versions, invalid values and historical collisions will be assessed and resolved. Decide the explicitly drafted ZWNJ semantics and exact policy scope as part of final review.

**Prerequisites for binding OD-BN-01:** final reviewed equality and input text and corrected vector explanations; selected and reproducibly verified versioned artifacts; owner-reviewed historical inventory/compatibility evidence or an explicit, authorized treatment of unresolved legacy risks; and explicit governance decision with owner, date, scope and conditions. This document is neither that decision nor implementation authorization.

**Effects on other pending decisions:** OD-BN-02 must assess encoded and canonical-key capacity separately from any business length policy. OD-BN-03 must enforce and look up the chosen exact Match Key without treating a hash as equality. OD-BN-04 must govern all writers and policy-version transitions. OD-BN-05 must preserve ownership and references across history and migration. OD-BN-06 must coordinate issuance and unknown-outcome recovery with the selected policy without inventing retries. OD-BN-07 remains a separate authorization for disposable SQL verification, including versioned exact comparisons, collisions, concurrency, isolation and bypass. No one decision automatically approves another.

**Recommendation:** Develop the owner-selected runtime-conformance direction into a reviewable immutable policy specification, then separately authorize a non-destructive historical inventory and compatibility assessment before a binding rollout decision. A frozen implementation offers stronger artifact control at maintenance cost; the selected-for-design runtime direction requires environment and upgrade controls. No SQL experiment or production persistence is authorized.
