using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Party;
using Hamgam.Application.Security;
using Hamgam.Party.Contracts;
using Hamgam.Party.Domain;
using Hamgam.Product.Contracts;
using Hamgam.Product.Domain;
using Hamgam.Sales.Contracts;
using Hamgam.Sales.Domain;

namespace Hamgam.Application.Sales;

public interface ISalesCreateAuthorizer
{
    ValueTask<bool> CanCreateCustomerOrderAsync(IEffectiveContext context, CancellationToken cancellationToken);
}
public enum CreateCustomerOrderCode { Success, ContextUnavailable, Unauthorized, InvalidInput, RelationshipNotFound, NumberIssuanceFailed, DuplicateNumber, IdentityConflict, TechnicalFailure, PersistenceFailed, PersistenceOutcomeUnknown }
public sealed record CreateCustomerOrderResult(CreateCustomerOrderCode Code, CustomerOrder? Order = null);

// SAL-01 candidate. No production authorization, issuer or storage binding is supplied.
public sealed class CreateEmptyCustomerOrder(IEffectiveContextAccessor? contexts, ISalesCreateAuthorizer? authorizer,
    ICustomerRelationshipStore relationships, ICustomerOrderNumberIssuer issuer, ICustomerOrderIdGenerator ids, ICustomerOrderStore store, IProductStore? products = null)
{
    public ValueTask<CreateCustomerOrderResult> ExecuteAsync(CustomerRelationshipId? relationshipId, CancellationToken ct = default) => ExecuteAsync(relationshipId, Array.Empty<CustomerOrderLine>(), ct);
    public async ValueTask<CreateCustomerOrderResult> ExecuteAsync(CustomerRelationshipId? relationshipId, IReadOnlyList<CustomerOrderLine>? initialLines, CancellationToken ct = default)
    {
        if (contexts is null) return new(CreateCustomerOrderCode.ContextUnavailable);
        var context = await contexts.GetAsync(ct);
        if (context?.Actor is null || context.Company is null) return new(CreateCustomerOrderCode.ContextUnavailable);
        if (authorizer is null || !await authorizer.CanCreateCustomerOrderAsync(context, ct)) return new(CreateCustomerOrderCode.Unauthorized);
        if (relationshipId is null || initialLines is null) return new(CreateCustomerOrderCode.InvalidInput);
        try
        {
            var lines = initialLines.ToArray();
            if (lines.Any(x => x is null) || lines.Select(x => x.Id).Distinct().Count() != lines.Length) return new(CreateCustomerOrderCode.InvalidInput);
            var relationship = await relationships.FindByIdAsync(context.Company, relationshipId, ct);
            if (relationship is null || relationship.Company != context.Company || relationship.Id != relationshipId)
                return new(CreateCustomerOrderCode.RelationshipNotFound);
            foreach (var line in lines)
            {
                if (products is null) return new(CreateCustomerOrderCode.TechnicalFailure);
                var product = await products.FindAsync(context.Company, new ProductId(line.Product.Value), ct);
                if (product is null || product.Company != context.Company || product.Id.Value != line.Product.Value) return new(CreateCustomerOrderCode.InvalidInput);
            }
            CustomerOrderBusinessNumber? number;
            try { number = await issuer.IssueAsync(context.Company, ct); }
            catch (OperationCanceledException) { throw; }
            catch (Exception) { return new(CreateCustomerOrderCode.NumberIssuanceFailed); }
            if (number is null) return new(CreateCustomerOrderCode.NumberIssuanceFailed);
            var order = new CustomerOrder(ids.NewId(), context.Company, new CustomerRelationshipReference(relationship.Id.Value), number);
            foreach (var line in lines) order = order.AddLine(line);
            CreateOrderStoreResult persisted;
            try { persisted = await store.TryCreateAsync(order, ct); }
            catch (OperationCanceledException) { throw; }
            catch (Exception) { return new(CreateCustomerOrderCode.PersistenceOutcomeUnknown); }
            return persisted switch
            {
                CreateOrderStoreResult.Created => new(CreateCustomerOrderCode.Success, order),
                CreateOrderStoreResult.DuplicateNumber => new(CreateCustomerOrderCode.DuplicateNumber),
                CreateOrderStoreResult.DuplicateId => new(CreateCustomerOrderCode.IdentityConflict),
                CreateOrderStoreResult.Failed => new(CreateCustomerOrderCode.PersistenceFailed),
                _ => new(CreateCustomerOrderCode.PersistenceOutcomeUnknown)
            };
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception) { return new(CreateCustomerOrderCode.TechnicalFailure); }
    }
}
