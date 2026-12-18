using Hamgam.Application.Foundation;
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
            return Results.Ok(new { reference = new ResourceRef(product.Company.Value, "Product", product.Id.Value), displayName = product.DisplayName });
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
                return Results.Ok(new { items = result.Value.Items.Select(p => new { reference = new ResourceRef(p.Company.Value, "Product", p.Id.Value), kind = p.Kind.ToString(), displayName = p.DisplayName }), nextCursor = result.Value.NextCursor });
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

    private static IResult Error(MasterResultCode code) => code switch
    {
        MasterResultCode.Forbidden => Results.StatusCode(403),
        MasterResultCode.InvalidQuery => Results.BadRequest(new { code = "InvalidQuery" }),
        _ => Results.StatusCode(503)
    };
}
