using Hamgam.Application.Foundation;
using Hamgam.Application.Party;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Product.Contracts;
using Hamgam.Product.Domain;
using Xunit;

public class ProductSalesPriceTests
{
    private sealed record Context(ActorId Actor, CompanyId Company) : IEffectiveContext;
    private sealed class Access : IEffectiveContextAccessor
    {
        public ValueTask<IEffectiveContext?> GetAsync(CancellationToken ct) => ValueTask.FromResult<IEffectiveContext?>(new Context(new("actor"),new("company")));
    }
    private sealed class Authorizer(bool allow) : IMasterDataAuthorizer
    {
        public ValueTask<bool> IsAllowedAsync(IEffectiveContext context, MasterOperation operation, CancellationToken ct) => ValueTask.FromResult(allow);
    }
    private sealed class Ids : IProductIdGenerator { public ProductId NewId() => new("product"); }
    private sealed class Store : IProductStore
    {
        public Product? Value;
        public ValueTask<bool> TryCreateAsync(Product product, CancellationToken ct)
        {
            if (Value is not null) return ValueTask.FromResult(false);
            Value = new Product(product.Id, product.Company, product.Kind, product.DisplayName, product.SalesUnitPrice, "first", product.Uom);
            return ValueTask.FromResult(true);
        }
        public ValueTask<Product?> FindAsync(CompanyId company, ProductId id, CancellationToken ct) => ValueTask.FromResult(Value?.Company == company && Value.Id == id ? Value : null);
        public ValueTask<IReadOnlyList<Product>> ListAsync(CompanyId company, ProductId? after, int limit, CancellationToken ct) => throw new NotSupportedException();
        public ValueTask<Product?> UpdateSalesPriceAsync(CompanyId company, ProductId id, string expectedVersion, MonetaryAmount price, CancellationToken ct)
        {
            if (Value?.Company != company || Value.Id != id || Value.Version != expectedVersion) return ValueTask.FromResult<Product?>(null);
            Value = new Product(id,company,Value.Kind,Value.DisplayName,price,"second",Value.Uom);
            return ValueTask.FromResult<Product?>(Value);
        }
    }

    [Fact] public async Task Valid_goods_require_a_price_and_versioned_maintenance_preserves_identity()
    {
        var store = new Store();
        var service = new ProductApplicationService(new Access(),new Authorizer(true),store,new Ids());
        var ct = TestContext.Current.CancellationToken;
        Assert.Equal(MasterResultCode.InvalidInput,(await service.CreateAsync(ProductKind.Good,ct)).Code);
        Assert.Equal(MasterResultCode.InvalidInput,(await service.CreateAsync(ProductKind.Good,"Good",new(0,new("IRR")),ct)).Code);
        Assert.Equal(MasterResultCode.InvalidInput,(await service.CreateAsync(ProductKind.Good,"Good",new(10,new("USD")),ct)).Code);
        Assert.Equal(MasterResultCode.InvalidInput,(await service.CreateAsync(ProductKind.Good,"Good",new(10,new("IRR")),ct)).Code);
        var created=await service.CreateAsync(ProductKind.Good,"Good",new(123456789.123456789m,new("IRR")),ct,new("EA"));
        Assert.Equal(MasterResultCode.Success,created.Code);
        Assert.Equal(123456789.123456789m,created.Value!.SalesUnitPrice!.Amount);
        var updated=await service.UpdateSalesPriceAsync(created.Value.Id,"first",new(200,new("IRR")),ct);
        Assert.Equal(MasterResultCode.Success,updated.Code);
        Assert.Equal(created.Value.Id,updated.Value!.Id);
        Assert.Equal(new UomId("EA"),created.Value.Uom);
        Assert.Equal(created.Value.Uom,updated.Value.Uom);
        Assert.Equal(200m,updated.Value.SalesUnitPrice!.Amount);
        Assert.Equal(123456789.123456789m,created.Value.SalesUnitPrice.Amount);
        Assert.Equal(MasterResultCode.StaleConflict,(await service.UpdateSalesPriceAsync(created.Value.Id,"first",new(300,new("IRR")),ct)).Code);
    }

    [Fact] public async Task Maintenance_denies_unauthorized_cross_company_and_invalid_values()
    {
        var id=new ProductId("product");
        var store=new Store { Value=new Product(id,new("foreign"),ProductKind.Good,version:"first") };
        var ct=TestContext.Current.CancellationToken;
        var service=new ProductApplicationService(new Access(),new Authorizer(true),store,new Ids());
        Assert.Equal(MasterResultCode.NotFound,(await service.UpdateSalesPriceAsync(id,"first",new(10,new("IRR")),ct)).Code);
        Assert.Equal(MasterResultCode.InvalidInput,(await service.UpdateSalesPriceAsync(id,"first",new(-1,new("IRR")),ct)).Code);
        var denied=new ProductApplicationService(new Access(),new Authorizer(false),store,new Ids());
        Assert.Equal(MasterResultCode.Forbidden,(await denied.UpdateSalesPriceAsync(id,"first",new(10,new("IRR")),ct)).Code);
        Assert.Null(store.Value.SalesUnitPrice);
    }
}
