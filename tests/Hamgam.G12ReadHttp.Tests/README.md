# G12 read-by-ID scoped implementation evidence

The Project Owner authorized construction and isolated tests of SAL-02 and SAL-09 read-by-ID using their existing candidate GET contracts. This authorization does not approve other routes, production activation, SQL, ADR-007 acceptance or any Gate. The controllers are marked `NonController` and the production Host does not register or map them. The isolated test host explicitly adds only these controllers and uses controlled owner facts.

The Customer Order reader contract must return its order and owner-issued version in one authoritative read. Security identity, authorization, and both owner read implementations remain unbound; activation additionally requires approved identity and Company resolution, authorization enforcement, read bindings, contract/security verification and the activation Ready Gate. RG-01 through RG-06 remain open.

Run from `prototypes/g12-rtl` after restoring the isolated test project: `npm run test:read-http`. This checks both controllers over loopback HTTP, candidate response schemas, identity and authorization failures, company isolation, missing owners, absent records and invalid owner versions. These controlled tests do not verify durable storage or production security.

Execution evidence for this batch: 28 isolated read/contract checks, 21 frontend/contract checks, 10 existing HTTP-chain checks, 153 G07 tests, 54 G08 tests, and 6 architecture tests passed. The solution build succeeded with 9 NU1900 vulnerability-feed warnings and no errors. Default MVC discovery does not expose the two controllers; cancellation propagation is checked separately.

The subsequent read UI batch injects `OrderReadClient` into the existing React orders workspace only in the opt-in isolated test entry. Chrome exercised both owner reads and error cases over loopback with GET-only business traffic. This is test-only evidence; no production route, identity provider, reader binding or Gate was activated.
