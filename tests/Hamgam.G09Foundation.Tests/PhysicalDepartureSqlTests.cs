using System.Data;
using System.Data.Common;
using System.Text.Json;
using Hamgam.Application.Fulfillment;
using Hamgam.Application.Inventory;
using Hamgam.Application.Party;
using Hamgam.Application.Sales;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Fulfillment.Domain;
using Hamgam.Fulfillment.Persistence;
using Hamgam.Inventory.Domain;
using Hamgam.Inventory.Persistence;
using Hamgam.Party.Domain;
using Hamgam.Party.Persistence;
using Hamgam.Product.Domain;
using Hamgam.Product.Persistence;
using Hamgam.Sales.Domain;
using Hamgam.Sales.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Xunit;

public sealed class PhysicalDepartureSqlTests
{
    [Fact]
    public async Task Workspace_review_departure_and_reconciliation_use_isolated_owner_data()
    {
        var server = Environment.GetEnvironmentVariable("HAMGAM_BUG002_SQL_SERVER");
        if (string.IsNullOrWhiteSpace(server)) Assert.Skip("An isolated SQL fixture requires HAMGAM_BUG002_SQL_SERVER.");
        var connection = new SqlConnectionStringBuilder
        {
            DataSource = server, InitialCatalog = "HamgamDeparture_" + Guid.NewGuid().ToString("N"),
            IntegratedSecurity = true, Encrypt = true, TrustServerCertificate = true, Pooling = false
        }.ConnectionString;
        var ct = TestContext.Current.CancellationToken;
        var inventoryOptions = Options<InventoryDbContext>("inventory");
        await using var inventory = new InventoryDbContext(inventoryOptions);
        await using var fulfillment = new FulfillmentDbContext(Options<FulfillmentDbContext>("fulfillment"));
        await using var sales = new SalesOrderPersistenceContext(Options<SalesOrderPersistenceContext>("sales"));
        await using var products = new ProductDbContext(Options<ProductDbContext>("product"));
        await using var parties = new PartyDbContext(Options<PartyDbContext>("party"));

        var company = new CompanyId("fixture-company");
        var actor = new ActorId("fixture-actor");
        var access = new Access(new Context(actor, company));
        var permitted = new Permissions();
        var references = new SalesReferences();
        var coverage = new SqlInventoryReservationCoverage();
        var termination = new SqlCheckpointTerminationCoverageReader();
        var policy = new SqlCheckpointReservationPolicy();
        var destination = new CheckpointDestinationSnapshot();
        var warehouse = new WarehouseId("fixture-warehouse");
        var source = new SalesOrderId("fixture-order");
        var relationship = new CustomerRelationshipReference("fixture-relationship");
        var line = new FulfillmentLineId("line-1");
        var secondLine = new FulfillmentLineId("line-2");
        var good = new CustomerOrderProductReference("fixture-good");
        var otherGood = new CustomerOrderProductReference("fixture-other-good");
        var at = DateTimeOffset.UtcNow;
        var target = new FulfillmentId("fixture-fulfillment");
        var store = new SqlFulfillmentPlanStore(fulfillment);
        var inventoryStore = new SqlStockDepartureStore(inventory);
        var replay = new SqlStockDepartureReplay(inventory);
        var planBinding = new SqlFulfillmentPlanBinding(store);
        var owner = new SqlStockDepartureOwnerCoordinator(inventory, replay, policy, references, termination);
        var material = new SqlStockDepartureBinding(inventoryStore, new SqlFulfillmentDepartureCoordinator(owner, destination, references, coverage));
        var depart = new RecordStockDeparture(access, permitted, new StoredFulfillmentDestinationAuthority(planBinding, destination), material);
        var read = new SqlDepartureProposalReader(fulfillment, store, coverage, policy, termination, references, destination,
            access, permitted, permitted, permitted, permitted);
        var partiesStore = new EfCustomerRelationshipStore(parties);
        var deliveryOwner = new SqlDeliveryOwnerCoordinator(fulfillment, coverage, termination, references);
        var deliveryRecovery = new SqlDeliveryKeyRecovery(fulfillment, deliveryOwner, access, permitted);
        var deliveryWorkspace = new SqlSuccessfulDeliveryWorkspace(fulfillment, store, references, termination,
            coverage, destination, access, permitted, permitted, permitted, permitted, partiesStore);
        RecordSuccessfulDelivery Delivery(FulfillmentDbContext database, Access authority, Permissions authorization) =>
            new(authority, authorization, new StoredHistoricalDestinationAuthority(planBinding, destination),
                new SqlFulfillmentPlanBinding(new(database), deliveryCoordinator:
                    new SqlFulfillmentDeliveryCoordinator(new SqlDeliveryOwnerCoordinator(database, coverage, termination, references), references, destination)));
        var delivery = Delivery(fulfillment, access, permitted);
        var amount = new UomId("EA");
        Quantity Q(decimal n) => new(n, amount);
        byte[] Key(string value) => InternalIdentityKeyV1.Encode(value);

        try
        {
            await inventory.Database.MigrateAsync(ct);
            await fulfillment.Database.MigrateAsync(ct);
            await sales.Database.MigrateAsync(ct);
            await products.Database.MigrateAsync(ct);
            await parties.Database.MigrateAsync(ct);
            Assert.Equal(Hamgam.Party.Contracts.CreateRelationshipStoreResult.Created,
                await partiesStore.TryCreateAsync(new(new(relationship.Value), new PartyReference.Company(new("party")), company, "Fixture customer"), ct));
            Assert.True(await new EfWarehouseStore(inventory).TryCreateAsync(new(warehouse, company, "Central warehouse"), ct));
            var productStore = new EfProductStore(products);
            Assert.True(await productStore.TryCreateAsync(new(new(good.Value), company, ProductKind.Good, "Laptop", new(100,new("IRR")),uom:new("EA")), ct));
            Assert.True(await productStore.TryCreateAsync(new(new(otherGood.Value), company, ProductKind.Good, "Monitor", new(100,new("IRR")),uom:new("EA")), ct));
            foreach (var (product, quantity) in new[] { (good, 65m), (otherGood, 3m) })
                inventory.OnHand.Add(new() { Company = Key(company.Value), Warehouse = Key(warehouse.Value),
                    Good = Key(product.Value), Uom = Key(amount.Value), AmountBits = Bits(quantity) });
            await inventory.SaveChangesAsync(ct);
            inventory.ChangeTracker.Clear();

            var drafts = new SqlSalesDraftStore(sales, references);
            var draft = await drafts.CreateDirectAsync(company, source, relationship,
                [new(new("sales-line-1"), null, good, Q(50), null), new(new("sales-line-2"), null, otherGood, Q(5), null)],
                new SqlSalesDraftNumberIssuer(sales, new CheckpointSalesDraftNumberPolicy()), ct);
            Assert.Equal(SqlSalesDraftStatus.Success, draft.Status);
            var commit = new SqlCommitSalesOrderTransaction(sales, drafts, new SqlSalesMaterialReplayStore(sales), references);
            var kinds = new Dictionary<CustomerOrderProductReference, CommittedProductKind> { [good] = CommittedProductKind.Good, [otherGood] = CommittedProductKind.Good };
            var committed = await commit.ExecuteAsync(company, actor, source, new(draft.Version!), "commit", (order, _) =>
                ValueTask.FromResult(new CommitSalesOrderResult(CommitSalesOrderCode.Success, order.Commit(actor, at,
                    new(company, relationship, true, true, [good, otherGood], new(CommittedPartyKind.Company, "party"), kinds)))), ct);
            Assert.Equal(CommitSalesOrderCode.Success, committed.Code);

            var created = await store.CreateAsync(company, source.Value, async (tx, token) =>
            {
                var number = await store.ReserveNumberAsync(tx, company, token);
                return new(PlannedFulfillment.Create(target, number.Number, company, source.Value, warehouse.Value,
                    [new(line, "sales-line-1", Q(50)), new(secondLine, "sales-line-2", Q(5))],
                    [new(source.Value, "sales-line-1", company, true, true, Q(50), Q(0)),
                     new(source.Value, "sales-line-2", company, true, true, Q(5), Q(0))]), number.NumberKeyHash);
            }, ct, null, (tx, plan, token) => coverage.EstablishAsync(tx, company, plan.Id, token));
            Assert.Equal(SqlPlanStatus.Success, created.Status);
            var version = new FulfillmentVersion(created.Version!);
            Task<DepartureResult> Execute(FulfillmentVersion v, string key, decimal quantity, ReservationConsumption[]? mapping = null,
                FulfillmentLineId? selected = null, DateTimeOffset? occurrence = null) =>
                depart.ExecuteAsync(target, selected ?? line, v, key, warehouse.Value, Q(quantity), occurrence ?? at, mapping ?? [], ct).AsTask();
            Assert.Equal(DepartureCode.DestinationUnavailable, (await Execute(version, "missing-destination", 1)).Code);
            Assert.Equal("Missing", View(await read.ReadWorkspaceAsync(target.Value, ct)).GetProperty("destinationStatus").GetString());

            var address = CheckpointDestinationSnapshot.Create("Office", "Tehran", "Main street");
            var changed = await new ChangeFulfillmentDestination(access, permitted, store, TimeProvider.System, destination)
                .ExecuteCorrelatedAsync(target, version, address, "destination", ct);
            Assert.Equal(SqlPlanStatus.Success, changed.Status);
            version = new(changed.ResultVersion!);

            InventoryReservationView otherReservation;
            await using (var tx = await inventory.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct))
            {
                var sql = tx.GetDbTransaction();
                await inventoryStore.CreateReservationAsync(sql, company, "own-a", target.Value, line.Value, warehouse.Value, good.Value, Q(8), Q(50), actor, at, ct);
                await inventoryStore.CreateReservationAsync(sql, company, "own-b", target.Value, line.Value, warehouse.Value, good.Value, Q(2), Q(50), actor, at, ct);
                otherReservation = await inventoryStore.CreateReservationAsync(sql, company, "other", "other-plan", "other-line", warehouse.Value, good.Value, Q(20), Q(20), actor, at, ct);
                await tx.CommitAsync(ct);
            }
            inventory.ChangeTracker.Clear();

            var workspace = View(await read.ReadWorkspaceAsync(target.Value, ct));
            Assert.Equal("FUL-000001", workspace.GetProperty("number").GetString());
            Assert.Equal("SO-000001", workspace.GetProperty("salesOrderNumber").GetString());
            Assert.Equal("Main street", workspace.GetProperty("destination").GetProperty("fullAddress").GetString());
            Assert.Equal(2, workspace.GetProperty("lines").GetArrayLength());
            var laptop = workspace.GetProperty("lines")[0];
            Assert.Equal("65", laptop.GetProperty("onHand").GetString());
            Assert.Equal("20", laptop.GetProperty("otherReserved").GetString());
            Assert.Equal("45", laptop.GetProperty("maximum").GetString());
            Assert.Equal(2, laptop.GetProperty("reservations").GetArrayLength());

            Assert.Equal(DepartureCode.InvalidInput, (await Execute(version, "zero", 0)).Code);
            Assert.Equal(DepartureCode.InvalidInput, (await Execute(version, "negative", -1)).Code);
            Assert.Equal(DepartureCode.OverDeparture, (await Execute(version, "excess", 51)).Code);
            Assert.Equal(DepartureCode.InvalidOccurrence, (await Execute(version, "future", 1, occurrence: at.AddDays(1))).Code);
            Assert.Equal(DepartureCode.InsufficientStock, (await Execute(version, "short", 4, selected: secondLine)).Code);
            Assert.Equal(DepartureCode.ReservationConflict, (await Execute(version, "foreign-reservation", 1, [new("other", Q(1))])).Code);
            Assert.Equal(DepartureCode.ReservationConflict, (await Execute(version, "protected-stock", 36)).Code);
            Assert.Equal(DepartureCode.StaleConflict, (await Execute(new(created.Version!), "stale", 1)).Code);

            var consumption = new ReservationConsumption[] { new("own-a", Q(5)), new("own-b", Q(2)) };
            var review = View(await read.ReadAsync(new(target.Value, line.Value, version.OpaqueValue, warehouse.Value, Q(20), at, consumption), ct));
            Assert.True(review.GetProperty("canProceed").GetBoolean());
            Assert.Equal("30", review.GetProperty("expectedRemaining").GetString());
            Assert.Equal("45", review.GetProperty("expectedOnHand").GetString());
            Assert.Equal("7", review.GetProperty("reserved").GetString());
            Assert.Equal("13", review.GetProperty("unreserved").GetString());
            Assert.Equal("InProgress", review.GetProperty("expectedState").GetString());
            Assert.Empty(await inventory.Departures.ToListAsync(ct));
            Assert.Empty(await inventory.DepartureRequests.ToListAsync(ct));
            Assert.Equal(65, (await inventoryStore.ReadOnHandAsync(company, warehouse.Value, good.Value, ct))!.Quantity.Amount);
            Assert.Equal(version.OpaqueValue, (await store.FindAsync(company, target, ct)).Version);

            var first = await Execute(version, "first", 20, consumption);
            Assert.Equal(DepartureCode.Success, first.Code);
            Assert.True(first.InProgress);
            Assert.Equal(45, (await inventoryStore.ReadOnHandAsync(company, warehouse.Value, good.Value, ct))!.Quantity.Amount);
            Assert.Equal(3, (await inventoryStore.ReadReservationAsync(company, "own-a", ct))!.Remaining.Amount);
            Assert.Equal(0, (await inventoryStore.ReadReservationAsync(company, "own-b", ct))!.Remaining.Amount);
            Assert.Equal(first.Departure!.Id, (await Execute(version, "first", 20, consumption)).Departure!.Id);
            Assert.Equal(DepartureCode.IdempotencyConflict, (await Execute(version, "first", 21, consumption)).Code);
            Assert.Equal(SqlPlanStatus.Rejected, (await store.ChangeWarehouseAsync(company, target, first.Version!.OpaqueValue,
                (_, _, _) => throw new InvalidOperationException("Protected warehouse cannot be changed."), ct)).Status);
            Assert.Equal(SqlPlanStatus.Rejected, (await new ChangeFulfillmentDestination(access, permitted, store, TimeProvider.System, destination)
                .ExecuteCorrelatedAsync(target, first.Version, CheckpointDestinationSnapshot.Create("Branch", "Tehran", "New street"), "edit", ct)).Status);

            await using var recoveryInventory = new InventoryDbContext(inventoryOptions);
            var recovery = new SqlDepartureKeyRecovery(recoveryInventory, new(recoveryInventory), access, permitted, planBinding);
            Assert.Equal("UnknownOutcome", (await recovery.ReadAsync(target.Value, "missing", ct)).Code);
            var committedWins = await recovery.ReadAsync(target.Value, "first", ct, closeUnused: true);
            Assert.Equal(first.Departure.Id, committedWins.Outcome!.Departure!.Id);
            Assert.Equal(first.Version, committedWins.Outcome.Version);
            Assert.Empty(await inventory.ClosedDepartureKeys.ToListAsync(ct));

            await using (var tx = await inventory.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct))
            {
                Assert.Null(await replay.BeginAsync(tx.GetDbTransaction(), company, actor, target, line, first.Version,
                    "missing", warehouse.Value, Q(1), at, [], ct));
                Assert.Equal("InProgress", (await recovery.ReadAsync(target.Value, "missing", ct)).Code);
                Assert.Equal("InProgress", (await recovery.ReadAsync(target.Value, "missing", ct, closeUnused: true)).Code);
                await tx.RollbackAsync(ct);
            }
            Assert.Equal("NotApplied", (await recovery.ReadAsync(target.Value, "missing", ct, closeUnused: true)).Code);
            Assert.Equal(DepartureCode.NotApplied, (await Execute(first.Version, "missing", 1)).Code);
            Assert.Single(await inventory.Departures.ToListAsync(ct));
            await using var reopened = new InventoryDbContext(inventoryOptions);
            Assert.Equal("NotApplied", (await new SqlDepartureKeyRecovery(reopened, new(reopened), access, permitted, planBinding)
                .ReadAsync(target.Value, "missing", ct)).Code);

            await using (var tx = await inventory.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct))
            {
                await inventoryStore.ReleaseReservationAsync(tx.GetDbTransaction(), company, "other", otherReservation.Version, Q(5), actor, at, ct);
                await tx.CommitAsync(ct);
            }
            inventory.ChangeTracker.Clear();
            var final = await Execute(first.Version, "remaining", 30, [new("own-a", Q(3))]);
            Assert.Equal(DepartureCode.Success, final.Code);
            Assert.Equal(15, (await inventoryStore.ReadOnHandAsync(company, warehouse.Value, good.Value, ct))!.Quantity.Amount);
            Assert.Equal(2, await inventory.Departures.CountAsync(ct));
            Assert.Equal(2, await inventory.DepartureRequests.CountAsync(ct));
            Assert.Empty(await fulfillment.Deliveries.ToListAsync(ct));
            Assert.Empty(await fulfillment.Shipments.ToListAsync(ct));
            Assert.Empty(await fulfillment.DocumentNumberCounters.ToListAsync(ct));
            var after = View(await read.ReadWorkspaceAsync(target.Value, ct));
            Assert.Equal("InProgress", after.GetProperty("state").GetString());
            Assert.Equal("0", after.GetProperty("lines")[0].GetProperty("remaining").GetString());
            Assert.Equal(2, after.GetProperty("history").GetArrayLength());
            Assert.Equal(address, (await store.FindAsync(company, target, ct)).Plan!.Destination);

            var partial = DeliveryView(await deliveryWorkspace.ReadAsync(target.Value, null, ct));
            Assert.Contains(partial.GetProperty("blockers").EnumerateArray(), x=>x.GetString()=="DepartureIncomplete");
            Assert.Equal(DeliveryCode.BusinessPrecondition, (await delivery.ExecuteAsync(target, final.Version, "partial", "Receiver", at, ct)).Code);
            Assert.Empty(await fulfillment.DocumentNumberCounters.ToListAsync(ct));

            // Replenish the second item's isolated fixture stock to finish departure.
            var monitorKey = Key(otherGood.Value);
            var monitor = await inventory.OnHand.SingleAsync(x=>x.Good==monitorKey,ct);
            monitor.AmountBits = Bits(5);
            await inventory.SaveChangesAsync(ct);
            inventory.ChangeTracker.Clear();
            var last = await Execute(final.Version!, "monitor", 5, selected:secondLine);
            Assert.Equal(DepartureCode.Success,last.Code);
            var deliveryVersion = last.Version!;
            var preview = new DeliveryReview(deliveryVersion.OpaqueValue, "Actual receiver", at);
            var reviewed = DeliveryView(await deliveryWorkspace.ReadAsync(target.Value, preview, ct));
            Assert.Equal("Fixture customer",reviewed.GetProperty("customerName").GetString());
            Assert.Equal("Completed",reviewed.GetProperty("prediction").GetProperty("state").GetString());
            Assert.Equal("50",reviewed.GetProperty("lines")[0].GetProperty("predictedFulfilled").GetString());
            Assert.Equal("0",reviewed.GetProperty("lines")[0].GetProperty("predictedRemaining").GetString());
            Assert.Equal(source.Value,reviewed.GetProperty("salesOrder").GetProperty("id").GetString());
            Assert.Empty(await fulfillment.Deliveries.ToListAsync(ct));
            Assert.Empty(await fulfillment.DeliveryRequests.ToListAsync(ct));
            Assert.Empty(await fulfillment.DocumentNumberCounters.ToListAsync(ct));
            Assert.Equal(deliveryVersion.OpaqueValue,(await store.FindAsync(company,target,ct)).Version);

            var foreign = new Access(new Context(actor,new("foreign-company")));
            Assert.Equal(DeliveryCode.NotFound,(await Delivery(fulfillment,foreign,permitted).ExecuteAsync(target,deliveryVersion,"foreign",preview.Receiver,at,ct)).Code);
            Assert.Equal("NotFound",(await new SqlDeliveryKeyRecovery(fulfillment,deliveryOwner,foreign,permitted)
                .ReadAsync(target.Value,"unused",ct,closeUnused:true)).Code);
            Assert.Equal("Unauthorized",(await new SqlDeliveryKeyRecovery(fulfillment,deliveryOwner,access,new Permissions(false))
                .ReadAsync(target.Value,"unused",ct,closeUnused:true)).Code);
            Assert.Equal(DeliveryCode.Unauthorized,(await Delivery(fulfillment,access,new(false)).ExecuteAsync(target,deliveryVersion,"denied",preview.Receiver,at,ct)).Code);
            Assert.Equal(DeliveryCode.StaleConflict,(await delivery.ExecuteAsync(target,version,"stale",preview.Receiver,at,ct)).Code);
            Assert.Equal(DeliveryCode.InvalidReceiver,(await delivery.ExecuteAsync(target,deliveryVersion,"control","R\tName",at,ct)).Code);
            Assert.Equal(DeliveryCode.InvalidOccurrence,(await delivery.ExecuteAsync(target,deliveryVersion,"future",preview.Receiver,at.AddDays(1),ct)).Code);
            Assert.Equal("UnknownOutcome",(await deliveryRecovery.ReadAsync(target.Value,"unused",ct)).Code);
            await using var otherDeliveryContext = new FulfillmentDbContext(Options<FulfillmentDbContext>("fulfillment"));
            await using (var inFlight = await otherDeliveryContext.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct))
            {
                var otherOwner = new SqlDeliveryOwnerCoordinator(otherDeliveryContext,coverage,termination,references);
                Assert.Null(await otherOwner.BeginAsync(inFlight.GetDbTransaction(),company,actor,target,deliveryVersion,"unused",preview.Receiver,at,ct));
                Assert.Equal("InProgress",(await deliveryRecovery.ReadAsync(target.Value,"unused",ct)).Code);
                Assert.Equal("InProgress",(await deliveryRecovery.ReadAsync(target.Value,"unused",ct,closeUnused:true)).Code);
                await inFlight.RollbackAsync(ct);
            }
            Assert.Equal("NotApplied",(await deliveryRecovery.ReadAsync(target.Value,"unused",ct,closeUnused:true)).Code);
            Assert.Equal(DeliveryCode.NotApplied,(await delivery.ExecuteAsync(target,deliveryVersion,"unused",preview.Receiver,at,ct)).Code);

            // Force a failure after the Delivery, document number and completion have been staged.
            await fulfillment.Database.ExecuteSqlRawAsync(
                "CREATE TRIGGER [fulfillment].[RejectFixtureDeliveryReceipt] ON [fulfillment].[DeliveryRequests] AFTER INSERT AS THROW 51000, 'Fixture rollback', 1;",ct);
            Assert.Equal(DeliveryCode.TechnicalFailure,(await delivery.ExecuteAsync(target,deliveryVersion,"rollback",preview.Receiver,at,ct)).Code);
            Assert.Empty(await fulfillment.Deliveries.ToListAsync(ct));
            Assert.Empty(await fulfillment.DeliveryLines.ToListAsync(ct));
            Assert.Empty(await fulfillment.DocumentNumberCounters.ToListAsync(ct));
            Assert.Equal(FulfillmentStoredState.InProgress,(await store.FindAsync(company,target,ct)).State);
            await fulfillment.Database.ExecuteSqlRawAsync("DROP TRIGGER [fulfillment].[RejectFixtureDeliveryReceipt]",ct);

            const string deliveryKey = "complete";
            var racing = await Task.WhenAll(delivery.ExecuteAsync(target,deliveryVersion,deliveryKey,preview.Receiver,at,ct).AsTask(),
                Delivery(otherDeliveryContext,access,permitted).ExecuteAsync(target,deliveryVersion,deliveryKey,preview.Receiver,at,ct).AsTask());
            Assert.Single(racing,x=>x.Code==DeliveryCode.Success && !x.Replayed);
            Assert.All(racing,x=>Assert.Contains(x.Code,new[]{DeliveryCode.Success,DeliveryCode.InProgress}));
            var completed = await delivery.ExecuteAsync(target,deliveryVersion,deliveryKey,preview.Receiver,at,ct);
            Assert.True(completed.Replayed);
            Assert.Equal("DOC-000001",completed.Document!.Number.Value);
            Assert.Equal(completed.Delivery!.Id,completed.Document.Delivery.Id);
            var history=new ReadDeliveryHistory(access,permitted,planBinding);
            var byNumber=await history.ByNumberAsync(completed.Document.Number,ct);
            var byId=await history.ByDocumentAsync(completed.Document.Id,ct);
            Assert.Equal(DeliveryReadCode.Success,byNumber.Code);
            Assert.Equal(byId.Document!.Id,byNumber.Document!.Id);
            Assert.Equal(byId.Delivery!.Destination.Content,byNumber.Delivery!.Destination.Content);
            Assert.Equal(byId.Delivery.Lines,byNumber.Delivery.Lines);
            Assert.Equal(DeliveryReadCode.NotFound,(await history.ByNumberAsync(new("DOC-999999"),ct)).Code);
            Assert.Equal(DeliveryReadCode.NotFound,(await history.ByNumberAsync(new("doc-000001"),ct)).Code);
            var found=Assert.Single(await store.ListDocumentsAsync(company,"DOC-",null,1,ct));
            Assert.Equal(completed.Document.Id.Value,found.Id);
            Assert.Empty(await store.ListDocumentsAsync(company,"DOC-",found.Number,1,ct));
            Assert.Empty(await store.ListDocumentsAsync(company,"doc-",null,1,ct));
            Assert.Empty(await store.ListDocumentsAsync(new CompanyId("other-company"),null,null,1,ct));
            Assert.Null(await planBinding.ByNumberAsync(new CompanyId("other-company"),completed.Document.Number,ct));
            Assert.Equal(DeliveryCode.BusinessPrecondition,(await delivery.ExecuteAsync(target,completed.Version,"duplicate",preview.Receiver,at,ct)).Code);
            var recovered = await deliveryRecovery.ReadAsync(target.Value,deliveryKey,ct,closeUnused:true);
            Assert.Equal(completed.Document.Id,recovered.Outcome!.Document!.Id);
            var differentActor = new Access(new Context(new("another-actor"),company));
            Assert.Equal("UnknownOutcome",(await new SqlDeliveryKeyRecovery(fulfillment,deliveryOwner,differentActor,permitted)
                .ReadAsync(target.Value,deliveryKey,ct)).Code);
            Assert.Single(await fulfillment.Deliveries.ToListAsync(ct));
            Assert.Single(await fulfillment.DeliveryRequests.ToListAsync(ct));
            Assert.Single(await fulfillment.ClosedDeliveryKeys.ToListAsync(ct));
            Assert.Empty(await fulfillment.Shipments.ToListAsync(ct));
            Assert.Equal(3,await inventory.Departures.CountAsync(ct));
            Assert.Equal(15,(await inventoryStore.ReadOnHandAsync(company,warehouse.Value,good.Value,ct))!.Quantity.Amount);
            Assert.Equal(0,(await inventoryStore.ReadOnHandAsync(company,warehouse.Value,otherGood.Value,ct))!.Quantity.Amount);
            Assert.Null((await drafts.FindAsync(company,source,ct)).Order!.Finalization);
            var reopenedDelivery = DeliveryView(await deliveryWorkspace.ReadAsync(target.Value,null,ct));
            Assert.Equal("Completed",reopenedDelivery.GetProperty("state").GetString());
            Assert.Equal("50",reopenedDelivery.GetProperty("lines")[0].GetProperty("fulfilled").GetString());
            Assert.Equal("0",reopenedDelivery.GetProperty("lines")[0].GetProperty("remainingCommitment").GetString());
            Assert.Equal(completed.Document.Id.Value,reopenedDelivery.GetProperty("outcome").GetProperty("document").GetProperty("id").GetString());

            // Repeated Goods from distinct Sales lines share stock while each
            // fulfillment, reservation and delivery quantity retains its line.
            var repeatedOrder = new SalesOrderId("repeated-good-order");
            var repeatedTarget = new FulfillmentId("repeated-good-fulfillment");
            var repeatedLines = new[] { (Sales: "repeated-sales-a", Fulfillment: new FulfillmentLineId("repeated-a"), Amount: 4m),
                (Sales: "repeated-sales-b", Fulfillment: new FulfillmentLineId("repeated-b"), Amount: 5m) };
            var repeatedDraft = await drafts.CreateDirectAsync(company, repeatedOrder, relationship,
                repeatedLines.Select(item => new DerivedSalesOrderLine(new(item.Sales), null, good, Q(item.Amount), null)).ToArray(),
                new SqlSalesDraftNumberIssuer(sales, new CheckpointSalesDraftNumberPolicy()), ct);
            Assert.Equal(SqlSalesDraftStatus.Success, repeatedDraft.Status);
            var repeatedCommit = await commit.ExecuteAsync(company, actor, repeatedOrder, new(repeatedDraft.Version!), "commit-repeated", (order, _) =>
                ValueTask.FromResult(new CommitSalesOrderResult(CommitSalesOrderCode.Success, order.Commit(actor, at,
                    new(company, relationship, true, true, [good], new(CommittedPartyKind.Company, "party"),
                        new Dictionary<CustomerOrderProductReference, CommittedProductKind> { [good] = CommittedProductKind.Good })))), ct);
            Assert.Equal(CommitSalesOrderCode.Success, repeatedCommit.Code);
            fulfillment.ChangeTracker.Clear();
            var repeatedPlan = await store.CreateAsync(company, repeatedOrder.Value, async (tx, token) =>
            {
                var number = await store.ReserveNumberAsync(tx, company, token);
                return new(PlannedFulfillment.Create(repeatedTarget, number.Number, company, repeatedOrder.Value, warehouse.Value,
                    repeatedLines.Select(item => new FulfillmentAllocation(item.Fulfillment, item.Sales, Q(item.Amount))).ToArray(),
                    repeatedLines.Select(item => new PlanningCapacity(repeatedOrder.Value, item.Sales, company, true, true, Q(item.Amount), Q(0))).ToArray())
                    .ChangeDestination(address, actor, at), number.NumberKeyHash);
            }, ct, afterCreate: (tx, plan, token) => coverage.EstablishAsync(tx, company, plan.Id, token));
            Assert.Equal(SqlPlanStatus.Success, repeatedPlan.Status);
            var sharedGoodKey = Key(good.Value);
            var sharedStock = await inventory.OnHand.SingleAsync(x => x.Good == sharedGoodKey, ct);
            sharedStock.AmountBits = Bits(30);
            await inventory.SaveChangesAsync(ct);
            inventory.ChangeTracker.Clear();
            await using (var tx = await inventory.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct))
            {
                foreach (var item in repeatedLines)
                    await inventoryStore.CreateReservationAsync(tx.GetDbTransaction(), company, item.Fulfillment.Value, repeatedTarget.Value,
                        item.Fulfillment.Value, warehouse.Value, good.Value, Q(item.Amount), Q(item.Amount), actor, at, ct);
                await tx.CommitAsync(ct);
            }
            inventory.ChangeTracker.Clear();
            var repeatedVersion = new FulfillmentVersion(repeatedPlan.Version!);
            foreach (var item in repeatedLines)
            {
                var mapping = new[] { new ReservationConsumption(item.Fulfillment.Value, Q(item.Amount)) };
                var executed = await depart.ExecuteAsync(repeatedTarget, item.Fulfillment, repeatedVersion, item.Sales, warehouse.Value, Q(item.Amount), at, mapping, ct);
                Assert.Equal(DepartureCode.Success, executed.Code);
                var replayed = await depart.ExecuteAsync(repeatedTarget, item.Fulfillment, repeatedVersion, item.Sales, warehouse.Value, Q(item.Amount), at, mapping, ct);
                Assert.True(replayed.Replayed);
                Assert.Equal(executed.Departure!.Id, replayed.Departure!.Id);
                repeatedVersion = executed.Version!;
            }
            var repeatedDelivery = await delivery.ExecuteAsync(repeatedTarget, repeatedVersion, "deliver-repeated", "Receiver", at, ct);
            Assert.Equal(DeliveryCode.Success, repeatedDelivery.Code);
            Assert.Equal(repeatedLines.Select(item => item.Sales), repeatedDelivery.Delivery!.Lines.Select(item => item.SalesOrderLineId));
            Assert.Equal(9m, repeatedDelivery.Delivery.Lines.Sum(item => item.Quantity.Amount));
            Assert.Equal(21m, (await inventoryStore.ReadOnHandAsync(company, warehouse.Value, good.Value, ct))!.Quantity.Amount);
            Assert.Equal(5, await inventory.Departures.CountAsync(ct));
            Assert.Equal(DeliveryCode.BusinessPrecondition,
                (await delivery.ExecuteAsync(repeatedTarget, repeatedDelivery.Version, "duplicate-repeated", "Receiver", at, ct)).Code);
        }
        finally
        {
            await inventory.Database.EnsureDeletedAsync(CancellationToken.None);
        }

        DbContextOptions<T> Options<T>(string schema) where T : DbContext =>
            new DbContextOptionsBuilder<T>().UseSqlServer(connection, sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", schema)).Options;
    }

    private static JsonElement View(DepartureProposalResult result)
    {
        Assert.Equal("Success", result.Code);
        return JsonSerializer.SerializeToElement(result.View, new JsonSerializerOptions(JsonSerializerDefaults.Web));
    }

    private static JsonElement DeliveryView(SqlFulfillmentProgressResult result)
    {
        Assert.Equal("Success",result.Code);
        return JsonSerializer.SerializeToElement(result.View, new JsonSerializerOptions(JsonSerializerDefaults.Web));
    }

    private static byte[] Bits(decimal value)
    {
        using var buffer = new MemoryStream();
        using var writer = new BinaryWriter(buffer);
        foreach (var part in decimal.GetBits(value)) writer.Write(part);
        return buffer.ToArray();
    }

    private sealed record Context(ActorId Actor, CompanyId Company) : IEffectiveContext;
    private sealed class Access(Context context) : IEffectiveContextAccessor
    {
        public ValueTask<IEffectiveContext?> GetAsync(CancellationToken ct) => ValueTask.FromResult<IEffectiveContext?>(context);
    }

    private sealed class SalesReferences : ISalesDraftReferenceValidator, ISalesMaterialTransactionGuard
    {
        public Task<MonetaryAmount?> ReadSalesPriceAsync(DbTransaction tx, CompanyId company, CustomerOrderProductReference product, CancellationToken ct) => Task.FromResult<MonetaryAmount?>(new(100,new("IRR")));
        public Task<bool> ValidateAsync(DbTransaction tx, SalesOrderDraft order, CancellationToken ct) => Task.FromResult(true);
        public Task<bool> ValidateAsync(DbTransaction tx, SalesMaterialAction action, SalesOrderDraft order, CancellationToken ct) => Task.FromResult(true);
    }

    private sealed class Permissions(bool canDeliver = true) : IStockDepartureHistoryAuthorizer, IDepartureAuthorizer, IReservationAuthorizer, ISalesDraftAuthorizer, IDestinationChangeAuthorizer, IDeliveryAuthorizer, IDeliveryHistoryAuthorizer
    {
        public ValueTask<bool> CanDeliverAsync(IEffectiveContext context, CancellationToken ct) => ValueTask.FromResult(canDeliver);
        public ValueTask<bool> CanDepartAsync(IEffectiveContext context, CancellationToken ct) => ValueTask.FromResult(true);
        public ValueTask<bool> CanReadAsync(IEffectiveContext context, CancellationToken ct) => ValueTask.FromResult(true);
        public ValueTask<bool> CanMaintainAsync(IEffectiveContext context, CancellationToken ct) => ValueTask.FromResult(true);
        public ValueTask<bool> CanChangeDestinationAsync(IEffectiveContext context, CancellationToken ct) => ValueTask.FromResult(true);
        public ValueTask<bool> CanCreateAsync(IEffectiveContext context, CancellationToken ct) => ValueTask.FromResult(true);
        public ValueTask<bool> CanReleaseAsync(IEffectiveContext context, CancellationToken ct) => ValueTask.FromResult(true);
        public ValueTask<bool> CanManagePolicyAsync(IEffectiveContext context, CancellationToken ct) => ValueTask.FromResult(true);
    }
}
