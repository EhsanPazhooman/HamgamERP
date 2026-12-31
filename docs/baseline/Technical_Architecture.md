**Hamgam ERP — Technical Architecture v0.1**

**Status:** Approved  
**Architecture Discovery:** Complete  
**Decision Baseline:** Approved  
**Architecture Decisions:** TAD-D001 … TAD-D040  
**Functional Specification Coverage:** 58 / 58  
**Blocking Architecture Gaps:** None identified

**1\. Document Purpose**

این سند معماری فنی سطح‌بالای **Hamgam ERP v0.1** را تعریف می‌کند.

هدف آن تعیین موارد زیر است:

- Architectural Style
- System and Module boundaries
- dependency rules
- data ownership
- transaction and consistency model
- Historical Integrity architecture
- cross-domain coordination
- Workflow / Approval boundaries
- Configuration architecture
- Document / Identification architecture
- API / Integration / Eventing architecture
- Reporting and Read Models
- Security boundary
- Observability / Auditability
- Localization / Internationalization
- Extension architecture
- deployment-neutral constraints
- failure handling
- testing architecture
- technical constraints and Deferred decisions

این سند وارد Database Schema، ORM model، API endpoint design، framework classes، UI design یا infrastructure provisioning نمی‌شود.

**2\. Source Documents & Authority**

معماری بر اساس سلسله‌مراتب زیر تعریف شده است:

1. **Product Vision**
2. **Domain Glossary**
3. **Domain Model**
4. **Business Rules**
5. **Business Requirements**
6. **Functional Specifications**
7. **Approved Technical Architecture Decisions**

Architecture حق تغییر Business Semantics اسناد بالادستی را ندارد.

در صورت conflict میان Architecture و Business Semantics، Architecture باید اصلاح شود.

Product Model رسمی Hamgam:

**Standard Shared Core + Optional Modules + Separate Extension Layer**

است.

**3\. Architecture Goals**

معماری v0.1 باید:

- MVP فعلی Customer Order → Delivery را end-to-end پشتیبانی کند؛
- Core semantics را از implementation technology مستقل نگه دارد؛
- Historical Integrity را تضمین کند؛
- coupling میان Domainها را کنترل کند؛
- strong transactional consistency لازم را فراهم کند؛
- growth آینده ERP را بدون ایجاد premature distributed architecture ممکن کند؛
- Integration و Extension را first-class نگه دارد؛
- Core Pollution را محدود کند؛
- testing و architectural enforcement را ممکن کند؛
- Deployment Model را بدون Requirement قطعی hard-code نکند.

**4\. Scope & Non-Scope**

**4.1 Architecture Scope**

Architecture v0.1 شامل:

- Party
- Product
- Sales
- Fulfillment
- Inventory
- Shipment capability
- Delivery capability
- Foundation capabilities
- Workflow / Approval
- Configuration
- Documents
- Identification
- API / Integration
- Read Models
- Security boundary
- Observability
- Extension boundary

است.

**4.2 Functional Deferred Scope**

معماری رفتار موارد زیر را تعریف نمی‌کند:

- Partial Customer Order Acceptance
- Sales Order Amendment / Revision
- Variant
- Product Composition
- Service Fulfillment / Completion
- Available Stock formula
- Location-level Reservation / Execution
- detailed Stock Movement taxonomy
- Stock correction / reversal
- detailed Shipment lifecycle
- Delivery Attempts
- Returns
- Delivery reversal / correction
- Receiver Authorization
- UoM Conversion
- Multi-currency Sales Order
- detailed RBAC
- Business Number generation / formatting
- detailed Workflow transitions
- Multi-company ERP Instance
- Procurement
- Manufacturing
- Finance / Accounting effects

Functional Specification همین موارد را Deferred نگه داشته است.

Architecture فقط باید future extensibility آنها را تخریب نکند.

**5\. Architecture Drivers**

مهم‌ترین Architecture Drivers عبارت‌اند از:

- **Historical Integrity**
- **Transactional Consistency**
- **Semantic Separation**
- **Module Ownership**
- **Maintainability**
- **Evolvability**
- **Integration Capability**
- **Extensibility**
- **Testability**
- **Traceability**
- **Deployment Neutrality**

Domain Model صریحاً Business Lifecycle را مستقل از Workflow، Domain Event را مستقل از Event-driven Architecture و Historical Fact را مستقل از تغییرات Master Data تعریف می‌کند.

**6\. Quality Attributes**

**6.1 Highest-priority attributes**

**Historical Integrity**  
گذشته کسب‌وکار باید مستقل از تغییرات بعدی قابل بازسازی باشد.

**Transactional Consistency**  
Material Business Actions نباید partial business facts ایجاد کنند.

**Maintainability & Modularity**  
Domain ownership و dependency boundaries باید روشن و enforceable باشند.

**Evolvability**  
معماری نباید future module extraction یا extension را بی‌دلیل دشوار کند.

**Testability**  
Business invariants، module contracts و transaction boundaries باید independently testable باشند.

**6.2 Additional attributes**

- Reliability
- Security
- Observability
- Deployability
- Extensibility
- Integration capability
- Localization / Internationalization
- Performance
- Scalability

برای Performance، Availability یا Scale هیچ target عددی بدون NFR مستقل تعیین نمی‌شود. Product Vision نیز این targets را Deferred نگه داشته است.

**7\. Architecture Principles**

معماری باید اصول زیر را حفظ کند:

Business Lifecycle ≠ Workflow

Business Status ≠ Workflow Status

Workflow ≠ Approval

Approval ≠ Authorization

Approval ≠ Business Action

Party ≠ Customer

Customer Order ≠ Sales Order

Request ≠ Acceptance ≠ Commitment

Commitment ≠ Execution

Fulfillment ≠ Stock Reservation

Stock Reservation ≠ Stock Departure

Stock Departure ≠ Shipment

Shipment ≠ Delivery

Delivery ≠ Delivery Document

Document ≠ Business Transaction

Identifier ≠ Business Number

Historical Fact ≠ Current Master Data

Read Model ≠ Source of Business Truth

Domain Event ≠ Integration Event

Extension ≠ Core Modification

همچنین:

- business meaning بر persistence مقدم است؛
- configuration حق شکستن Core Invariant را ندارد؛
- Module boundary حق semantic ownership را تغییر نمی‌دهد؛
- technical failure نباید Business Fact مصنوعی ایجاد کند.

**8\. Architectural Style**

**Primary Style: Domain-aligned Modular Monolith**

Hamgam v0.1 یک application واحد با Moduleهای دارای boundary روشن است.

ویژگی‌ها:

- یک deployment مستقل برای هر Domain الزامی نیست؛
- modules دارای ownership و contracts مستقل‌اند؛
- direct access به internals Module دیگر ممنوع است؛
- extraction آینده یک Module به Service مستقل باید ممکن بماند؛
- distributed architecture بدون requirement واقعی وارد MVP نمی‌شود.

Microservices و Service-per-Domain معماری پیش‌فرض MVP نیستند.

**9\. System Context**

سطح‌بالای سیستم:

Users / UI

External Systems

Extensions

│

▼

API / Adapter Boundary

│

▼

Application Use Cases

│

▼

Business Modules + Foundation Capabilities

│

├── Operational Persistence

├── Historical Facts / Snapshots

├── Post-commit Events

└── Read Models / Integrations

UI، Public API و Integrations business logic مستقل ندارند و از Application Use Cases استفاده می‌کنند.

**10\. High-level System Decomposition**

**Business Modules**

- **Party**
- **Product**
- **Sales**
- **Fulfillment**
- **Inventory**

Shipment و Delivery در v0.1 capabilityهای semantic مستقل داخل **Fulfillment Module** هستند.

Domain Model نیز مسئولیت‌های Sales، Fulfillment و Inventory را جدا تعریف می‌کند و Shipment/Delivery را در Fulfillment boundary فعلی قرار می‌دهد.

**Foundation Capabilities**

- Enterprise / Company Context
- Identification
- Reference / Shared Value Foundation
- Configuration
- Workflow / Approval
- Document Infrastructure
- Security / Identity Boundary

Foundation capabilities به Shared God Module تبدیل نمی‌شوند.

**11\. Module Architecture**

**11.1 Party**

مالک:

- Party-related semantics
- Customer Relationship
- lifecycle و eligibility مربوط به Customer Relationship

**11.2 Product**

مالک:

- Product
- Good / Service distinction
- Product identity/context required by downstream domains

**11.3 Sales**

مالک:

- Customer Order
- Customer Order Decision
- Sales Order
- Effective Sales Commitment
- commitment lifecycle
- termination / cancellation / closure semantics
- committed context

**11.4 Fulfillment**

مالک:

- Fulfillment planning
- Fulfillment execution context
- warehouse assignment at fulfillment level
- destination context
- Shipment capability
- Delivery capability
- fulfillment progress

**11.5 Inventory**

مالک:

- Stock
- Reservation
- physical Stock Departure
- inventory-related consistency rules

هر Module تنها writer state خودش است.

**12\. Dependency Rules**

Dependency graph باید:

- explicit باشد؛
- directed باشد؛
- cycle-free باشد.

Starting conceptual direction:

Party ─────┐

Product ───┼──> Sales ──> Fulfillment

│ │

└────────────────> Inventory

Foundation contracts توسط Moduleها مصرف می‌شوند.

Rules:

- no circular dependencies؛
- no direct persistence dependency across Modules؛
- no duplication of owner Module business rules؛
- no internal repository sharing؛
- no downstream mutation of upstream-owned state؛
- cross-domain interaction فقط از طریق published internal contracts.

Architecture Tests باید این constraints را تا حد عملی enforce کنند.

**13\. Shared Core Architecture**

Shared Kernel عمداً minimal است.

کاندیدهای Shared Kernel:

- Company Context
- base identity primitives
- Quantity
- Monetary Amount
- Address
- common attribution/time primitives
- basic identification contracts

موارد زیر Shared Kernel نیستند:

- Sales lifecycle
- Fulfillment lifecycle
- Inventory policies
- Customer eligibility rules
- Delivery lifecycle
- generic global Business Status
- Workflow-owned business state

هدف جلوگیری از **Core Pollution** و ایجاد God Core است.

**14\. Domain / Application / Infrastructure Responsibilities**

**Domain Layer**

مسئول:

- Business invariants
- lifecycle semantics
- business decisions
- Business Facts
- domain-owned policies and calculations

**Application Layer**

مسئول:

- Use Cases
- cross-module orchestration
- Unit of Work coordination
- invoking owner Modules
- composing results
- authorization/workflow prerequisite integration

Application Coordinator business semantics را own نمی‌کند.

**Infrastructure Layer**

مسئول implementation concerns مانند:

- persistence
- messaging
- external transports
- technical logging
- integration adapters

است.

Infrastructure نباید Domain semantics را تعریف کند.

**15\. Data Ownership**

اصل:

**Exclusive Logical Module Ownership**

حتی اگر Physical Database مشترک باشد:

- هر Module logical persistence namespace خودش را owns می‌کند؛
- فقط owner Module اجازه write دارد؛
- migration/evolution boundary باید قابل تشخیص باشد؛
- cross-module SQL/repository write ممنوع است.

Shared physical database به معنی Shared Data Model نیست.

Aggregate consistency candidates در Domain Model نیز boundaries مجزا برای Customer Order، Sales Order و Fulfillment تعیین کرده‌اند.

**16\. Transaction & Consistency Model**

Material Business Actions به‌صورت پیش‌فرض **strongly consistent** هستند.

اگر یک Action برای حفظ Business Invariant نیازمند چند Module باشد:

Application Coordinator

│

├── Module A validation/change

├── Module B validation/change

└── Module C validation/change

│

▼

Atomic Commit

Transaction boundary از Business Requirement مشتق می‌شود، نه تعداد Moduleها.

**Action-time Revalidation**

Readiness قبلی guarantee نیست.

قبل از commit:

- current facts
- applicable configuration
- approval prerequisites
- quantities
- stock/reservation state
- lifecycle constraints

دوباره validate می‌شوند.

FSPEC-XDOM-001 نیز current-fact revalidation و نبود partial downstream fact را الزام می‌کند.

**17\. Historical Data Architecture**

Hamgam از **Full Event Sourcing** استفاده نمی‌کند.

مدل:

Current Operational State

-

Immutable Historical Business Facts

-

Purpose-specific Transactional Snapshots

Material history شامل، در صورت applicability:

- Customer Order Decisions
- Effective Commitment
- committed Customer/Product context
- Fulfillment execution facts
- Stock Departure
- destination snapshot
- Shipment fact
- Successful Delivery
- Explicit Termination
- Business Number provenance

است.

Historical Facts نباید با تغییر Master Data overwrite شوند.

Snapshot:

- cache نیست؛
- clone کامل object graph نیست؛
- فقط material historical context را freeze می‌کند.

**18\. Cross-domain Coordination**

Cross-domain actions توسط **Application-level Use-case Coordinator** مدیریت می‌شوند.

Coordinator:

- contracts Moduleها را صدا می‌زند؛
- transaction را coordinate می‌کند؛
- result را compose می‌کند؛
- business state مستقل ندارد؛
- Ruleهای Domain را duplicate نمی‌کند؛
- Workflow Engine نیست.

هر invariant توسط owner Module evaluate می‌شود.

برای نمونه Stock Departure ممکن است نیازمند:

- Fulfillment eligibility
- current CP-01 configuration
- Inventory availability
- reservation consistency

باشد؛ ولی semantics هر بخش نزد owner خودش باقی می‌ماند.

**19\. Workflow & Approval Architecture**

Workflow / Approval یک Foundation Capability مستقل است.

Workflow:

- Business Lifecycle نیست؛
- Business Status را تعیین نمی‌کند؛
- Business Fact ایجاد نمی‌کند.

Approval:

- Authorization نیست؛
- Business Action نیست؛
- Effective Commitment نیست.

Approval Decision به:

Business Object

\+ Business Action

\+ Material Context

\+ Actor

\+ Decision

\+ Decision Time

متصل است.

Material Context change می‌تواند Approval را برای Action جدید stale کند ولی Approval Fact تاریخی تغییر نمی‌کند.

Business Rules نیز Workflow/Approval را prerequisite می‌دانند و rollback خودکار Business Facts را ممنوع می‌کنند.

**20\. Configuration Architecture**

Configuration بر پایه **Explicit Typed Business Policies** است.

در v0.1 فقط:

- **CP-01 — Stock Reservation Requirement**
- **CP-02 — Workflow / Approval Preconditions**

قابل Configuration هستند.

هر Policy:

- Company-scoped است؛
- semantics مشخص دارد؛
- current value دارد؛
- history دارد؛
- در action time evaluate می‌شود؛
- Core Invariant را override نمی‌کند.

Generic arbitrary scripting یا unlimited key/value customization بخشی از معماری نیست.

**21\. Document & Identification Architecture**

**21.1 Documents**

Business semantics یک Document متعلق به Domain مرتبط است.

مثلاً:

**Fulfillment / Delivery capability**

مالک رابطه semantic:

Successful Delivery ↔ Delivery Document

The FUL-10 workspace composes inventory departures, the protected destination, Sales commitment effects and Fulfillment history as an advisory read. The Fulfillment owner remains responsible for the atomic material result and actor-scoped replay and closure evidence. [FUL-10 Successful Delivery Workspace](../decisions/FUL-10-Successful-Delivery-Workspace.md)

The FUL-10 workspace composes inventory departures, the protected destination, Sales commitment effects and Fulfillment history as an advisory read. The Fulfillment owner remains responsible for the atomic material result and actor-scoped replay and closure evidence. [FUL-10 Successful Delivery Workspace](../decisions/FUL-10-Successful-Delivery-Workspace.md)

است.

Document Foundation فقط common infrastructure و contracts را ارائه می‌دهد.

اصل:

**Document ≠ Business Transaction**

**21.2 Internal Identifier**

برای stable technical object identity استفاده می‌شود.

**21.3 Business Number**

Operational human-facing reference است.

قواعد:

Uniqueness = Company + Business Object Type

No reuse

Historical continuity

Business Number ≠ Identifier

حداقل Customer Order، Sales Order، Fulfillment و Delivery Document در v0.1 Business Number دارند.

Generation/formatting algorithm Deferred است.

**22\. API & Integration Architecture**

Public API یک **adapter over Application Layer** است.

API:

- Use Case را invoke می‌کند؛
- Domain internals را expose نمی‌کند؛
- persistence model را contract نمی‌کند؛
- همان Business Rules UI را طی می‌کند.

اصل:

Different Entry Point

≠

Different Business Logic

Published API contracts باید controlled و compatibility-aware evolve شوند.

Product Vision نیز Public API، SDK، Extension Mechanism و Integration Framework را جهت‌های رسمی محصول می‌داند.

**23\. Eventing / Messaging Strategy**

دو مفهوم مستقل:

**Domain Event**

یک internal Business Fact / Domain concept.

**Integration Event**

یک explicitly published external contract.

هر Domain Event الزاماً publish نمی‌شود.

Material Business Action ابتدا commit می‌شود.

سپس:

Committed Business Fact

↓

Durable Post-commit Publication Boundary

↓

Integration Events / Read Models / Subscribers

Publication نباید بین commit و delivery به‌صورت silent از دست برود.

اما implementation mechanism مانند:

- Outbox
- Message Broker
- transactional log
- queue technology

در v0.1 Architecture انتخاب نشده است.

Exactly-once guarantee نیز ادعا نمی‌شود.

**24\. Reporting & Management Read Architecture**

Cross-domain visibility از:

- Module Query Contracts
- Application Query Composition
- dedicated Read Models / Projections

استفاده می‌کند.

Read Models می‌توانند eventually consistent باشند.

اما:

Read Model ≠ Business Authority

Dashboard ≠ Source of Truth

Material Action هیچ‌گاه فقط بر اساس projection state commit نمی‌شود.

Management totals/statuses باید derived و traceable به underlying Business Facts باشند.

**25\. Security Architecture Boundary**

Security/Identity یک boundary مستقل است.

جریان conceptual:

Authentication

↓

Authorization

↓

Workflow / Approval Prerequisites

↓

Business Preconditions

↓

Business Action

Authentication:

هویت Actor را establish می‌کند.

Authorization:

تعیین می‌کند Actor اجازه درخواست Action را دارد.

Domain:

تعیین می‌کند Action از نظر Business معتبر است یا خیر.

Approval:

یک prerequisite business/process decision مستقل است.

Detailed:

- RBAC
- Permission Matrix
- Authorization Rules

در Scope این Architecture نیستند.

**26\. Observability & Auditability**

سه concern جدا وجود دارد.

**26.1 Business History**

برای:

- Business Facts
- historical attribution
- provenance
- actor/time context

**26.2 Operational Observability**

برای:

- logs
- metrics
- traces
- correlation
- diagnostics

**26.3 Security / Administrative Audit**

برای رخدادهای امنیتی یا مدیریتی لازم.

اصول:

Logs ≠ Business History

Security Audit ≠ Domain History

Every DB Change ≠ Domain Event

generalized audit برای هر edit Draft/Open الزام functional نیست.

**27\. Localization / Internationalization Architecture**

Hamgam:

**Iran-first, Internationalizable Core**

است.

Iran-specific behavior نباید foundational semantic Core را country-bound کند.

Core باید conceptsی مانند:

- Money
- Currency
- Address
- Quantity
- Identifier
- Date/time semantics

را مستقل از presentation convention خاص یک کشور نگه دارد.

Localization / country adaptation در boundaries مناسب انجام می‌شود.

در عین حال معماری یک global localization platform برای تمام کشورها در MVP طراحی نمی‌کند.

**28\. Extension Architecture**

نیازهایی که خارج از Standard Core و Configuration تأییدشده هستند می‌توانند از **Separate Extension Layer** استفاده کنند.

Extensionها:

- فقط از published Extension Contracts استفاده می‌کنند؛
- internal persistence را مستقیم write نمی‌کنند؛
- Core Invariants را bypass نمی‌کنند؛
- Core Domain source را fork نمی‌کنند؛
- فقط در extension points رسمی شرکت می‌کنند.

Product Vision نیز Extension را جدا از Core قرار داده و Core Pollution را منع کرده است.

Plugin technology / SDK/runtime model بعداً تعیین می‌شود.

**29\. Deployment-neutral Architecture Considerations**

Deployment Model هنوز قطعی نیست.

Architecture به:

- SaaS-only
- Self-hosted-only
- On-premise-only
- specific Cloud
- Kubernetes
- Microservice deployment

وابسته نمی‌شود.

Product Vision گزینه‌های Cloud/SaaS، Self-hosted، On-premise و Hybrid را Deferred نگه داشته است.

Modular Monolith یک Application Architecture decision است، نه تصمیم commercial/deployment model.

**30\. Error / Failure Handling Principles**

Application باید حداقل failure categories زیر را تفکیک کند:

**Business Rejection**

Rule یا prerequisite کسب‌وکاری satisfied نیست.

**Authorization Failure**

Actor permission لازم ندارد.

**Validation Failure**

Input یا context معتبر نیست.

**Concurrency / Stale-state Conflict**

State از زمان مشاهده تغییر کرده و Action باید دوباره evaluate شود.

**Technical Failure**

Infrastructure/runtime قادر به completion نیست.

اصل:

Business Rejection ≠ Technical Failure

Technical Failure ≠ Business Status

**Transaction Failure**

قبل از commit:

Failure

→ entire Business Action fails

→ no partial material Business Fact

بعد از commit در asynchronous side effect:

Original Business Fact remains valid

→ Retry / Recovery / Reconciliation

Automatic business reversal اختراع نمی‌شود.

**31\. Testing Architecture**

Testing strategy layered است:

Domain Invariant Tests

↓

Module Tests

↓

Application / Use-case Tests

↓

Transactional Integration Tests

↓

Module Contract Tests

↓

Critical End-to-End Flow Tests

باید به‌طور ویژه پوشش داده شوند:

- Historical Integrity
- Company scope
- quantity invariants
- action-time revalidation
- cross-module atomicity
- failure-before-commit behavior
- Workflow/Business separation
- Configuration invariant protection
- provenance
- read-model non-authority
- extension/module boundaries

همچنین Architecture Tests باید dependency و ownership constraints را تا حد عملی enforce کنند.

**32\. Technical Constraints**

Technical constraints قطعی فعلی:

- Modular Monolith
- explicit Module boundaries
- no cross-module persistence write
- directed cycle-free dependencies
- stable module contracts
- atomic transaction support برای Material Actions موردنیاز
- durable post-commit publication capability
- Historical Fact persistence
- explicit Company Context
- Application/API separation
- Extension contract isolation
- testable architectural boundaries

موارد زیر architectural commitment نیستند:

- programming language
- web framework
- ORM
- database vendor
- message broker
- cloud vendor
- container/orchestration platform
- frontend framework

مگر آنکه Detailed Design یا NFR بعدی آنها را تثبیت کند.

**33\. Deferred Technical Decisions**

| **Area**             | **Deferred Decision**                       |
| -------------------- | ------------------------------------------- |
| Programming          | Language / framework                        |
| Persistence          | DBMS / ORM / physical schema                |
| Transactions         | isolation level / locking strategy          |
| Concurrency          | optimistic vs pessimistic implementation    |
| Messaging            | broker / protocol                           |
| Reliable publication | Outbox یا equivalent mechanism              |
| API                  | endpoint design / transport / serialization |
| Contract versioning  | concrete version notation                   |
| Extension            | plugin packaging / SDK/runtime              |
| Security             | Auth technology / RBAC / Permission Matrix  |
| Identification       | ID generator                                |
| Business Number      | format / sequence / reset                   |
| Localization         | Persian calendar and date/time UI selected for current business frontend under [UI-017](../decisions/UI-017-Shared-Persian-Date-Time-Picker.md); wider localization technology remains open |
| Deployment           | SaaS / self-hosted / on-prem / hybrid       |
| Infrastructure       | cloud / container orchestration             |
| Performance          | latency/throughput targets                  |
| Availability         | SLA/SLO                                     |
| Scalability          | concurrency/data-volume targets             |

**34\. Architecture Risks**

| **Risk**                                     | **Mitigation**                                       |
| -------------------------------------------- | ---------------------------------------------------- |
| Modular Monolith becomes coupled monolith    | explicit ownership + contracts + architecture tests  |
| Coordinator becomes God Service              | invariants stay in owner Modules                     |
| Shared DB destroys ownership                 | module-owned namespaces + direct write prohibition   |
| Cross-domain transaction bypasses boundaries | coordination only through Module contracts           |
| Snapshots insufficient                       | purpose-specific snapshot definitions + tests        |
| Snapshots excessive                          | snapshot only material historical context            |
| Read Model treated as source of truth        | mandatory authoritative action-time validation       |
| Workflow owns Business Lifecycle             | explicit orthogonality                               |
| Config becomes customization engine          | typed confirmed policies only                        |
| Extension corrupts Core                      | contract-only Extension Layer                        |
| Integration exposes internals                | API/Integration contracts separate from Domain model |
| Event loss after commit                      | durable publication boundary                         |
| Security confused with Approval              | separate Security and Workflow boundaries            |
| Deployment assumptions constrain future      | deployment-neutral architecture                      |
| Future scale invalidates topology            | Module boundaries preserve extraction options        |

هیچ‌کدام در v0.1 Blocking Architecture Gap محسوب نمی‌شوند.

**35\. Architecture Decision Summary**

**Architecture Shape**

- **D001:** Modular Monolith
- **D002:** Exclusive Module Data Ownership
- **D003:** Strong consistency for material actions
- **D004:** Sync Module Contracts + after-commit events
- **D005:** Minimal Shared Kernel

**Decomposition**

- **D006:** Party / Product / Sales / Fulfillment / Inventory Modules
- **D007:** Decomposed Foundation capabilities
- **D008:** Directed cycle-free dependencies
- **D009:** Application-level coordination
- **D010:** Query Contracts + Read Models

**Data & History**

- **D011:** Operational State + immutable Historical Facts
- **D012:** Purpose-specific snapshots
- **D013:** Stable typed references
- **D014:** Business History ≠ Technical Audit
- **D015:** Module-owned persistence namespaces

**Transactions**

- **D016:** Atomic Unit of Work per material action when required
- **D017:** Invariants remain with owner Module
- **D018:** Action-time revalidation
- **D019:** Durable post-commit publication
- **D020:** Pre/post-commit failure distinction
  - Fulfillment planning serializes a scoped command key within its owner SQL transaction. Original success commits with the business facts. Explicit closure of an unused key creates immutable technical evidence and excludes future execution with that key. A missing receipt is inconclusive. Apply the same pattern to other commands only after reviewing their owner transaction and recovery contract. [Decision and rollout](../decisions/BUG-002-B-Fulfillment-Command-Recovery.md)
  - Physical Departure uses the same recovery pattern at the Inventory owner boundary. The Inventory execution, receipt lookup and unused-key closure share a transaction-owned lock. The cross-module read projection computes advisory departure constraints. The write transaction remains authoritative for stock, reservation consumption, immutable departure facts and the Fulfillment transition. [Physical Departure decision](../decisions/INV-04-Physical-Departure-Workspace.md)

**Foundation**

- **D021:** Orthogonal Workflow/Approval
- **D022:** Context-bound immutable Approval Decisions
- **D023:** Explicit typed Configuration Policies
- **D024:** Business-owned Document semantics
- **D025:** Shared Business Number semantics

**Integration**

- **D026:** API over Application Use Cases
- **D027:** Domain Events ≠ Integration Events
- **D028:** Separate contract-based Extension Layer
- **D029:** Non-authoritative Read Models
- **D030:** Sync commands/queries + async fact propagation

**Platform**

- **D031:** Security/Identity boundary
- **D032:** Explicit Company Context
- **D033:** History / Observability / Security Audit separation
- **D034:** Internationalizable Semantic Core
- **D035:** Deployment neutrality

**Engineering**

- **D036:** Layered Testing
- **D037:** Mechanical Architecture Enforcement
- **D038:** Explicit Failure Model
- **D039:** Controlled External Contract Evolution
- **D040:** Evidence-backed Technical Constraints

**36\. Functional Specification → Architecture Traceability**

تمام ۵۸ FSPEC دارای Architecture path هستند.

| **FSPEC**        | **Architecture Decisions / Components**          |
| ---------------- | ------------------------------------------------ |
| FSPEC-SHARED-001 | D032, D015, D016                                 |
| FSPEC-SHARED-002 | D006, D007, D015                                 |
| FSPEC-SHARED-003 | D013, D025                                       |
| FSPEC-SHARED-004 | D011–D014, D033                                  |
| FSPEC-SHARED-005 | D010, D011, D029                                 |
| FSPEC-PARTY-001  | Party, D013, D015, D025                          |
| FSPEC-PARTY-002  | Party, D016, D018, D020                          |
| FSPEC-PARTY-003  | D010, D018, D029                                 |
| FSPEC-PARTY-004  | D011, D014, D033                                 |
| FSPEC-SALES-001  | Sales, D015, D016, D025                          |
| FSPEC-SALES-002  | Sales, D014, D020                                |
| FSPEC-SALES-003  | D011, D016, D018, D021, D022                     |
| FSPEC-SALES-004  | D011, D016, D018, D021, D022                     |
| FSPEC-SALES-005  | Sales, D015, D016                                |
| FSPEC-SALES-006  | D009, D013, D016, D020                           |
| FSPEC-SALES-007  | D011, D012, D016–D018, D021                      |
| FSPEC-SALES-008  | D011, D012, D010, D029                           |
| FSPEC-SALES-009  | D011, D013, D033                                 |
| FSPEC-SALES-010  | D010, D029                                       |
| FSPEC-FUL-001    | Fulfillment, D009, D016–D018                     |
| FSPEC-FUL-002    | Fulfillment, D016, D018, D020                    |
| FSPEC-FUL-003    | D016, D017, D018                                 |
| FSPEC-FUL-004    | D010, D029                                       |
| FSPEC-FUL-005    | Fulfillment, D017, D032                          |
| FSPEC-FUL-006    | D011, D012, D016                                 |
| FSPEC-INV-001    | Inventory, D016–D018, D023                       |
| FSPEC-INV-002    | D010, D018, D023, D029                           |
| FSPEC-INV-003    | D011, D012, D016–D018, D023                      |
| FSPEC-INV-004    | D011, D029, D033                                 |
| FSPEC-SHIP-001   | Fulfillment/Shipment, D011, D016, D018           |
| FSPEC-SHIP-002   | D006, D017, D018                                 |
| FSPEC-DEL-001    | Fulfillment/Delivery, D011–D012, D016–D020, D024 |
| FSPEC-DEL-002    | D010, D011, D029                                 |
| FSPEC-SALES-011  | D010, D017, D018, D029                           |
| FSPEC-SALES-012  | D011, D016–D018, D020                            |
| FSPEC-SALES-013  | D011, D016–D018, D020                            |
| FSPEC-SALES-014  | D016–D018, D020                                  |
| FSPEC-SALES-015  | D010, D018, D029, D038                           |
| FSPEC-DOC-001    | D013, D025                                       |
| FSPEC-DOC-002    | D011–D012, D016, D024, D025                      |
| FSPEC-DOC-003    | D011, D014, D021, D024                           |
| FSPEC-WF-001     | D018, D021–D023                                  |
| FSPEC-WF-002     | D011, D021, D022, D031, D033                     |
| FSPEC-WF-003     | D011, D020–D022                                  |
| FSPEC-HIST-001   | D011–D014, D033                                  |
| FSPEC-HIST-002   | D011, D014, D033                                 |
| FSPEC-HIST-003   | D011, D013–D014, D025                            |
| FSPEC-VIS-001    | D010, D029, D038                                 |
| FSPEC-VIS-002    | D010, D029, D031                                 |
| FSPEC-VIS-003    | D010, D018, D038                                 |
| FSPEC-VIS-004    | D010, D013, D029                                 |
| FSPEC-VIS-005    | D010, D029                                       |
| FSPEC-XDOM-001   | D003, D009, D016–D020, D023                      |
| FSPEC-XDOM-002   | D003, D005, D016–D018                            |
| FSPEC-XDOM-003   | D005–D006, D017, D021, D024                      |
| FSPEC-CFG-001    | D011, D018, D023                                 |
| FSPEC-CFG-002    | D018, D021–D023                                  |
| FSPEC-CFG-003    | D011, D014, D023, D033                           |

**Traceability Result: 58 / 58 — PASS**

**37\. Definition of Done**

| **Technical Architecture Requirement**       | **Result**          |
| -------------------------------------------- | ------------------- |
| Architectural Style defined                  | PASS                |
| Module boundaries defined                    | PASS                |
| Dependency directions defined                | PASS                |
| Data ownership defined                       | PASS                |
| Transaction / consistency boundaries defined | PASS                |
| Historical Integrity supported               | PASS                |
| Workflow separated from Business Lifecycle   | PASS                |
| Configuration limited to confirmed Policies  | PASS                |
| API / Integration strategy defined           | PASS                |
| Eventing strategy defined                    | PASS                |
| Reporting / Read architecture defined        | PASS                |
| Security boundary defined                    | PASS                |
| Observability / Auditability defined         | PASS                |
| Localization direction defined               | PASS                |
| Extension without Core Pollution defined     | PASS                |
| Deployment remains appropriately neutral     | PASS                |
| Failure handling defined                     | PASS                |
| Testing architecture defined                 | PASS                |
| Architectural enforcement defined            | PASS                |
| Deferred decisions explicitly protected      | PASS                |
| All 58 FSPEC traced                          | **PASS — 58/58**    |
| Blocking Architecture Gap                    | **NONE IDENTIFIED** |

**Final Architecture Status**

**Hamgam ERP — Technical Architecture v0.1 is APPROVED and COMPLETE.**

این سند از این نقطه مرجع معماری سطح‌بالای توسعه MVP است.

Detailed Technical Designهای بعدی، از جمله persistence design، API design، concurrency mechanism، event publication mechanism، security implementation و technology selection باید با این Architecture سازگار باشند و حق تغییر Business Semantics یا TADهای تأییدشده را بدون Architecture Decision جدید ندارند.


### ADR-010 — Product sales pricing

ADR-011: Product owns the current Good UoM and version. Sales validates the unit through a transaction-bound Product owner read. Product UoM maintenance is guarded by a host-composed transaction-bound Sales and Inventory history read.

ADR-012: Product owns bundle master data and current component lookups. Sales owns the optional line grouping snapshot and includes it in original creation receipts. The host composes the Product owner read inside the Sales creation transaction. Downstream contracts continue to use Product-level line identities.

ADR-013 (Confirmed): Product owns Formula Set master data and its bounded decimal evaluator. The Product DbContext stores the ordered current definition on a company-scoped, row-versioned record. The application resolves bindings through Product and Bundle owner reads and executes previews without business writes.

ADR-013 Phase 2 (Confirmed): the order workspace uses the existing Sales create authorizer and Product owner reads. Confirmation recalculates and compares a scoped preview fingerprint before the browser copies material into the draft. The Sales create transaction and its persistence and recovery contracts continue to use the ordinary order lines and ADR-012 grouping.

Product owns the current Good SalesUnitPrice and optimistic version. Sales captures the price through the Product owner contract. The SQL transaction-bound owner read validates the price at creation/line replacement; Sales retains captured values and historical commitment snapshots. No new module or cross-module persistence write is introduced.
