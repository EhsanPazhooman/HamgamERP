# Module persistence conventions

Each module owns its context and its logical schema:

| Module | Context | Schema | Future migration namespace and location |
| --- | --- | --- | --- |
| Party | `PartyDbContext` | `party` | `Hamgam.Party.Persistence.Migrations`, `Hamgam.Party/Persistence/Migrations` |
| Product | `ProductDbContext` | `product` | `Hamgam.Product.Persistence.Migrations`, `Hamgam.Product/Persistence/Migrations` |
| Sales | `SalesDbContext` | `sales` | `Hamgam.Sales.Persistence.Migrations`, `Hamgam.Sales/Persistence/Migrations` |
| Fulfillment | `FulfillmentDbContext` | `fulfillment` | `Hamgam.Fulfillment.Persistence.Migrations`, `Hamgam.Fulfillment/Persistence/Migrations` |
| Inventory | `InventoryDbContext` | `inventory` | `Hamgam.Inventory.Persistence.Migrations`, `Hamgam.Inventory/Persistence/Migrations` |

Each module owns and reviews its migration sequence before application. No module may mutate another module's schema. Production startup must not execute migrations or create a database. These source conventions do not decide physical topology, migration history table configuration, model contents, migration execution, connection configuration or SQL target authorization. No initial migration is provided.
