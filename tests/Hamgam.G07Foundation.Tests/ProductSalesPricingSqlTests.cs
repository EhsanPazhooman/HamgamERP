using System.Data.Common;
using System.Security.Cryptography;
using System.Text;
using Hamgam.Application.Party;
using Hamgam.Application.Sales;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Party.Domain;
using Hamgam.Party.Persistence;
using Hamgam.Product.Domain;
using Hamgam.Product.Contracts;
using Hamgam.Product.Persistence;
using Hamgam.Sales.Domain;
using Hamgam.Sales.Contracts;
using Hamgam.Sales.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage;
using Hamgam.Inventory.Persistence;
using Xunit;

public sealed class ProductSalesPricingSqlTests
{
    private sealed record Context(ActorId Actor,CompanyId Company) : IEffectiveContext;
    private sealed class Access(Context context) : IEffectiveContextAccessor, IDirectSalesDraftAuthorizer, IDirectSalesDraftMaintenanceAuthorizer, ICommitSalesOrderAuthorizer, IDerivedOrderAuthorizer, ISalesDraftAuthorizer, ISalesOrderActionAuthorizer
    {
        public ValueTask<IEffectiveContext?> GetAsync(CancellationToken ct)=>ValueTask.FromResult<IEffectiveContext?>(context);
        public ValueTask<bool> CanCreateAsync(IEffectiveContext value,CancellationToken ct)=>ValueTask.FromResult(true);
        public ValueTask<bool> CanMaintainDirectAsync(IEffectiveContext value,CancellationToken ct)=>ValueTask.FromResult(true);
        public ValueTask<bool> CanCommitAsync(IEffectiveContext value,CancellationToken ct)=>ValueTask.FromResult(true);
        public ValueTask<bool> CanDeriveAsync(IEffectiveContext value,CancellationToken ct)=>ValueTask.FromResult(true);
        public ValueTask<bool> CanMaintainAsync(IEffectiveContext value,CancellationToken ct)=>ValueTask.FromResult(true);
        public ValueTask<bool> CanReadAsync(IEffectiveContext value,CancellationToken ct)=>ValueTask.FromResult(true);
        public ValueTask<bool> CanAcceptAsync(IEffectiveContext value,CancellationToken ct)=>ValueTask.FromResult(true);
    }
    private sealed class FixtureUnits : ICustomerOrderUnitReferenceValidator
    {
        public Task<bool> ValidateAsync(DbTransaction transaction,CompanyId company,CustomerOrderLine line,CancellationToken ct)
            => Task.FromResult(company.Value=="fixture" && line.Quantity.Uom.Value=="EA" && line.Quantity.Amount>0);
    }

    [Fact]
    public async Task Product_bundles_keep_customized_order_snapshots_and_repeated_lines_through_recovery_and_sales()
    {
        var server = Environment.GetEnvironmentVariable("HAMGAM_PRICING_SQL_SERVER");
        if (string.IsNullOrWhiteSpace(server)) Assert.Skip("Isolated pricing SQL server opt-in required.");
        var catalog = "HamgamBundles_" + Guid.NewGuid().ToString("N");
        var connection = $"Server={server};Database={catalog};Integrated Security=True;Encrypt=True;TrustServerCertificate=True;Pooling=False";
        DbContextOptions<T> Options<T>(string schema) where T : DbContext => new DbContextOptionsBuilder<T>()
            .UseSqlServer(connection, sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", schema)).Options;
        await using var products = new ProductDbContext(Options<ProductDbContext>("product"));
        await using var parties = new PartyDbContext(Options<PartyDbContext>("party"));
        await using var sales = new SalesOrderPersistenceContext(Options<SalesOrderPersistenceContext>("sales"));
        var ct = TestContext.Current.CancellationToken;
        var company = new CompanyId("fixture");
        var foreign = new CompanyId("foreign");
        var actor = new ActorId("actor");
        var access = new Access(new(actor, company));
        var relation = new CustomerRelationshipReference("relationship");
        var productStore = new EfProductStore(products);
        var partyStore = new EfCustomerRelationshipStore(parties);
        var bundles = new EfProductBundleStore(products);
        var units = new FixtureUnits();
        var writer = new SqlCustomerOrderCreator(sales);
        var coordinator = new CoordinatedCustomerOrderCreator(writer, sales, units, checkpointGoodOnly:true, contexts:access);
        var reader = new SqlCustomerOrderReader(sales);
        var definition = new BundleDefinition("KIT-1", "پکیج اول", "شرح", [new(new("a"), 2), new(new("b"), 0.25m)]);
        try
        {
            await products.Database.MigrateAsync(ct);
            await parties.Database.MigrateAsync(ct);
            await sales.Database.MigrateAsync(ct);
            Assert.Equal(Hamgam.Party.Contracts.CreateRelationshipStoreResult.Created,
                await partyStore.TryCreateAsync(new(new(relation.Value), new PartyReference.Company(new("party")), company), ct));
            foreach (var (productId, owner, price) in new[] { ("a", company, 10m), ("b", company, 30m), ("foreign-good", foreign, 1m) })
                Assert.True(await productStore.TryCreateAsync(new(new(productId), owner, ProductKind.Good, productId, new(price, new("IRR")), uom:new("EA")), ct));
            Assert.True(await productStore.TryCreateAsync(new(new("unpriced"), company, ProductKind.Service, "Service"), ct));

            foreach (var invalid in new[] { definition with { Name = " " }, definition with { Code = "" },
                definition with { Components = [] }, definition with { Components = [new(new("a"), 0)] },
                definition with { Components = [new(new("foreign-good"), 1)] },
                definition with { Components = [new(new("missing"), 1)] } })
                Assert.Equal(BundleWriteCode.InvalidInput, (await bundles.SaveAsync(company, null, null, invalid, ct)).Code);
            var first = (await bundles.SaveAsync(company, null, null, definition, ct)).Id!.Value;
            var secondDefinition = new BundleDefinition("KIT-2", "پکیج دوم", null, [new(new("a"), 3)]);
            var second = (await bundles.SaveAsync(company, null, null, secondDefinition, ct)).Id!.Value;
            Assert.Equal(BundleWriteCode.DuplicateCode, (await bundles.SaveAsync(company, null, null, definition with { Code = " kit-1 " }, ct)).Code);
            Assert.Equal(BundleWriteCode.Success, (await bundles.SaveAsync(foreign, null, null,
                definition with { Components = [new(new("foreign-good"), 1)] }, ct)).Code);
            var missing = (await bundles.SaveAsync(company, null, null,
                new("KIT-3", "Incomplete value", null, [new(new("a"), 1), new(new("unpriced"), 1)]), ct)).Id!.Value;
            Assert.Null((await bundles.ReadAsync(company, missing, false, ct))!.CurrentValue());
            Assert.Null(await bundles.ReadAsync(foreign, first, false, ct));
            Assert.Equal(BundleWriteCode.NotFound, (await bundles.DeactivateAsync(foreign, first, "version", ct)).Code);
            Assert.Equal(first, Assert.Single(await bundles.SearchAsync(company, true, "kit-1", 0, 25, ct)).Id);
            Assert.Equal(second, Assert.Single(await bundles.SearchAsync(company, true, "دوم", 0, 25, ct)).Id);
            var master = (await bundles.ReadAsync(company, first, false, ct))!;
            Assert.Equal(27.5m, master.CurrentValue());
            Assert.All(master.Components, component => Assert.Equal("EA", component.Product.Uom!.Value));

            var group1 = new CustomerOrderBundle(Guid.NewGuid(), definition.Code, definition.Name);
            var group2 = new CustomerOrderBundle(Guid.NewGuid(), secondDefinition.Code, secondDefinition.Name);
            CustomerOrderLine Line(string id, string product, decimal quantity, CustomerOrderBundle? group = null) =>
                new(new(id), new(product), new(quantity, new("EA")), group);
            var lines = new[] { Line("one", "a", 4.5m, group1), Line("custom", "b", 2, group2),
                Line("two", "a", 3, group2), Line("independent", "a", 5) };
            var invalidSnapshot = new[] { Line("invalid", "a", 1, new(Guid.NewGuid(), definition.Code, "Wrong name")) };
            Assert.Equal(AtomicOrderCreateStatus.ReferenceUnavailable, (await coordinator.CreateAsync(company, new("invalid"), relation,
                invalidSnapshot, "invalid-snapshot", _ => Task.FromResult(true), ct)).Status);
            sales.ChangeTracker.Clear();
            var id = new CustomerOrderId("grouped");
            var created = await coordinator.CreateAsync(company, id, relation, lines, "create-grouped", _ => Task.FromResult(true), ct, "یادداشت");
            Assert.Equal(AtomicOrderCreateStatus.Created, created.Status);
            sales.ChangeTracker.Clear();
            Assert.Equal(lines, (await reader.FindByIdAsync(company, id, ct))!.Lines);
            Assert.Equal(new[] { 2m, 0.25m }, (await bundles.ReadAsync(company, first, false, ct))!.Components.Select(x => x.Quantity));
            Assert.Single((await bundles.ReadAsync(company, second, false, ct))!.Components);

            var currentA = (await productStore.FindAsync(company, new("a"), ct))!;
            Assert.NotNull(await productStore.UpdateSalesPriceAsync(company, currentA.Id, currentA.Version!, new(12, new("IRR")), ct));
            Assert.Equal(31.5m, (await bundles.ReadAsync(company, first, false, ct))!.CurrentValue());
            Assert.Equal(BundleWriteCode.Success, (await bundles.SaveAsync(company, first, master.Bundle.Version,
                definition with { Code = "KIT-NEW", Name = "نام جدید", Components = [new(new("b"), 7)] }, ct)).Code);
            var edited = (await bundles.ReadAsync(company, first, false, ct))!;
            Assert.Equal("KIT-NEW", edited.Bundle.Code);
            Assert.Equal("b", Assert.Single(edited.Components).Product.Id.Value);
            Assert.Equal(BundleWriteCode.StaleConflict, (await bundles.DeactivateAsync(company, first, master.Bundle.Version, ct)).Code);
            Assert.Equal(BundleWriteCode.Success, (await bundles.DeactivateAsync(company, first, edited.Bundle.Version, ct)).Code);
            Assert.Null(await bundles.ReadAsync(company, first, true, ct));
            Assert.Empty(await bundles.SearchAsync(company, true, "KIT-NEW", 0, 25, ct));
            Assert.False((await bundles.ReadAsync(company, first, false, ct))!.Bundle.Active);
            Assert.Equal(lines, (await reader.FindByNumberAsync(company, created.Order!.BusinessNumber, ct))!.Lines);

            var recovered = await writer.RecoverByActorAndKeyAsync(company, actor, "create-grouped", ct);
            Assert.Equal(AtomicOrderCreateStatus.Replayed, recovered.Status);
            Assert.Equal(lines, recovered.Order!.Lines);
            Assert.Equal("یادداشت", recovered.Order.Notes);
            Assert.Equal(created.Version, recovered.Version);
            Assert.Equal(AtomicOrderCreateStatus.RecoveryUnavailable, (await writer.RecoverByActorAndKeyAsync(company, new("other"), "create-grouped", ct)).Status);
            var moved = lines.ToArray();
            moved[0] = Line("one", "a", 4.5m, group2);
            Assert.Equal(AtomicOrderCreateStatus.Conflict, (await writer.RecoverMatchingAsync(company, actor, relation, moved, "create-grouped", ct, "یادداشت")).Status);
            var retry = await coordinator.CreateAsync(company, new("retry"), relation, lines, "create-grouped",
                _ => throw new InvalidOperationException("A replay must precede owner validation."), ct, "یادداشت");
            Assert.Equal(AtomicOrderCreateStatus.Replayed, retry.Status);
            Assert.Equal(id, retry.Order!.Id);
            Assert.Single(await sales.Headers.ToListAsync(ct));
            sales.ChangeTracker.Clear();

            var policy = new SqlCheckpointApprovalPolicy();
            var validator = new SqlCustomerOrderMaintenanceReferenceValidator(units);
            var maintenance = new SqlCustomerOrderMaintenance(sales);
            var actions = new CustomerOrderActions(access, access, partyStore, productStore, policy,
                new SqlCustomerOrderMaintenanceAdapter(maintenance, validator),
                new SqlCustomerOrderAcceptanceAdapter(maintenance, access, new SqlCustomerOrderAcceptanceCoordinator(policy), validator, true), TimeProvider.System);
            var quote = new AcceptancePricing(lines.Select(x => new AcceptedLinePrice(x.Id.Value, x.Product.Value == "a" ? 12 : 30)).ToArray(), 10);
            var accepted = await actions.AcceptAsync(id, created.Version, "accept-grouped", ct, quote);
            Assert.Equal(CustomerOrderActionCode.Success, accepted.Code);
            Assert.Equal("200", accepted.Order!.Pricing!.Totals(lines).Net.Amount);
            Assert.Equal(lines, accepted.Order.Lines);
            Assert.Equal(SqlMaintenanceStatus.Replayed, (await maintenance.RecoverAcceptanceAsync(company, actor, id,
                created.Version!, "accept-grouped", ct, pricing:quote)).Status);
            var referenceValidator = new SqlSalesDraftReferenceValidator(validator, policy);
            var drafts = new SqlSalesDraftStore(sales, referenceValidator);
            var derive = new DeriveSalesOrder(access, access, partyStore, productStore, new SqlDeriveSalesOrderTransaction(sales, drafts,
                new SqlSalesDraftNumberIssuer(sales, new CheckpointSalesDraftNumberPolicy()), new SqlSalesMaterialReplayStore(sales), referenceValidator));
            var derived = await derive.ExecuteAsync(id, accepted.Version, "derive-grouped", ct);
            Assert.Equal(DerivedOrderCode.Success, derived.Code);
            Assert.Equal(lines.Select(x => x.Id), derived.Order!.Lines.Select(x => x.SourceLineId));
            Assert.Equal(12.5m, derived.Order.Lines.Where(x => x.Product.Value == "a").Sum(x => x.Quantity.Amount));
            Assert.Equal(4, derived.Order.Lines.Select(x => x.Id).Distinct().Count());
            Assert.Equal(10m, derived.Order.Discount);
            var commit = new CommitSalesOrder(access, access, partyStore, productStore, policy,
                new SqlCommitSalesOrderTransaction(sales, drafts, new SqlSalesMaterialReplayStore(sales), referenceValidator), TimeProvider.System, reader);
            var committed = await commit.ExecuteAsync(derived.Order.Id, derived.Version, "commit-grouped", ct);
            Assert.Equal(CommitSalesOrderCode.Success, committed.Code);
            Assert.Equal(12.5m, committed.Order!.Commitment!.Lines.Where(x => x.Product.Value == "a").Sum(x => x.Quantity.Amount));
            Assert.Equal(4, committed.Order.Commitment.Lines.Select(x => x.Id).Distinct().Count());
        }
        finally { await products.Database.EnsureDeletedAsync(CancellationToken.None); }
    }

    [Fact]
    public async Task Legacy_product_migration_and_direct_sales_capture_preserve_prices_and_company_scope()
    {
        var server=Environment.GetEnvironmentVariable("HAMGAM_PRICING_SQL_SERVER");
        if(string.IsNullOrWhiteSpace(server)) Assert.Skip("Isolated pricing SQL server opt-in required.");
        var catalog="HamgamPricing_"+Guid.NewGuid().ToString("N");
        var connection=$"Server={server};Database={catalog};Integrated Security=True;Encrypt=True;TrustServerCertificate=True;Pooling=False";
        DbContextOptions<T> Options<T>(string schema) where T:DbContext => new DbContextOptionsBuilder<T>().UseSqlServer(connection,x=>x.MigrationsHistoryTable("__EFMigrationsHistory",schema)).Options;
        await using var products=new ProductDbContext(Options<ProductDbContext>("product"));
        await using var parties=new PartyDbContext(Options<PartyDbContext>("party"));
        await using var sales=new SalesOrderPersistenceContext(Options<SalesOrderPersistenceContext>("sales"));
        await using var inventory=new InventoryDbContext(Options<InventoryDbContext>("inventory"));
        var ct=TestContext.Current.CancellationToken;
        var company=new CompanyId("fixture");
        var authority=new Access(new(new("actor"),company));
        var relation=new CustomerRelationshipReference("relationship");
        var productStore=new EfProductStore(products,new SqlProductUomHistoryGuard());
        var partyStore=new EfCustomerRelationshipStore(parties);
        var policy=new SqlCheckpointApprovalPolicy();
        var references=new SqlSalesDraftReferenceValidator(new SqlCustomerOrderMaintenanceReferenceValidator(new FixtureUnits()),policy);
        var drafts=new SqlSalesDraftStore(sales,references);
        var issuer=new SqlSalesDraftNumberIssuer(sales,new CheckpointSalesDraftNumberPolicy());
        var coordinator=new SqlDirectSalesCoordinator(sales,drafts,issuer,authority,authority,authority);
        DerivedSalesOrderLine Line(string id,string product,decimal quantity,MonetaryAmount? supplied=null) => new(new(id),null,new(product),new(quantity,new("EA")),supplied);
        try
        {
            await products.GetService<IMigrator>().MigrateAsync("20261124135601_AddProductDisplayName",ct);
            var oldId=InternalIdentityKeyV1.Encode("old");var owner=InternalIdentityKeyV1.Encode(company.Value);
            await products.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO [product].[Products] ([Id],[CompanyKey],[Kind],[DisplayName]) VALUES ({oldId},{owner},1,N'Legacy good')",ct);
            await products.Database.MigrateAsync(ct);
            await parties.Database.MigrateAsync(ct);
            await sales.Database.MigrateAsync(ct);
            await inventory.Database.MigrateAsync(ct);
            var old=await productStore.FindAsync(company,new("old"),ct);
            Assert.NotNull(old);Assert.Null(old.SalesUnitPrice);Assert.Null(old.Uom);Assert.NotNull(old.Version);
            Assert.Equal(Hamgam.Party.Contracts.CreateRelationshipStoreResult.Created,await partyStore.TryCreateAsync(new(new(relation.Value),new PartyReference.Company(new("party")),company),ct));
            Assert.True(await productStore.TryCreateAsync(new(new("a"),company,ProductKind.Good,"A",new(12.5m,new("IRR")),uom:new("EA")),ct));
            Assert.True(await productStore.TryCreateAsync(new(new("b"),company,ProductKind.Good,"B",new(100,new("IRR")),uom:new("EA")),ct));
            Assert.Equal("old",Assert.Single(await productStore.SearchAsync(company,"old",null,25,ct)).Id.Value);
            Assert.Single(await productStore.SearchAsync(company,"B",null,25,ct));
            Assert.Single(await partyStore.PageActiveAsync(company,"relationship",null,25,ct));
            var configured=await productStore.UpdateUomAsync(company,old.Id,old.Version!,new("EA"),ct);
            Assert.Equal(new UomId("EA"),configured!.Uom);
            Assert.Null(await productStore.UpdateUomAsync(company,old.Id,old.Version!,new("EA"),ct));
            var unusedChanged=await productStore.UpdateUomAsync(company,old.Id,configured.Version!,new("KG"),ct);
            Assert.Equal(new UomId("KG"),unusedChanged!.Uom);
            Assert.NotNull(await productStore.UpdateUomAsync(company,old.Id,unusedChanged.Version!,new("EA"),ct));
            var stockId=InternalIdentityKeyV1.Encode("stock-legacy");
            var warehouse=InternalIdentityKeyV1.Encode("stock-warehouse");
            var each=InternalIdentityKeyV1.Encode("EA");
            var amount=decimal.GetBits(3m).SelectMany(BitConverter.GetBytes).ToArray();
            await products.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO [product].[Products] ([Id],[CompanyKey],[Kind],[DisplayName],[Code]) VALUES ({stockId},{owner},1,N'Stocked legacy',N'stocked')",ct);
            await inventory.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO [inventory].[OnHand] ([Company],[Warehouse],[Good],[Uom],[AmountBits]) VALUES ({owner},{warehouse},{stockId},{each},{amount})",ct);
            var stocked=await productStore.FindAsync(company,new("stock-legacy"),ct);
            Assert.Null(await productStore.UpdateUomAsync(company,stocked!.Id,stocked.Version!,new("KG"),ct));
            var stockedConfigured=await productStore.UpdateUomAsync(company,stocked.Id,stocked.Version!,new("EA"),ct);
            Assert.NotNull(stockedConfigured);
            Assert.Null(await productStore.UpdateUomAsync(company,stocked.Id,stockedConfigured.Version!,new("KG"),ct));
            Assert.Equal("MissingProductPrice",(await coordinator.CreateAsync(relation,[Line("a","a",2),Line("old","old",1)],"missing",ct:ct)).Code);
            Assert.Equal("InvalidInput",(await coordinator.CreateAsync(relation,[Line("a","a",2,new(1,new("IRR")))],"override",ct:ct)).Code);
            Assert.Empty(await sales.DraftHeaders.ToListAsync(ct));
            var order=await coordinator.CreateAsync(relation,[Line("a","a",2),Line("b","b",3)],"create",ct:ct);
            Assert.Equal("Success",order.Code);
            Assert.Equal("325",SalesOrderAmounts.Total(order.Order!.Lines)!.Amount);
            var retired=new SqlSalesPriceRecovery(sales,drafts,authority,authority,TimeProvider.System);
            var overrideAttempt=await retired.ExecuteAsync(order.Order.Id,order.Version,new("a"),new(1,new("IRR")),"retired-override",ct);
            Assert.Equal("BusinessPrecondition",overrideAttempt.Code);
            var unchanged=await drafts.FindAsync(company,order.Order.Id,ct);
            Assert.Equal(order.Version!.OpaqueValue,unchanged.Version);
            Assert.Equal(12.5m,unchanged.Order!.Lines[0].Price!.Amount);
            var a=await productStore.FindAsync(company,new("a"),ct);
            var changed=await productStore.UpdateSalesPriceAsync(company,a!.Id,a.Version!,new(25,new("IRR")),ct);
            Assert.NotNull(changed);Assert.Equal(25m,changed.SalesUnitPrice!.Amount);
            Assert.Equal(new UomId("EA"),changed.Uom);
            Assert.Null(await productStore.UpdateUomAsync(company,a.Id,changed.Version!,new("KG"),ct));
            Assert.Null(await productStore.UpdateSalesPriceAsync(company,a.Id,a.Version!,new(30,new("IRR")),ct));
            Assert.Null(await productStore.UpdateSalesPriceAsync(new("foreign"),a.Id,changed.Version!,new(30,new("IRR")),ct));
            var quantity=await coordinator.MaintainAsync(order.Order.Id,order.Version!,"quantity","put",null,null,Line("a","a",4),ct:ct);
            Assert.Equal("Success",quantity.Code);Assert.Equal(12.5m,quantity.Order!.Lines[0].Price!.Amount);
            var added=await coordinator.MaintainAsync(order.Order.Id,quantity.Version!,"add","put",null,null,Line("new","a",1),ct:ct);
            Assert.Equal("Success",added.Code);Assert.Equal(25m,added.Order!.Lines.Single(x=>x.Id.Value=="new").Price!.Amount);
            var replaced=await coordinator.MaintainAsync(order.Order.Id,added.Version!,"replace","put",null,null,Line("b","a",3),ct:ct);
            Assert.Equal("Success",replaced.Code);Assert.Equal(25m,replaced.Order!.Lines.Single(x=>x.Id.Value=="b").Price!.Amount);
            var commitment=new CommitSalesOrder(authority,authority,partyStore,productStore,policy,new SqlCommitSalesOrderTransaction(sales,drafts,new SqlSalesMaterialReplayStore(sales),references),TimeProvider.System,null);
            var committed=await commitment.ExecuteAsync(order.Order.Id,replaced.Version,"commit",ct);
            Assert.Equal(CommitSalesOrderCode.Success,committed.Code);
            var currentSnapshot=Encoding.UTF8.GetString(SqlSalesMaterialReplayStore.CaptureSnapshot(committed.Order!));
            const string financialFields=",\"Discount\":null,\"CommittedDiscount\":null}";
            Assert.EndsWith(financialFields,currentSnapshot);
            var legacyHash=SHA256.HashData(Encoding.UTF8.GetBytes(currentSnapshot[..^financialFields.Length]+"}"));
            Assert.True(SqlSalesMaterialReplayStore.MatchesCoverageSnapshot(committed.Order!,legacyHash));
            await productStore.UpdateSalesPriceAsync(company,a.Id,changed.Version!,new(50,new("IRR")),ct);
            var historical=await drafts.FindAsync(company,order.Order.Id,ct);
            Assert.Equal(12.5m,historical.Order!.Commitment!.Lines[0].Price.Amount);
            Assert.Equal("150",SalesOrderAmounts.Total(historical.Order.Lines)!.Amount);
            var later=await coordinator.CreateAsync(relation,[Line("later","a",1)],"later",ct:ct);
            Assert.Equal("Success",later.Code);Assert.Equal(50m,later.Order!.Lines[0].Price!.Amount);
            var actor=new ActorId("actor");var customerId=new CustomerOrderId("customer");
            var customerLines=new CustomerOrderLine[]{new(new("line-a"),new("a"),new(2,new("EA"))),new(new("line-b"),new("b"),new(1,new("EA")))};
            var customerReferences=new SqlCustomerOrderMaintenanceReferenceValidator(new FixtureUnits());
            var wrongLines=new CustomerOrderLine[]{new(new("wrong"),new("a"),new(1,new("KG")))};
            var rejected=await new SqlCustomerOrderCreator(sales).CreateWithActorAsync(company,new("rejected"),relation,wrongLines,"wrong-unit",
                token=>customerReferences.ValidateReferencesAsync(sales.Database.CurrentTransaction!.GetDbTransaction(),
                    company,relation,wrongLines,token,requireActive:true,requireGood:true,requireConfiguredUnit:true),actor,ct);
            Assert.Equal(AtomicOrderCreateStatus.ReferenceUnavailable,rejected.Status);
            sales.ChangeTracker.Clear();
            var customer=await new SqlCustomerOrderCreator(sales).CreateWithActorAsync(company,customerId,relation,
                customerLines,"customer-create",token=>customerReferences.ValidateReferencesAsync(sales.Database.CurrentTransaction!.GetDbTransaction(),
                    company,relation,customerLines,token,requireActive:true,requireGood:true,requireConfiguredUnit:true),actor,ct);
            Assert.NotNull(customer.Version);sales.ChangeTracker.Clear();
            var afterPriceEdit = (await productStore.FindAsync(company, new("a"), ct))!;
            var detailsEdited = await productStore.UpdateDetailsAsync(company, afterPriceEdit.Id, afterPriceEdit.Version!, "Renamed A", "NEW-A", ct);
            Assert.NotNull(detailsEdited);
            Assert.Equal("Renamed A", detailsEdited.DisplayName);
            Assert.Equal((afterPriceEdit.Id, afterPriceEdit.SalesUnitPrice, afterPriceEdit.Uom),
                (detailsEdited.Id, detailsEdited.SalesUnitPrice, detailsEdited.Uom));
            var existingCustomer = (await new SqlCustomerOrderReader(sales).FindByIdAsync(company, customerId, ct))!;
            Assert.Equal(customerLines.Select(x => (x.Product, x.Quantity)), existingCustomer.Lines.Select(x => (x.Product, x.Quantity)));
            var committedAfterEdit = await drafts.FindAsync(company, order.Order.Id, ct);
            Assert.Equal(currentSnapshot, Encoding.UTF8.GetString(SqlSalesMaterialReplayStore.CaptureSnapshot(committedAfterEdit.Order!)));
            var accepted=await new SqlCustomerOrderMaintenance(sales).AcceptAsync(company,actor,customerId,customer.Version!,"customer-accept",
                (_,_)=>Task.FromResult(true),(current,_)=>Task.FromResult<CustomerOrder?>(current.Accept(actor,DateTimeOffset.UtcNow)),(_,_,_)=>Task.FromResult(true),(_,_,_,_)=>Task.CompletedTask,ct);
            Assert.NotNull(accepted.Version);sales.ChangeTracker.Clear();
            var derive=new DeriveSalesOrder(authority,authority,partyStore,productStore,new SqlDeriveSalesOrderTransaction(sales,drafts,issuer,new SqlSalesMaterialReplayStore(sales),references));
            var derived=await derive.ExecuteAsync(customerId,accepted.Version,"derive",ct);
            Assert.Equal(DerivedOrderCode.Success,derived.Code);Assert.Null(derived.Order!.Commitment);
            Assert.Equal("200",SalesOrderAmounts.Total(derived.Order.Lines)!.Amount);
            Assert.Equal(customerLines.Select(line=>line.Quantity),derived.Order.Lines.Select(line=>line.Quantity));
            Assert.Null(derived.Order.Discount); // Legacy accepted order retains its original behavior.
            var pricedId=new CustomerOrderId("priced-customer");
            var pricedCustomer=await new SqlCustomerOrderCreator(sales).CreateWithActorAsync(company,pricedId,relation,customerLines,"priced-create",_=>Task.FromResult(true),actor,ct);
            Assert.NotNull(pricedCustomer.Version);sales.ChangeTracker.Clear();
            var actions=new CustomerOrderActions(authority,authority,partyStore,productStore,policy,
                new SqlCustomerOrderMaintenanceAdapter(new(sales),customerReferences),
                new SqlCustomerOrderAcceptanceAdapter(new(sales),authority,new SqlCustomerOrderAcceptanceCoordinator(policy),customerReferences,true),TimeProvider.System);
            var quoted=new AcceptancePricing([new("line-a",50),new("line-b",100)],20);
            var pricedProduct=await productStore.FindAsync(company,new("a"),ct);
            var repriced=await productStore.UpdateSalesPriceAsync(company,pricedProduct!.Id,pricedProduct.Version!,new(60,new("IRR")),ct);
            Assert.NotNull(repriced);
            Assert.Equal(CustomerOrderActionCode.StaleConflict,(await actions.AcceptAsync(pricedId,pricedCustomer.Version,"stale-price",ct,quoted)).Code);
            var open=await new SqlCustomerOrderReader(sales).FindByIdAsync(company,pricedId,ct);Assert.Equal(CustomerOrderState.Open,open!.State);Assert.Null(open.Pricing);
            var excessive=new AcceptancePricing([new("line-a",60),new("line-b",100)],221);
            Assert.Equal(CustomerOrderActionCode.InvalidInput,(await actions.AcceptAsync(pricedId,pricedCustomer.Version,"invalid-discount",ct,excessive)).Code);
            var reviewed=new AcceptancePricing([new("line-a",60),new("line-b",100)],20);
            var pricedAccepted=await actions.AcceptAsync(pricedId,pricedCustomer.Version,"priced-accept",ct,reviewed);
            Assert.Equal(CustomerOrderActionCode.Success,pricedAccepted.Code);
            Assert.Equal("220",pricedAccepted.Order!.Pricing!.Totals(customerLines).Gross.Amount);
            Assert.Equal("200",pricedAccepted.Order.Pricing.Totals(customerLines).Net.Amount);
            Assert.Equal(20m,pricedAccepted.Order.Pricing.Discount);
            var receipt=await new SqlCustomerOrderMaintenance(sales).RecoverAcceptanceAsync(company,actor,pricedId,pricedCustomer.Version!,"priced-accept",ct,pricing:reviewed);
            Assert.Equal(SqlMaintenanceStatus.Replayed,receipt.Status);Assert.True(AcceptancePricing.Equal(reviewed,receipt.Order!.Pricing));
            Assert.Equal(SqlMaintenanceStatus.IdempotencyConflict,(await new SqlCustomerOrderMaintenance(sales).RecoverAcceptanceAsync(company,actor,pricedId,pricedCustomer.Version!,"priced-accept",ct,pricing:new([new("line-a",60),new("line-b",100)],21))).Status);
            Assert.NotNull(await productStore.UpdateSalesPriceAsync(company,repriced!.Id,repriced.Version!,new(70,new("IRR")),ct));
            var pricedDerived=await derive.ExecuteAsync(pricedId,pricedAccepted.Version,"priced-derive",ct);
            Assert.Equal(DerivedOrderCode.Success,pricedDerived.Code);Assert.Equal(20m,pricedDerived.Order!.Discount);
            Assert.Equal(60m,pricedDerived.Order.Lines[0].Price!.Amount);
            Assert.Equal("200",SalesOrderAmounts.WithDiscount(pricedDerived.Order.Lines,pricedDerived.Order.Discount!.Value)!.Net.Amount);
            var derivedReplay=await derive.ExecuteAsync(pricedId,pricedAccepted.Version,"priced-derive",ct);
            Assert.True(derivedReplay.Replayed);Assert.Equal(20m,derivedReplay.Order!.Discount);
            var pricedCommitment=new CommitSalesOrder(authority,authority,partyStore,productStore,policy,new SqlCommitSalesOrderTransaction(sales,drafts,new SqlSalesMaterialReplayStore(sales),references),TimeProvider.System,new SqlCustomerOrderReader(sales));
            var pricedCommitted=await pricedCommitment.ExecuteAsync(pricedDerived.Order.Id,pricedDerived.Version,"priced-commit",ct);
            Assert.Equal(CommitSalesOrderCode.Success,pricedCommitted.Code);Assert.Equal(20m,pricedCommitted.Order!.Commitment!.Discount);
            Assert.Equal(60m,pricedCommitted.Order.Commitment.Lines[0].Price.Amount);
            var commitReplay=await pricedCommitment.ExecuteAsync(pricedDerived.Order.Id,pricedDerived.Version,"priced-commit",ct);
            Assert.True(commitReplay.Replayed);Assert.Equal(20m,commitReplay.Order!.Commitment!.Discount);
            var savedPriced=await drafts.FindAsync(company,pricedDerived.Order.Id,ct);
            Assert.Equal(20m,savedPriced.Order!.Discount);Assert.Equal(20m,savedPriced.Order.Commitment!.Discount);
            Assert.Null((await new SqlCustomerOrderReader(sales).FindByIdAsync(company,customerId,ct))!.Pricing);
            var missingId=new CustomerOrderId("missing-price-order");
            var missing=await new SqlCustomerOrderCreator(sales).CreateWithActorAsync(company,missingId,relation,[new(new("missing-line"),new("old"),new(1,new("EA")))],"missing-create",_=>Task.FromResult(true),actor,ct);
            sales.ChangeTracker.Clear();
            Assert.Equal(CustomerOrderActionCode.StaleConflict,(await actions.AcceptAsync(missingId,missing.Version,"missing-price-accept",ct,new([new("missing-line",1)],0))).Code);
            Assert.Equal(CustomerOrderState.Open,(await new SqlCustomerOrderReader(sales).FindByIdAsync(company,missingId,ct))!.State);
        }
        finally {await products.Database.EnsureDeletedAsync(CancellationToken.None);}
    }
}
