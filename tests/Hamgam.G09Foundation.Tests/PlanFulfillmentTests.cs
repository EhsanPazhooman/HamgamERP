using Hamgam.Application.Fulfillment;
using Hamgam.Application.Party;
using Hamgam.Application.Security;
using Hamgam.Application.Sales;
using Hamgam.Foundation.Contracts;
using Hamgam.Fulfillment.Domain;
using Hamgam.Inventory.Contracts;
using Hamgam.Inventory.Domain;
using Hamgam.Sales.Domain;
using Xunit;
using Hamgam.Fulfillment.Persistence;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

public class PlanFulfillmentTests
{
    [Fact] public void Fulfillment_number_format_and_counter_ownership_are_stable()
    {
        Assert.Equal("FUL-000001",SqlFulfillmentPlanStore.FormatNumber(1).Value);
        Assert.Equal("FUL-1000000",SqlFulfillmentPlanStore.FormatNumber(1_000_000).Value);
        Assert.Throws<ArgumentOutOfRangeException>(()=>SqlFulfillmentPlanStore.FormatNumber(0));
        using var db=new FulfillmentDbContext(new DbContextOptionsBuilder<FulfillmentDbContext>().UseSqlServer().Options);
        var counter=new FulfillmentNumberCounterRow { Company=InternalIdentityKeyV1.Encode("company"),LastNumber=2 };
        db.Attach(counter);counter.LastNumber=1;
        Assert.Throws<InvalidOperationException>(()=>db.SaveChanges());
    }
    [Fact] public void Delivery_document_number_format_and_counter_are_stable()
    {
        Assert.Equal("DOC-000001",SqlFulfillmentPlanStore.FormatDocumentNumber(1).Value);
        Assert.Equal("DOC-1000000",SqlFulfillmentPlanStore.FormatDocumentNumber(1_000_000).Value);
        Assert.Throws<ArgumentOutOfRangeException>(()=>SqlFulfillmentPlanStore.FormatDocumentNumber(0));
        using var db=new FulfillmentDbContext(new DbContextOptionsBuilder<FulfillmentDbContext>().UseSqlServer().Options);
        var counter=new DeliveryDocumentNumberCounterRow { Company=InternalIdentityKeyV1.Encode("company"),LastNumber=2 };
        db.Attach(counter);counter.LastNumber=1;
        Assert.Throws<InvalidOperationException>(()=>db.SaveChanges());
    }
    [Fact] public async Task Delivery_storage_enforces_single_document_and_fails_closed_without_owner_coordinator()
    {
        using var db=new FulfillmentDbContext(new DbContextOptionsBuilder<FulfillmentDbContext>().UseSqlServer().Options);
        var model=db.Model.FindEntityType(typeof(FulfillmentDeliveryRow))!;
        Assert.Contains(model.GetIndexes(),x=>x.IsUnique && x.Properties.Select(p=>p.Name).SequenceEqual(new[] { "FulfillmentId" }));
        Assert.Contains(model.GetIndexes(),x=>x.IsUnique && x.Properties.Select(p=>p.Name).SequenceEqual(new[] { "DocumentId" }));
        Assert.Contains(model.GetIndexes(),x=>x.IsUnique && x.Properties.Select(p=>p.Name).SequenceEqual(new[] { "Company","DocumentNumberKeyHash" }));
        var historical=new FulfillmentDeliveryRow { Id=InternalIdentityKeyV1.Encode("delivery"),Company=InternalIdentityKeyV1.Encode("company"),FulfillmentId=InternalIdentityKeyV1.Encode("f"),DocumentId=InternalIdentityKeyV1.Encode("doc"),DocumentNumber="number",DocumentNumberKeyHash=new byte[32],Receiver="receiver",Actor=InternalIdentityKeyV1.Encode("actor"),Destination=[1] };
        db.Attach(historical); historical.Receiver="changed";
        Assert.Throws<InvalidOperationException>(()=>db.SaveChanges());
        db.ChangeTracker.Clear();
        var binding=new SqlFulfillmentPlanBinding(new SqlFulfillmentPlanStore(db));
        var result=await binding.ExecuteAsync(new("company"),new("actor"),new("f"),new("v"),"key","receiver",DateTimeOffset.UnixEpoch,
            (_,_)=>throw new InvalidOperationException("Must not run."),TestContext.Current.CancellationToken);
        Assert.Equal(DeliveryCode.TechnicalFailure,result.Code);
    }
    [Fact] public void Completed_fulfillment_requires_a_delivery_fact()
    {
        static byte[] Key(string value)=>InternalIdentityKeyV1.Encode(value);
        var header=new FulfillmentPlanRow { Id=Key("f"),Company=Key("company"),SalesOrderId=Key("so"),Number="n",NumberKeyHash=new byte[32],WarehouseId=Key("wh"),Version=new byte[8],State=2 };
        var line=new FulfillmentPlanLineRow { FulfillmentId=header.Id,Id=Key("line"),SalesLineId=Key("sales-line"),Uom=Key("kg"),QuantityBits=[1,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0] };
        Assert.Throws<InvalidOperationException>(()=>SqlFulfillmentPlanStore.Restore(header,[line]));
        Assert.Equal(FulfillmentStoredState.Completed,SqlFulfillmentPlanStore.Restore(header,[line],hasDelivery:true).State);
    }
    [Fact] public void Owner_rows_restore_provenance_and_enforce_unique_source_line()
    {
        static byte[] Key(string value)=>InternalIdentityKeyV1.Encode(value);
        var header=new FulfillmentPlanRow { Id=Key("f"),Company=Key("company"),SalesOrderId=Key("so"),Number="number",NumberKeyHash=new byte[32],WarehouseId=Key("wh"),Version=new byte[8] };
        var line=new FulfillmentPlanLineRow { FulfillmentId=header.Id,Id=Key("line"),SalesLineId=Key("sales-line"),Uom=Key("kg"),QuantityBits=[1,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0] };
        var result=SqlFulfillmentPlanStore.Restore(header,[line]);
        Assert.Equal("so",result.Plan!.SalesOrderId); Assert.Equal("sales-line",Assert.Single(result.Plan.Lines).SalesOrderLineId);
        header.State=1; Assert.Equal(FulfillmentStoredState.InProgress,SqlFulfillmentPlanStore.Restore(header,[line]).State);
        using var db=new FulfillmentDbContext(new DbContextOptionsBuilder<FulfillmentDbContext>().UseSqlServer().Options);
        var model=db.Model.FindEntityType(typeof(FulfillmentPlanLineRow))!;
        Assert.Contains(model.GetIndexes(),index=>index.IsUnique && index.Properties.Select(x=>x.Name).SequenceEqual(new[] { "FulfillmentId","SalesLineId" }));
    }
    [Fact] public void Owner_read_preserves_warehouse_change_history()
    {
        static byte[] Key(string value)=>InternalIdentityKeyV1.Encode(value);
        var header=new FulfillmentPlanRow { Id=Key("f"),Company=Key("company"),SalesOrderId=Key("so"),Number="number",NumberKeyHash=new byte[32],WarehouseId=Key("new"),Version=new byte[8] };
        var line=new FulfillmentPlanLineRow { FulfillmentId=header.Id,Id=Key("line"),SalesLineId=Key("sales-line"),Uom=Key("kg"),QuantityBits=[1,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0] };
        var change=new FulfillmentWarehouseHistoryRow { FulfillmentId=header.Id,Previous=Key("old"),Current=Key("new"),Actor=Key("actor"),At=DateTimeOffset.UnixEpoch };
        var result=SqlFulfillmentPlanStore.Restore(header,[line],[change]);
        Assert.Equal("old",Assert.Single(result.Plan!.WarehouseHistory).Previous);
        change.Current=Key("other");
        Assert.Throws<ArgumentException>(()=>SqlFulfillmentPlanStore.Restore(header,[line],[change]));
    }
    [Fact] public void Cancelled_owner_record_requires_immutable_attributed_fact()
    {
        static byte[] Key(string value)=>InternalIdentityKeyV1.Encode(value);
        var header=new FulfillmentPlanRow { Id=Key("f"),Company=Key("company"),SalesOrderId=Key("so"),Number="number",NumberKeyHash=new byte[32],WarehouseId=Key("wh"),Version=new byte[8],State=3 };
        var line=new FulfillmentPlanLineRow { FulfillmentId=header.Id,Id=Key("line"),SalesLineId=Key("sales-line"),Uom=Key("kg"),QuantityBits=[1,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0] };
        Assert.Throws<InvalidOperationException>(()=>SqlFulfillmentPlanStore.Restore(header,[line]));
        var fact=new FulfillmentCancellationRow { FulfillmentId=header.Id,Actor=Key("actor"),At=DateTimeOffset.UnixEpoch,Reason="reason" };
        var plan=SqlFulfillmentPlanStore.Restore(header,[line],[],[],fact).Plan!;
        Assert.Equal("actor",plan.Cancellation!.Actor.Value);
        Assert.Throws<InvalidOperationException>(()=>plan.ChangeDestination(new([1],[2]),new("actor"),DateTimeOffset.UnixEpoch));
        header.State=0; Assert.Throws<InvalidOperationException>(()=>SqlFulfillmentPlanStore.Restore(header,[line],[],[],fact));
    }
    [Fact] public void Destination_read_preserves_context_address_and_attributed_history()
    {
        static byte[] Key(string value)=>InternalIdentityKeyV1.Encode(value);
        var header=new FulfillmentPlanRow { Id=Key("f"),Company=Key("company"),SalesOrderId=Key("so"),Number="number",NumberKeyHash=new byte[32],WarehouseId=Key("wh"),Version=new byte[8],DestinationContext=[1],Destination=[2] };
        var line=new FulfillmentPlanLineRow { FulfillmentId=header.Id,Id=Key("line"),SalesLineId=Key("sales-line"),Uom=Key("kg"),QuantityBits=[1,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0] };
        var history=new FulfillmentDestinationHistoryRow { FulfillmentId=header.Id,CurrentContext=[1],CurrentAddress=[2],Actor=Key("actor"),At=DateTimeOffset.UnixEpoch };
        var plan=SqlFulfillmentPlanStore.Restore(header,[line],[],[history]).Plan!;
        header.Destination![0]=9;
        Assert.Equal((byte)2,Assert.Single(plan.Destination!.Address)); Assert.Equal("actor",Assert.Single(plan.DestinationHistory).Actor.Value);
        Assert.Throws<ArgumentException>(()=>SqlFulfillmentPlanStore.Restore(header,[line],[],[history]));
        var changed=plan.ChangeDestination(new FulfillmentDestination([3],[4]),new("other"),DateTimeOffset.UnixEpoch.AddMinutes(1));
        Assert.Equal(2,changed.DestinationHistory.Count); Assert.Equal((byte)2,Assert.Single(plan.Destination.Address));
    }
    [Fact] public async Task Planning_without_transaction_coordinator_fails_closed_before_database_access()
    {
        using var db=new FulfillmentDbContext(new DbContextOptionsBuilder<FulfillmentDbContext>().UseSqlServer().Options);
        var binding=new SqlFulfillmentPlanBinding(new SqlFulfillmentPlanStore(db));
        var result=await binding.ExecuteAsync(new("company"),new("actor"),new SalesOrderId("so"),new SalesOrderVersion("v"),
            (_,_,_)=>throw new InvalidOperationException("Must not run."),TestContext.Current.CancellationToken);
        Assert.Equal(PlanFulfillmentCode.TechnicalFailure,result.Code);
    }
    private sealed record Context(ActorId Actor, CompanyId Company) : IEffectiveContext;
    private sealed class Access : IEffectiveContextAccessor { public ValueTask<IEffectiveContext?> GetAsync(CancellationToken ct) => ValueTask.FromResult<IEffectiveContext?>(new Context(new("actor"), new("company"))); }
    private sealed class Auth(bool allowed) : IPlanFulfillmentAuthorizer { public ValueTask<bool> CanPlanAsync(IEffectiveContext c, CancellationToken ct) => ValueTask.FromResult(allowed); }
    private sealed class Warehouses(bool foreign) : IWarehouseStore
    {
        public ValueTask<Warehouse?> FindAsync(CompanyId c, WarehouseId id, CancellationToken ct) => ValueTask.FromResult<Warehouse?>(new(id, foreign ? new("foreign") : c));
        public ValueTask<bool> TryCreateAsync(Warehouse w, CancellationToken ct) => throw new NotSupportedException();
        public ValueTask<IReadOnlyList<Warehouse>> ListAsync(CompanyId c, WarehouseId? after, int limit, CancellationToken ct) => throw new NotSupportedException();
    }
    // Controlled inputs and outcome, not durable concurrency evidence.
    private sealed class Transaction(SalesOrderDraft order, decimal open = 0) : IPlanFulfillmentTransaction
    {
        public async ValueTask<PlanFulfillmentResult> ExecuteAsync(CompanyId company, ActorId actor, SalesOrderId source, SalesOrderVersion version, Func<SalesOrderDraft, PlanAllocation, CancellationToken, ValueTask<PlanFulfillmentResult>> decide, CancellationToken ct)
        {
            if (version.OpaqueValue != "source-v1") return new(PlanFulfillmentCode.StaleConflict);
            var capacity = new PlanningCapacity("so", "so-line", company, true, true, new(100, new("kg")), new(open, new("kg")));
            var result = await decide(order, new(new("f"), new("number"), [capacity]), ct);
            return result.Code == PlanFulfillmentCode.Success ? result with { Version = new("f-v1") } : result;
        }
    }
    private static SalesOrderDraft Source(bool committed = true, CommittedProductKind kind = CommittedProductKind.Good)
    {
        var co = new CustomerOrder(new("co"), new("company"), new("rel"), new("co-number"))
            .AddLine(new(new("co-line"), new("product"), new(100, new("kg")))).Accept(new("actor"), DateTimeOffset.UnixEpoch);
        var order = SalesOrderDraft.Derive(new("so"), new("company"), new("so-number"), co, new Dictionary<CustomerOrderLineId, SalesOrderLineId> { [new("co-line")] = new("so-line") }).SetPrice(new("so-line"), new(10, new("IRR")));
        return committed ? order.Commit(new("actor"), DateTimeOffset.UnixEpoch, new(new("company"), new("rel"), true, true, new[] { new CustomerOrderProductReference("product") }, new(CommittedPartyKind.Person, "person"), new Dictionary<CustomerOrderProductReference, CommittedProductKind> { [new("product")] = kind })) : order;
    }
    private static FulfillmentAllocation[] Lines() => [new(new("f-line"), "so-line", new(30, new("kg")))];
    [Fact] public async Task Plans_partial_committed_good_without_stock_input()
    {
        var service = new PlanFulfillment(new Access(), new Auth(true), new Warehouses(false), new Transaction(Source()));
        var result = await service.ExecuteAsync(new("so"), new("source-v1"), new("wh"), Lines(), TestContext.Current.CancellationToken);
        Assert.Equal(PlanFulfillmentCode.Success, result.Code); Assert.Equal("f-v1", result.Version!.OpaqueValue);
        Assert.Equal("so-line", Assert.Single(result.Fulfillment!.Lines).SalesOrderLineId); Assert.Equal(30, result.Fulfillment.Lines[0].Quantity.Amount);
    }
    [Fact] public async Task Planning_accepts_an_optional_attributed_destination_snapshot()
    {
        var service=new PlanFulfillment(new Access(),new Auth(true),new Warehouses(false),new Transaction(Source()));
        var result=await service.ExecuteWithDestinationAsync(new("so"),new("source-v1"),new("wh"),Lines(),new([1],[2]),TestContext.Current.CancellationToken);
        Assert.Equal(PlanFulfillmentCode.Success,result.Code);
        Assert.Equal((byte)2,Assert.Single(result.Fulfillment!.Destination!.Address));
        Assert.Equal("actor",Assert.Single(result.Fulfillment.DestinationHistory).Actor.Value);
    }
    [Fact]
    public async Task Correlated_planning_normalizes_decimals_and_preserves_line_order_and_identity()
    {
        var transaction = new CaptureCorrelation();
        var service = new PlanFulfillment(new Access(), new Auth(true), new Warehouses(false), transaction);
        FulfillmentAllocation[] lines =
        [
            new(new("line-b"), "source-b", new(50.000m, new("EA"))),
            new(new("line-a"), "source-a", new(0.0000000000000000000000000001m, new("EA")))
        ];
        var ct = TestContext.Current.CancellationToken;
        await service.ExecuteWithDestinationAsync(new("so"), new("version"), new("wh"), lines, null, ct, "fixture-command");
        var submitted = transaction.Correlation!;
        await service.ExecuteWithDestinationAsync(new("so"), new("version"), new("wh"),
            [lines[0] with { Quantity = new(50m, new("EA")) }, lines[1]], null, ct, "fixture-command", recoverOnly: true);
        Assert.Equal(submitted.KeyBytes, transaction.Correlation!.KeyBytes);
        Assert.Equal(submitted.RequestBytes, transaction.Correlation.RequestBytes);
        Assert.Equal(new[] { "actor", "fixture-command" }, JsonSerializer.Deserialize<string[]>(submitted.KeyBytes));
        using var request = JsonDocument.Parse(submitted.RequestBytes);
        var body = request.RootElement;
        Assert.Equal("so", body.GetProperty("source").GetString());
        Assert.Equal("version", body.GetProperty("version").GetString());
        Assert.Equal("wh", body.GetProperty("warehouse").GetString());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("destinationContext").ValueKind);
        Assert.Equal(JsonValueKind.Null, body.GetProperty("destinationAddress").ValueKind);
        Assert.Collection(body.GetProperty("lines").EnumerateArray(),
            line => Assert.Equal(("line-b", "source-b", "50", "EA"), ReadLine(line)),
            line => Assert.Equal(("line-a", "source-a", "1E-28", "EA"), ReadLine(line)));

        static (string?, string?, string?, string?) ReadLine(JsonElement line) =>
            (line.GetProperty("id").GetString(), line.GetProperty("source").GetString(),
                line.GetProperty("amount").GetString(), line.GetProperty("uom").GetString());
    }

    private sealed class CaptureCorrelation : IPlanFulfillmentTransaction, ICorrelatedPlanFulfillmentTransaction
    {
        public FulfillmentCreateCorrelation? Correlation { get; private set; }

        public ValueTask<PlanFulfillmentResult> ExecuteAsync(CompanyId company, ActorId actor, SalesOrderId source,
            SalesOrderVersion version, Func<SalesOrderDraft, PlanAllocation, CancellationToken, ValueTask<PlanFulfillmentResult>> decide, CancellationToken ct) =>
            throw new NotSupportedException();

        public ValueTask<PlanFulfillmentResult> ExecuteCorrelatedAsync(CompanyId company, ActorId actor, SalesOrderId source,
            SalesOrderVersion version, FulfillmentCreateCorrelation correlation,
            Func<SalesOrderDraft, PlanAllocation, CancellationToken, ValueTask<PlanFulfillmentResult>> decide, CancellationToken ct)
        {
            Assert.Equal(new ActorId("actor"), actor);
            return RecoverAsync(company, correlation, ct);
        }

        public ValueTask<PlanFulfillmentResult> RecoverAsync(CompanyId company, FulfillmentCreateCorrelation correlation, CancellationToken ct)
        {
            Assert.Equal(new CompanyId("company"), company);
            Correlation = correlation;
            return ValueTask.FromResult(new PlanFulfillmentResult(PlanFulfillmentCode.UnknownOutcome));
        }
    }

    [Fact] public async Task Rejects_capacity_ineligible_sources_and_missing_or_foreign_dependencies()
    {
        var ct = TestContext.Current.CancellationToken;
        async Task<PlanFulfillmentCode> Run(SalesOrderDraft s, decimal open = 0, bool foreign = false, string version = "source-v1") => (await new PlanFulfillment(new Access(), new Auth(true), new Warehouses(foreign), new Transaction(s, open)).ExecuteAsync(new("so"), new(version), new("wh"), Lines(), ct)).Code;
        Assert.Equal(PlanFulfillmentCode.BusinessPrecondition, await Run(Source(), open: 80));
        Assert.Equal(PlanFulfillmentCode.BusinessPrecondition, await Run(Source(false)));
        Assert.Equal(PlanFulfillmentCode.BusinessPrecondition, await Run(Source(kind: CommittedProductKind.Service)));
        Assert.Equal(PlanFulfillmentCode.BusinessPrecondition, await Run(Source(), foreign: true));
        Assert.Equal(PlanFulfillmentCode.StaleConflict, await Run(Source(), version: "old"));
        Assert.Equal(PlanFulfillmentCode.Unauthorized, (await new PlanFulfillment(new Access(), new Auth(false), new Warehouses(false), new Transaction(Source())).ExecuteAsync(new("so"), new("source-v1"), new("wh"), Lines(), ct)).Code);
        Assert.Equal(PlanFulfillmentCode.TechnicalFailure, (await new PlanFulfillment(new Access(), new Auth(true), null, null).ExecuteAsync(new("so"), new("source-v1"), new("wh"), Lines(), ct)).Code);
    }
}
