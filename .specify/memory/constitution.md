<!--
Sync Impact Report
- Version change: unversioned template -> 1.0.0 (initial ratification; version retained)
- Modified principles: none; this is the initial project constitution.
- Added sections: Core Principles; Baseline Boundaries and Decision Classification;
  Delivery, Traceability, and Evidence Discipline; Governance.
- Removed sections: none.
- Ratification: Hamgam ERP Project Owner ratified v1.0.0 effective 2026-10-18;
  approval provenance is recorded in `docs/decisions/GOV-001-SDD-Foundation-Ratification.md`.
- Source-status classification: GOV-001 resolves the Domain Model v0.1 and approved
  Business Rules / Business Requirements decision-baseline authority while preserving
  the original document headers and all Proposed/Deferred content boundaries.
-->

# Hamgam ERP Constitution

## Core Principles

### I. Baseline Authority and Semantic Fidelity

`docs/baseline/` is the authoritative product and specification baseline. Work MUST
preserve its canonical vocabulary, approved business semantics, and the documented
source precedence: Product Vision, Domain Glossary, Domain Model, Business Rules,
Business Requirements, Functional Specifications, Technical Architecture, API, and UI
specifications. Business meaning takes precedence over implementation convenience.

No work item may silently introduce a business operation, lifecycle state, permission,
configuration policy, status, or scope expansion absent from an approved source. A
conflict, missing decision, or status ambiguity that blocks correct behavior MUST be
recorded for human decision; it MUST NOT be resolved by implementation inference.

Rationale: Hamgam is a standards-based ERP whose reliable cross-domain behavior
depends on one shared, stable meaning for every business concept.

### II. Domain-Aligned Modular Monolith and Exclusive Ownership

Hamgam MVP MUST be a domain-aligned Modular Monolith with explicit, directed,
cycle-free module contracts. Party owns Customer Relationship semantics; Product owns
Product and Good/Service semantics; Sales owns Customer Order, Sales Order, and
Effective Commitment; Fulfillment owns planning, execution context, Shipment, and
Delivery; Inventory owns Stock, Reservation, and physical Stock Departure. Foundation
capabilities remain minimal and MUST NOT become a shared god module.

Each module is the only writer of its logical state, even when modules share a physical
database. Cross-module SQL, repository writes, persistence dependencies, internal
repository sharing, downstream mutation of upstream-owned state, and duplication of
owner-module rules are prohibited. Cross-domain use cases MUST coordinate published
module contracts in the application layer; a coordinator owns neither independent
business state nor duplicated domain semantics. UI, public API, integrations, and
extensions MUST invoke application use cases rather than bypass module ownership.

Rationale: exclusive logical ownership protects invariants now and preserves future
module extraction without adopting premature distributed architecture.

### III. Explicit Business Facts and Semantic Separation

Material business decisions and execution facts MUST be explicit named commands with
actor/time attribution. CRUD-style creation or mutable Draft/Open maintenance MUST NOT
silently trigger irreversible business effects. A named action is logically scoped to
its natural resource; a cross-domain exception may exist only when no natural owner
exists and still MUST preserve owner semantics.

The following distinctions are non-negotiable: Request is not Acceptance or Commitment;
Acceptance is not Commitment; Commitment is not Execution; Fulfillment is not Reservation;
Reservation is not
Departure; Departure is not Shipment; Shipment is not Delivery; Delivery is not a
Delivery Document. Customer Order is not Sales Order; Business Lifecycle and Business
Status are not Workflow Lifecycle or Workflow Status; Approval is not Authorization or
a Business Action; and derived progress/read-model states are not manually writable
business facts. Skipped optional stages MUST NOT be represented by fabricated facts.

Rationale: merging these facts would produce false fulfillment, commitment, or delivery
claims and destroy trustworthy operational and management information.

### IV. Strongly Consistent, Safe Material Actions

Material business actions MUST be strongly consistent. When an action affects several
modules, the application coordinator MUST validate and change the required owner-module
state and historical effects in one atomic business result. A failed pre-commit action
MUST leave no partial downstream material fact; a technical failure MUST NOT be encoded
as a synthetic business status.

Before commit, every action MUST revalidate current authoritative facts, relevant
quantity and lifecycle constraints, Company scope, applicable configuration, approval
preconditions, inventory/reservation state, and all other applicable owner invariants.
Readiness queries are advisory only and MUST neither reserve, lock, approve, execute,
nor guarantee a later action. Material actions MUST NOT commit from a projection or
management read model alone.

At logical API boundaries, an existing version-protected target MUST receive and enforce
an expected target version; dependency revalidation remains mandatory after that check.
Every material command MUST require a scoped idempotency key: same canonical request
and key replays the recorded original outcome, while the same key with a different
request conflicts without execution. Retry after an uncertain outcome MUST reuse the
same key. Concrete tokens, transport encoding, key retention, canonicalization, and
in-progress recovery remain unresolved detailed-contract decisions.

Rationale: current facts, concurrency protection, idempotent replay, and atomicity are
all necessary to prevent duplicate or stale commitments, departures, deliveries, and
quantity violations.

### V. Historical Integrity Without Full Event Sourcing

Hamgam MUST preserve immutable material historical business facts, provenance, actor and
time attribution, stable historical references, and purpose-specific transactional
snapshots. Current operational state, historical facts, and snapshots are distinct.
Master-data, workflow, document, or configuration changes MUST NOT silently rewrite the
meaning of past commitments, execution, delivery, quantities, destination, or source
lineage. Historical context views MUST distinguish a snapshot from current master data.

Full Event Sourcing is not selected. Domain Events are business facts and are not by
themselves a requirement for event-driven architecture or external publication.
Integration/read-model publication occurs only after a committed business result; its
post-commit recovery must not silently lose a selected published event or reverse the
committed fact. The publication mechanism and delivery guarantees are unresolved.

Rationale: ERP history must remain intelligible and auditable without conflating it with
current state, technical logs, security audit records, or an unselected persistence
architecture.

### VI. Company Scope, Configuration, and Deferred Boundaries

MVP operates one Company per ERP instance. Every operational business transaction and
its referenced objects MUST remain in that instance's Company context; cross-Company
references and Company-boundary bypasses are rejected. Multi-company instance modeling
is deferred and MUST NOT be inferred from organizational structure or future vision.

Configuration is limited to explicitly approved policies. In v0.1 only CP-01 Stock
Reservation Requirement and CP-02 Workflow/Approval Preconditions are configurable;
configuration MUST be action-time evaluated where applicable, historically traceable,
non-retroactive, and unable to weaken core invariants or canonical semantics.

Explicitly deferred features and technical decisions remain unavailable until approved.
They include, among others, partial acceptance, amendment/revision, service fulfillment,
returns/reversals, detailed shipment lifecycle, detailed RBAC, multi-company instances,
and unselected language, framework, database vendor, ORM, messaging, transaction,
deployment, and localization technologies. A proposal, roadmap item, or plausible
implementation convention is not approval to add any of them.

Rationale: controlled scope and bounded configurability prevent accidental customization
of the core or conversion of a deferred decision into an irreversible product behavior.

### VII. Traceability, Tests, and Truthful Evidence

Every requirement-bearing change MUST retain traceability from BREQ and BR through
FSPEC, API and UI contracts, tests, and code. The appropriate source identifiers and
the owning module/contract MUST be visible in the design and verification artifacts.
Management aggregates and derived statuses MUST be traceable to authoritative underlying
business facts.

Material behavior requires automated positive, negative, and integration evidence
proportionate to its risk. The test suite MUST cover relevant domain invariants,
module ownership/contracts, application use cases, transactional integration, and
critical end-to-end flows; architecture tests MUST enforce practical dependency and
persistence-boundary constraints. At a minimum, affected tests MUST address relevant
historical integrity, Company scope, quantity, action-time revalidation, atomicity,
concurrency, idempotency, failure recovery, and semantic-separation risks.

No artifact, mapping, document review, or unexecuted test may be represented as a passed
implementation test. Traceability mapping, implemented behavior, and executed/passing
verification are separate states.

Rationale: a traceable, automated evidence chain is the only reliable way to preserve
business invariants as the modular ERP evolves.

### VIII. Persian RTL Experience, Locale-Independent Domain Core

The initial UI MUST be Persian and RTL, with direction-aware components and navigation.
It MUST present canonical domain distinctions, current blockers, concurrency conflicts,
unknown outcomes, historical snapshots, and authoritative versus derived/projection data
without claiming actions or facts that did not occur. Critical feedback MUST be usable by
keyboard and not depend solely on color.

The domain core MUST remain locale-independent: money, currency, quantity, UoM,
identifier, address, and time semantics MUST NOT be rewritten by Persian/Jalali display
or localized numeric presentation. Specific locale/date-time technologies, accessibility
conformance thresholds, and device support are deferred; they MUST NOT be chosen by this
constitution.

Rationale: Iran-first usability must coexist with stable business facts and an
internationalizable semantic core.

## Baseline Boundaries and Decision Classification

Approved baseline rules are binding when they are stated in an approved decision baseline
or explicitly confirmed in the baseline sources. This constitution does not alter their
source precedence, lifecycle semantics, or ownership. The approved API specification
defines logical semantics, not endpoint paths, HTTP methods, JSON fields, status codes,
or token formats; those bindings remain follow-on design work.

The Implementation Plan is a proposed delivery roadmap, not a source of new business
rules. Its slice order, checkpoints, Definition of Ready/Done, ADR names, backlog,
coverage-matrix tooling, and delivery process are engineering conventions only until
explicitly approved. They may guide planning but MUST NOT be cited as authority to change
business semantics, architecture commitments, scope, permissions, configuration, or
technology selections.

`docs/decisions/GOV-001-SDD-Foundation-Ratification.md` is the controlling governance
record for source-status classification. The nine `docs/baseline/` documents are the
controlled specification source set and retain their documented precedence. Domain
Model v0.1 is approved as the semantic baseline for the current MVP only within its
explicitly scoped, non-deferred decisions. The approved Business Rules and Business
Requirements decision baselines bind to their approved extent; the containing
documents' `Draft for Review` labels remain accurate publication metadata and do not
automatically approve unconfirmed prose. Proposed, Deferred, unconfirmed draft,
candidate, and future-scope content remains non-binding unless specifically approved
by the responsible project authority. Original baseline headers and business
semantics are unchanged by GOV-001.

## Delivery, Traceability, and Evidence Discipline

Before design or implementation, work MUST identify the relevant baseline source sections
and record the source-to-code/test path. Any unresolved business, contract, or
architecture decision MUST be raised with a decision proposal and impact, rather than
filled by a framework, persistence, UI, or infrastructure choice.

Detailed implementation may select a technology only through an explicitly accepted
detailed decision consistent with this constitution and the approved architecture. The
current technology preferences—ASP.NET Core/C#, SQL Server, and GitHub Spec Kit—are
preferences, not ratified selections. Production, deployment, performance, availability,
security/RBAC, and physical API-binding claims require their respective accepted decisions
and executed evidence.

## Governance

This constitution governs project planning, specifications, design, implementation,
tests, reviews, and release claims. It supersedes lower-level practices when they
conflict, but it does not amend an approved baseline business rule. Reviewers MUST reject
changes that bypass module ownership, invent deferred behavior, weaken an invariant,
erase historical meaning, misstate verification evidence, or omit required traceability.

Amendments require: a written rationale; identified baseline sources and impact; explicit
approval by the responsible project authority; updates to affected traceability and
verification expectations; and a semantic version change. MAJOR changes remove or
incompatibly redefine a principle; MINOR changes add a principle or materially expand
binding guidance; PATCH changes clarify wording without changing governance meaning.
Every material work item and review MUST assess compliance with the applicable principles.

Open decisions remain open unless recorded as accepted in their owning source. This
constitution may govern how they are resolved but MUST NOT select them by implication.

**Version**: 1.0.0 | **Ratified**: 2026-10-18 | **Ratified by**: Hamgam ERP Project Owner | **Ratification record**: `docs/decisions/GOV-001-SDD-Foundation-Ratification.md` | **Last Amended**: 2026-10-18
