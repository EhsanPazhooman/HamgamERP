using Hamgam.Application.Foundation;
using Hamgam.Application.Party;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Product.Contracts;
using Hamgam.Product.Domain;
using Hamgam.Inventory.Contracts;
using Hamgam.Inventory.Domain;
using Xunit;
using ProductEntity = Hamgam.Product.Domain.Product;

public sealed class FoundationTests
{
    private static readonly CompanyId A = new("a"), B = new("b");
    private sealed record Context(ActorId Actor, CompanyId Company) : IEffectiveContext;
    private sealed class Access(CompanyId company) : IEffectiveContextAccessor { public ValueTask<IEffectiveContext?> GetAsync(CancellationToken ct) => ValueTask.FromResult<IEffectiveContext?>(new Context(new ActorId("actor"), company)); }
    private sealed class Auth(bool allowed) : IMasterDataAuthorizer { public ValueTask<bool> IsAllowedAsync(IEffectiveContext c, MasterOperation o, CancellationToken ct) => ValueTask.FromResult(allowed); }
    private sealed class Products : IProductStore, IProductIdGenerator
    {
        public List<ProductEntity> Rows = []; public string Next = "id"; public int Writes;
        public ProductId NewId() => new(Next);
        public ValueTask<bool> TryCreateAsync(ProductEntity p, CancellationToken ct) { Writes++; if (Rows.Any(x => x.Id == p.Id)) return ValueTask.FromResult(false); Rows.Add(p); return ValueTask.FromResult(true); }
        public ValueTask<ProductEntity?> FindAsync(CompanyId c, ProductId id, CancellationToken ct) => ValueTask.FromResult(Rows.FirstOrDefault(x => x.Company == c && x.Id == id));
        public ValueTask<IReadOnlyList<ProductEntity>> ListAsync(CompanyId c, ProductId? after, int limit, CancellationToken ct) => ValueTask.FromResult<IReadOnlyList<ProductEntity>>(Rows.Where(x => x.Company == c && (after is null || StringComparer.Ordinal.Compare(x.Id.Value, after.Value) > 0)).OrderBy(x => x.Id.Value, StringComparer.Ordinal).Take(limit).ToArray());
    }
    private sealed class Warehouses : IWarehouseStore, IWarehouseIdGenerator
    {
        public List<Warehouse> Rows = []; public string Next = "id"; public int Writes;
        public WarehouseId NewId() => new(Next);
        public ValueTask<bool> TryCreateAsync(Warehouse w, CancellationToken ct) { Writes++; if (Rows.Any(x => x.Id == w.Id)) return ValueTask.FromResult(false); Rows.Add(w); return ValueTask.FromResult(true); }
        public ValueTask<Warehouse?> FindAsync(CompanyId c, WarehouseId id, CancellationToken ct) => ValueTask.FromResult(Rows.FirstOrDefault(x => x.Company == c && x.Id == id));
        public ValueTask<IReadOnlyList<Warehouse>> ListAsync(CompanyId c, WarehouseId? after, int limit, CancellationToken ct) => ValueTask.FromResult<IReadOnlyList<Warehouse>>(Rows.Where(x => x.Company == c && (after is null || StringComparer.Ordinal.Compare(x.Id.Value, after.Value) > 0)).OrderBy(x => x.Id.Value, StringComparer.Ordinal).Take(limit).ToArray());
    }
    [Fact] public void Product_invariants_and_distinct_identity_types()
    {
        var p = new ProductEntity(new ProductId("x"), A, ProductKind.Good);
        Assert.Equal("x", p.Id.Value); Assert.Equal(A, p.Company); Assert.Equal(ProductKind.Good, p.Kind);
        Assert.Equal(ProductKind.Service, new ProductEntity(new ProductId("s"), A, ProductKind.Service).Kind);
        Assert.Throws<ArgumentOutOfRangeException>(() => new ProductEntity(new ProductId("x"), A, (ProductKind)0));
        Assert.ThrowsAny<ArgumentException>(() => new ProductId(" "));
        Assert.ThrowsAny<ArgumentException>(() => new ProductId(new string('x', 129)));
        Assert.NotEqual((object)new ProductId("x"), new WarehouseId("x"));
        Assert.Null(typeof(ProductEntity).GetProperty("Item")); Assert.Null(typeof(ProductEntity).GetProperty("Company")!.SetMethod);
    }
    [Fact] public void Warehouse_invariants_require_neither_organization_nor_location()
    {
        var w = new Warehouse(new WarehouseId("x"), A);
        Assert.Equal("x", w.Id.Value); Assert.Equal(A, w.Company);
        Assert.ThrowsAny<ArgumentException>(() => new WarehouseId(" "));
        Assert.Null(typeof(Warehouse).GetProperty("Organization")); Assert.Null(typeof(Warehouse).GetProperty("Location"));
        Assert.Null(typeof(Warehouse).GetProperty("Id")!.SetMethod); Assert.Null(typeof(Warehouse).GetProperty("Company")!.SetMethod);
    }
    [Fact] public async Task Product_access_create_conflict_and_scoped_listing()
    {
        var db = new Products(); var service = new ProductApplicationService(new Access(A), new Auth(true), db, db);
        Assert.Equal(MasterResultCode.Success, (await service.CreateAsync(ProductKind.Good,null,new(100,new("IRR")), TestContext.Current.CancellationToken,new("EA"))).Code);
        Assert.Equal(MasterResultCode.IdentityConflict, (await service.CreateAsync(ProductKind.Service, TestContext.Current.CancellationToken)).Code);
        Assert.Equal(MasterResultCode.Success, (await service.ReadAsync(new("id"), TestContext.Current.CancellationToken)).Code);
        db.Rows.Add(new(new("foreign"), B, ProductKind.Good));
        Assert.Equal(MasterResultCode.NotFound, (await service.ReadAsync(new("foreign"), TestContext.Current.CancellationToken)).Code);
        db.Rows.Add(new(new("a"), A, ProductKind.Service));
        Assert.Equal("a", Assert.Single((await service.ListAsync(1, TestContext.Current.CancellationToken)).Value!).Id.Value);
        Assert.Equal(MasterResultCode.InvalidQuery, (await service.ListAsync(101, TestContext.Current.CancellationToken)).Code);
        Assert.Single((await service.ListAsync(1, TestContext.Current.CancellationToken)).Value!);
    }
    [Fact] public async Task Warehouse_access_create_conflict_and_scoped_listing()
    {
        var db = new Warehouses(); var service = new WarehouseApplicationService(new Access(A), new Auth(true), db, db);
        Assert.Equal(MasterResultCode.Success, (await service.CreateAsync(TestContext.Current.CancellationToken)).Code);
        Assert.Equal(MasterResultCode.IdentityConflict, (await service.CreateAsync(TestContext.Current.CancellationToken)).Code);
        Assert.Equal(MasterResultCode.Success, (await service.ReadAsync(new("id"), TestContext.Current.CancellationToken)).Code);
        db.Rows.Add(new(new("foreign"), B)); db.Rows.Add(new(new("a"), A));
        Assert.Equal(MasterResultCode.NotFound, (await service.ReadAsync(new("foreign"), TestContext.Current.CancellationToken)).Code);
        Assert.Equal("a", Assert.Single((await service.ListAsync(1, TestContext.Current.CancellationToken)).Value!).Id.Value);
        Assert.Equal(MasterResultCode.InvalidQuery, (await service.ListAsync(0, TestContext.Current.CancellationToken)).Code);
    }
    [Fact] public async Task Missing_or_denied_security_never_writes()
    {
        var p = new Products(); var w = new Warehouses();
        Assert.Equal(MasterResultCode.ContextUnavailable, (await new ProductApplicationService(null, new Auth(true), p, p).CreateAsync(ProductKind.Good, TestContext.Current.CancellationToken)).Code);
        Assert.Equal(MasterResultCode.Forbidden, (await new ProductApplicationService(new Access(A), null, p, p).CreateAsync(ProductKind.Good, TestContext.Current.CancellationToken)).Code);
        Assert.Equal(MasterResultCode.Forbidden, (await new WarehouseApplicationService(new Access(A), new Auth(false), w, w).CreateAsync(TestContext.Current.CancellationToken)).Code);
        Assert.Equal(MasterResultCode.ContextUnavailable, (await new WarehouseApplicationService(null, new Auth(true), w, w).ReadAsync(new("x"), TestContext.Current.CancellationToken)).Code);
        Assert.Equal(0, p.Writes); Assert.Equal(0, w.Writes);
    }
}
