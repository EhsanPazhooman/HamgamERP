using System;
using System.Threading;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Hamgam.Application.Party;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Domain;

namespace Hamgam.Application.Sales;

public enum SalesOrderAccessCode { Success, InvalidInput, ContextUnavailable, Unauthorized, NotFound, BusinessPrecondition, StaleConflict, TechnicalFailure, UnknownOutcome }
public sealed record SalesOrderAccessResult(SalesOrderAccessCode Code, SalesOrderDraft? Order = null, SalesOrderVersion? Version = null);
// Version is an opaque value supplied by the authoritative Sales owner together with the state.
public sealed record VersionedSalesOrder(SalesOrderDraft Order, SalesOrderVersion Version);
public interface ISalesDraftAuthorizer
{
    ValueTask<bool> CanMaintainAsync(IEffectiveContext context, CancellationToken ct);
    ValueTask<bool> CanReadAsync(IEffectiveContext context, CancellationToken ct);
}
// The Sales owner must load the company-scoped authoritative state and enforce the target
// version atomically with the mutation. It must validate the resulting relationship,
// products and units against their authoritative owners in the same transaction and
// keep those facts valid through commit. No durable implementation is supplied.
public interface ISalesDraftMaintenanceTransaction
{
    ValueTask<SalesOrderAccessResult> ExecuteAsync(CompanyId company, SalesOrderId id, SalesOrderVersion version,
        Func<SalesOrderDraft, SalesOrderAccessResult> change, CancellationToken ct);
}
public interface ISalesOrderReader
{
    ValueTask<VersionedSalesOrder?> FindAsync(CompanyId company, SalesOrderId id, CancellationToken ct);
}
// Matching and historical ownership must be provided by an approved Sales number binding.
public interface ISalesOrderNumberReader
{
    ValueTask<VersionedSalesOrder?> FindByNumberAsync(CompanyId company, SalesOrderBusinessNumber number, CancellationToken ct);
}
// Owner controls page bound, deterministic order and opaque cursors in Company scope.
// Cursor continuation does not promise a snapshot when underlying data changes.
public sealed record SalesOrderOwnerPage(IReadOnlyList<VersionedSalesOrder> Items, string? NextCursor, bool HasMore);
public interface ISalesOrderCollectionReader
{
    ValueTask<SalesOrderOwnerPage> ReadPageAsync(CompanyId company, string? cursor, CancellationToken ct);
}
public sealed record SalesOrderPageResult(SalesOrderAccessCode Code, IReadOnlyList<VersionedSalesOrder>? Items = null, string? NextCursor = null, bool? HasMore = null);
public sealed class SalesDraftAccess(IEffectiveContextAccessor? contexts, ISalesDraftAuthorizer? authorizer,
    ISalesDraftMaintenanceTransaction? transaction, ISalesOrderReader? reader, ISalesOrderNumberReader? numberReader = null, ISalesOrderCollectionReader? collectionReader = null)
{
    public async ValueTask<SalesOrderAccessResult> SetPriceAsync(SalesOrderId? id, SalesOrderVersion? version, SalesOrderLineId? line, MonetaryAmount? price, CancellationToken ct = default)
        => await MaintainAsync(id, version, line is null ? null : order => order.SetPrice(line, price), ct);

    public async ValueTask<SalesOrderAccessResult> ChangeRelationshipAsync(SalesOrderId? id, SalesOrderVersion? version, CustomerRelationshipReference? relationship, CancellationToken ct = default)
        => await MaintainAsync(id, version, relationship is null ? null : order => order.ChangeRelationship(relationship), ct);

    public async ValueTask<SalesOrderAccessResult> PutDirectLineAsync(SalesOrderId? id, SalesOrderVersion? version, SalesOrderLineId? line,
        CustomerOrderProductReference? product, Quantity? quantity, MonetaryAmount? price, CancellationToken ct = default)
        => await MaintainAsync(id, version, line is null || product is null || quantity is null ? null : order => order.PutDirectLine(line, product, quantity, price), ct);

    public async ValueTask<SalesOrderAccessResult> RemoveDirectLineAsync(SalesOrderId? id, SalesOrderVersion? version, SalesOrderLineId? line, CancellationToken ct = default)
        => await MaintainAsync(id, version, line is null ? null : order => order.RemoveDirectLine(line), ct);

    private async ValueTask<SalesOrderAccessResult> MaintainAsync(SalesOrderId? id, SalesOrderVersion? version, Func<SalesOrderDraft, SalesOrderDraft>? change, CancellationToken ct)
    {
        if (contexts is null) return new(SalesOrderAccessCode.ContextUnavailable);
        IEffectiveContext? context;
        try
        {
            context = await contexts.GetAsync(ct);
            if (context?.Actor is null || context.Company is null) return new(SalesOrderAccessCode.ContextUnavailable);
            if (authorizer is null || !await authorizer.CanMaintainAsync(context, ct)) return new(SalesOrderAccessCode.Unauthorized);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception) { return new(SalesOrderAccessCode.TechnicalFailure); }
        if (id is null || version is null || string.IsNullOrWhiteSpace(version.OpaqueValue) || change is null) return new(SalesOrderAccessCode.InvalidInput);
        if (transaction is null) return new(SalesOrderAccessCode.TechnicalFailure);
        try
        {
            SalesOrderDraft? expected = null;
            var result = await transaction.ExecuteAsync(context.Company, id, version, order =>
            {
                if (order.Company != context.Company || order.Id != id) return new(SalesOrderAccessCode.NotFound);
                if (order.Commitment is not null) return new(SalesOrderAccessCode.BusinessPrecondition);
                try { expected = change(order); }
                catch (ArgumentException) { return new(SalesOrderAccessCode.InvalidInput); }
                catch (InvalidOperationException) { return new(SalesOrderAccessCode.BusinessPrecondition); }
                return new(SalesOrderAccessCode.Success, expected);
            }, ct);
            if (result.Code != SalesOrderAccessCode.Success) return new(result.Code);
            return expected is not null && SalesOrderFacts.Equal(expected, result.Order) && result.Version is not null && !string.IsNullOrWhiteSpace(result.Version.OpaqueValue) ? result : new(SalesOrderAccessCode.UnknownOutcome);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception) { return new(SalesOrderAccessCode.UnknownOutcome); }
    }
    public async ValueTask<SalesOrderAccessResult> ReadAsync(SalesOrderId? id, CancellationToken ct = default)
    {
        if (contexts is null) return new(SalesOrderAccessCode.ContextUnavailable);
        IEffectiveContext? context;
        try
        {
            context = await contexts.GetAsync(ct);
            if (context?.Actor is null || context.Company is null) return new(SalesOrderAccessCode.ContextUnavailable);
            if (authorizer is null || !await authorizer.CanReadAsync(context, ct)) return new(SalesOrderAccessCode.Unauthorized);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception) { return new(SalesOrderAccessCode.TechnicalFailure); }
        if (id is null) return new(SalesOrderAccessCode.InvalidInput);
        if (reader is null) return new(SalesOrderAccessCode.TechnicalFailure);
        try
        {
            var order = await reader.FindAsync(context.Company, id, ct);
            if (order is null || order.Order.Company != context.Company || order.Order.Id != id) return new(SalesOrderAccessCode.NotFound);
            if (order.Version is null || string.IsNullOrWhiteSpace(order.Version.OpaqueValue)) return new(SalesOrderAccessCode.TechnicalFailure);
            return new(SalesOrderAccessCode.Success, order.Order, order.Version);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception) { return new(SalesOrderAccessCode.TechnicalFailure); }
    }
    // The owner contract resolves Sales Order numbers in the effective Company; matching is not specified here.
    public async ValueTask<SalesOrderAccessResult> ReadByNumberAsync(SalesOrderBusinessNumber? number, CancellationToken ct = default)
    {
        if (contexts is null) return new(SalesOrderAccessCode.ContextUnavailable);
        IEffectiveContext? context;
        try
        {
            context = await contexts.GetAsync(ct);
            if (context?.Actor is null || context.Company is null) return new(SalesOrderAccessCode.ContextUnavailable);
            if (authorizer is null || !await authorizer.CanReadAsync(context, ct)) return new(SalesOrderAccessCode.Unauthorized);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception) { return new(SalesOrderAccessCode.TechnicalFailure); }
        if (number is null) return new(SalesOrderAccessCode.InvalidInput);
        if (numberReader is null) return new(SalesOrderAccessCode.TechnicalFailure);
        try
        {
            var found = await numberReader.FindByNumberAsync(context.Company, number, ct);
            if (found is null || found.Order.Company != context.Company) return new(SalesOrderAccessCode.NotFound);
            if (found.Version is null || string.IsNullOrWhiteSpace(found.Version.OpaqueValue)) return new(SalesOrderAccessCode.TechnicalFailure);
            return new(SalesOrderAccessCode.Success, found.Order, found.Version);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception) { return new(SalesOrderAccessCode.TechnicalFailure); }
    }

    // No filter or client-selected sort is assumed; the owner applies its approved page policy.
    public async ValueTask<SalesOrderPageResult> ReadPageAsync(string? cursor = null, CancellationToken ct = default)
    {
        if (contexts is null) return new(SalesOrderAccessCode.ContextUnavailable);
        IEffectiveContext? context;
        try
        {
            context = await contexts.GetAsync(ct);
            if (context?.Actor is null || context.Company is null) return new(SalesOrderAccessCode.ContextUnavailable);
            if (authorizer is null || !await authorizer.CanReadAsync(context, ct)) return new(SalesOrderAccessCode.Unauthorized);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception) { return new(SalesOrderAccessCode.TechnicalFailure); }
        if (cursor is not null && string.IsNullOrWhiteSpace(cursor)) return new(SalesOrderAccessCode.InvalidInput);
        if (collectionReader is null) return new(SalesOrderAccessCode.TechnicalFailure);
        try
        {
            var page = await collectionReader.ReadPageAsync(context.Company, cursor, ct);
            if (page is null || page.Items is null || page.HasMore != (page.NextCursor is not null) ||
                (page.HasMore && (string.IsNullOrWhiteSpace(page.NextCursor) || page.NextCursor == cursor || page.Items.Count == 0)))
                return new(SalesOrderAccessCode.TechnicalFailure);
            var items = page.Items.ToArray();
            if (items.Any(x => x is null || x.Order is null || x.Order.Company != context.Company || x.Version is null || string.IsNullOrWhiteSpace(x.Version.OpaqueValue)) ||
                items.Select(x => x.Order.Id).Distinct().Count() != items.Length)
                return new(SalesOrderAccessCode.TechnicalFailure);
            return new(SalesOrderAccessCode.Success, Array.AsReadOnly(items), page.NextCursor, page.HasMore);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception) { return new(SalesOrderAccessCode.TechnicalFailure); }
    }
}
