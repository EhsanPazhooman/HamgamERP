using Hamgam.Application.Foundation;
using Hamgam.Product.Contracts;
using Hamgam.Product.Domain;
using Hamgam.Application.Party;
using Hamgam.Application.Security;

namespace Hamgam.ApiHost.G12;

// Exposes the existing approved unit reference in Company scope and resolves
// configured Product units. Production still requires the approved host binding.
public static class DevelopmentUnitReferences
{
    public static async Task<IResult> ReadAsync(HttpContext http,string? productId,CancellationToken ct)
    {
        http.Response.Headers.CacheControl="no-store";
        var services=http.RequestServices;
        var context=await (services.GetService<IEffectiveContextAccessor>()?.GetAsync(ct) ?? ValueTask.FromResult<IEffectiveContext?>(null));
        if(context?.Actor is null || context.Company is null)return Results.Unauthorized();
        var authorizer=services.GetService<IMasterDataAuthorizer>();
        if(authorizer is null || !await authorizer.IsAllowedAsync(context,MasterOperation.ReadProduct,ct))return Results.StatusCode(403);
        if(productId is not null && (string.IsNullOrWhiteSpace(productId) || productId.Length>128))return Results.BadRequest(new {code="InvalidInput"});
        if(services.GetService<ICustomerOrderUnitReferenceValidator>() is not DevelopmentCustomerOrderUnitValidator source)return Results.StatusCode(503);
        var unit=source.CatalogUnit(context.Company);
        if (productId is not null)
        {
            var product=await services.GetRequiredService<IProductStore>().FindAsync(context.Company,new ProductId(productId),ct);
            unit=product?.Uom?.Value ?? source.UnitFor(context.Company,productId);
        }
        return Results.Ok(new {items=unit is null ? Array.Empty<object>() : new object[]{new {code=unit,label=unit=="EA"?"عدد":unit}}});
    }
}
