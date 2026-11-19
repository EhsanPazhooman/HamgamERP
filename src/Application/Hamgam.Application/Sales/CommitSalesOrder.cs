using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Party;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Party.Contracts;
using Hamgam.Party.Domain;
using Hamgam.Product.Contracts;
using Hamgam.Product.Domain;
using Hamgam.Sales.Domain;
using Hamgam.Sales.Contracts;

namespace Hamgam.Application.Sales;

public sealed record SalesOrderVersion(string OpaqueValue);
public enum CommitSalesOrderCode { Success, InvalidInput, ContextUnavailable, Unauthorized, NotFound, BusinessPrecondition, StaleConflict, IdempotencyConflict, InProgress, TechnicalFailure, UnknownOutcome }
public sealed record CommitSalesOrderResult(CommitSalesOrderCode Code, SalesOrderDraft? Order = null, bool Replayed = false, SalesOrderVersion? Version = null);
public interface ICommitSalesOrderAuthorizer { ValueTask<bool> CanCommitAsync(IEffectiveContext context, CancellationToken ct); }
// CP-02 applicability and approval are evaluated by the owner, not inferred from authorization.
public interface ISalesCommitPrerequisites { ValueTask<bool> IsSatisfiedAsync(IEffectiveContext context, SalesOrderDraft draft, CancellationToken ct); }
// The owner transaction must load the company-scoped authoritative target, enforce the expected
// version, and atomically store the complete state and recorded outcome, including the owner-
// supplied resulting version. Within the owner-approved scope, the same canonical request
// replays its original outcome and version; a different request conflicts, in-progress is distinct,
// and uncertain outcome remains unknown. Scope, canonicalization and retention remain undecided.
// Owner facts and prerequisites must remain valid through the transaction's commit boundary.
public interface ICommitSalesOrderTransaction
{
    ValueTask<CommitSalesOrderResult> ExecuteAsync(CompanyId company, ActorId actor, SalesOrderId id, SalesOrderVersion version, string key,
        Func<SalesOrderDraft, CancellationToken, ValueTask<CommitSalesOrderResult>> decide, CancellationToken ct);
}
public sealed class CommitSalesOrder(IEffectiveContextAccessor? contexts, ICommitSalesOrderAuthorizer? authorizer,
    ICustomerRelationshipStore? relationships, IProductStore? products, ISalesCommitPrerequisites? prerequisites,
    ICommitSalesOrderTransaction? transaction, TimeProvider clock, ICustomerOrderReader? sources)
{
    public async ValueTask<CommitSalesOrderResult> ExecuteAsync(SalesOrderId? id, SalesOrderVersion? version, string? key, CancellationToken ct = default)
    {
        if (contexts is null) return new(CommitSalesOrderCode.ContextUnavailable);
        IEffectiveContext? context;
        try
        {
            context = await contexts.GetAsync(ct);
            if (context?.Actor is null || context.Company is null) return new(CommitSalesOrderCode.ContextUnavailable);
            if (authorizer is null || !await authorizer.CanCommitAsync(context, ct)) return new(CommitSalesOrderCode.Unauthorized);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception) { return new(CommitSalesOrderCode.TechnicalFailure); }
        if (id is null || version is null || string.IsNullOrWhiteSpace(version.OpaqueValue) || string.IsNullOrWhiteSpace(key)) return new(CommitSalesOrderCode.InvalidInput);
        if (relationships is null || products is null || prerequisites is null || transaction is null || clock is null) return new(CommitSalesOrderCode.TechnicalFailure);
        try
        {
            SalesOrderDraft? expected = null; var invoked = false;
            var result = await transaction.ExecuteAsync(context.Company, context.Actor, id, version, key, async (draft, token) =>
            {
                invoked = true;
                if (draft.Company != context.Company || draft.Id != id) return new(CommitSalesOrderCode.NotFound);
                if (draft.Commitment is not null) return new(CommitSalesOrderCode.BusinessPrecondition);
                // The transaction binding must keep this authoritative owner read consistent through commit.
                if (draft.Source is not null && sources is null) return new(CommitSalesOrderCode.TechnicalFailure);
                var source = draft.Source is null ? null : await sources!.FindByIdAsync(context.Company, draft.Source, token);
                if (draft.Source is not null && (source is null || source.Company != context.Company || source.Id != draft.Source ||
                    source.State != CustomerOrderState.Accepted || source.Relationship != draft.Relationship ||
                    source.Lines.Count == 0 || source.Lines.Count != draft.Lines.Count ||
                    draft.Lines.Select(x => x.SourceLineId).Distinct().Count() != draft.Lines.Count ||
                    draft.Lines.Any(line => !source.Lines.Any(original => original.Id == line.SourceLineId &&
                        original.Product == line.Product && original.Quantity == line.Quantity))))
                    return new(CommitSalesOrderCode.BusinessPrecondition);
                var relationship = await relationships.FindByIdAsync(context.Company, new CustomerRelationshipId(draft.Relationship.Value), token);
                if (relationship is null || relationship.Company != context.Company || relationship.Id.Value != draft.Relationship.Value || !relationship.CanCreateEffectiveCommitment)
                    return new(CommitSalesOrderCode.BusinessPrecondition);
                var valid = new System.Collections.Generic.List<CustomerOrderProductReference>();
                var kinds = new System.Collections.Generic.Dictionary<CustomerOrderProductReference, CommittedProductKind>();
                foreach (var line in draft.Lines)
                {
                    var product = await products.FindAsync(context.Company, new ProductId(line.Product.Value), token);
                    if (product is null || product.Company != context.Company || product.Id.Value != line.Product.Value) return new(CommitSalesOrderCode.BusinessPrecondition);
                    if (!valid.Contains(line.Product)) valid.Add(line.Product);
                    kinds[line.Product] = product.Kind == ProductKind.Good ? CommittedProductKind.Good : CommittedProductKind.Service;
                }
                var party = relationship.Party switch
                {
                    PartyReference.Person p => new CommittedPartyReference(CommittedPartyKind.Person, p.Id.Value),
                    PartyReference.Company c => new CommittedPartyReference(CommittedPartyKind.Company, c.Id.Value),
                    _ => null
                };
                if (party is null) return new(CommitSalesOrderCode.TechnicalFailure);
                if (!await prerequisites.IsSatisfiedAsync(context, draft, token)) return new(CommitSalesOrderCode.BusinessPrecondition);
                try { expected = draft.Commit(context.Actor, clock.GetUtcNow(), new(context.Company, draft.Relationship, true, true, valid, party, kinds)); }
                catch (InvalidOperationException) { return new(CommitSalesOrderCode.BusinessPrecondition); }
                return new(CommitSalesOrderCode.Success, expected);
            }, ct);
            if (result.Code != CommitSalesOrderCode.Success) return new(result.Code);
            if (result.Version is null || string.IsNullOrWhiteSpace(result.Version.OpaqueValue) || result.Order is null || result.Order.Company != context.Company || result.Order.Id != id || result.Order.Commitment is null ||
                (result.Replayed ? invoked : expected is null || !SalesOrderFacts.Equal(expected, result.Order))) return new(CommitSalesOrderCode.UnknownOutcome);
            return result;
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception) { return new(CommitSalesOrderCode.UnknownOutcome); }
    }
}
