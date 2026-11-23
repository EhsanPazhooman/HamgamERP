using System.Text.Json;
using Hamgam.ApiHost.G12;
using Hamgam.Application.Foundation;
using Hamgam.Application.Party;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Inventory.Contracts;
using Hamgam.Inventory.Domain;
using Hamgam.Product.Contracts;
using Hamgam.Product.Domain;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using ProductEntity = Hamgam.Product.Domain.Product;

public sealed class MasterReferenceLookupTests
{
    private sealed record Context(ActorId Actor, CompanyId Company) : IEffectiveContext;
    private sealed class Access : IEffectiveContextAccessor
    { public ValueTask<IEffectiveContext?> GetAsync(CancellationToken ct) => ValueTask.FromResult<IEffectiveContext?>(new Context(new("actor"), new("company"))); }
    private sealed class Auth(bool allow) : IMasterDataAuthorizer
    { public ValueTask<bool> IsAllowedAsync(IEffectiveContext context, MasterOperation operation, CancellationToken ct) => ValueTask.FromResult(allow); }
    private sealed class Products : IProductStore
    {
        public int Reads;
        public ValueTask<bool> TryCreateAsync(ProductEntity value, CancellationToken ct) => throw new NotSupportedException();
        public ValueTask<ProductEntity?> FindAsync(CompanyId company, ProductId id, CancellationToken ct) => throw new NotSupportedException();
        public ValueTask<IReadOnlyList<ProductEntity>> ListAsync(CompanyId company, ProductId? after, int limit, CancellationToken ct)
        { Reads++; Assert.Equal("company", company.Value); return ValueTask.FromResult<IReadOnlyList<ProductEntity>>([new(new("p"),company,ProductKind.Good)]); }
    }
    private sealed class Warehouses : IWarehouseStore
    {
        public int Reads;
        public ValueTask<bool> TryCreateAsync(Warehouse value, CancellationToken ct) => throw new NotSupportedException();
        public ValueTask<Warehouse?> FindAsync(CompanyId company, WarehouseId id, CancellationToken ct) => throw new NotSupportedException();
        public ValueTask<IReadOnlyList<Warehouse>> ListAsync(CompanyId company, WarehouseId? after, int limit, CancellationToken ct)
        { Reads++; Assert.Equal("company", company.Value); return ValueTask.FromResult<IReadOnlyList<Warehouse>>([new(new("w"),company)]); }
    }
    private static DefaultHttpContext Request(Products products, Warehouses warehouses, IMasterDataAuthorizer? auth)
    {
        var services=new ServiceCollection().AddSingleton<IEffectiveContextAccessor>(new Access()).AddSingleton<IProductStore>(products).AddSingleton<IWarehouseStore>(warehouses);
        if(auth is not null) services.AddSingleton(auth);
        return new DefaultHttpContext { RequestServices=services.BuildServiceProvider() };
    }
    [Fact] public async Task Missing_or_denied_master_grants_never_query_the_owners()
    {
        var products=new Products();var warehouses=new Warehouses();var http=Request(products,warehouses,null);
        Assert.Equal(403,((IStatusCodeHttpResult)await G12MasterReferenceLookups.ProductsAsync(http,25,null,TestContext.Current.CancellationToken)).StatusCode);
        http=Request(products,warehouses,new Auth(false));
        Assert.Equal(403,((IStatusCodeHttpResult)await G12MasterReferenceLookups.WarehousesAsync(http,25,null,TestContext.Current.CancellationToken)).StatusCode);
        Assert.Equal(0,products.Reads);Assert.Equal(0,warehouses.Reads);
    }
    [Fact] public async Task Authorized_pages_return_typed_company_scoped_facts_and_validate_limit()
    {
        var products=new Products();var warehouses=new Warehouses();var http=Request(products,warehouses,new Auth(true));
        var result=await G12MasterReferenceLookups.ProductsAsync(http,25,null,TestContext.Current.CancellationToken);
        Assert.Equal(200,((IStatusCodeHttpResult)result).StatusCode);
        using var doc=JsonDocument.Parse(JsonSerializer.Serialize(((IValueHttpResult)result).Value));
        var reference=doc.RootElement.GetProperty("items")[0].GetProperty("reference");
        Assert.Equal("company",reference.GetProperty("CompanyId").GetString());Assert.Equal("Product",reference.GetProperty("ObjectType").GetString());Assert.Equal("p",reference.GetProperty("Id").GetString());
        Assert.Equal(200,((IStatusCodeHttpResult)await G12MasterReferenceLookups.WarehousesAsync(http,1,null,TestContext.Current.CancellationToken)).StatusCode);
        Assert.Equal(400,((IStatusCodeHttpResult)await G12MasterReferenceLookups.ProductsAsync(http,101,null,TestContext.Current.CancellationToken)).StatusCode);
        Assert.Equal(1,products.Reads);Assert.Equal(1,warehouses.Reads);
    }
}
