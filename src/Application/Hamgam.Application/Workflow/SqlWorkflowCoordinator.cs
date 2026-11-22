using System;
using System.Data;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Party;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Hamgam.Application.Workflow;

public enum WorkflowPermission { ReadPolicy, ManagePolicy, RecordDecision, RevokeDecision, ReadApplicability, ReadHistory }
public interface IWorkflowAuthorizer { ValueTask<bool> IsAllowedAsync(IEffectiveContext context,WorkflowPermission permission,CancellationToken ct); }
public sealed record WorkflowResult(string Code,object? Value=null,bool Replayed=false);
public sealed record ApprovalPolicyChange(string Action,long ExpectedRevision,bool Required,string Key,string[]? Prerequisites=null);
public sealed record ApprovalRevocation(string DecisionId,string Key);
public sealed record WorkflowRecovery(string Operation,string Key);
public sealed record ApprovalDecision(string Action,string Target,string ExpectedVersion,string ContextIdentity,string Decision,string Key,ApprovalProposal? Proposal=null,string? Prerequisite=null);
public sealed record ApprovalApplicabilityRequest(string Action,string Target,ApprovalProposal? Proposal);

// Configuration remains the existing CP-02 history. No client identity is accepted.
public sealed class SqlWorkflowCoordinator(SalesOrderPersistenceContext db,IEffectiveContextAccessor? contexts,IWorkflowAuthorizer? authorization,IApprovalMaterialContextReader materials,TimeProvider clock)
{
    private static readonly JsonSerializerOptions Json=new(JsonSerializerDefaults.Web);
    public static bool Supported(string action)=>action is "SAL-04" or "SAL-10" or "SAL-13" or "SAL-14" or "SAL-15";
    private async Task<IEffectiveContext?> Authorized(WorkflowPermission permission,CancellationToken ct)
    {
        if(contexts is null || authorization is null) return null;
        var context=await contexts.GetAsync(ct);
        return context?.Company is not null && context.Actor is not null && await authorization.IsAllowedAsync(context,permission,ct) ? context : null;
    }
    private Task<ApprovalPolicyRevision[]> Policy(byte[] company,string action,CancellationToken ct)=>ApprovalPolicyHistory.LoadAsync(db,company,action,ct);
    private static object PolicyView(string action,ApprovalPolicyRevision[] rows)=>new { action,revision=rows.LongLength,required=rows.Length!=0 && rows[^1].Prerequisites.Length!=0,prerequisites=rows.Length==0?Array.Empty<string>():rows[^1].Prerequisites,history=rows.Select((x,i)=>new { x.Revision,previousRequired=i>0 && rows[i-1].Prerequisites.Length!=0,required=x.Prerequisites.Length!=0,previousPrerequisites=i>0?rows[i-1].Prerequisites:Array.Empty<string>(),prerequisites=x.Prerequisites,actorId=InternalIdentityKeyV1.Decode(x.Row.Actor),occurredAt=x.Row.At }).ToArray() };
    public async Task<WorkflowResult> ReadPolicyAsync(string action,CancellationToken ct=default)
    {
        var context=await Authorized(WorkflowPermission.ReadPolicy,ct); if(context is null)return new("Unauthorized");
        if(!Supported(action))return new("InvalidInput");
        try { await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct); var rows=await Policy(InternalIdentityKeyV1.Encode(context.Company!.Value),action,ct); await tx.CommitAsync(ct); return new("Success",PolicyView(action,rows)); }
        catch(OperationCanceledException){throw;} catch(Exception){return new("TechnicalFailure");}
    }
    public async Task<WorkflowResult> ChangePolicyAsync(ApprovalPolicyChange command,bool recovery=false,CancellationToken ct=default)
    {
        var context=await Authorized(WorkflowPermission.ManagePolicy,ct); if(context is null)return new("Unauthorized");
        if(command is null || !Supported(command.Action) || command.ExpectedRevision<0 || string.IsNullOrWhiteSpace(command.Key) || command.Key.Length>200)return new("InvalidInput");
        if(command.Prerequisites is not null && (command.Prerequisites.Length>32 || command.Prerequisites.Any(x=>!ApprovalPolicyHistory.ValidIdentity(x)) || command.Prerequisites.Distinct(StringComparer.Ordinal).Count()!=command.Prerequisites.Length))return new("InvalidInput");
        var ids=command.Prerequisites?.Order(StringComparer.Ordinal).ToArray();
        var company=InternalIdentityKeyV1.Encode(context.Company!.Value);var key=JsonSerializer.SerializeToUtf8Bytes(new[]{context.Actor!.Value,command.Key});var hash=SHA256.HashData(key);
        var request=ids is null?JsonSerializer.SerializeToUtf8Bytes(new { command.Action,command.ExpectedRevision,command.Required }):JsonSerializer.SerializeToUtf8Bytes(new {command.Action,command.ExpectedRevision,prerequisites=ids});var committing=false;
        try {
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            var prior=await db.WorkflowRequests.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==company && x.Operation=="CFG-04" && x.KeyHash==hash,ct);
            if(prior is not null) return !prior.KeyBytes.SequenceEqual(key) || !prior.RequestBytes.SequenceEqual(request)?new("IdempotencyConflict"):new("Success",JsonSerializer.Deserialize<JsonElement>(prior.Outcome),true);
            if(recovery)return new("UnknownOutcome");
            var rows=await Policy(company,command.Action,ct);if(rows.LongLength!=command.ExpectedRevision)return new("StaleConflict");
            if(ids is null && rows.Length>0 && rows[^1].Row.Requirement==2)return new("InvalidInput");
            var now=clock.GetUtcNow();var row=new CheckpointApprovalPolicyRow { Company=company,Action=command.Action,Revision=checked(command.ExpectedRevision+1),Requirement=ids is null?(command.Required?1:0):2,Actor=InternalIdentityKeyV1.Encode(context.Actor.Value),At=now };
            var effective=ids ?? (command.Required?new[]{ApprovalPolicyHistory.Legacy}:Array.Empty<string>());
            db.CheckpointApprovalPolicies.Add(row);
            if(ids is not null) {db.ApprovalPolicyManifests.Add(new(){Company=company,Action=command.Action,Revision=row.Revision,ItemCount=ids.Length});db.ApprovalPolicyItems.AddRange(ids.Select(id=>new ApprovalPolicyItemRow{Company=company,Action=command.Action,Revision=row.Revision,Prerequisite=id,Kind=1}));}
            var view=PolicyView(command.Action,rows.Append(new(row.Revision,effective,row)).ToArray());
            db.WorkflowRequests.Add(new(){Company=company,Operation="CFG-04",KeyHash=hash,KeyBytes=key,RequestBytes=request,Outcome=JsonSerializer.SerializeToUtf8Bytes(view,Json),At=now});
            await db.SaveChangesAsync(ct);committing=true;await tx.CommitAsync(ct);return new("Success",view);
        } catch(OperationCanceledException) when(!committing){throw;} catch(Exception){return new(committing?"UnknownOutcome":"TechnicalFailure");} finally {db.ChangeTracker.Clear();}
    }
    // Recover only the original outcome bound to the authenticated actor and key.
    // The caller need not retain or resend the original business proposal.
    public async Task<WorkflowResult> RecoverByKeyAsync(WorkflowRecovery command,CancellationToken ct=default)
    {
        if(command is null || string.IsNullOrWhiteSpace(command.Key) || command.Key.Length>200)return new("InvalidInput");
        var permission=command.Operation switch {"WF-01"=>WorkflowPermission.RecordDecision,"WF-02"=>WorkflowPermission.RevokeDecision,"CFG-04"=>WorkflowPermission.ManagePolicy,_=>(WorkflowPermission?)null};
        if(permission is null)return new("InvalidInput");
        var context=await Authorized(permission.Value,ct);if(context is null)return new("Unauthorized");
        try {
            var company=InternalIdentityKeyV1.Encode(context.Company!.Value);var key=JsonSerializer.SerializeToUtf8Bytes(new[]{context.Actor!.Value,command.Key});var hash=SHA256.HashData(key);
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            var prior=await db.WorkflowRequests.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==company && x.Operation==command.Operation && x.KeyHash==hash,ct);
            if(prior is null)return new("UnknownOutcome");
            if(!prior.KeyBytes.SequenceEqual(key))return new("IdempotencyConflict");
            var outcome=JsonSerializer.Deserialize<JsonElement>(prior.Outcome);if(outcome.ValueKind!=JsonValueKind.Object)return new("UnknownOutcome");
            await tx.CommitAsync(ct);return new("Success",outcome,true);
        } catch(OperationCanceledException){throw;} catch(Exception){return new("TechnicalFailure");}
    }
    // Until an action-specific material-context adapter is available, a required
    // approval is unavailable rather than inferred from the target version.
    public async Task<WorkflowResult> ApplicabilityAsync(string action,string target,CancellationToken ct=default,ApprovalProposal? proposal=null)
    {
        var context=await Authorized(WorkflowPermission.ReadApplicability,ct);if(context is null)return new("Unauthorized");
        if(string.IsNullOrWhiteSpace(target))return new("InvalidInput");
        if(!Supported(action))return new("Success",new {action,target,state="Unsupported",blockers=new[]{"Unsupported"}});
        try {
            var company=InternalIdentityKeyV1.Encode(context.Company!.Value);var id=InternalIdentityKeyV1.Encode(target);
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            var material=await materials.ReadAsync(context.Company,action,target,ct,proposal);
            byte[]? version=action=="SAL-04"
                ? await db.Headers.AsNoTracking().Where(x=>x.Company==company && x.Id==id).Select(x=>x.Version).SingleOrDefaultAsync(ct)
                : await db.DraftHeaders.AsNoTracking().Where(x=>x.Company==company && x.Id==id).Select(x=>x.Version).SingleOrDefaultAsync(ct);
            if(version is null)return new("NotFound");
            if(version.Length!=8)throw new InvalidOperationException("Invalid target version.");
            var rows=await Policy(company,action,ct);var required=rows.Length==0?Array.Empty<string>():rows[^1].Prerequisites;
            var facts=required.Length==0 || material is null?Array.Empty<WorkflowDecisionRow>():await db.WorkflowDecisions.AsNoTracking().Where(x=>x.Company==company && x.Action==action && x.Target==id).OrderByDescending(x=>x.Sequence).ToArrayAsync(ct);
            var revocations=required.Length==0 || material is null?Array.Empty<WorkflowRevocationRow>():await db.WorkflowRevocations.AsNoTracking().Where(x=>x.Company==company).ToArrayAsync(ct);
            var items=required.Select(prerequisite=>{
                var related=facts.Where(x=>ApprovalPolicyHistory.DecisionIdentity(x)==prerequisite).ToArray();var current=material is null?null:related.FirstOrDefault(x=>x.Context.SequenceEqual(material.Canonical));
                var state=material is null?"Unavailable":current is null?(related.Length==0?"Missing":"ContextStale"):revocations.Any(x=>x.DecisionId.SequenceEqual(current.Id))?"Revoked":current.Decision==1?"Satisfied":"Rejected";
                return new {prerequisite,type="Approval",required=true,state,decisionId=current is null?null:InternalIdentityKeyV1.Decode(current.Id),actorId=current is null?null:InternalIdentityKeyV1.Decode(current.Actor),occurredAt=current?.At};
            }).ToArray();
            var aggregate=items.Length==0?"NotRequired":items.All(x=>x.state=="Satisfied")?"Satisfied":items.First(x=>x.state!="Satisfied").state;
            var view=new {action,target,version=Convert.ToBase64String(version),policyRevision=rows.LongLength,state=aggregate,eligible=items.All(x=>x.state=="Satisfied"),prerequisites=items,contextIdentity=material?.Identity,context=material?.Summary,blockers=items.Where(x=>x.state!="Satisfied").Select(x=>x.state).ToArray()};
            await tx.CommitAsync(ct);return new("Success",view);
        } catch(OperationCanceledException){throw;} catch(ArgumentException){return new("InvalidInput");} catch(Exception){return new("TechnicalFailure");}
    }
    public async Task<WorkflowResult> RecordAsync(ApprovalDecision command,bool recovery=false,CancellationToken ct=default)
    {
        var context=await Authorized(WorkflowPermission.RecordDecision,ct);if(context is null)return new("Unauthorized");
        if(command is null || !Supported(command.Action) || string.IsNullOrWhiteSpace(command.Target) || string.IsNullOrWhiteSpace(command.ExpectedVersion) || string.IsNullOrWhiteSpace(command.ContextIdentity) || command.Decision is not ("Approved" or "Rejected") || string.IsNullOrWhiteSpace(command.Key) || command.Key.Length>200)return new("InvalidInput");
        var prerequisite=command.Prerequisite ?? ApprovalPolicyHistory.Legacy;
        if(!ApprovalPolicyHistory.ValidIdentity(prerequisite))return new("InvalidInput");
        var committing=false;
        try {
            var company=InternalIdentityKeyV1.Encode(context.Company!.Value);var target=InternalIdentityKeyV1.Encode(command.Target);var key=JsonSerializer.SerializeToUtf8Bytes(new[]{context.Actor!.Value,command.Key});var hash=SHA256.HashData(key);
            var request=command.Prerequisite is null?JsonSerializer.SerializeToUtf8Bytes(new {command.Action,command.Target,command.ExpectedVersion,command.ContextIdentity,command.Decision,command.Proposal}):JsonSerializer.SerializeToUtf8Bytes(new {command.Action,command.Target,command.ExpectedVersion,command.ContextIdentity,command.Decision,command.Proposal,prerequisite});
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            var prior=await db.WorkflowRequests.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==company && x.Operation=="WF-01" && x.KeyHash==hash,ct);
            if(prior is not null)return !prior.KeyBytes.SequenceEqual(key) || !prior.RequestBytes.SequenceEqual(request)?new("IdempotencyConflict"):new("Success",JsonSerializer.Deserialize<JsonElement>(prior.Outcome),true);
            if(recovery)return new("UnknownOutcome");
            var material=await materials.ReadAsync(context.Company,command.Action,command.Target,ct,command.Proposal);if(material is null)return new("NotFound");
            var rows=await Policy(company,command.Action,ct);if(rows.Length==0 || !rows[^1].Prerequisites.Contains(prerequisite,StringComparer.Ordinal))return new("BusinessPrecondition");
            if(material.Version!=command.ExpectedVersion || material.Identity!=command.ContextIdentity)return new("StaleConflict");
            var previous=await db.WorkflowDecisions.AsNoTracking().Where(x=>x.Company==company && x.Action==command.Action && x.Target==target).OrderByDescending(x=>x.Sequence).ToArrayAsync(ct);
            var previousForPrerequisite=previous.FirstOrDefault(x=>ApprovalPolicyHistory.DecisionIdentity(x)==prerequisite);
            if(previousForPrerequisite is not null && previousForPrerequisite.Decision==0 && previousForPrerequisite.Context.SequenceEqual(material.Canonical))return new("BusinessPrecondition");
            var now=clock.GetUtcNow();var fact=new WorkflowDecisionRow {Id=InternalIdentityKeyV1.Encode(Guid.NewGuid().ToString("N")),Company=company,Action=command.Action,Target=target,Sequence=checked((previous.FirstOrDefault()?.Sequence ?? 0)+1),Prerequisite=command.Prerequisite,Context=material.Canonical,Decision=command.Decision=="Approved"?1:0,Actor=InternalIdentityKeyV1.Encode(context.Actor.Value),At=now};
            db.WorkflowDecisions.Add(fact);var view=new {id=InternalIdentityKeyV1.Decode(fact.Id),action=command.Action,target=command.Target,version=material.Version,contextIdentity=material.Identity,prerequisite,decision=command.Decision,sequence=fact.Sequence,actorId=context.Actor.Value,occurredAt=now};
            db.WorkflowRequests.Add(new(){Company=company,Operation="WF-01",KeyHash=hash,KeyBytes=key,RequestBytes=request,Outcome=JsonSerializer.SerializeToUtf8Bytes(view,Json),At=now});
            await db.SaveChangesAsync(ct);committing=true;await tx.CommitAsync(ct);return new("Success",view);
        } catch(OperationCanceledException) when(!committing){throw;} catch(ArgumentException) when(!committing){return new("InvalidInput");} catch(Exception){return new(committing?"UnknownOutcome":"TechnicalFailure");} finally {db.ChangeTracker.Clear();}
    }
    public async Task<WorkflowResult> RevokeAsync(ApprovalRevocation command,bool recovery=false,CancellationToken ct=default)
    {
        var context=await Authorized(WorkflowPermission.RevokeDecision,ct);if(context is null)return new("Unauthorized");
        if(command is null || string.IsNullOrWhiteSpace(command.DecisionId) || string.IsNullOrWhiteSpace(command.Key) || command.Key.Length>200)return new("InvalidInput");
        var committing=false;
        try {
            var company=InternalIdentityKeyV1.Encode(context.Company!.Value);var decisionId=InternalIdentityKeyV1.Encode(command.DecisionId);
            var key=JsonSerializer.SerializeToUtf8Bytes(new[]{context.Actor!.Value,command.Key});var hash=SHA256.HashData(key);var request=JsonSerializer.SerializeToUtf8Bytes(new {command.DecisionId});
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            var prior=await db.WorkflowRequests.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==company && x.Operation=="WF-02" && x.KeyHash==hash,ct);
            if(prior is not null)return !prior.KeyBytes.SequenceEqual(key) || !prior.RequestBytes.SequenceEqual(request)?new("IdempotencyConflict"):new("Success",JsonSerializer.Deserialize<JsonElement>(prior.Outcome),true);
            if(recovery)return new("UnknownOutcome");
            var decision=await db.WorkflowDecisions.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==company && x.Id==decisionId,ct);if(decision is null)return new("NotFound");
            if(await db.WorkflowRevocations.AsNoTracking().AnyAsync(x=>x.DecisionId==decisionId,ct))return new("StaleConflict");
            var now=clock.GetUtcNow();var actor=InternalIdentityKeyV1.Encode(context.Actor.Value);
            db.WorkflowRevocations.Add(new(){DecisionId=decisionId,Company=company,Actor=actor,At=now});
            var view=new {decisionId=command.DecisionId,actorId=context.Actor.Value,occurredAt=now};
            db.WorkflowRequests.Add(new(){Company=company,Operation="WF-02",KeyHash=hash,KeyBytes=key,RequestBytes=request,Outcome=JsonSerializer.SerializeToUtf8Bytes(view,Json),At=now});
            await db.SaveChangesAsync(ct);committing=true;await tx.CommitAsync(ct);return new("Success",view);
        } catch(OperationCanceledException) when(!committing){throw;} catch(ArgumentException) when(!committing){return new("InvalidInput");} catch(Exception){return new(committing?"UnknownOutcome":"TechnicalFailure");} finally {db.ChangeTracker.Clear();}
    }
    public async Task<WorkflowResult> HistoryAsync(string action,string target,CancellationToken ct=default,ApprovalProposal? proposal=null)
    {
        var context=await Authorized(WorkflowPermission.ReadHistory,ct);if(context is null)return new("Unauthorized");
        if(!Supported(action) || string.IsNullOrWhiteSpace(target))return new("InvalidInput");
        try {var company=InternalIdentityKeyV1.Encode(context.Company!.Value);var id=InternalIdentityKeyV1.Encode(target);
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            var material=await materials.ReadAsync(context.Company,action,target,ct,proposal);
            var facts=await db.WorkflowDecisions.AsNoTracking().Where(x=>x.Company==company && x.Action==action && x.Target==id).OrderBy(x=>x.Sequence).ToArrayAsync(ct);
            var revocations=await db.WorkflowRevocations.AsNoTracking().Where(x=>x.Company==company).ToArrayAsync(ct);
            var current=material is null?Array.Empty<WorkflowDecisionRow>():facts.Where(x=>x.Context.SequenceEqual(material.Canonical)).GroupBy(ApprovalPolicyHistory.DecisionIdentity,StringComparer.Ordinal).Select(x=>x.Last()).ToArray();
            var view=facts.Select(x=>new {id=InternalIdentityKeyV1.Decode(x.Id),x.Sequence,current=current.Any(y=>x.Sequence==y.Sequence),prerequisite=ApprovalPolicyHistory.DecisionIdentity(x),decision=x.Decision==1?"Approved":"Rejected",contextIdentity=Convert.ToHexString(SHA256.HashData(x.Context)),actorId=InternalIdentityKeyV1.Decode(x.Actor),occurredAt=x.At,revocation=revocations.Where(r=>r.DecisionId.SequenceEqual(x.Id)).Select(r=>new {actorId=InternalIdentityKeyV1.Decode(r.Actor),occurredAt=r.At}).SingleOrDefault()}).ToArray();
            await tx.CommitAsync(ct);return new("Success",view);
        } catch(OperationCanceledException){throw;} catch(ArgumentException){return new("InvalidInput");} catch(Exception){return new("TechnicalFailure");}
    }
}
