using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Foundation;
using Hamgam.Application.Party;
using Hamgam.Application.Security;
using Hamgam.Sales.Contracts;
using Hamgam.Sales.Domain;

namespace Hamgam.Application.Sales;

public interface ISalesReadAuthorizer
{
    ValueTask<bool> CanReadCustomerOrdersAsync(IEffectiveContext context, CancellationToken ct);
}
public enum CustomerOrderReadCode { Success, ContextUnavailable, Unauthorized, InvalidQuery, NotFound, TechnicalFailure }
public sealed record CustomerOrderReadResult<T>(CustomerOrderReadCode Code, T? Value = default);
// Historical type name retained for compatibility; the view also carries lines and both decision kinds.
public sealed record EmptyCustomerOrderView(CustomerOrderId Id, Hamgam.Foundation.Contracts.CompanyId Company,
    CustomerRelationshipReference Relationship, CustomerOrderBusinessNumber BusinessNumber, CustomerOrderState State)
{
    public EmptyCustomerOrderView(CustomerOrderId id, Hamgam.Foundation.Contracts.CompanyId company,
        CustomerRelationshipReference relationship, CustomerOrderBusinessNumber number, CustomerOrderState state, CustomerOrderRejection? rejection)
        : this(id, company, relationship, number, state) { Rejection = rejection; }
    // Actual immutable historical fact, separate from the current lifecycle state.
    public CustomerOrderRejection? Rejection { get; }
    public CustomerOrderAcceptance? Acceptance { get; init; }
    public string? Notes { get; init; }
    public IReadOnlyList<CustomerOrderLine> Lines { get; init; } = Array.Empty<CustomerOrderLine>();
    public int LineCount => Lines.Count;
}
public sealed record CustomerOrderPage(IReadOnlyList<EmptyCustomerOrderView> Items, string? NextCursor);

public sealed class ReadCustomerOrders(IEffectiveContextAccessor? contexts, ISalesReadAuthorizer? authorizer, ICustomerOrderReader store)
{
    public const int MaximumPageSize = 100;
    private async ValueTask<(IEffectiveContext? Context, CustomerOrderReadCode Error)> Access(CancellationToken ct)
    {
        if (contexts is null) return (null, CustomerOrderReadCode.ContextUnavailable);
        var context = await contexts.GetAsync(ct);
        if (context?.Actor is null || context.Company is null) return (null, CustomerOrderReadCode.ContextUnavailable);
        if (authorizer is null || !await authorizer.CanReadCustomerOrdersAsync(context, ct)) return (null, CustomerOrderReadCode.Unauthorized);
        return (context, CustomerOrderReadCode.Success);
    }
    private static EmptyCustomerOrderView View(CustomerOrder order) => new(order.Id, order.Company, order.Relationship, order.BusinessNumber, order.State, order.Rejection) { Acceptance = order.Acceptance, Notes = order.Notes, Lines = Array.AsReadOnly(order.Lines.ToArray()) };
    public async ValueTask<CustomerOrderReadResult<EmptyCustomerOrderView>> ByIdAsync(CustomerOrderId? id, CancellationToken ct = default)
    {
        var (context, error) = await Access(ct); if (context is null) return new(error);
        if (id is null) return new(CustomerOrderReadCode.InvalidQuery);
        try { var found = await store.FindByIdAsync(context.Company, id, ct); return found is null || found.Company != context.Company || found.Id != id ? new(CustomerOrderReadCode.NotFound) : new(CustomerOrderReadCode.Success, View(found)); }
        catch (OperationCanceledException) { throw; } catch (Exception) { return new(CustomerOrderReadCode.TechnicalFailure); }
    }
    public async ValueTask<CustomerOrderReadResult<EmptyCustomerOrderView>> ByNumberAsync(CustomerOrderBusinessNumber? number, CancellationToken ct = default)
    {
        var (context, error) = await Access(ct); if (context is null) return new(error);
        if (number is null) return new(CustomerOrderReadCode.InvalidQuery);
        try
        {
            var found = await store.FindByNumberAsync(context.Company, number, ct);
            var matches = found is not null && (CustomerOrderNumberPolicy.TryParseLookup(number.Value, out var requested)
                ? CustomerOrderNumberPolicy.TryParseLookup(found.BusinessNumber.Value, out var actual) && actual == requested
                : found.BusinessNumber == number);
            return found is null || found.Company != context.Company || !matches ? new(CustomerOrderReadCode.NotFound) : new(CustomerOrderReadCode.Success, View(found));
        }
        catch (OperationCanceledException) { throw; } catch (Exception) { return new(CustomerOrderReadCode.TechnicalFailure); }
    }
    // No filters or sort options are accepted by this typed API; only ID ascending is supported.
    public async ValueTask<CustomerOrderReadResult<CustomerOrderPage>> PageAsync(int limit, string? cursor = null, CancellationToken ct = default)
    {
        var (context, error) = await Access(ct); if (context is null) return new(error);
        if (limit < 1 || limit > MaximumPageSize || !MasterCursor.TryDecode(cursor, 3, context.Company, out var after)) return new(CustomerOrderReadCode.InvalidQuery);
        try
        {
            var rows = (await store.ListAsync(context.Company, after is null ? null : new CustomerOrderId(after), limit + 1, ct)).ToArray();
            if (rows.Length > limit + 1 || rows.Any(x => x is null || x.Company != context.Company || (after is not null && StringComparer.Ordinal.Compare(x.Id.Value, after) <= 0)) || rows.Zip(rows.Skip(1), (a, b) => StringComparer.Ordinal.Compare(a.Id.Value, b.Id.Value)).Any(c => c >= 0)) return new(CustomerOrderReadCode.TechnicalFailure);
            var page = rows.Take(limit).ToArray();
            return new(CustomerOrderReadCode.Success, new(page.Select(View).ToArray(), rows.Length > limit ? MasterCursor.Encode(3, context.Company, page[^1].Id.Value) : null));
        }
        catch (OperationCanceledException) { throw; } catch (Exception) { return new(CustomerOrderReadCode.TechnicalFailure); }
    }
}
