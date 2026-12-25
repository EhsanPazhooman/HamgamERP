using Hamgam.Application.Party;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Party.Domain;
using Hamgam.Party.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Hamgam.ApiHost.G12;

public static class G12CustomerMaster
{
    public sealed record SaveRequest(string? Name, string? Code, string? Type, string? Phone, string? Address, string? NationalIdentifier, string? ExpectedVersion);
    public static void Map(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/candidate/customers", ListAsync);
        endpoints.MapGet("/candidate/customers/{id}", DetailAsync);
        endpoints.MapPost("/candidate/customers", CreateAsync);
        endpoints.MapPut("/candidate/customers/{id}", UpdateAsync);
    }
    private static async Task<IResult> Authorized(HttpContext http, PartyOperation operation, Func<IEffectiveContext, CustomerMasterStore, Task<IResult>> execute, CancellationToken ct)
    {
        http.Response.Headers.CacheControl = "no-store";
        var services = http.RequestServices;
        var context = await (services.GetService<IEffectiveContextAccessor>()?.GetAsync(ct) ?? ValueTask.FromResult<IEffectiveContext?>(null));
        if (context?.Actor is null || context.Company is null) return Results.Unauthorized();
        var authorizer = services.GetService<IPartyOperationAuthorizer>();
        if (authorizer is null || !await authorizer.IsAllowedAsync(context, PartyOperation.ReadRelationships, ct) ||
            (operation != PartyOperation.ReadRelationships && !await authorizer.IsAllowedAsync(context, operation, ct))) return Results.StatusCode(403);
        try { return await execute(context, new CustomerMasterStore(services.GetRequiredService<PartyDbContext>())); }
        catch (ArgumentException) { return Results.BadRequest(new { code = "InvalidInput" }); }
        catch (DbUpdateConcurrencyException) { return Results.Conflict(new { code = "StaleConflict" }); }
        catch (DbUpdateException e) when (e.InnerException is SqlException { Number: 2601 or 2627 }) { return Results.Conflict(new { code = "DuplicateCode" }); }
        catch (OperationCanceledException) { throw; }
        catch (Exception) { return Results.StatusCode(503); }
    }
    private static object View(RelationshipRow row, bool detail) => new
    {
        reference = new ResourceRef(InternalIdentityKeyV1.Decode(row.CompanyKey), "CustomerRelationship", InternalIdentityKeyV1.Decode(row.Id)),
        name = row.DisplayName, code = row.CustomerCode, type = row.PartyKind == 1 ? "Person" : "Company", row.Phone,
        address = detail ? row.Address : null, nationalIdentifier = detail ? row.NationalIdentifier : null,
        state = row.State.ToString(), version = Convert.ToBase64String(row.Version)
    };
    public static Task<IResult> ListAsync(HttpContext http, string? q, int? page, CancellationToken ct) => Authorized(http, PartyOperation.ReadRelationships, async (context, store) =>
    {
        var search = q?.Trim() ?? "";
        var index = page ?? 1;
        if (search.Length > 128 || index < 1 || index > int.MaxValue / 25) return Results.BadRequest(new { code = "InvalidQuery" });
        var rows = store.ActiveCustomers(context.Company, search);
        var total = await rows.CountAsync(ct);
        var items = await rows.OrderBy(r => r.CustomerCode).ThenBy(r => r.Id).Skip((index - 1) * 25).Take(25).ToListAsync(ct);
        return Results.Ok(new { items = items.Select(r => View(r, false)), total, page = index });
    }, ct);
    public static Task<IResult> DetailAsync(HttpContext http, string id, CancellationToken ct) => Authorized(http, PartyOperation.ReadRelationships, async (context, store) =>
    {
        var row = await store.FindAsync(context.Company, new(id), ct);
        return row is null ? Results.NotFound() : Results.Ok(View(row, true));
    }, ct);
    private static CustomerMasterData Data(SaveRequest r) => new(r.Name, r.Code, r.Type, r.Phone, r.Address, r.NationalIdentifier);
    public static Task<IResult> CreateAsync(HttpContext http, SaveRequest request, CancellationToken ct) => Authorized(http, PartyOperation.CreateRelationship, async (context, store) =>
        Results.Ok(View(await store.CreateAsync(context.Company, Data(request), ct), true)), ct);
    public static Task<IResult> UpdateAsync(HttpContext http, string id, SaveRequest request, CancellationToken ct) => Authorized(http, PartyOperation.MaintainCustomerMaster, async (context, store) =>
    {
        var row = await store.FindAsync(context.Company, new(id), ct);
        if (row is null) return Results.NotFound();
        await store.UpdateAsync(row, Data(request), request.ExpectedVersion, ct);
        return Results.Ok(View(row, true));
    }, ct);
}
