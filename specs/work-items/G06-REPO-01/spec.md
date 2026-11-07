# G06-REPO-01 specification and preflight

Historical REPO-01 checkpoint: master, clean, HEAD 6882f1e; 66685f6 is its parent. Inspected AGENTS.md, constitution, GOV-001, ADR-002/003/005/006/008/009; G03 fixture plan, open decision register, G06 roadmap and WP-02 (roadmaps are not semantic authority). Domain Model sections 8 and 13 distinguish Product/Item and Warehouse/Location and establish Company and kind; Technical Architecture sections 10–12 assign Product and Inventory boundaries and Fulfillment assignment. Fixture plan section 2's Warehouse owner wording is ambiguous; see decision-register.

Sources mapped: FSPEC-SHARED-001/002/005, BREQ-SHARED-003, BR-PROD-001/002, BR-INV-009, BR-SHARED-006/007/009/010, logical FND-02..05, UI-SCR-010/011 as consumers. No physical API binding is implied. Historical snapshots and UoM behaviors are downstream scope, not implemented by these minimum records.

Historical findings before REPO-01 source changes: nine-project solution; ProductDbContext and InventoryDbContext were empty, owner-schema EF contexts; Foundation Values and InternalIdentityKeyV1 bound opaque ordinal identities; PartyApplicationService provides fail-closed context/authorization and result patterns. Application already referenced both owners; Host Program.cs denies all requests with 503. Party migrations are separate. Fixture plan permits only isolated, owner-written test/demo data with provenance; its approval does not authorize a database connection. Current candidates and limits are in convergence-03.md.

Deliver minimum immutable Product and Warehouse identity, ownership, create/read/list internal contracts and tests. No editable attributes, lifecycle, SQL connection, physical endpoint, fixture execution or acceptance is authorized.
