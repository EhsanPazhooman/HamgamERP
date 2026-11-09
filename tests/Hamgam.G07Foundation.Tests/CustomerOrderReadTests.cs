using Hamgam.Application.Party;
using Hamgam.Application.Sales;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Contracts;
using Hamgam.Sales.Domain;
using Xunit;

public sealed class CustomerOrderReadTests
{
    private static readonly CompanyId A = new("a"), B = new("b");
    private sealed record Context(ActorId Actor, CompanyId Company) : IEffectiveContext;
    private sealed class Access(IEffectiveContext? context) : IEffectiveContextAccessor { public ValueTask<IEffectiveContext?> GetAsync(CancellationToken ct) => ValueTask.FromResult(context); }
    private sealed class Auth(bool allowed) : ISalesReadAuthorizer { public ValueTask<bool> CanReadCustomerOrdersAsync(IEffectiveContext context, CancellationToken ct) => ValueTask.FromResult(allowed); }
    private sealed class Store : ICustomerOrderReader
    {
        public readonly List<CustomerOrder> Rows = []; public int Calls; public bool ForeignResponse; public bool Fail;
        public ValueTask<CustomerOrder?> FindByIdAsync(CompanyId c, CustomerOrderId id, CancellationToken ct) { Calls++; if (Fail) throw new InvalidOperationException(); return ValueTask.FromResult(Rows.FirstOrDefault(x => (ForeignResponse || x.Company == c) && x.Id == id)); }
        public ValueTask<CustomerOrder?> FindByNumberAsync(CompanyId c, CustomerOrderBusinessNumber n, CancellationToken ct) { Calls++; if (Fail) throw new InvalidOperationException(); return ValueTask.FromResult(Rows.FirstOrDefault(x => (ForeignResponse || x.Company == c) && x.BusinessNumber == n)); }
        public ValueTask<IReadOnlyList<CustomerOrder>> ListAsync(CompanyId c, CustomerOrderId? after, int limit, CancellationToken ct) { Calls++; return ValueTask.FromResult<IReadOnlyList<CustomerOrder>>(Rows.Where(x => (ForeignResponse || x.Company == c) && (after is null || StringComparer.Ordinal.Compare(x.Id.Value, after.Value) > 0)).OrderBy(x => x.Id.Value, StringComparer.Ordinal).Take(limit).ToArray()); }
    }
    private static CustomerOrder Order(string id, CompanyId c, string number) => new(new(id), c, new("relationship"), new(number));
    private static ReadCustomerOrders Service(Store s, CompanyId? company = null, bool allowed = true) => new(new Access(new Context(new("actor"), company ?? A)), new Auth(allowed), s);
    [Fact] public async Task Same_company_reads_preserve_open_empty_order_fields_without_mutation()
    {
        var s = new Store(); var order = Order("id", A, "number"); s.Rows.Add(order); var svc = Service(s); var ct = TestContext.Current.CancellationToken;
        var byId = await svc.ByIdAsync(new("id"), ct); var byNumber = await svc.ByNumberAsync(new("number"), ct);
        Assert.Equal(CustomerOrderReadCode.Success, byId.Code); Assert.Equal(byId.Value, byNumber.Value);
        Assert.Equal("id", byId.Value!.Id.Value); Assert.Equal(A, byId.Value.Company); Assert.Equal("number", byId.Value.BusinessNumber.Value);
        Assert.Equal("relationship", byId.Value.Relationship.Value); Assert.Equal(CustomerOrderState.Open, byId.Value.State); Assert.Equal(0, byId.Value.LineCount);
        Assert.Same(order, Assert.Single(s.Rows));
    }
    [Fact] public async Task Missing_foreign_and_faulty_store_responses_do_not_disclose()
    {
        var s = new Store(); s.Rows.Add(Order("foreign", B, "secret")); var svc = Service(s); var ct = TestContext.Current.CancellationToken;
        Assert.Equal(CustomerOrderReadCode.NotFound, (await svc.ByIdAsync(new("missing"), ct)).Code);
        Assert.Equal(CustomerOrderReadCode.NotFound, (await svc.ByIdAsync(new("foreign"), ct)).Code);
        Assert.Equal(CustomerOrderReadCode.NotFound, (await svc.ByNumberAsync(new("secret"), ct)).Code);
        s.ForeignResponse = true;
        var id = await svc.ByIdAsync(new("foreign"), ct); var number = await svc.ByNumberAsync(new("secret"), ct);
        Assert.Equal(CustomerOrderReadCode.NotFound, id.Code); Assert.Null(id.Value); Assert.Equal(CustomerOrderReadCode.NotFound, number.Code); Assert.Null(number.Value);
    }
    [Fact] public async Task Missing_context_and_denied_authorization_never_query_store()
    {
        var s = new Store(); s.Rows.Add(Order("id", A, "number")); var ct = TestContext.Current.CancellationToken;
        var missing = new ReadCustomerOrders(new Access(null), new Auth(true), s);
        Assert.Equal(CustomerOrderReadCode.ContextUnavailable, (await missing.ByIdAsync(new("id"), ct)).Code);
        var denied = Service(s, allowed: false); var result = await denied.ByNumberAsync(new("number"), ct);
        Assert.Equal(CustomerOrderReadCode.Unauthorized, result.Code); Assert.Null(result.Value);
        Assert.Equal(CustomerOrderReadCode.Unauthorized, (await new ReadCustomerOrders(new Access(new Context(new("actor"), A)), null, s).PageAsync(1, null, ct)).Code);
        Assert.Equal(0, s.Calls);
    }
    [Fact] public async Task Scoped_ordinal_pages_have_validated_cursors_and_end()
    {
        var s = new Store(); s.Rows.AddRange([Order("z", A, "z"), Order("a", A, "a"), Order("m", A, "m"), Order("foreign", B, "b")]);
        var svc = Service(s); var ct = TestContext.Current.CancellationToken;
        var first = await svc.PageAsync(2, null, ct); Assert.Equal(CustomerOrderReadCode.Success, first.Code);
        Assert.Equal(new[] { "a", "m" }, first.Value!.Items.Select(x => x.Id.Value)); Assert.NotNull(first.Value.NextCursor);
        var last = await svc.PageAsync(2, first.Value.NextCursor, ct); Assert.Equal("z", Assert.Single(last.Value!.Items).Id.Value); Assert.Null(last.Value.NextCursor);
        Assert.Equal(CustomerOrderReadCode.InvalidQuery, (await Service(s, B).PageAsync(2, first.Value.NextCursor, ct)).Code);
        Assert.Equal(CustomerOrderReadCode.InvalidQuery, (await svc.PageAsync(2, "invalid", ct)).Code);
        Assert.Equal(CustomerOrderReadCode.InvalidQuery, (await svc.PageAsync(0, null, ct)).Code);
        Assert.Equal(CustomerOrderReadCode.InvalidQuery, (await svc.PageAsync(101, null, ct)).Code);
        s.ForeignResponse = true; Assert.Equal(CustomerOrderReadCode.TechnicalFailure, (await svc.PageAsync(10, null, ct)).Code);
    }
    [Fact] public async Task Identical_numbers_are_resolved_within_company()
    {
        var s = new Store(); s.Rows.Add(Order("b", B, "same")); s.Rows.Add(Order("a", A, "same")); var ct = TestContext.Current.CancellationToken;
        Assert.Equal("a", (await Service(s).ByNumberAsync(new("same"), ct)).Value!.Id.Value);
        Assert.Equal("b", (await Service(s, B).ByNumberAsync(new("same"), ct)).Value!.Id.Value);
    }
    [Fact] public async Task Cursor_rejects_other_resource_kind_and_orders_prefixes_ordinally()
    {
        var s = new Store();
        foreach (var value in new[] { "a\0", "a", "A" }) s.Rows.Add(Order(value, A, value));
        var service = Service(s); var ct = TestContext.Current.CancellationToken;
        var first = await service.PageAsync(1, null, ct);
        Assert.Equal("A", Assert.Single(first.Value!.Items).Id.Value);
        var second = await service.PageAsync(1, first.Value.NextCursor, ct);
        Assert.Equal("a", Assert.Single(second.Value!.Items).Id.Value);
        var third = await service.PageAsync(1, second.Value.NextCursor, ct);
        Assert.Equal("a\0", Assert.Single(third.Value!.Items).Id.Value); Assert.Null(third.Value.NextCursor);
        var bytes = Convert.FromBase64String(first.Value.NextCursor!); bytes[0] = 1;
        var wrongKind = await service.PageAsync(1, Convert.ToBase64String(bytes), ct);
        Assert.Equal(CustomerOrderReadCode.InvalidQuery, wrongKind.Code); Assert.Null(wrongKind.Value);
    }
    [Fact] public async Task Read_store_failure_is_not_not_found()
    {
        var s = new Store { Fail = true }; var result = await Service(s).ByIdAsync(new("id"), TestContext.Current.CancellationToken);
        Assert.Equal(CustomerOrderReadCode.TechnicalFailure, result.Code); Assert.Null(result.Value);
    }
}
