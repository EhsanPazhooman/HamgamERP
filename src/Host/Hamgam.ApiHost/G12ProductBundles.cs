using System.Globalization;
using Hamgam.Application.Foundation;
using Hamgam.Product.Contracts;
using Hamgam.Product.Domain;

namespace Hamgam.ApiHost.G12;

public static class G12ProductBundles
{
    public sealed record ComponentInput(string ProductId, string Quantity);
    public sealed record BundleInput(string Code, string Name, string? Description, ComponentInput[] Components, string? ExpectedVersion);
    public sealed record VersionInput(string ExpectedVersion);

    public static void Map(IEndpointRouteBuilder endpoints)
    {
        var master = endpoints.MapGroup("/candidate/product-bundles");
        master.MapGet("", (HttpContext http, ProductBundleService service, string? q, string? cursor, bool? activeOnly, CancellationToken ct) =>
            ListAsync(http, service, false, q, cursor, ct, activeOnly == true));
        master.MapGet("/{id:guid}", (HttpContext http, ProductBundleService service, Guid id, CancellationToken ct) =>
            ReadAsync(http, service, false, id, ct));
        master.MapPost("", (ProductBundleService service, BundleInput input, CancellationToken ct) => SaveAsync(service, null, input, ct));
        master.MapPut("/{id:guid}", (ProductBundleService service, Guid id, BundleInput input, CancellationToken ct) => SaveAsync(service, id, input, ct));
        master.MapPost("/{id:guid}/deactivate", async (ProductBundleService service, Guid id, VersionInput input, CancellationToken ct) =>
            Write(await service.DeactivateAsync(id, input.ExpectedVersion, ct)));

        var reference = endpoints.MapGroup("/candidate/reference/product-bundles");
        reference.MapGet("", (HttpContext http, ProductBundleService service, string? q, string? cursor, CancellationToken ct) =>
            ListAsync(http, service, true, q, cursor, ct));
        reference.MapGet("/{id:guid}", (HttpContext http, ProductBundleService service, Guid id, CancellationToken ct) =>
            ReadAsync(http, service, true, id, ct));
    }

    private static async Task<IResult> ListAsync(HttpContext http, ProductBundleService service, bool order, string? query, string? cursor, CancellationToken ct, bool activeOnly = false)
    {
        http.Response.Headers.CacheControl = "no-store";
        var result = await service.SearchAsync(order, query, cursor, ct, activeOnly);
        return result.Value is { } page ? Results.Ok(new
        {
            items = page.Items.Select(x => order ? (object)new { reference = new { id = x.Id }, displayName = x.Name, x.Code } : x),
            page.NextCursor
        }) : Error(result.Code);
    }

    private static async Task<IResult> ReadAsync(HttpContext http, ProductBundleService service, bool order, Guid id, CancellationToken ct)
    {
        http.Response.Headers.CacheControl = "no-store";
        var result = await service.ReadAsync(order, id, ct);
        if (result.Value is not { } detail) return Error(result.Code);
        var components = detail.Components.Select(x => new
        {
            product = new { reference = new ResourceRef(x.Product.Company.Value, "Product", x.Product.Id.Value),
                x.Product.DisplayName, x.Product.Code, kind = x.Product.Kind.ToString(), uom = x.Product.Uom?.Value },
            quantity = DecimalText(x.Quantity)
        }).ToArray();
        return order
            ? Results.Ok(new { detail.Bundle.Id, detail.Bundle.Code, detail.Bundle.Name, components })
            : Results.Ok(new { detail.Bundle, components, missingPrice = detail.Components.Any(x => x.Product.SalesUnitPrice is null), currentValue = detail.CurrentValue() is { } value
                ? new { amount = DecimalText(value), currency = "IRR" } : null });
    }

    private static string DecimalText(decimal value) => value.ToString("0.############################", CultureInfo.InvariantCulture);

    private static async Task<IResult> SaveAsync(ProductBundleService service, Guid? id, BundleInput input, CancellationToken ct)
    {
        if (input.Components is null || (id is not null && string.IsNullOrEmpty(input.ExpectedVersion)))
            return Error(MasterResultCode.InvalidInput);
        try
        {
            var components = input.Components.Select(x => x is null ? throw new ArgumentException() :
                new BundleComponent(new ProductId(x.ProductId), decimal.Parse(x.Quantity, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture))).ToArray();
            return Write(await service.SaveAsync(id, input.ExpectedVersion, new(input.Code, input.Name, input.Description, components), ct));
        }
        catch (Exception ex) when (ex is ArgumentException or FormatException or OverflowException)
        { return Error(MasterResultCode.InvalidInput); }
    }

    private static IResult Write(MasterResult<BundleWriteResult> result) => result.Value switch
    {
        { Code: BundleWriteCode.Success } value => Results.Ok(new { value.Id }),
        { Code: BundleWriteCode.NotFound } => Error(MasterResultCode.NotFound),
        { Code: BundleWriteCode.InvalidInput } => Error(MasterResultCode.InvalidInput),
        { Code: BundleWriteCode.StaleConflict } => Error(MasterResultCode.StaleConflict),
        { Code: BundleWriteCode.DuplicateCode } => Results.Conflict(new { code = "DuplicateCode" }),
        _ => Error(result.Code)
    };

    private static IResult Error(MasterResultCode code) => Results.Json(new { code = code.ToString() }, statusCode: code switch
    {
        MasterResultCode.ContextUnavailable => 401,
        MasterResultCode.Forbidden => 403,
        MasterResultCode.NotFound => 404,
        MasterResultCode.StaleConflict => 409,
        _ => 400
    });
}
