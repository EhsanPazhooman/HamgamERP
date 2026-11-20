using System;
using System.Data;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Party;
using Hamgam.Foundation.Contracts;
using Hamgam.Inventory.Persistence;
using Hamgam.Sales.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Hamgam.Application.Inventory;

public sealed record ReservationPolicyChange(string Key,long ExpectedRevision,ReservationPolicy Policy,DateTimeOffset OccurredAt);
public sealed class SqlReservationPolicyCoordinator(InventoryDbContext inventory,IEffectiveContextAccessor? contexts,IReservationAuthorizer? authorization)
{
    private static readonly JsonSerializerOptions JsonOptions=new(JsonSerializerDefaults.Web);
    public async Task<ReservationCommandResult> ReadAsync(CancellationToken ct=default)
    {
        if(contexts is null || authorization is null) return new("ContextUnavailable");
        var context=await contexts.GetAsync(ct);
        if(context?.Company is null || context.Actor is null) return new("ContextUnavailable");
        if(!await authorization.CanReadAsync(context,ct) && !await authorization.CanManagePolicyAsync(context,ct)) return new("Unauthorized");
        try {
            await using var tx=await inventory.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            await using var sales=new SalesOrderPersistenceContext(new DbContextOptionsBuilder<SalesOrderPersistenceContext>().UseSqlServer(tx.GetDbTransaction().Connection!).Options);
            await sales.Database.UseTransactionAsync(tx.GetDbTransaction(),ct);
            var rows=await LoadAsync(sales,context.Company,ct);
            var json=Snapshot(rows);
            await tx.CommitAsync(ct); return new("Success",json);
        } catch(OperationCanceledException) { throw; } catch(Exception) { return new("TechnicalFailure"); }
    }
    public async Task<ReservationCommandResult> ChangeAsync(ReservationPolicyChange command,bool recovery=false,CancellationToken ct=default)
    {
        if(contexts is null || authorization is null) return new("ContextUnavailable");
        var context=await contexts.GetAsync(ct);
        if(context?.Company is null || context.Actor is null) return new("ContextUnavailable");
        if(!await authorization.CanManagePolicyAsync(context,ct)) return new("Unauthorized");
        if(command is null || string.IsNullOrWhiteSpace(command.Key) || command.Key.Length>200 || command.ExpectedRevision<0 || command.Policy is not (ReservationPolicy.Optional or ReservationPolicy.Required) || command.OccurredAt==default) return new("InvalidInput");
        var key=JsonSerializer.SerializeToUtf8Bytes(new[] { context.Actor.Value,command.Key });
        var request=JsonSerializer.SerializeToUtf8Bytes(new { action="policy",command.ExpectedRevision,policy=command.Policy.ToString(),occurredAt=command.OccurredAt.ToUniversalTime().ToString("O") });
        var company=InternalIdentityKeyV1.Encode(context.Company.Value); var hash=SHA256.HashData(key); var committing=false;
        try {
            await using var tx=await inventory.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            var previous=await inventory.ReservationRequests.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==company && x.KeyHash==hash,ct);
            if(previous is not null) return !previous.KeyBytes.SequenceEqual(key) || !previous.RequestBytes.SequenceEqual(request) ? new("IdempotencyConflict") : new("Success",previous.ResultJson,true);
            if(recovery) return new("UnknownOutcome");
            await using var sales=new SalesOrderPersistenceContext(new DbContextOptionsBuilder<SalesOrderPersistenceContext>().UseSqlServer(tx.GetDbTransaction().Connection!).Options);
            await sales.Database.UseTransactionAsync(tx.GetDbTransaction(),ct);
            var rows=await LoadAsync(sales,context.Company,ct);
            if(rows.LongLength!=command.ExpectedRevision) return new("StaleConflict");
            var row=new CheckpointReservationPolicyRow { Company=company,Revision=checked(command.ExpectedRevision+1),Requirement=command.Policy==ReservationPolicy.Required?1:0,Actor=InternalIdentityKeyV1.Encode(context.Actor.Value),At=command.OccurredAt };
            sales.CheckpointReservationPolicies.Add(row); await sales.SaveChangesAsync(ct);
            var json=Snapshot(rows.Append(row).ToArray());
            inventory.ReservationRequests.Add(new() { Company=company,KeyHash=hash,KeyBytes=key,RequestBytes=request,ResultJson=json });
            await inventory.SaveChangesAsync(ct); committing=true; await tx.CommitAsync(ct); return new("Success",json);
        } catch(OperationCanceledException) when(!committing) { throw; }
        catch(Exception) { return new(committing?"UnknownOutcome":"TechnicalFailure"); }
        finally { inventory.ChangeTracker.Clear(); }
    }
    private static async Task<CheckpointReservationPolicyRow[]> LoadAsync(SalesOrderPersistenceContext sales,CompanyId company,CancellationToken ct)
    {
        var key=InternalIdentityKeyV1.Encode(company.Value);
        var rows=await sales.CheckpointReservationPolicies.AsNoTracking().Where(x=>x.Company==key).OrderBy(x=>x.Revision).ToArrayAsync(ct);
        if(rows.Where((x,i)=>x.Revision!=i+1 || x.Requirement is not (0 or 1) || x.At==default).Any()) throw new InvalidOperationException("Invalid policy history.");
        foreach(var row in rows) _=InternalIdentityKeyV1.Decode(row.Actor);
        return rows;
    }
    private static string Snapshot(CheckpointReservationPolicyRow[] rows)=>JsonSerializer.Serialize(new { revision=rows.LongLength,policy=rows.Length==0 || rows[^1].Requirement==0?"Optional":"Required",history=rows.Select(x=>new { revision=x.Revision,policy=x.Requirement==0?"Optional":"Required",actorId=InternalIdentityKeyV1.Decode(x.Actor),occurredAt=x.At }).ToArray() },JsonOptions);
}
