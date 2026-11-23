using Hamgam.Sales.Contracts;
using Hamgam.Sales.Domain;

namespace Hamgam.ApiHost.G12;

// Lookup is performed by the Sales owner in the authenticated company, then the
// existing checked owner read supplies the versioned detail and reauthorizes it.
public static class G12CustomerNumberLookup
{
    public static async Task<G12OrderReads.Outcome> ReadAsync(string? number, IG12TrustedIdentityProvider? identities,
        IG12ReadAuthorizer? authorization, ICustomerOrderReader? owner, G12OrderReads reads, CancellationToken ct)
    {
        static G12OrderReads.Outcome Error(int status, string code) => new(status, new ReadError(code, "Request could not be completed."));
        if (identities is null || authorization is null || owner is null) return Error(503, "TechnicalFailure");
        try {
            var resolved = await identities.ResolveAsync(ct);
            if (resolved is null || resolved.Status == IdentityStatus.Unavailable) return Error(503, "TechnicalFailure");
            if (resolved.Status != IdentityStatus.Authenticated || resolved.Identity?.Company is null) return Error(401, "Unauthorized");
            if (!await authorization.CanReadAsync(resolved.Identity, G12ReadResource.CustomerOrder, ct)) return Error(403, "Unauthorized");
            if (string.IsNullOrWhiteSpace(number)) return Error(400, "InvalidInput");
            CustomerOrderBusinessNumber typed;
            try { typed = new(number); } catch (ArgumentException) { return Error(400, "InvalidInput"); }
            var order = await owner.FindByNumberAsync(resolved.Identity.Company, typed, ct);
            if (order is null || order.Company != resolved.Identity.Company) return Error(404, "NotFound");
            if (!CustomerOrderNumberPolicy.TryParseLookup(typed.Value, out var requested) ||
                !CustomerOrderNumberPolicy.TryParseLookup(order.BusinessNumber.Value, out var actual) || requested != actual)
                return Error(404, "NotFound");
            var result = await reads.CustomerAsync(order.Id.Value, ct);
            if (result.Status != 200) return result;
            if (result.Body is not ResourceView<CustomerFacts> view || view.Ref.CompanyId != resolved.Identity.Company.Value ||
                view.Ref.Id != order.Id.Value || view.Facts.BusinessNumber != order.BusinessNumber.Value)
                return Error(503, "TechnicalFailure");
            return result;
        } catch (OperationCanceledException) { throw; } catch (Exception) { return Error(503, "TechnicalFailure"); }
    }
}
