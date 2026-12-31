using Hamgam.Application.Foundation;
using Hamgam.Foundation.Contracts;
using System.Globalization;
using Hamgam.Application.Party;
using Hamgam.Inventory.Contracts;
using Hamgam.Inventory.Domain;
using Hamgam.Product.Contracts;
using Hamgam.Product.Domain;

namespace Hamgam.ApiHost.G12;

// Read-only adapters for the existing owner-authorized, Company-scoped pages.
// No action grant implies master-data read access. When the owner authorizer
// is not bound these endpoints fail closed via the application services.
public static class G12MasterReferenceLookups
{
    public static void Map(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/candidate/reference/products", ProductsAsync);
        endpoints.MapPost("/candidate/products", CreateProductAsync);
        endpoints.MapPost("/candidate/products/{id}/code", UpdateCodeAsync);
        endpoints.MapPost("/candidate/products/{id}/details", UpdateDetailsAsync);
        endpoints.MapPost("/candidate/products/{id}/sales-price", UpdatePriceAsync);
        endpoints.MapPost("/candidate/products/{id}/uom", UpdateUomAsync);
        endpoints.MapGet("/candidate/reference/products/{id}", ProductAsync);
        endpoints.MapGet("/candidate/reference/warehouses", WarehousesAsync);
        endpoints.MapGet("/candidate/reference/warehouses/{id}", WarehouseAsync);
    }

    public static async Task<IResult> ProductAsync(HttpContext http, string id, CancellationToken ct)
    {
        http.Response.Headers.CacheControl = "no-store";
        var services = http.RequestServices;
        var store = services.GetService<IProductStore>();
        if (store is null) return Results.StatusCode(503);
        try
        {
            var reader = new ProductApplicationService(services.GetService<IEffectiveContextAccessor>(), services.GetService<IMasterDataAuthorizer>(), store, new ProductIdGenerator());
            var result = await reader.ReadAsync(new ProductId(id), ct);
            if (result.Code == MasterResultCode.NotFound) return Results.NotFound();
            if (result.Code != MasterResultCode.Success || result.Value is not { } product) return Error(result.Code);
            return Results.Ok(await ProductView(http, product, ct));
        }
        catch (OperationCanceledException) { throw; }
        catch (ArgumentException) { return Error(MasterResultCode.InvalidQuery); }
        catch (Exception) { return Results.StatusCode(503); }
    }

    public static async Task<IResult> ProductsAsync(HttpContext http, int? limit, string? cursor, CancellationToken ct, string? q = null)
        {
            http.Response.Headers.CacheControl = "no-store";
            var services = http.RequestServices;
            var store = services.GetService<IProductStore>();
            if (store is null) return Results.StatusCode(503);
            try
            {
                var reader = new ProductApplicationService(services.GetService<IEffectiveContextAccessor>(), services.GetService<IMasterDataAuthorizer>(), store, new ProductIdGenerator());
                var result = await reader.PageAsync(limit ?? 25, cursor, ct, q);
                if (result.Code != MasterResultCode.Success || result.Value is null) return Error(result.Code);
                var items = new List<object>();
                foreach (var product in result.Value.Items) items.Add(await ProductView(http,product,ct));
                return Results.Ok(new { items, nextCursor = result.Value.NextCursor });
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception) { return Results.StatusCode(503); }
        }

    public static async Task<IResult> WarehouseAsync(HttpContext http, string id, CancellationToken ct)
    {
        http.Response.Headers.CacheControl = "no-store";
        var services = http.RequestServices;
        var store = services.GetService<IWarehouseStore>();
        if (store is null) return Results.StatusCode(503);
        try
        {
            var reader = new WarehouseApplicationService(services.GetService<IEffectiveContextAccessor>(), services.GetService<IMasterDataAuthorizer>(), store, new WarehouseIdGenerator());
            var result = await reader.ReadAsync(new WarehouseId(id), ct);
            if (result.Code == MasterResultCode.NotFound) return Results.NotFound();
            if (result.Code != MasterResultCode.Success || result.Value is null) return Error(result.Code);
            var warehouse = result.Value;
            return Results.Ok(new { reference = new ResourceRef(warehouse.Company.Value, "Warehouse", warehouse.Id.Value), displayName = warehouse.DisplayName });
        }
        catch (ArgumentException) { return Results.BadRequest(new { code = "InvalidQuery" }); }
        catch (OperationCanceledException) { throw; }
        catch (Exception) { return Results.StatusCode(503); }
    }

    public static async Task<IResult> WarehousesAsync(HttpContext http, int? limit, string? cursor, CancellationToken ct, string? q = null)
        {
            http.Response.Headers.CacheControl = "no-store";
            var services = http.RequestServices;
            var store = services.GetService<IWarehouseStore>();
            if (store is null) return Results.StatusCode(503);
            try
            {
                var reader = new WarehouseApplicationService(services.GetService<IEffectiveContextAccessor>(), services.GetService<IMasterDataAuthorizer>(), store, new WarehouseIdGenerator());
                var result = await reader.PageAsync(limit ?? 25, cursor, ct, q);
                if (result.Code != MasterResultCode.Success || result.Value is null) return Error(result.Code);
                return Results.Ok(new { items = result.Value.Items.Select(w => new { reference = new ResourceRef(w.Company.Value, "Warehouse", w.Id.Value), displayName = w.DisplayName }), nextCursor = result.Value.NextCursor });
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception) { return Results.StatusCode(503); }
        }

    public sealed record CreateProductRequest(string? DisplayName, string SalesUnitPrice, string? Uom, string? Code);
    public sealed record UpdateProductCodeRequest(string? ExpectedVersion, string? Code);
    public sealed record UpdateProductDetailsRequest(string? ExpectedVersion, string? DisplayName, string? Code);
    public sealed record UpdateProductUomRequest(string ExpectedVersion, string Uom);
    public sealed record UpdateProductPriceRequest(string ExpectedVersion, string SalesUnitPrice);

    private static ProductApplicationService ProductService(HttpContext http) => new(
        http.RequestServices.GetService<IEffectiveContextAccessor>(), http.RequestServices.GetService<IMasterDataAuthorizer>(),
        http.RequestServices.GetRequiredService<IProductStore>(), new ProductIdGenerator());

    private static MonetaryAmount? ParsePrice(string? value)
    {
        if (value is null || !decimal.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount) || amount <= 0) return null;
        // Decimal parsing can round excessive precision. Require exact round-trip.
        var canonical = value.TrimStart('0').TrimEnd('.');
        if (canonical.Contains('.')) canonical = canonical.TrimEnd('0').TrimEnd('.');
        if (canonical.StartsWith('.')) canonical = "0" + canonical;
        return canonical == amount.ToString("0.############################", CultureInfo.InvariantCulture) ? new(amount,new("IRR")) : null;
    }

    private static async Task<object> ProductView(HttpContext http, Hamgam.Product.Domain.Product product, CancellationToken ct)
    {
        var context = await (http.RequestServices.GetService<IEffectiveContextAccessor>()?.GetAsync(ct) ?? ValueTask.FromResult<Hamgam.Application.Security.IEffectiveContext?>(null));
        var authorizer = http.RequestServices.GetService<IMasterDataAuthorizer>();
        var commercial = context is not null && context.Company == product.Company && authorizer is not null && await authorizer.IsAllowedAsync(context, MasterOperation.ReadProductPrice, ct);
        return new { reference = new ResourceRef(product.Company.Value,"Product",product.Id.Value), kind=product.Kind.ToString(), displayName=product.DisplayName, code=product.Code, uom=product.Uom?.Value,
            salesUnitPrice = commercial && product.SalesUnitPrice is { } price ? new { amount = price.Amount.ToString("0.############################", CultureInfo.InvariantCulture), currency = price.Currency.Value } : null,
            version = commercial ? product.Version : null };
    }
    private static async Task<IResult> CreateProductAsync(HttpContext http, CreateProductRequest request, CancellationToken ct)
    {
        http.Response.Headers.CacheControl="no-store";
        var price=ParsePrice(request.SalesUnitPrice);
        var unit=await CatalogUnit(http,request.Uom,ct);
        if(price is null || unit is null || string.IsNullOrWhiteSpace(request.Code) || string.IsNullOrWhiteSpace(request.DisplayName))
            return Error(MasterResultCode.InvalidInput);
        var result=await ProductService(http).CreateAsync(ProductKind.Good,request.DisplayName.Trim(),price,ct,unit,request.Code);
        return result.Value is null ? Error(result.Code) : Results.Ok(await ProductView(http,result.Value,ct));
    }
    private static async Task<IResult> UpdateDetailsAsync(HttpContext http, string id, UpdateProductDetailsRequest request, CancellationToken ct)
    {
        http.Response.Headers.CacheControl = "no-store";
        try
        {
            var result = await ProductService(http).UpdateDetailsAsync(new ProductId(id), request.ExpectedVersion, request.DisplayName, request.Code, ct);
            return result.Value is null ? Error(result.Code) : Results.Ok(await ProductView(http, result.Value, ct));
        }
        catch (ArgumentException) { return Error(MasterResultCode.InvalidInput); }
    }
    private static async Task<IResult> UpdateCodeAsync(HttpContext http, string id, UpdateProductCodeRequest request, CancellationToken ct)
    {
        http.Response.Headers.CacheControl = "no-store";
        try
        {
            var result = await ProductService(http).UpdateCodeAsync(new ProductId(id), request.ExpectedVersion, request.Code, ct);
            return result.Value is null ? Error(result.Code) : Results.Ok(await ProductView(http, result.Value, ct));
        }
        catch (ArgumentException) { return Error(MasterResultCode.InvalidInput); }
    }
    private static async Task<IResult> UpdatePriceAsync(HttpContext http, string id, UpdateProductPriceRequest request, CancellationToken ct)
    {
        http.Response.Headers.CacheControl="no-store";
        var price=ParsePrice(request.SalesUnitPrice);
        if(price is null) return Error(MasterResultCode.InvalidInput);
        try {
            var result=await ProductService(http).UpdateSalesPriceAsync(new ProductId(id),request.ExpectedVersion,price,ct);
            return result.Value is null ? Error(result.Code) : Results.Ok(await ProductView(http,result.Value,ct));
        } catch(ArgumentException) { return Error(MasterResultCode.InvalidInput); }
    }

    private static async Task<UomId?> CatalogUnit(HttpContext http,string? requested,CancellationToken ct)
    {
        var context = await (http.RequestServices.GetService<IEffectiveContextAccessor>()?.GetAsync(ct) ?? ValueTask.FromResult<Hamgam.Application.Security.IEffectiveContext?>(null));
        var catalog = http.RequestServices.GetService<ICustomerOrderUnitReferenceValidator>() as DevelopmentCustomerOrderUnitValidator;
        return context?.Company is not null && requested is not null && catalog?.CatalogUnit(context.Company) == requested ? new UomId(requested) : null;
    }
    private static async Task<IResult> UpdateUomAsync(HttpContext http,string id,UpdateProductUomRequest request,CancellationToken ct)
    {
        http.Response.Headers.CacheControl="no-store";
        var unit=await CatalogUnit(http,request.Uom,ct);
        if(unit is null) return Error(MasterResultCode.InvalidInput);
        try {
            var result=await ProductService(http).UpdateUomAsync(new ProductId(id),request.ExpectedVersion,unit,ct);
            return result.Value is null ? Error(result.Code) : Results.Ok(await ProductView(http,result.Value,ct));
        } catch(ArgumentException) { return Error(MasterResultCode.InvalidInput); }
    }

    private static IResult Error(MasterResultCode code) => code switch
    {
        MasterResultCode.Forbidden => Results.StatusCode(403),
        MasterResultCode.NotFound => Results.NotFound(),
        MasterResultCode.StaleConflict => Results.Conflict(new { code = "StaleConflict" }),
        MasterResultCode.DuplicateCode => Results.Conflict(new { code = "DuplicateCode" }),
        MasterResultCode.InvalidInput => Results.BadRequest(new { code = "InvalidInput" }),
        MasterResultCode.InvalidQuery => Results.BadRequest(new { code = "InvalidQuery" }),
        _ => Results.StatusCode(503)
    };
}
