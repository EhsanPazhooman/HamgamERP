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
using Hamgam.Product.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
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
    private sealed class ReferenceOnly : IMasterDataAuthorizer
    { public ValueTask<bool> IsAllowedAsync(IEffectiveContext context, MasterOperation operation, CancellationToken ct) => ValueTask.FromResult(operation==MasterOperation.ReadProduct); }
    private sealed class Products : IProductStore
    {
        public int Reads;
        public ValueTask<bool> TryCreateAsync(ProductEntity value, CancellationToken ct) => throw new NotSupportedException();
        public ValueTask<ProductEntity?> FindAsync(CompanyId company, ProductId id, CancellationToken ct)
        {
            Reads++;
            Assert.Equal("company",company.Value);
            return ValueTask.FromResult<ProductEntity?>(new(id,id.Value=="foreign"?new("another-company"):company,ProductKind.Good,"نام کالا",new(125.5m,new("IRR")),"version",new("EA")));
        }
        public ValueTask<IReadOnlyList<ProductEntity>> ListAsync(CompanyId company, ProductId? after, int limit, CancellationToken ct)
        { Reads++; Assert.Equal("company", company.Value); return ValueTask.FromResult<IReadOnlyList<ProductEntity>>([new(new("p"),company,ProductKind.Good)]); }
        public ValueTask<IReadOnlyList<ProductEntity>> SearchAsync(CompanyId company, string name, ProductId? after, int limit, CancellationToken ct)
        {
            Reads++;
            Assert.Equal("company",company.Value);
            Assert.Equal("نمونه",name);
            Assert.Equal(2,limit);
            IReadOnlyList<ProductEntity> rows = after is null
                ? [new(new("p26"),company,ProductKind.Good,"نمونهٔ اول"),new(new("p27"),company,ProductKind.Good,"نمونهٔ دوم")]
                : [new(new("p27"),company,ProductKind.Good,"نمونهٔ دوم")];
            if(after is not null)Assert.Equal("p26",after.Value);
            return ValueTask.FromResult(rows);
        }
    }
    private sealed class Warehouses : IWarehouseStore
    {
        public int Reads;
        public ValueTask<bool> TryCreateAsync(Warehouse value, CancellationToken ct) => throw new NotSupportedException();
        public ValueTask<Warehouse?> FindAsync(CompanyId company, WarehouseId id, CancellationToken ct)
        {
            Reads++;
            Assert.Equal("company", company.Value);
            return ValueTask.FromResult<Warehouse?>(new(id,id.Value=="foreign"?new("other-company"):company,"انبار مرکزی"));
        }
        public ValueTask<IReadOnlyList<Warehouse>> ListAsync(CompanyId company, WarehouseId? after, int limit, CancellationToken ct)
        { Reads++; Assert.Equal("company", company.Value); return ValueTask.FromResult<IReadOnlyList<Warehouse>>([new(new("w"),company)]); }
        public ValueTask<IReadOnlyList<Warehouse>> SearchByDisplayNameAsync(CompanyId company, string name, WarehouseId? after, int limit, CancellationToken ct)
        {
            Reads++;
            Assert.Equal("company", company.Value);
            Assert.Equal("مرکزی",name);
            Assert.Equal(2,limit);
            if(after is not null)Assert.Equal("w1",after.Value);
            IReadOnlyList<Warehouse> rows=after is null
                ? [new(new("w1"),company,"انبار مرکزی یک"),new(new("w2"),company,"انبار مرکزی دو")]
                : [new(new("w2"),company,"انبار مرکزی دو")];
            return ValueTask.FromResult(rows);
        }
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

    [Fact] public async Task Name_filter_is_owner_scoped_and_reuses_the_product_cursor()
    {
        var products=new Products();var warehouses=new Warehouses();var ct=TestContext.Current.CancellationToken;
        var denied=await G12MasterReferenceLookups.ProductsAsync(Request(products,warehouses,new Auth(false)),1,null,ct,"نمونه");
        Assert.Equal(403,((IStatusCodeHttpResult)denied).StatusCode);
        var http=Request(products,warehouses,new Auth(true));
        var invalid=await G12MasterReferenceLookups.ProductsAsync(http,1,null,ct,new string('x',201));
        Assert.Equal(400,((IStatusCodeHttpResult)invalid).StatusCode);
        Assert.Equal(0,products.Reads);
        var first=await G12MasterReferenceLookups.ProductsAsync(http,1,null,ct," نمونه ");
        using var page=JsonDocument.Parse(JsonSerializer.Serialize(((IValueHttpResult)first).Value));
        Assert.Equal("نمونهٔ اول",page.RootElement.GetProperty("items")[0].GetProperty("displayName").GetString());
        var next=await G12MasterReferenceLookups.ProductsAsync(http,1,page.RootElement.GetProperty("nextCursor").GetString(),ct,"نمونه");
        using var nextPage=JsonDocument.Parse(JsonSerializer.Serialize(((IValueHttpResult)next).Value));
        Assert.Equal("نمونهٔ دوم",nextPage.RootElement.GetProperty("items")[0].GetProperty("displayName").GetString());
        Assert.Equal(JsonValueKind.Null,nextPage.RootElement.GetProperty("nextCursor").ValueKind);
        Assert.Equal(2,products.Reads);
    }

    [Fact] public void Product_search_composes_a_bounded_parameterized_owner_query()
    {
        using var db=new ProductDbContext(new DbContextOptionsBuilder<ProductDbContext>().UseSqlServer("Server=unused;Database=unused").Options);
        var sql=new EfProductStore(db).SearchQuery(new("company"),"نمونه_%",new("p25"),26).ToQueryString();
        Assert.Contains("SELECT TOP (",sql);
        Assert.Contains("WHERE [CompanyKey] = @",sql);
        Assert.Contains("CHARINDEX(@",sql);
        Assert.Contains("SUBSTRING([Id], 3, 256) > @",sql);
        Assert.Contains("ORDER BY SUBSTRING([Id], 3, 256), DATALENGTH([Id]), [Id]",sql);
    }

    [Fact] public async Task Single_product_name_lookup_checks_authorization_and_company()
    {
        var products=new Products();var warehouses=new Warehouses();var ct=TestContext.Current.CancellationToken;
        var denied=await G12MasterReferenceLookups.ProductAsync(Request(products,warehouses,new Auth(false)),"p",ct);
        Assert.Equal(403,((IStatusCodeHttpResult)denied).StatusCode);
        Assert.Equal(0,products.Reads);
        var http=Request(products,warehouses,new Auth(true));
        var result=await G12MasterReferenceLookups.ProductAsync(http,"p",ct);
        using var document=JsonDocument.Parse(JsonSerializer.Serialize(((IValueHttpResult)result).Value));
        Assert.Equal("نام کالا",document.RootElement.GetProperty("displayName").GetString());
        var foreign=await G12MasterReferenceLookups.ProductAsync(http,"foreign",ct);
        Assert.Equal(404,((IStatusCodeHttpResult)foreign).StatusCode);
    }

    [Fact] public async Task Reference_read_does_not_grant_commercial_price_visibility()
    {
        var products=new Products();var warehouses=new Warehouses();var ct=TestContext.Current.CancellationToken;
        var reference=await G12MasterReferenceLookups.ProductAsync(Request(products,warehouses,new ReferenceOnly()),"p",ct);
        using var safe=JsonDocument.Parse(JsonSerializer.Serialize(((IValueHttpResult)reference).Value));
        Assert.Equal("EA",safe.RootElement.GetProperty("uom").GetString());
        Assert.Equal("p",safe.RootElement.GetProperty("code").GetString());
        Assert.Equal(JsonValueKind.Null,safe.RootElement.GetProperty("salesUnitPrice").ValueKind);
        Assert.Equal(JsonValueKind.Null,safe.RootElement.GetProperty("version").ValueKind);
        var commercial=await G12MasterReferenceLookups.ProductAsync(Request(products,warehouses,new Auth(true)),"p",ct);
        using var full=JsonDocument.Parse(JsonSerializer.Serialize(((IValueHttpResult)commercial).Value));
        Assert.Equal("125.5",full.RootElement.GetProperty("salesUnitPrice").GetProperty("amount").GetString());
        Assert.Equal("IRR",full.RootElement.GetProperty("salesUnitPrice").GetProperty("currency").GetString());
    }

    [Fact] public async Task Warehouse_name_search_and_detail_preserve_owner_authorization_and_pagination()
    {
        var warehouses=new Warehouses();
        var ct=TestContext.Current.CancellationToken;
        var denied=Request(new Products(),warehouses,new Auth(false));
        Assert.Equal(403,((IStatusCodeHttpResult)await G12MasterReferenceLookups.WarehousesAsync(denied,1,null,ct,"مرکزی")).StatusCode);
        Assert.Equal(403,((IStatusCodeHttpResult)await G12MasterReferenceLookups.WarehouseAsync(denied,"w",ct)).StatusCode);
        Assert.Equal(0,warehouses.Reads);
        var http=Request(new Products(),warehouses,new Auth(true));
        Assert.Equal(400,((IStatusCodeHttpResult)await G12MasterReferenceLookups.WarehousesAsync(http,1,null,ct,new string('x',101))).StatusCode);
        var first=await G12MasterReferenceLookups.WarehousesAsync(http,1,null,ct," مرکزی ");
        using var firstPage=JsonDocument.Parse(JsonSerializer.Serialize(((IValueHttpResult)first).Value));
        Assert.Equal("انبار مرکزی یک",firstPage.RootElement.GetProperty("items")[0].GetProperty("displayName").GetString());
        var next=await G12MasterReferenceLookups.WarehousesAsync(http,1,firstPage.RootElement.GetProperty("nextCursor").GetString(),ct,"مرکزی");
        using var nextPage=JsonDocument.Parse(JsonSerializer.Serialize(((IValueHttpResult)next).Value));
        Assert.Equal("انبار مرکزی دو",nextPage.RootElement.GetProperty("items")[0].GetProperty("displayName").GetString());
        Assert.Equal(JsonValueKind.Null,nextPage.RootElement.GetProperty("nextCursor").ValueKind);
        Assert.Equal(200,((IStatusCodeHttpResult)await G12MasterReferenceLookups.WarehouseAsync(http,"w",ct)).StatusCode);
        Assert.Equal(404,((IStatusCodeHttpResult)await G12MasterReferenceLookups.WarehouseAsync(http,"foreign",ct)).StatusCode);
    }
}
