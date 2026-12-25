using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Security;
using Hamgam.Party.Contracts;
using Hamgam.Party.Domain;

namespace Hamgam.Application.Party;

public enum PartyOperation { LookupReference, CreateRelationship, ReadRelationships, InactivateRelationship, ReactivateRelationship, ReadEligibility, MaintainCustomerMaster }
public interface IEffectiveContextAccessor { ValueTask<IEffectiveContext?> GetAsync(CancellationToken cancellationToken); }
public interface IPartyOperationAuthorizer { ValueTask<bool> IsAllowedAsync(IEffectiveContext context, PartyOperation operation, CancellationToken cancellationToken); }
public enum PartyResultCode { Success, ContextUnavailable, Forbidden, NotFound, Duplicate, IdentityConflict, InvalidQuery }
public sealed record PartyResult<T>(PartyResultCode Code, T? Value = default);
public sealed record RelationshipView(CustomerRelationshipId Id, PartyReference Party, CustomerRelationshipState State);

// No production context, authorizer, reference source or store is supplied here.
public sealed class PartyApplicationService(IEffectiveContextAccessor? contexts, IPartyOperationAuthorizer? authorizer,
    IPartyReferenceReader references, ICustomerRelationshipStore store, ICustomerRelationshipIdGenerator ids)
{
    public const int MaximumPageSize = 100;
    private async ValueTask<(IEffectiveContext? Context, PartyResultCode Error)> Access(PartyOperation op, CancellationToken ct)
    {
        if (contexts is null) return (null, PartyResultCode.ContextUnavailable);
        var context = await contexts.GetAsync(ct);
        if (context?.Actor is null || context.Company is null) return (null, PartyResultCode.ContextUnavailable);
        if (authorizer is null || !await authorizer.IsAllowedAsync(context, op, ct)) return (null, PartyResultCode.Forbidden);
        return (context, PartyResultCode.Success);
    }
    public async ValueTask<PartyResult<PartyReference>> LookupReferenceAsync(PartyReference party, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(party);
        var (context, error) = await Access(PartyOperation.LookupReference, ct);
        if (context is null) return new(error);
        return await references.IsAccessibleAsync(party, context.Company, ct) ? new(PartyResultCode.Success, party) : new(PartyResultCode.NotFound);
    }
    public async ValueTask<PartyResult<RelationshipView>> CreateAsync(PartyReference party, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(party);
        var (context, error) = await Access(PartyOperation.CreateRelationship, ct);
        if (context is null) return new(error);
        if (!await references.IsAccessibleAsync(party, context.Company, ct)) return new(PartyResultCode.NotFound);
        if (await store.FindByPartyAsync(context.Company, party, ct) is not null) return new(PartyResultCode.Duplicate);
        var relationship = new CustomerRelationship(ids.NewId(), party, context.Company);
        var result = await store.TryCreateAsync(relationship, ct);
        return result switch { CreateRelationshipStoreResult.Created => new(PartyResultCode.Success, View(relationship)), CreateRelationshipStoreResult.DuplicatePair => new(PartyResultCode.Duplicate), _ => new(PartyResultCode.IdentityConflict) };
    }
    public async ValueTask<PartyResult<RelationshipView>> ReadAsync(CustomerRelationshipId id, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(id);
        var (context, error) = await Access(PartyOperation.ReadRelationships, ct);
        if (context is null) return new(error);
        var found = await store.FindByIdAsync(context.Company, id, ct);
        return found is null || found.Company != context.Company || found.Id != id ? new(PartyResultCode.NotFound) : new(PartyResultCode.Success, View(found));
    }
    public async ValueTask<PartyResult<IReadOnlyList<RelationshipView>>> ListAsync(int limit, CustomerRelationshipState? state = null, CancellationToken ct = default)
    {
        var (context, error) = await Access(PartyOperation.ReadRelationships, ct);
        if (context is null) return new(error);
        if (limit < 1 || limit > MaximumPageSize || (state is not null && state != CustomerRelationshipState.Active && state != CustomerRelationshipState.Inactive)) return new(PartyResultCode.InvalidQuery);
        var rows = await store.ListAsync(context.Company, state, limit, ct);
        var result = rows.Where(x => x.Company == context.Company && (state is null || x.State == state)).OrderBy(x => x.Id.Value, StringComparer.Ordinal).Take(limit).Select(View).ToArray();
        return new(PartyResultCode.Success, result);
    }
    private static RelationshipView View(CustomerRelationship relationship) => new(relationship.Id, relationship.Party, relationship.State);
}
