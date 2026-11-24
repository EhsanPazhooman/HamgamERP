using Hamgam.Application.Party;
using Hamgam.Application.Security;
using Hamgam.Party.Contracts;
using Hamgam.Party.Domain;

namespace Hamgam.ApiHost.G12;

// An opt-in, read-only binding for the explicitly configured local demo.
// Production must supply its own Party authorizer instead.
public sealed class DevelopmentDemoRelationshipReadAuthorizer
{
    public bool CanRead(IEffectiveContext context) => context.Actor?.Value == "DEMO-ACTOR" && context.Company?.Value == "HAMGAM-DEMO";
}

public static class G12RelationshipReferences
{
    public static async Task<IResult> ReadAsync(HttpContext http, int? limit, CancellationToken ct)
    {
        http.Response.Headers.CacheControl = "no-store";
        var services = http.RequestServices;
        var context = await (services.GetService<IEffectiveContextAccessor>()?.GetAsync(ct) ?? ValueTask.FromResult<IEffectiveContext?>(null));
        if (context?.Actor is null || context.Company is null) return Results.Unauthorized();
        var authorizer = services.GetService<IPartyOperationAuthorizer>();
        var allowed = authorizer is not null && await authorizer.IsAllowedAsync(context, PartyOperation.ReadRelationships, ct);
        if (!allowed && services.GetService<DevelopmentDemoRelationshipReadAuthorizer>()?.CanRead(context) != true) return Results.StatusCode(403);
        var count = limit ?? 25;
        if (count < 1 || count > 99) return Results.BadRequest(new { code = "InvalidQuery" });
        var owner = services.GetService<ICustomerRelationshipStore>();
        if (owner is null) return Results.StatusCode(503);
        try {
            var rows = await owner.ListAsync(context.Company, CustomerRelationshipState.Active, count + 1, ct);
            if (rows.Count > count + 1 || rows.Any(x => x.Company != context.Company || x.State != CustomerRelationshipState.Active)) return Results.StatusCode(503);
            return Results.Ok(new { items = rows.Take(count).Select(x => new {
                reference = new ResourceRef(context.Company.Value, "CustomerRelationship", x.Id.Value),
                party = x.Party switch { PartyReference.Person p => new { type = "Person", id = p.Id.Value }, PartyReference.Company c => new { type = "Company", id = c.Id.Value }, _ => throw new InvalidOperationException() },
                state = x.State.ToString(), displayName = x.DisplayName
            }), hasMore = rows.Count > count });
        } catch (OperationCanceledException) { throw; } catch (Exception) { return Results.StatusCode(503); }
    }
}
