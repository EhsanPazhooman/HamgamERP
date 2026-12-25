using System.Data.Common;
using Hamgam.Application.Foundation;
using Hamgam.Application.Party;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Inventory.Contracts;
using Hamgam.Inventory.Domain;
using Hamgam.Inventory.Persistence;
using Hamgam.Product.Contracts;
using Hamgam.Product.Domain;
using Hamgam.Product.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;
using ProductEntity = Hamgam.Product.Domain.Product;

public sealed class RepositoryCompletionTests
{
    private static readonly CompanyId A = new("A"), B = new("B");
    private sealed record Context(ActorId Actor, CompanyId Company) : IEffectiveContext;
    private sealed class Access(CompanyId company) : IEffectiveContextAccessor
    { public ValueTask<IEffectiveContext?> GetAsync(CancellationToken ct) { ct.ThrowIfCancellationRequested(); return ValueTask.FromResult<IEffectiveContext?>(new Context(new("actor"), company)); } }
    private sealed class Auth(bool allowed) : IMasterDataAuthorizer
    { public ValueTask<bool> IsAllowedAsync(IEffectiveContext context, MasterOperation op, CancellationToken ct) { ct.ThrowIfCancellationRequested(); return ValueTask.FromResult(allowed); } }
    private sealed class ProductStore : IProductStore, IProductIdGenerator
    {
        public List<ProductEntity> Rows = []; public bool Fail; public int Reads;
        public ProductId NewId() => new("generated");
        public ValueTask<bool> TryCreateAsync(ProductEntity p, CancellationToken ct) { ct.ThrowIfCancellationRequested(); if (Fail) throw new InvalidOperationException("store failure"); if (Rows.Any(x => x.Id == p.Id)) return ValueTask.FromResult(false); Rows.Add(p); return ValueTask.FromResult(true); }
        public ValueTask<ProductEntity?> FindAsync(CompanyId c, ProductId id, CancellationToken ct) { ct.ThrowIfCancellationRequested(); Reads++; return ValueTask.FromResult(Rows.FirstOrDefault(x => x.Company == c && x.Id == id)); }
        public ValueTask<IReadOnlyList<ProductEntity>> ListAsync(CompanyId c, ProductId? after, int limit, CancellationToken ct) { ct.ThrowIfCancellationRequested(); Reads++; return ValueTask.FromResult<IReadOnlyList<ProductEntity>>(Rows.Where(x => x.Company == c && (after is null || StringComparer.Ordinal.Compare(x.Id.Value, after.Value) > 0)).OrderBy(x => x.Id.Value, StringComparer.Ordinal).Take(limit).ToArray()); }
    }
    private sealed class WarehouseStore : IWarehouseStore, IWarehouseIdGenerator
    {
        public List<Warehouse> Rows = []; public bool Fail; public int Reads;
        public WarehouseId NewId() => new("generated");
        public ValueTask<bool> TryCreateAsync(Warehouse w, CancellationToken ct) { ct.ThrowIfCancellationRequested(); if (Fail) throw new InvalidOperationException("store failure"); if (Rows.Any(x => x.Id == w.Id)) return ValueTask.FromResult(false); Rows.Add(w); return ValueTask.FromResult(true); }
        public ValueTask<Warehouse?> FindAsync(CompanyId c, WarehouseId id, CancellationToken ct) { ct.ThrowIfCancellationRequested(); Reads++; return ValueTask.FromResult(Rows.FirstOrDefault(x => x.Company == c && x.Id == id)); }
        public ValueTask<IReadOnlyList<Warehouse>> ListAsync(CompanyId c, WarehouseId? after, int limit, CancellationToken ct) { ct.ThrowIfCancellationRequested(); Reads++; return ValueTask.FromResult<IReadOnlyList<Warehouse>>(Rows.Where(x => x.Company == c && (after is null || StringComparer.Ordinal.Compare(x.Id.Value, after.Value) > 0)).OrderBy(x => x.Id.Value, StringComparer.Ordinal).Take(limit).ToArray()); }
    }
    private sealed class NoConnections : DbConnectionInterceptor
    {
        public override InterceptionResult ConnectionOpening(DbConnection c, ConnectionEventData e, InterceptionResult r) => throw new InvalidOperationException("Offline test: connection prohibited.");
        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(DbConnection c, ConnectionEventData e, InterceptionResult r, CancellationToken ct = default) => throw new InvalidOperationException("Offline test: connection prohibited.");
    }
    private static ProductDbContext Products() => new(new DbContextOptionsBuilder<ProductDbContext>().UseSqlServer("Server=unused;Database=unused").AddInterceptors(new NoConnections()).Options);
    private static InventoryDbContext Inventory() => new(new DbContextOptionsBuilder<InventoryDbContext>().UseSqlServer("Server=unused;Database=unused").AddInterceptors(new NoConnections()).Options);

    [Fact] public void Generators_produce_valid_distinct_typed_identities()
    {
        var products = new ProductIdGenerator(); var warehouses = new WarehouseIdGenerator();
        var p = products.NewId(); var w = warehouses.NewId();
        Assert.NotEqual(p, products.NewId()); Assert.NotEqual(w, warehouses.NewId());
        Assert.NotEqual((object)p, w); Assert.InRange(p.Value.Length, 1, InternalIdentityKeyV1.MaximumCodeUnits);
    }

    [Fact] public async Task Product_pages_are_ordered_and_company_scoped_across_cursor()
    {
        var s = new ProductStore(); foreach (var id in new[] { "a\0", "b", "a", "A" }) s.Rows.Add(new(new(id), A, ProductKind.Good));
        s.Rows.Add(new(new("aa"), B, ProductKind.Service));
        var app = new ProductApplicationService(new Access(A), new Auth(true), s, s);
        var one = (await app.PageAsync(2, ct: TestContext.Current.CancellationToken)).Value!;
        var two = (await app.PageAsync(2, one.NextCursor, TestContext.Current.CancellationToken)).Value!;
        Assert.Equal(new[] { "A", "a" }, one.Items.Select(x => x.Id.Value));
        Assert.Equal(new[] { "a\0", "b" }, two.Items.Select(x => x.Id.Value)); Assert.Null(two.NextCursor);
        Assert.Equal(MasterResultCode.InvalidQuery, (await new ProductApplicationService(new Access(B), new Auth(true), s, s).PageAsync(2, one.NextCursor, TestContext.Current.CancellationToken)).Code);
    }
    [Fact] public async Task Warehouse_pages_are_ordered_and_company_scoped_across_cursor()
    {
        var s = new WarehouseStore(); foreach (var id in new[] { "z", "b", "a" }) s.Rows.Add(new(new(id), A)); s.Rows.Add(new(new("aa"), B));
        var app = new WarehouseApplicationService(new Access(A), new Auth(true), s, s);
        var one = (await app.PageAsync(1, ct: TestContext.Current.CancellationToken)).Value!;
        var two = (await app.PageAsync(2, one.NextCursor, TestContext.Current.CancellationToken)).Value!;
        Assert.Equal("a", Assert.Single(one.Items).Id.Value); Assert.Equal(new[] { "b", "z" }, two.Items.Select(x => x.Id.Value)); Assert.Null(two.NextCursor);
        Assert.Equal(MasterResultCode.InvalidQuery, (await new WarehouseApplicationService(new Access(B), new Auth(true), s, s).PageAsync(1, one.NextCursor, TestContext.Current.CancellationToken)).Code);
    }
    [Fact] public async Task Invalid_and_wrong_resource_cursors_are_rejected()
    {
        var p = new ProductStore(); p.Rows.Add(new(new("a"), A, ProductKind.Good)); p.Rows.Add(new(new("b"), A, ProductKind.Good));
        var w = new WarehouseStore(); var ps = new ProductApplicationService(new Access(A), new Auth(true), p, p); var ws = new WarehouseApplicationService(new Access(A), new Auth(true), w, w);
        var cursor = (await ps.PageAsync(1, ct: TestContext.Current.CancellationToken)).Value!.NextCursor;
        Assert.Equal(MasterResultCode.InvalidQuery, (await ws.PageAsync(1, cursor, TestContext.Current.CancellationToken)).Code);
        Assert.Equal(MasterResultCode.InvalidQuery, (await ps.PageAsync(1, "!", TestContext.Current.CancellationToken)).Code);
        Assert.Equal(MasterResultCode.InvalidQuery, (await ps.PageAsync(101, ct: TestContext.Current.CancellationToken)).Code);
    }
    [Fact] public async Task Denied_reads_do_not_reach_either_store()
    {
        var p = new ProductStore(); var w = new WarehouseStore();
        Assert.Equal(MasterResultCode.Forbidden, (await new ProductApplicationService(new Access(A), new Auth(false), p, p).ReadAsync(new("x"), TestContext.Current.CancellationToken)).Code);
        Assert.Equal(MasterResultCode.Forbidden, (await new WarehouseApplicationService(new Access(A), null, w, w).PageAsync(1, ct: TestContext.Current.CancellationToken)).Code);
        Assert.Equal(0, p.Reads); Assert.Equal(0, w.Reads);
    }
    [Fact] public async Task Failed_store_create_never_reports_success()
    {
        var p = new ProductStore { Fail = true }; var w = new WarehouseStore { Fail = true };
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await new ProductApplicationService(new Access(A), new Auth(true), p, p).CreateAsync(ProductKind.Good,null,new(100,new("IRR")), TestContext.Current.CancellationToken,new("EA")));
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await new WarehouseApplicationService(new Access(A), new Auth(true), w, w).CreateAsync(TestContext.Current.CancellationToken));
        Assert.Empty(p.Rows); Assert.Empty(w.Rows);
    }
    [Fact] public async Task Cancellation_reaches_security_boundary()
    {
        var p = new ProductStore(); using var c = new CancellationTokenSource(); c.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await new ProductApplicationService(new Access(A), new Auth(true), p, p).PageAsync(1, ct: c.Token));
        Assert.Equal(0, p.Reads);
    }
    [Fact] public void Owner_models_have_separate_schemas_binary_primary_keys_and_valid_kind_constraint()
    {
        using var p = Products(); using var w = Inventory();
        var pm = p.Model.FindEntityType(typeof(ProductRow))!; var wm = w.Model.FindEntityType(typeof(WarehouseRow))!;
        Assert.Equal("product", pm.GetSchema()); Assert.Equal("inventory", wm.GetSchema());
        Assert.Equal("Id", Assert.Single(pm.FindPrimaryKey()!.Properties).Name); Assert.Equal("Id", Assert.Single(wm.FindPrimaryKey()!.Properties).Name);
        Assert.Equal("varbinary(258)", pm.FindProperty("Id")!.GetColumnType()); Assert.Equal("varbinary(258)", wm.FindProperty("CompanyKey")!.GetColumnType());
        Assert.DoesNotContain(p.Model.GetEntityTypes(), x => x.ClrType == typeof(WarehouseRow)); Assert.DoesNotContain(w.Model.GetEntityTypes(), x => x.ClrType == typeof(ProductRow));
        Assert.Contains("CK_Products_Kind", p.Database.GenerateCreateScript());
    }
    [Fact] public void Queries_include_scope_bounds_and_ordinal_candidate_order_without_connecting()
    {
        using var p = Products(); using var w = Inventory();
        var ps = new EfProductStore(p).ListQuery(A, new("a"), 11).ToQueryString(); var ws = new EfWarehouseStore(w).ListQuery(A, new("a"), 11).ToQueryString();
        foreach (var sql in new[] { ps, ws }) { Assert.Contains("CompanyKey", sql); Assert.Contains("TOP", sql); Assert.Contains("SUBSTRING", sql); Assert.Contains("DATALENGTH", sql); }
        Assert.Contains("[product].[Products]", ps); Assert.Contains("[inventory].[Warehouses]", ws);
    }
    [Theory] [InlineData(EntityState.Modified)] [InlineData(EntityState.Deleted)]
    public async Task Both_contexts_reject_destructive_changes_before_connection(EntityState state)
    {
        using var p = Products(); using var w = Inventory(); var pr = new ProductRow(new(new("p"), A, ProductKind.Good)); var wr = new WarehouseRow(new(new("w"), A));
        p.Attach(pr); w.Attach(wr); p.Entry(pr).State = state; w.Entry(wr).State = state;
        Assert.Throws<InvalidOperationException>(() => p.SaveChanges()); Assert.Throws<InvalidOperationException>(() => w.SaveChanges());
        await Assert.ThrowsAsync<InvalidOperationException>(() => p.SaveChangesAsync(TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<InvalidOperationException>(() => w.SaveChangesAsync(TestContext.Current.CancellationToken));
    }
    [Fact] public void Binary_keys_are_defensive_copies_and_detect_mutation()
    {
        using var p = Products(); var row = new ProductRow(new(new("p"), A, ProductKind.Good)); var key = row.Id; key[2] ^= 1; Assert.NotEqual(key, row.Id);
        p.Attach(row); p.Entry(row).Property(x => x.CompanyKey).CurrentValue[2] ^= 1;
        Assert.Throws<InvalidOperationException>(() => p.SaveChanges());
    }
    [Fact] public async Task Candidate_writers_refuse_unrelated_pending_changes()
    {
        using var p = Products(); using var w = Inventory();
        p.Add(new ProductRow(new(new("pending"), A, ProductKind.Good))); w.Add(new WarehouseRow(new(new("pending"), A)));
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await new EfProductStore(p).TryCreateAsync(new(new("new"), A, ProductKind.Good), TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await new EfWarehouseStore(w).TryCreateAsync(new(new("new"), A), TestContext.Current.CancellationToken));
        Assert.Single(p.ChangeTracker.Entries()); Assert.Single(w.ChangeTracker.Entries());
    }
    [Fact] public async Task Offline_connection_guard_propagates_failure_and_detaches_failed_rows()
    {
        using var p = Products(); using var w = Inventory();
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await new EfProductStore(p).TryCreateAsync(new(new("p"), A, ProductKind.Good), TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await new EfWarehouseStore(w).TryCreateAsync(new(new("w"), A), TestContext.Current.CancellationToken));
        Assert.Empty(p.ChangeTracker.Entries()); Assert.Empty(w.ChangeTracker.Entries());
    }
    [Fact] public void Owner_contexts_cannot_track_the_other_modules_row()
    {
        using var p = Products(); using var w = Inventory();
        Assert.Throws<InvalidOperationException>(() => p.Add(new WarehouseRow(new(new("w"), A))));
        Assert.Throws<InvalidOperationException>(() => w.Add(new ProductRow(new(new("p"), A, ProductKind.Good))));
    }
}
