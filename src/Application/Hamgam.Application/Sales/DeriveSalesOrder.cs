using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Party;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Party.Contracts;
using Hamgam.Party.Domain;
using Hamgam.Product.Contracts;
using Hamgam.Product.Domain;
using Hamgam.Sales.Contracts;
using Hamgam.Sales.Domain;

namespace Hamgam.Application.Sales;

public enum DerivedOrderCode { Success, InvalidInput, ContextUnavailable, Unauthorized, NotFound, BusinessPrecondition, MissingProductPrice, DuplicateSource, StaleConflict, IdempotencyConflict, InProgress, TechnicalFailure, UnknownOutcome }
public sealed record DerivedOrderResult(DerivedOrderCode Code, SalesOrderDraft? Order = null, bool Replayed = false, SalesOrderVersion? Version = null);
public interface IDerivedOrderAuthorizer { ValueTask<bool> CanDeriveAsync(IEffectiveContext context, CancellationToken ct); }
public sealed record DerivedOrderAllocation(SalesOrderId Id, SalesOrderBusinessNumber Number, IReadOnlyDictionary<CustomerOrderLineId, SalesOrderLineId> LineIds);
// Owner transaction obligations: authoritative scoped source/version, lifetime source ownership
// (including final orders), identity/number allocation, request-bound scoped idempotency and
// atomic storage of the decision and original outcome, including its owner-supplied resulting
// Sales Order version. Replay returns that original version. Scope, retention and canonicalization
// remain owner decisions. No implementation is registered here.
public interface IDerivedOrderTransaction
{
    ValueTask<DerivedOrderResult> ExecuteAsync(CompanyId company, ActorId actor, CustomerOrderId source, CustomerOrderVersion version, string key,
        Func<CustomerOrder, DerivedOrderAllocation, CancellationToken, ValueTask<DerivedOrderResult>> decide, CancellationToken ct);
}
public sealed class DeriveSalesOrder(IEffectiveContextAccessor? contexts, IDerivedOrderAuthorizer? authorizer,
    ICustomerRelationshipStore? relationships, IProductStore? products, IDerivedOrderTransaction? transaction)
{
    public async ValueTask<DerivedOrderResult> ExecuteAsync(CustomerOrderId? source, CustomerOrderVersion? version, string? key, CancellationToken ct = default)
    {
        if (contexts is null) return new(DerivedOrderCode.ContextUnavailable);
        IEffectiveContext? context;
        try
        {
            context = await contexts.GetAsync(ct);
            if (context?.Actor is null || context.Company is null) return new(DerivedOrderCode.ContextUnavailable);
            if (authorizer is null || !await authorizer.CanDeriveAsync(context, ct)) return new(DerivedOrderCode.Unauthorized);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception) { return new(DerivedOrderCode.TechnicalFailure); }
        if (source is null || version is null || string.IsNullOrWhiteSpace(version.OpaqueValue) || string.IsNullOrWhiteSpace(key)) return new(DerivedOrderCode.InvalidInput);
        if (transaction is null || relationships is null || products is null) return new(DerivedOrderCode.TechnicalFailure);
        try
        {
            SalesOrderDraft? expected = null; bool invoked = false;
            var result = await transaction.ExecuteAsync(context.Company, context.Actor, source, version, key, async (order, allocation, token) =>
            {
                invoked = true;
                if (order.Id != source || order.Company != context.Company) return new(DerivedOrderCode.NotFound);
                if (order.State != CustomerOrderState.Accepted || order.Lines.Count == 0) return new(DerivedOrderCode.BusinessPrecondition);
                var relationship = await relationships.FindByIdAsync(context.Company, new CustomerRelationshipId(order.Relationship.Value), token);
                if (relationship is null || relationship.Company != context.Company || relationship.Id.Value != order.Relationship.Value) return new(DerivedOrderCode.BusinessPrecondition);
                var prices = new Dictionary<CustomerOrderLineId, MonetaryAmount>();
                foreach (var line in order.Lines)
                {
                    var product = await products.FindAsync(context.Company, new ProductId(line.Product.Value), token);
                    if (product is null || product.Company != context.Company || product.Id.Value != line.Product.Value) return new(DerivedOrderCode.BusinessPrecondition);
                    if (product.Kind != ProductKind.Good || (order.Pricing is null && !Product.Domain.Product.IsValidSalesPrice(product.SalesUnitPrice))) return new(DerivedOrderCode.MissingProductPrice);
                    prices.Add(line.Id, order.Pricing?.Price(line.Id) ?? product.SalesUnitPrice!);
                }
                try { expected = SalesOrderDraft.Derive(allocation.Id, context.Company, allocation.Number, order, allocation.LineIds, prices); }
                catch (ArgumentException) { return new(DerivedOrderCode.TechnicalFailure); }
                return new(DerivedOrderCode.Success, expected);
            }, ct);
            if (result.Code != DerivedOrderCode.Success) return new(result.Code);
            if (result.Version is null || string.IsNullOrWhiteSpace(result.Version.OpaqueValue) || result.Order is null || result.Order.Company != context.Company || result.Order.Source != source || result.Order.Commitment is not null ||
                (result.Replayed ? invoked : expected is null || !SalesOrderFacts.Equal(expected, result.Order))) return new(DerivedOrderCode.UnknownOutcome);
            return result;
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception) { return new(DerivedOrderCode.UnknownOutcome); }
    }
}
