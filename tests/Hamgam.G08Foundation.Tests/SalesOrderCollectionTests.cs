using Hamgam.Application.Party;
using Hamgam.Application.Sales;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Domain;
using Xunit;

public class SalesOrderCollectionTests
{
    private sealed record Context(ActorId Actor, CompanyId Company) : IEffectiveContext;
    private sealed class Access(int mode = 0) : IEffectiveContextAccessor
    {
        public ValueTask<IEffectiveContext?> GetAsync(CancellationToken ct) => mode == 1 ? throw new InvalidOperationException() : mode == 2 ? throw new OperationCanceledException(ct) : ValueTask.FromResult<IEffectiveContext?>(new Context(new("actor"), new("c")));
    }
    private sealed class Auth(int mode = 0) : ISalesDraftAuthorizer
    {
        public ValueTask<bool> CanMaintainAsync(IEffectiveContext c, CancellationToken ct) => throw new NotSupportedException();
        public ValueTask<bool> CanReadAsync(IEffectiveContext c, CancellationToken ct) => mode == 1 ? throw new InvalidOperationException() : ValueTask.FromResult(mode != 2);
    }
    private sealed class Reader : ISalesOrderCollectionReader
    {
        public List<VersionedSalesOrder> Rows = []; public bool Foreign; public bool Duplicate; public bool BadCursor; public bool BadVersion;
        // A small fixed policy exists only in this test fake, not in the application contract.
        public ValueTask<SalesOrderOwnerPage> ReadPageAsync(CompanyId company, string? cursor, CancellationToken ct)
        {
            var rows = Rows.Where(x => Foreign || x.Order.Company == company).OrderBy(x => x.Order.Id.Value, StringComparer.Ordinal).ToArray();
            var start = cursor is null ? 0 : int.Parse(cursor, System.Globalization.CultureInfo.InvariantCulture);
            var items = rows.Skip(start).Take(2).ToList();
            if (Duplicate && items.Count > 0) items.Add(items[0]);
            if (BadVersion && items.Count > 0) items[0] = items[0] with { Version = new("") };
            var more = start + 2 < rows.Length;
            return ValueTask.FromResult(new SalesOrderOwnerPage(items, BadCursor ? "cursor" : more ? (start + 2).ToString(System.Globalization.CultureInfo.InvariantCulture) : null, more));
        }
    }
    private static SalesOrderDraft Draft(string id, string company = "c")
    {
        var source = new CustomerOrder(new("co-" + id), new(company), new("rel"), new("co-number"))
            .AddLine(new(new("line"), new("p"), new(1, new("kg")))).Accept(new("actor"), DateTimeOffset.UnixEpoch);
        return SalesOrderDraft.Derive(new(id), new(company), new("number-" + id), source, new Dictionary<CustomerOrderLineId, SalesOrderLineId> { [new("line")] = new("line-" + id) });
    }
    private static SalesOrderDraft Committed(string id)
    {
        var draft = Draft(id).SetPrice(new("line-" + id), new(3, new("IRR")));
        return draft.Commit(new("actor"), DateTimeOffset.UnixEpoch, new(new("c"), new("rel"), true, true, new[] { new CustomerOrderProductReference("p") }, new(CommittedPartyKind.Person, "person"), new Dictionary<CustomerOrderProductReference, CommittedProductKind> { [new("p")] = CommittedProductKind.Good }));
    }
    private static SalesDraftAccess Service(Reader? reader, int access = 0, int auth = 0) => new(new Access(access), new Auth(auth), null, null, null, reader);
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    [Fact] public async Task Static_collection_pages_are_ordered_versioned_and_historical()
    {
        var reader = new Reader { Rows = [new(Draft("c"), new("v3")), new(Committed("b"), new("v2")), new(Draft("a"), new("v1"))] };
        var service = Service(reader); var first = await service.ReadPageAsync(null, Ct); var second = await service.ReadPageAsync(first.NextCursor, Ct);
        Assert.Equal(SalesOrderAccessCode.Success, first.Code); Assert.True(first.HasMore); Assert.False(second.HasMore); Assert.Null(second.NextCursor);
        var all = first.Items!.Concat(second.Items!).ToArray(); Assert.Equal(new[] { "a", "b", "c" }, all.Select(x => x.Order.Id.Value));
        Assert.Equal(new[] { "v1", "v2", "v3" }, all.Select(x => x.Version.OpaqueValue));
        Assert.Null(all[0].Order.Commitment); Assert.Equal("person", all[1].Order.Commitment!.Party!.Id);
        reader.Rows.Clear(); Assert.Equal("person", all[1].Order.Commitment!.Party!.Id);
        Assert.Throws<NotSupportedException>(() => ((IList<VersionedSalesOrder>)first.Items!).Clear());
    }
    [Fact] public async Task Empty_reader_is_distinct_from_missing_or_denied_reader()
    {
        var empty = await Service(new Reader()).ReadPageAsync(null, Ct);
        Assert.Equal(SalesOrderAccessCode.Success, empty.Code); Assert.Empty(empty.Items!); Assert.False(empty.HasMore);
        var unavailable = await Service(null).ReadPageAsync(null, Ct);
        Assert.Equal(SalesOrderAccessCode.TechnicalFailure, unavailable.Code); Assert.Null(unavailable.Items);
        Assert.Equal(SalesOrderAccessCode.Unauthorized, (await Service(new Reader(), auth: 2).ReadPageAsync(null, Ct)).Code);
    }
    [Theory] [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)]
    public async Task Invalid_owner_pages_fail_closed(int mode)
    {
        var reader = new Reader { Rows = [new(Draft(mode == 1 ? "foreign" : "a", mode == 1 ? "other" : "c"), new("v"))], Foreign = mode == 1, Duplicate = mode == 2, BadCursor = mode == 3, BadVersion = mode == 4 };
        var result = await Service(reader).ReadPageAsync(null, Ct); Assert.Equal(SalesOrderAccessCode.TechnicalFailure, result.Code); Assert.Null(result.Items);
    }
    [Fact] public async Task Dependency_failures_and_cancellation_are_distinct()
    {
        Assert.Equal(SalesOrderAccessCode.TechnicalFailure, (await Service(new Reader(), access: 1).ReadPageAsync(null, Ct)).Code);
        Assert.Equal(SalesOrderAccessCode.TechnicalFailure, (await Service(new Reader(), auth: 1).ReadPageAsync(null, Ct)).Code);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await Service(new Reader(), access: 2).ReadPageAsync(null, Ct));
    }
    [Fact] public async Task Continuation_is_not_a_snapshot_guarantee()
    {
        var reader = new Reader { Rows = [new(Draft("a"), new("v")), new(Draft("b"), new("v")), new(Draft("c"), new("v"))] };
        var service = Service(reader); var first = await service.ReadPageAsync(null, Ct); reader.Rows.RemoveAt(0);
        var second = await service.ReadPageAsync(first.NextCursor, Ct);
        Assert.Empty(second.Items!); Assert.False(second.HasMore);
    }
}
