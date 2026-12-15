# Pending registry operation inventory

All entries are UNVERIFIED for the new protocol; no exemption is approved. Classification is only stated where the owner decision request establishes it. Transaction, all writers, permissions, binding, dependencies and SQL tests require owner-specific evidence before rollout. Existing recovery endpoint mappings do not prove atomicity.

| Registry operation | Candidate owning area | Classification / next review |
|---|---|---|
| CO-create | Sales | C-R; separately approved bounded create idempotency; Wave 1 |
| CO-accept | Sales | Review C-M and acceptance receipt |
| CO-reject | Sales | Review lifecycle/history and receipt |
| RelationshipLifecycle | Party | Review Party owner transaction and history |
| DerivedSalesCreate | Sales | SAL-08 C-M; review source uniqueness |
| DirectSalesCreate | Sales | SAL-06 C-R; separate contract |
| DirectSalesMaintain | Sales | Review draft mutation and version |
| SalesCommit | Sales | Review commitment snapshot and transaction |
| SalesPrice | Sales | Review draft price, version and dependencies |
| FulfillmentPlan | Fulfillment | FUL-01 C-R; separate contract |
| FulfillmentCancel | Fulfillment | Review owner facts and dependencies |
| FulfillmentDestination | Fulfillment | Review destination snapshot and execution dependencies |
| ReservationCreate | Inventory | Review atomic reservation and availability |
| ReservationRelease | Inventory | Review atomic release and competing departures |
| StockDeparture | Inventory/Fulfillment | Review cross-owner atomic execution |
| ShipmentRecord | Fulfillment | Review shipment fact and recovery |
| SuccessfulDelivery | Fulfillment | FUL-10 C-M; review delivery/document atomicity |
| SAL-13 | Sales | Review termination receipt and dependencies |
| SAL-14 | Sales | Review finalization contract |
| SAL-15 | Sales | Review finalization contract |
| WF-01 | Workflow | Review decision attribution and scope |
| WF-02 | Workflow | Review revocation attribution and scope |
| CFG-04 | Configuration | Review policy revision and authorization |

Frontend `PendingOperationRegistryV2.ts` maps all 23 to owner-specific recovery identifiers. The matrix does not certify deployed routes, all writers, operation classification, independent execution, or transaction correctness.
