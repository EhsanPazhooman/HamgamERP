using System.Data.Common;
using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Contracts;
using Hamgam.Sales.Domain;
using Hamgam.Sales.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;

public sealed class SalesPersistenceCandidateTests
{
    private sealed class NoConnections : DbConnectionInterceptor
    {
        public int Attempts;
        public override InterceptionResult ConnectionOpening(DbConnection c, ConnectionEventData e, InterceptionResult r) { Attempts++; throw new InvalidOperationException("Offline connection prohibited"); }
        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(DbConnection c, ConnectionEventData e, InterceptionResult r, CancellationToken ct = default) { Attempts++; throw new InvalidOperationException("Offline connection prohibited"); }
    }
    private static SalesDbContext Context(NoConnections guard) => new(new DbContextOptionsBuilder<SalesDbContext>().UseSqlServer("Server=unused;Database=unused").AddInterceptors(guard).Options);
    private static CustomerOrder Order() => new(new("id\0x"), new("company"), new("relationship\0x"), new(new string('n', 1000) + "\0\ud800"));
    [Fact] public void Model_has_sales_ownership_required_fields_and_distinct_key_without_false_number_uniqueness()
    {
        var guard = new NoConnections(); using var db = Context(guard); var entity = db.Model.FindEntityType(typeof(CustomerOrderRow))!;
        Assert.Single(db.Model.GetEntityTypes()); Assert.Equal("sales", entity.GetSchema()); Assert.Equal("Id", Assert.Single(entity.FindPrimaryKey()!.Properties).Name);
        foreach (var name in new[] { "CompanyKey", "RelationshipKey", "Number", "State" }) Assert.False(entity.FindProperty(name)!.IsNullable);
        Assert.Equal("varbinary(258)", entity.FindProperty("Id")!.GetColumnType()); Assert.Equal("varbinary(max)", entity.FindProperty("Number")!.GetColumnType());
        Assert.DoesNotContain(entity.GetIndexes(), x => x.IsUnique); Assert.Contains("CK_CustomerOrders_Open", db.Database.GenerateCreateScript()); Assert.Equal(0, guard.Attempts);
    }
    [Fact] public void Row_round_trips_identity_reference_number_and_open_without_truncation()
    {
        var original = Order(); var row = new CustomerOrderRow(original); var actual = row.ToDomain();
        Assert.Equal(original.Id, actual.Id); Assert.Equal(original.Company, actual.Company); Assert.Equal(original.Relationship, actual.Relationship);
        Assert.Equal(original.BusinessNumber, actual.BusinessNumber); Assert.Equal(CustomerOrderState.Open, actual.State);
        var key = row.Id; key[2] ^= 1; Assert.NotEqual(key, row.Id);
    }
    [Fact] public void Incomplete_offline_row_rejects_orders_with_lines_or_final_decisions()
    {
        var empty = Order();
        var populated = empty.AddLine(new(new("line"), new("product"), new Quantity(1, new("unit"))));
        Assert.Throws<InvalidOperationException>(() => new CustomerOrderRow(populated));
        Assert.Throws<InvalidOperationException>(() => new CustomerOrderRow(populated.Accept(new("actor"), DateTimeOffset.UnixEpoch)));
        Assert.Throws<InvalidOperationException>(() => new CustomerOrderRow(empty.Reject(new("actor"), DateTimeOffset.UnixEpoch, null)));
    }
    [Fact] public void Corrupt_number_or_identity_bytes_are_not_rehydrated()
    {
        var numberRow = new CustomerOrderRow(Order());
        typeof(CustomerOrderRow).GetField("_number", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.SetValue(numberRow, new byte[] { 1 });
        Assert.Throws<InvalidOperationException>(() => numberRow.ToDomain());
        var identityRow = new CustomerOrderRow(Order());
        typeof(CustomerOrderRow).GetField("_id", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.SetValue(identityRow, Array.Empty<byte>());
        Assert.ThrowsAny<Exception>(() => identityRow.ToDomain());
    }
    [Fact] public void Offline_queries_include_scope_bounded_ordinal_candidate_and_never_connect()
    {
        var guard = new NoConnections(); using var db = Context(guard); var adapter = new EfCustomerOrderCandidate(db);
        var id = adapter.ByIdQuery(new("company"), new("a\0")).ToQueryString(); var sql = adapter.ListQuery(new("company"), new("a\0"), 11).ToQueryString();
        Assert.Contains("CompanyKey", id); Assert.Contains("[Id]", id);
        foreach (var term in new[] { "[sales].[CustomerOrders]", "CompanyKey", "TOP", "SUBSTRING", "DATALENGTH", "ORDER BY" }) Assert.Contains(term, sql);
        Assert.Equal(0, guard.Attempts);
    }
    [Theory] [InlineData(EntityState.Added)] [InlineData(EntityState.Modified)] [InlineData(EntityState.Deleted)]
    public void Context_blocks_all_writes_before_opening_connection(EntityState state)
    {
        var guard = new NoConnections(); using var db = Context(guard); var row = new CustomerOrderRow(Order()); db.Attach(row); db.Entry(row).State = state;
        Assert.Throws<InvalidOperationException>(() => db.SaveChanges()); Assert.Equal(0, guard.Attempts);
    }
    [Fact] public async Task Blocked_write_and_number_lookup_fail_without_connection()
    {
        var guard = new NoConnections(); using var db = Context(guard); var adapter = new EfCustomerOrderCandidate(db); var ct = TestContext.Current.CancellationToken;
        Assert.Equal(CreateOrderStoreResult.Failed, await adapter.TryCreateAsync(Order(), ct));
        await Assert.ThrowsAsync<NotSupportedException>(async () => await adapter.FindByNumberAsync(new("company"), new("number"), ct));
        Assert.Empty(db.ChangeTracker.Entries()); Assert.Equal(0, guard.Attempts);
    }
}
