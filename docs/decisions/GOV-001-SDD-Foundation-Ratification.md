# GOV-001 — SDD Foundation Governance Ratification

**Decision status:** Approved by the Hamgam ERP Project Owner  
**Effective date:** 2026-10-18  
**Approving authority:** Hamgam ERP Project Owner  
**Approval provenance:** Explicit Project Owner authorization in the project conversation dated 2026-10-18, transcribed here. This is a repository record of that approval; it is not a cryptographic signature or an external issue approval.

The Product Owner later authorized routine technical evolution and corresponding updates to living specifications. [GOV-002](GOV-002-Evolutionary-Development.md)

## Decision

### 1. Controlled sources and authority classification

The existing nine documents in `docs/baseline/` are accepted as Hamgam ERP’s controlled product and specification source set. Their documented source precedence remains:

`Product Vision → Domain Glossary → Domain Model → Business Rules → Business Requirements → Functional Specifications → Technical Architecture → API → UI`

For the current MVP, Domain Model v0.1 is approved as the semantic baseline within its explicitly scoped, non-deferred decisions. The previously approved Business Rules and Business Requirements decision baselines are binding to their approved extent.

Approval of a decision baseline is distinct from approval, issuance, or publication status of the document containing or describing it. The original `Proposed for Approval` Domain Model header and `Draft for Review` Business Rules and Business Requirements headers remain unchanged as historical/document-publication metadata. They do not negate the Project Owner’s decision in this record, and they do not cause every passage in those documents to become approved.

Only decisions explicitly approved in the relevant decision baseline and content explicitly confirmed within its stated scope are binding. Proposed, Deferred, unconfirmed draft, candidate, and future-scope content remains non-binding unless the Project Owner or responsible project authority explicitly approves that specific content. Such approval must be recorded. No content may be promoted through filename, downstream citation, roadmap sequencing, or implementation convention alone.

This decision records authority classification only. It does not revise the source hierarchy, add a business operation or lifecycle state, relax an invariant, broaden MVP scope, or alter any baseline business semantics or architecture.

### 2. Constitution ratification

The Hamgam ERP Constitution version 1.0.0, as reviewed in `.specify/memory/constitution.md`, is ratified as project development governance effective 2026-10-18 by the Hamgam ERP Project Owner. Its semantic and architectural principles remain intact. The initial ratification retains version 1.0.0.

Ratification does not select any open engineering choice. In particular, ORM, frontend technology, authentication/authorization implementation, physical API binding, deployment, database implementation details, messaging, or other unselected technologies remain open until approved in their proper decision records. It also does not approve deferred business features.

### 3. `AGENTS.md` authority rule

`AGENTS.md` shall identify `docs/baseline/` as the controlled source set, state the approved precedence, distinguish decision approval from containing-document publication status, enforce the classification above, and prohibit automatic promotion of unapproved or deferred content. `docs/planning/Implementation_Plan_v0.1.md` remains a proposed roadmap and is not authority for new business rules.

## Scope and exceptions

This decision applies to SDD planning, specifications, design, implementation, review, and release claims for the current Hamgam ERP MVP. It reconciles the historical status labels without editing the nine baseline files. It does not:

- approve unconfirmed draft prose, Proposed or Deferred content, or future-scope material;
- alter any approved business rule, domain meaning, module boundary, or architecture decision;
- turn an issued specification into evidence of implemented or tested software;
- select ORM, frontend, authentication, physical API, deployment, or other open engineering decisions;
- approve feature specifications, ADRs, code, tests, or application scaffolding.

If a future content-level conflict cannot be resolved by the approved precedence and this classification, record the exact passages and seek a specific Project Owner decision before relying on the disputed content.

## Source references

- `AGENTS.md` — “Authoritative Sources” and Working Rules 1–12.
- `.specify/memory/constitution.md` — Principle I; “Baseline Boundaries and Decision Classification”; “Governance”; ratification metadata.
- `docs/planning/SDD_Foundation_Audit.md` — findings on source authority, constitution governance, and deferred/open engineering gates.
- `docs/planning/G00_Remediation_Proposal.md` — §1 source-authority matrix; §§2, 6, and 7 proposed governance, ratification, and `AGENTS.md` wording.
- `docs/baseline/Product_Vision.md` — header, §23, and final Decision Baseline / Approval State.
- `docs/baseline/Domain_Glossary.md` — header; §§14–15; §16 Approval State and Decision Baseline.
- `docs/baseline/Domain_Model.md` — header and §§1, 31–32, including its explicit candidate/proposed status and “if approved” language.
- `docs/baseline/Business_Rules.md` — header and §36 Approval State.
- `docs/baseline/Business_Requirements.md` — header and final Decision Summary / Approval State.
- `docs/baseline/Hamgam_ERP_Functional_Specifications_v0.1.md` — header and §§2, 11; FSD-D001…FSD-D092 and the stated 98/98 BREQ mapping.
- `docs/baseline/Technical_Architecture.md` — header and §§1, 33–34; Approved status and TAD-D001…TAD-D040.
- `docs/baseline/Hamgam_ERP_API_Specifications_v0.1_Approved.md` — header, §§1, 14–15, 18; approved semantic contract and its physical-binding limits.
- `docs/baseline/Hamgam_ERP_UI_Specifications_v0.1.md` — header and §§1, 24–26; issued specification, approved UI decisions, and pending implementation/validation.
- `docs/planning/Implementation_Plan_v0.1.md` — §§2, 5–6; proposed roadmap, explicit open gates, and non-approval of deferred items.

## Consequences

1. Update `AGENTS.md` and the constitution’s status-classification text to reference this decision; preserve all nine source files unchanged.
2. Retain constitution version 1.0.0 and record the actual ratification date, authority, and this decision path. The clarification and ratification metadata are recorded as of the effective date; no principle text is amended.
3. Treat approved decisions and confirmed content according to their scope and source precedence. Preserve explicit Proposed/Deferred classifications and all open engineering gates.
4. Maintain traceability from requirements and approved decisions into future specs, tests, and implementation. Do not treat a mapping as implementation or test evidence.
5. Revisit this decision only through a separately recorded governance decision; any change to principles continues to follow the constitution’s amendment and versioning rules.

## Approval record

| Field | Record |
|---|---|
| Decision | Approved |
| Authority | Hamgam ERP Project Owner |
| Effective date | 2026-10-18 |
| Provenance | Explicit Project Owner authorization in the project conversation dated 2026-10-18; transcribed in this repository decision record |
| Signature / external issue | None claimed |
