using System.Data.Common;
using Hamgam.Application.Party;
using Hamgam.Application.Sales;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Party.Domain;
using Hamgam.Party.Persistence;
using Hamgam.Product.Domain;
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
            Assert.Equal("old",Assert.Single(await productStore.SearchByDisplayNameAsync(company,"old",null,25,ct)).Id.Value);
            Assert.Single(await productStore.SearchByDisplayNameAsync(company,"B",null,25,ct));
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
            await products.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO [product].[Products] ([Id],[CompanyKey],[Kind],[DisplayName]) VALUES ({stockId},{owner},1,N'Stocked legacy')",ct);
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
