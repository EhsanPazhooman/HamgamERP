using System.Security.Claims;
using Hamgam.Application.Sales;
using Hamgam.Application.Fulfillment;
using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Contracts;
using Hamgam.Sales.Domain;
using FoundationCompany = Hamgam.Foundation.Contracts.CompanyId;

namespace Hamgam.ApiHost.G12;

// A configured security boundary must validate the principal (including issuer, audience,
// signature and lifetime when applicable). No issuer, claims mapping or provider is selected here.
public enum PrincipalStatus { Validated, Unauthenticated, Unavailable }
public sealed record PrincipalResolution(PrincipalStatus Status, ClaimsPrincipal? Principal = null);
public interface IG12ValidatedPrincipalSource { ValueTask<PrincipalResolution> ResolveAsync(CancellationToken ct); }
// This trusted mapping must establish both identities from server-controlled facts, including
// the applicable Company membership decision; caller-supplied identifiers are not authority.
public interface IG12IdentityMapper { ValueTask<TrustedIdentity?> MapAsync(ClaimsPrincipal principal, CancellationToken ct); }
public enum ReadPolicyDecision { Allow, Deny, Unavailable }
public interface IG12ReadPolicy { ValueTask<ReadPolicyDecision> EvaluateAsync(TrustedIdentity identity, G12ReadResource resource, CancellationToken ct); }

public sealed class ValidatedPrincipalIdentityProvider(IG12ValidatedPrincipalSource? source, IG12IdentityMapper? mapper) : IG12TrustedIdentityProvider
{
    public async ValueTask<IdentityResolution> ResolveAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (source is null || mapper is null) return new(IdentityStatus.Unavailable);
        var result = await source.ResolveAsync(ct);
        if (result is null || result.Status == PrincipalStatus.Unavailable) return new(IdentityStatus.Unavailable);
        if (result.Status != PrincipalStatus.Validated || result.Principal?.Identity?.IsAuthenticated != true) return new(IdentityStatus.Unauthenticated);
        var identity = await mapper.MapAsync(result.Principal,ct);
        return identity?.Actor is null || identity.Company is null ? new(IdentityStatus.Unauthenticated) : new(IdentityStatus.Authenticated,identity);
    }
}
public sealed class PolicyReadAuthorizer(IG12ReadPolicy? policy) : IG12ReadAuthorizer
{
    public async ValueTask<bool> CanReadAsync(TrustedIdentity identity, G12ReadResource resource, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (policy is null) throw new InvalidOperationException("Authorization policy is unavailable.");
        return await policy.EvaluateAsync(identity,resource,ct) switch {
            ReadPolicyDecision.Allow => true, ReadPolicyDecision.Deny => false,
            _ => throw new InvalidOperationException("Authorization policy is unavailable.") };
    }
}

// Read wrappers do not supply data: they validate the owner result and preserve its version.
// A mismatched Company or identifier is hidden as not-found; malformed owner data is unavailable.
public sealed class CheckedCustomerOrderReader(IVersionedCustomerOrderReader owner) : IVersionedCustomerOrderReader
{
    public async ValueTask<VersionedCustomerOrder?> FindAsync(FoundationCompany company, CustomerOrderId id, CancellationToken ct)
    {
        var found = await owner.FindAsync(company,id,ct);
        if (found is null) return null;
        if (found.Order is null || found.Version is null || string.IsNullOrWhiteSpace(found.Version.OpaqueValue)) throw new InvalidOperationException("Invalid owner read.");
        if (found.Order.Company != company || found.Order.Id != id) return null;
        if (found.Order.Relationship is null || found.Order.BusinessNumber is null || found.Order.Lines is null || found.Order.Lines.Any(l=>l is null) || found.Order.Lines.Select(l=>l.Id).Distinct().Count()!=found.Order.Lines.Count) throw new InvalidOperationException("Invalid owner read.");
        return found;
    }
}
public sealed class CheckedSalesOrderReader(ISalesOrderReader owner) : ISalesOrderReader
{
    public async ValueTask<VersionedSalesOrder?> FindAsync(FoundationCompany company, SalesOrderId id, CancellationToken ct)
    {
        var found = await owner.FindAsync(company,id,ct);
        if (found is null) return null;
        var order = found.Order;
        if (order is null || found.Version is null || string.IsNullOrWhiteSpace(found.Version.OpaqueValue)) throw new InvalidOperationException("Invalid owner read.");
        if (order.Company != company || order.Id != id) return null;
        if (order.Relationship is null || order.BusinessNumber is null || order.Lines is null || (order.Source is not null && order.Lines.Count == 0) ||
            order.Lines.Any(l=>l is null || l.Id is null || (order.Source is null) != (l.SourceLineId is null) || l.Product is null || l.Quantity is null) ||
            order.Lines.Select(l=>l.Id).Distinct().Count()!=order.Lines.Count || (order.Source is not null && order.Lines.Select(l=>l.SourceLineId).Distinct().Count()!=order.Lines.Count))
            throw new InvalidOperationException("Invalid owner provenance.");
        if (order.Commitment is { } commitment && (commitment.Lines.Count != order.Lines.Count || order.Lines.Any(l=>
            !commitment.Lines.Any(c=>c.Id==l.Id && c.SourceLineId==l.SourceLineId && c.Product==l.Product && c.Quantity==l.Quantity && c.Price==l.Price))))
            throw new InvalidOperationException("Inconsistent commitment.");
        return found;
    }
}

// Explicit composition only: no DI registration, route activation, security provider or storage is supplied.
public static class G12ReadComposition
{
    public static G12OrderReads Create(IG12ValidatedPrincipalSource? principals, IG12IdentityMapper? mapper, IG12ReadPolicy? policy,
        IVersionedCustomerOrderReader? customers, ISalesOrderReader? sales, IDeliveryHistoryReader? deliveries = null) => new(
            new ValidatedPrincipalIdentityProvider(principals,mapper),new PolicyReadAuthorizer(policy),
            customers is null ? null : new CheckedCustomerOrderReader(customers),sales is null ? null : new CheckedSalesOrderReader(sales),deliveries);
}
