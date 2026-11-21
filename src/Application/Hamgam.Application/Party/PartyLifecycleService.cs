using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Security;
using Hamgam.Party.Contracts;
using Hamgam.Party.Domain;

namespace Hamgam.Application.Party;

public enum LifecycleResultCode { Success, InvalidInput, Unauthenticated, Unauthorized, NotFound, BusinessPrecondition, BusinessRuleViolation, StaleConflict, IdempotencyConflict, InProgress, Contention, UnknownOutcome, TechnicalFailure }
public sealed record LifecycleResult<T>(LifecycleResultCode Code, T? Value = default, bool Replayed = false);
public sealed record CommercialEligibility(VersionedRelationship Current, bool CaptureOpenRequest, bool AcceptOrder, bool CreateCommitment, bool ExecuteExistingValidCommitment, IReadOnlyList<LifecycleChange> History, string OperationalHistoryCapability);

// Eligibility covers relationship state only; other domain guards still apply.
public sealed class PartyLifecycleService(IEffectiveContextAccessor? contexts, IPartyOperationAuthorizer? authorizer, IPartyLifecycleTransaction transactions, TimeProvider clock)
{
    private async ValueTask<(IEffectiveContext? Context, LifecycleResultCode Error)> Access(PartyOperation operation, CancellationToken ct)
    {
        var context = contexts is null ? null : await contexts.GetAsync(ct);
        if (context?.Actor is null || context.Company is null) return (null, LifecycleResultCode.Unauthenticated);
        if (authorizer is null || !await authorizer.IsAllowedAsync(context, operation, ct)) return (null, LifecycleResultCode.Unauthorized);
        return (context, LifecycleResultCode.Success);
    }
    public ValueTask<LifecycleResult<VersionedRelationship>> InactivateAsync(CustomerRelationshipId? id, RelationshipVersion? version, string? key, CancellationToken ct = default) => Change(id, version, key, CustomerRelationshipState.Inactive, PartyOperation.InactivateRelationship, ct);
    public ValueTask<LifecycleResult<VersionedRelationship>> ReactivateAsync(CustomerRelationshipId? id, RelationshipVersion? version, string? key, CancellationToken ct = default) => Change(id, version, key, CustomerRelationshipState.Active, PartyOperation.ReactivateRelationship, ct);
    public async ValueTask<LifecycleResult<VersionedRelationship>> RecoverAsync(CustomerRelationshipId? id,RelationshipVersion? version,string? key,CustomerRelationshipState target,CancellationToken ct=default)
    {
        if(target is not (CustomerRelationshipState.Active or CustomerRelationshipState.Inactive)) return new(LifecycleResultCode.InvalidInput);
        var (context,error)=await Access(target==CustomerRelationshipState.Active?PartyOperation.ReactivateRelationship:PartyOperation.InactivateRelationship,ct);if(context is null) return new(error);
        if(id is null || version is null || string.IsNullOrWhiteSpace(version.OpaqueValue) || string.IsNullOrWhiteSpace(key)) return new(LifecycleResultCode.InvalidInput);
        try {var result=await transactions.RecoverAsync(context.Company,context.Actor,key,new(id,target,version),ct);return new(Enum.Parse<LifecycleResultCode>(result.Code.ToString()),result.Result,result.Replayed);}
        catch(OperationCanceledException) when(ct.IsCancellationRequested) {throw;} catch(Exception) {return new(LifecycleResultCode.UnknownOutcome);}
    }
    private async ValueTask<LifecycleResult<VersionedRelationship>> Change(CustomerRelationshipId? id, RelationshipVersion? version, string? key, CustomerRelationshipState target, PartyOperation operation, CancellationToken ct)
    {
        var (context, error) = await Access(operation, ct);
        if (context is null) return new(error);
        if (id is null || version is null || string.IsNullOrWhiteSpace(version.OpaqueValue) || string.IsNullOrWhiteSpace(key)) return new(LifecycleResultCode.InvalidInput);
        try
        {
            var result = await transactions.ExecuteAsync(context.Company, context.Actor, key, new(id, target, version), clock, ct);
            return new(Enum.Parse<LifecycleResultCode>(result.Code.ToString()), result.Result, result.Replayed);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception) { return new(LifecycleResultCode.TechnicalFailure); }
    }
    public async ValueTask<LifecycleResult<CommercialEligibility>> EligibilityAsync(CustomerRelationshipId? id, CancellationToken ct = default)
    {
        var (context, error) = await Access(PartyOperation.ReadEligibility, ct);
        if (context is null) return new(error);
        if (id is null) return new(LifecycleResultCode.InvalidInput);
        try
        {
            var row = await transactions.ReadAsync(context.Company, id, ct);
            if (row is null || row.Relationship.Company != context.Company || row.Relationship.Id != id) return new(LifecycleResultCode.NotFound);
            var r = row.Relationship;
            return new(LifecycleResultCode.Success, new(row, r.CanCaptureOpenOrder, r.CanAcceptNewOrder, r.CanCreateEffectiveCommitment, true, r.History, "Unavailable: Sales and Fulfillment operational history requires owner-module integration."));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception) { return new(LifecycleResultCode.TechnicalFailure); }
    }
}
