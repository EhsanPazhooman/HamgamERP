using System;
using System.Threading;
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
// version atomically with the mutation. No durable implementation is supplied.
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
public sealed class SalesDraftAccess(IEffectiveContextAccessor? contexts, ISalesDraftAuthorizer? authorizer,
    ISalesDraftMaintenanceTransaction? transaction, ISalesOrderReader? reader, ISalesOrderNumberReader? numberReader = null)
{
    public async ValueTask<SalesOrderAccessResult> SetPriceAsync(SalesOrderId? id, SalesOrderVersion? version, SalesOrderLineId? line, MonetaryAmount? price, CancellationToken ct = default)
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
        if (id is null || version is null || string.IsNullOrWhiteSpace(version.OpaqueValue) || line is null) return new(SalesOrderAccessCode.InvalidInput);
        if (transaction is null) return new(SalesOrderAccessCode.TechnicalFailure);
        try
        {
            SalesOrderDraft? expected = null;
            var result = await transaction.ExecuteAsync(context.Company, id, version, order =>
            {
                if (order.Company != context.Company || order.Id != id) return new(SalesOrderAccessCode.NotFound);
                if (order.Commitment is not null) return new(SalesOrderAccessCode.BusinessPrecondition);
                try { expected = order.SetPrice(line, price); }
                catch (ArgumentException) { return new(SalesOrderAccessCode.InvalidInput); }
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
    }}
