using System;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Party;
using Hamgam.Application.Security;
using Hamgam.Party.Contracts;
using Hamgam.Party.Domain;
using Hamgam.Sales.Contracts;
using Hamgam.Sales.Domain;

namespace Hamgam.Application.Sales;

public interface ISalesCreateAuthorizer
{
    ValueTask<bool> CanCreateCustomerOrderAsync(IEffectiveContext context, CancellationToken cancellationToken);
}
public enum CreateCustomerOrderCode { Success, ContextUnavailable, Unauthorized, InvalidInput, RelationshipNotFound, NumberIssuanceFailed, DuplicateNumber, IdentityConflict, TechnicalFailure, PersistenceFailed, PersistenceOutcomeUnknown }
public sealed record CreateCustomerOrderResult(CreateCustomerOrderCode Code, CustomerOrder? Order = null);

// SAL-01 empty-order subset. No production authorization, issuer or storage binding is supplied.
public sealed class CreateEmptyCustomerOrder(IEffectiveContextAccessor? contexts, ISalesCreateAuthorizer? authorizer,
    ICustomerRelationshipStore relationships, ICustomerOrderNumberIssuer issuer, ICustomerOrderIdGenerator ids, ICustomerOrderStore store)
{
    public async ValueTask<CreateCustomerOrderResult> ExecuteAsync(CustomerRelationshipId? relationshipId, CancellationToken ct = default)
    {
        if (contexts is null) return new(CreateCustomerOrderCode.ContextUnavailable);
        var context = await contexts.GetAsync(ct);
        if (context?.Actor is null || context.Company is null) return new(CreateCustomerOrderCode.ContextUnavailable);
        if (authorizer is null || !await authorizer.CanCreateCustomerOrderAsync(context, ct)) return new(CreateCustomerOrderCode.Unauthorized);
        if (relationshipId is null) return new(CreateCustomerOrderCode.InvalidInput);
        try
        {
            var relationship = await relationships.FindByIdAsync(context.Company, relationshipId, ct);
            if (relationship is null || relationship.Company != context.Company || relationship.Id != relationshipId)
                return new(CreateCustomerOrderCode.RelationshipNotFound);
            CustomerOrderBusinessNumber? number;
            try { number = await issuer.IssueAsync(context.Company, ct); }
            catch (OperationCanceledException) { throw; }
            catch (Exception) { return new(CreateCustomerOrderCode.NumberIssuanceFailed); }
            if (number is null) return new(CreateCustomerOrderCode.NumberIssuanceFailed);
            var order = new CustomerOrder(ids.NewId(), context.Company, new CustomerRelationshipReference(relationship.Id.Value), number);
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
