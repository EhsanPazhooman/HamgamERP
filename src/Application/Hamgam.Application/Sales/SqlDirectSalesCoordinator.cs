using System;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Party;
using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Domain;
using Hamgam.Sales.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Hamgam.Application.Sales;

public sealed record DirectSalesResult(string Code,SalesOrderDraft? Order=null,SalesOrderVersion? Version=null,bool Replayed=false);
public sealed class SqlDirectSalesCoordinator(SalesOrderPersistenceContext db,SqlSalesDraftStore store,ISalesDraftNumberIssuer issuer,IEffectiveContextAccessor? contexts,IDirectSalesDraftAuthorizer? authorizer)
{
    private const int Action=2;
    public async Task<DirectSalesResult> CreateAsync(CustomerRelationshipReference relationship,DerivedSalesOrderLine[] lines,string key,bool recovery=false,CancellationToken ct=default)
    {
        if(contexts is null || authorizer is null) return new("ContextUnavailable");
        var context=await contexts.GetAsync(ct); if(context?.Actor is null || context.Company is null) return new("ContextUnavailable");
        if(!await authorizer.CanCreateAsync(context,ct)) return new("Unauthorized");
        if(relationship is null || lines is null || string.IsNullOrWhiteSpace(key) || key.Length>200 || lines.Any(x=>x is null || x.SourceLineId is not null || x.Quantity.Amount<=0) || lines.Select(x=>x.Id).Distinct().Count()!=lines.Length) return new("InvalidInput");
        var committing=false;
        try {
            var company=InternalIdentityKeyV1.Encode(context.Company.Value); var keyBytes=SqlSalesMaterialReplayStore.Encode(context.Actor.Value,key); var hash=SHA256.HashData(keyBytes);
            var request=JsonSerializer.SerializeToUtf8Bytes(new { relationship=relationship.Value,lines=lines.Select(x=>new { id=x.Id.Value,product=x.Product.Value,amount=x.Quantity.Amount.ToString("G29",CultureInfo.InvariantCulture),uom=x.Quantity.Uom.Value,price=x.Price?.Amount.ToString("G29",CultureInfo.InvariantCulture),currency=x.Price?.Currency.Value }).ToArray() });
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct); var sql=tx.GetDbTransaction();
            var previous=await db.MaterialRequests.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==company && x.Action==Action && x.KeyHash==hash,ct);
            if(previous is not null) {
                if(!previous.KeyBytes.SequenceEqual(keyBytes) || !previous.RequestBytes.SequenceEqual(request)) return new("IdempotencyConflict");
                var replay=SqlSalesMaterialReplayStore.RestoreSnapshot(previous.Outcome);
                if(replay.Company!=context.Company || replay.Source is not null || replay.Commitment is not null || string.IsNullOrWhiteSpace(previous.ResultVersion)) return new("UnknownOutcome");
                return new("Success",replay,new(previous.ResultVersion),true);
            }
            if(recovery) return new("UnknownOutcome");
            var id=new SalesOrderId(Guid.NewGuid().ToString("N")); var provisional=SalesOrderDraft.CreateDirect(id,context.Company,new("validation"),relationship);
            foreach(var line in lines) provisional=provisional.PutDirectLine(line.Id,line.Product,line.Quantity,line.Price);
            if(!await store.ValidateReferencesAsync(sql,provisional,ct)) return new("BusinessPrecondition");
            var number=await issuer.ReserveAsync(sql,context.Company,ct); if(number.EqualityKeyHash is not {Length:32}) throw new InvalidOperationException("Invalid number allocation.");
            var order=SalesOrderDraft.Restore(id,context.Company,number.Number,null,relationship,provisional.Lines); var idBytes=InternalIdentityKeyV1.Encode(id.Value);
            db.DraftHeaders.Add(new() { Id=idBytes,Company=company,Number=number.Number.Value,NumberKeyHash=number.EqualityKeyHash,SourceKind=0,Relationship=InternalIdentityKeyV1.Encode(relationship.Value),State=0 });
            db.DraftLines.AddRange(order.Lines.Select((line,position)=>SqlSalesDraftStore.Row(idBytes,line,position)));
            await db.SaveChangesAsync(ct); var saved=await store.ReadSavedAsync(context.Company,id,ct);
            if(saved.Order is null || saved.Order.Source is not null || saved.Version is null || !SalesOrderFacts.Equal(order,saved.Order)) throw new InvalidOperationException("Direct order readback mismatch.");
            db.MaterialRequests.Add(new() { Company=company,Action=Action,KeyHash=hash,KeyBytes=keyBytes,RequestBytes=request,Outcome=SqlSalesMaterialReplayStore.CaptureSnapshot(saved.Order),ResultVersion=saved.Version,CommittedAt=DateTimeOffset.UtcNow });
            await db.SaveChangesAsync(ct); committing=true; await tx.CommitAsync(ct); return new("Success",saved.Order,new(saved.Version));
        } catch(OperationCanceledException) when(!committing) { throw; }
        catch(ArgumentException) when(!committing) { return new("InvalidInput"); }
        catch(Exception) { return new(committing?"UnknownOutcome":"TechnicalFailure"); }
        finally { db.ChangeTracker.Clear(); }
    }
}
