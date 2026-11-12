using Hamgam.Application.Party;
using Hamgam.Application.Sales;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Party.Contracts;
using Hamgam.Party.Domain;
using Hamgam.Product.Contracts;
using Hamgam.Product.Domain;
using Hamgam.Sales.Contracts;
using Hamgam.Sales.Domain;
using Xunit;

public class DeriveSalesOrderTests
{
    private sealed record Context(ActorId Actor, CompanyId Company) : IEffectiveContext;
    private sealed class Access : IEffectiveContextAccessor { public ValueTask<IEffectiveContext?> GetAsync(CancellationToken ct) => ValueTask.FromResult<IEffectiveContext?>(new Context(new("actor"), new("company"))); }
    private sealed class Auth : IDerivedOrderAuthorizer { public ValueTask<bool> CanDeriveAsync(IEffectiveContext c, CancellationToken ct) => ValueTask.FromResult(true); }
    private sealed class Parties : ICustomerRelationshipStore
    {
        public ValueTask<CustomerRelationship?> FindByIdAsync(CompanyId c, CustomerRelationshipId id, CancellationToken ct) => ValueTask.FromResult<CustomerRelationship?>(new(id, new PartyReference.Person(new("person")), c));
        public ValueTask<CustomerRelationship?> FindByPartyAsync(CompanyId c, PartyReference p, CancellationToken ct) => throw new NotSupportedException();
        public ValueTask<IReadOnlyList<CustomerRelationship>> ListAsync(CompanyId c, CustomerRelationshipState? s, int l, CancellationToken ct) => throw new NotSupportedException();
        public ValueTask<CreateRelationshipStoreResult> TryCreateAsync(CustomerRelationship r, CancellationToken ct) => throw new NotSupportedException();
    }
    private sealed class Products : IProductStore
    {
        public ValueTask<Product?> FindAsync(CompanyId c, ProductId id, CancellationToken ct) => ValueTask.FromResult<Product?>(new(id, c, ProductKind.Good));
        public ValueTask<bool> TryCreateAsync(Product p, CancellationToken ct) => throw new NotSupportedException();
        public ValueTask<IReadOnlyList<Product>> ListAsync(CompanyId c, ProductId? id, int n, CancellationToken ct) => throw new NotSupportedException();
    }
    // Controlled fake, not a durability or concurrency test.
    private sealed class Transaction(CustomerOrder order) : IDerivedOrderTransaction
    {
        private DerivedOrderResult? recorded; private string? recordedKey; public int Calls;
        public async ValueTask<DerivedOrderResult> ExecuteAsync(CompanyId company, ActorId actor, CustomerOrderId source, CustomerOrderVersion version, string key, Func<CustomerOrder, DerivedOrderAllocation, CancellationToken, ValueTask<DerivedOrderResult>> decide, CancellationToken ct)
        {
            if (recorded is not null && key == recordedKey) return recorded with { Replayed = true };
            if (version.OpaqueValue != "v1") return new(DerivedOrderCode.StaleConflict);
            if (recorded is not null) return new(DerivedOrderCode.DuplicateSource);
            Calls++;
            var map = order.Lines.ToDictionary(x => x.Id, x => new SalesOrderLineId("so-" + x.Id.Value));
            var result = await decide(order, new(new("so"), new("number"), map), ct);
            if (result.Code == DerivedOrderCode.Success) { recorded = result; recordedKey = key; }
            return result;
        }
    }
    private static CustomerOrder Order(bool accepted = true)
    {
        var o = new CustomerOrder(new("co"), new("company"), new("rel"), new("n"))
            .AddLine(new(new("a"), new("p"), new(1, new("kg"))))
            .AddLine(new(new("b"), new("p"), new(2, new("kg"))));
        return accepted ? o.Accept(new("actor"), DateTimeOffset.UnixEpoch) : o;
    }
    private static DeriveSalesOrder Service(IDerivedOrderTransaction? t) => new(new Access(), new Auth(), new Parties(), new Products(), t);
    [Fact] public async Task Derives_all_lines_and_replays_without_reexecution()
    {
        var tx = new Transaction(Order()); var service = Service(tx);
        var first = await service.ExecuteAsync(new("co"), new("v1"), "key", TestContext.Current.CancellationToken);
        var replay = await service.ExecuteAsync(new("co"), new("v1"), "key", TestContext.Current.CancellationToken);
        Assert.Equal(DerivedOrderCode.Success, first.Code); Assert.Equal(2, first.Order!.Lines.Count);
        Assert.NotEqual(first.Order.Lines[0].SourceLineId, first.Order.Lines[1].SourceLineId);
        Assert.Null(first.Order.Commitment); Assert.True(replay.Replayed); Assert.Same(first.Order, replay.Order); Assert.Equal(1, tx.Calls);
        Assert.Equal(DerivedOrderCode.DuplicateSource, (await service.ExecuteAsync(new("co"), new("v1"), "other", TestContext.Current.CancellationToken)).Code);
    }
    [Fact] public async Task Rejects_open_stale_and_unbound_transactions()
    {
        Assert.Equal(DerivedOrderCode.BusinessPrecondition, (await Service(new Transaction(Order(false))).ExecuteAsync(new("co"), new("v1"), "k", TestContext.Current.CancellationToken)).Code);
        Assert.Equal(DerivedOrderCode.StaleConflict, (await Service(new Transaction(Order())).ExecuteAsync(new("co"), new("old"), "k", TestContext.Current.CancellationToken)).Code);
        Assert.Equal(DerivedOrderCode.TechnicalFailure, (await Service(null).ExecuteAsync(new("co"), new("v1"), "k", TestContext.Current.CancellationToken)).Code);
    }
}
