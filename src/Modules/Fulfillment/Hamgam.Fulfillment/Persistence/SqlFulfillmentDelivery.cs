using System;
using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Foundation.Contracts;
using Hamgam.Fulfillment.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Hamgam.Fulfillment.Persistence;

public sealed record SqlDeliveryMaterial(SuccessfulDelivery Delivery, DeliveryDocument Document, byte[] NumberKeyHash);
public sealed record SqlDeliveryResult(SqlPlanStatus Status, SqlDeliveryMaterial? Material = null, string? Version = null);
public sealed record DeliveryDocumentNumberAllocation(DeliveryDocumentNumber Number,byte[] NumberKeyHash);
public sealed record DeliveryDocumentOption(string Id,string Number);

public sealed partial class SqlFulfillmentPlanStore
{
    public async Task<DeliveryDocumentNumberAllocation> ReserveDocumentNumberAsync(DbTransaction transaction,CompanyId company,CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(transaction); ArgumentNullException.ThrowIfNull(company);
        if(db.Database.CurrentTransaction?.GetDbTransaction()!=transaction || transaction.Connection!=db.Database.GetDbConnection() || transaction.IsolationLevel!=IsolationLevel.Serializable)
            throw new InvalidOperationException("The active Fulfillment serializable transaction is required.");
        var key=Key(company.Value); var counter=await db.DocumentNumberCounters.SingleOrDefaultAsync(x=>x.Company==key,ct);
        var next=checked((counter?.LastNumber ?? 0)+1);
        if(counter is null) db.DocumentNumberCounters.Add(new() { Company=key,LastNumber=next }); else counter.LastNumber=next;
        var number=FormatDocumentNumber(next);
        return new(number,SHA256.HashData(Encoding.UTF8.GetBytes(number.Value)));
    }
    internal static DeliveryDocumentNumber FormatDocumentNumber(long sequence)
    {
        if(sequence<=0) throw new ArgumentOutOfRangeException(nameof(sequence));
        return new("DOC-"+sequence.ToString("D6",CultureInfo.InvariantCulture));
    }
    // The coordinator must verify complete Inventory departures, the stored destination,
    // number ownership and replay in the supplied transaction. It is deliberately unbound
    // until those owner contracts are available; no independent owner commit is permitted.
    public async Task<SqlDeliveryResult> DeliverAsync(CompanyId company, FulfillmentId id, string version,
        Func<DbTransaction,CancellationToken,Task<bool>> begin,
        Func<DbTransaction,PlannedFulfillment,CancellationToken,Task<SqlDeliveryMaterial?>> decide,
        Func<DbTransaction,SqlDeliveryMaterial,string,CancellationToken,Task> complete, CancellationToken ct=default)
    {
        EnsureClean(); var committing=false;
        try
        {
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            var sql=tx.GetDbTransaction();
            if(!await begin(sql,ct)) return new(SqlPlanStatus.Rejected);
            var key=Key(id.Value); var header=await LoadForUpdateAsync(Key(company.Value),key,ct);
            if(header is null) return new(SqlPlanStatus.NotFound);
            await LockSourceAsync(company,Unkey(header.SalesOrderId),ct);
            if(header.Version is not {Length:8}) throw new InvalidOperationException("Invalid fulfillment version.");
            if(!StringComparer.Ordinal.Equals(Convert.ToBase64String(header.Version),version)) return new(SqlPlanStatus.Stale);
            if(header.State!=1 || await db.Deliveries.AnyAsync(x=>x.FulfillmentId==key,ct)) return new(SqlPlanStatus.Rejected);
            var rows=await db.PlanLines.AsNoTracking().Where(x=>x.FulfillmentId==key).OrderBy(x=>x.Position).ToArrayAsync(ct);
            var warehouses=await db.WarehouseHistory.AsNoTracking().Where(x=>x.FulfillmentId==key).OrderBy(x=>x.Position).ToArrayAsync(ct);
            var destinations=await db.DestinationHistory.AsNoTracking().Where(x=>x.FulfillmentId==key).OrderBy(x=>x.Position).ToArrayAsync(ct);
            var cancellation=await db.Cancellations.AsNoTracking().SingleOrDefaultAsync(x=>x.FulfillmentId==key,ct);
            var plan=Restore(header,rows,warehouses,destinations,cancellation).Plan!;
            var material=await decide(sql,plan,ct);
            if(material is null) return new(SqlPlanStatus.Rejected);
            var delivery=material.Delivery; var document=material.Document;
            if(delivery is null || document is null || !ReferenceEquals(document.Delivery,delivery) || delivery.Company!=company || delivery.Fulfillment!=id ||
                material.NumberKeyHash is not {Length:32} || delivery.Lines.Count!=plan.Lines.Count ||
                plan.Lines.Any(x=>!delivery.Lines.Any(y=>y.LineId==x.Id && y.SalesOrderLineId==x.SalesOrderLineId && y.Quantity==x.Quantity)))
                throw new InvalidOperationException("Delivery material does not match the stored Fulfillment.");
            var deliveryId=Key(delivery.Id.Value);
            db.Deliveries.Add(new() { Id=deliveryId,Company=Key(company.Value),FulfillmentId=key,DocumentId=Key(document.Id.Value),DocumentNumber=document.Number.Value,
                DocumentNumberKeyHash=material.NumberKeyHash.ToArray(),Receiver=delivery.Receiver,Actor=Key(delivery.Actor.Value),OccurredAt=delivery.Occurrence,Destination=delivery.Destination.Content.ToArray() });
            db.DeliveryLines.AddRange(delivery.Lines.Select((x,i)=>new FulfillmentDeliveryLineRow { DeliveryId=deliveryId,LineId=Key(x.LineId.Value),Position=i,SalesLineId=Key(x.SalesOrderLineId),QuantityBits=Bytes(x.Quantity.Amount),Uom=Key(x.Quantity.Uom.Value) }));
            header.State=2;
            await db.SaveChangesAsync(ct);
            if(header.Version is not {Length:8}) throw new InvalidOperationException("Fulfillment version is unavailable.");
            var resultVersion=Convert.ToBase64String(header.Version);
            var saved=await ReadDeliveryInsideAsync(company,delivery.Id.Value,1,ct) ?? throw new InvalidOperationException("Delivery readback unavailable.");
            if(saved.Delivery.Id!=delivery.Id || saved.Document.Id!=document.Id || saved.Document.Number!=document.Number || saved.Delivery.Actor!=delivery.Actor ||
                saved.Delivery.Receiver!=delivery.Receiver || saved.Delivery.Occurrence!=delivery.Occurrence || !saved.Delivery.Destination.Content.SequenceEqual(delivery.Destination.Content) ||
                !saved.Delivery.Lines.SequenceEqual(delivery.Lines) || !saved.NumberKeyHash.SequenceEqual(material.NumberKeyHash)) throw new InvalidOperationException("Delivery readback differs from the decided facts.");
            await complete(sql,saved,resultVersion,ct);
            // Completion may stage replay evidence in this owner context.
            // Flush every staged owner fact before the single final commit.
            await db.SaveChangesAsync(ct);
            committing=true; await tx.CommitAsync(ct);
            return new(SqlPlanStatus.Success,saved,resultVersion);
        }
        catch(DbUpdateConcurrencyException) when(!committing) { return new(SqlPlanStatus.Stale); }
        catch(OperationCanceledException) when(!committing) { throw; }
        catch(Exception) { return new(committing?SqlPlanStatus.UnknownOutcome:SqlPlanStatus.TechnicalFailure); }
        finally { db.ChangeTracker.Clear(); }
    }

    public async Task<SqlDeliveryMaterial?> FindDeliveryAsync(CompanyId company,string id,bool byDocument,CancellationToken ct=default)
    {
        EnsureClean(); await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var result=await ReadDeliveryInsideAsync(company,id,byDocument?2:1,ct); await tx.CommitAsync(ct); return result;
    }
    public async Task<SqlDeliveryMaterial?> FindDeliveryForFulfillmentAsync(CompanyId company,FulfillmentId id,CancellationToken ct=default)
    {
        EnsureClean(); await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var result=await ReadDeliveryInsideAsync(company,id.Value,0,ct); await tx.CommitAsync(ct); return result;
    }
    public async Task<SqlDeliveryMaterial?> FindDeliveryByNumberAsync(CompanyId company,DeliveryDocumentNumber number,CancellationToken ct)
    {
        EnsureClean(); await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var result=await ReadDeliveryInsideAsync(company,number.Value,3,ct); await tx.CommitAsync(ct); return result;
    }
    public async Task<DeliveryDocumentOption[]> ListDocumentsAsync(CompanyId company,string? prefix,string? after,int take,CancellationToken ct)
    {
        var owner=Key(company.Value);
        var query=db.Deliveries.AsNoTracking().Where(x=>x.Company==owner);
        if(!string.IsNullOrEmpty(prefix)) query=query.Where(x=>EF.Functions.Collate(x.DocumentNumber,"Latin1_General_100_BIN2").StartsWith(prefix));
        if(!string.IsNullOrEmpty(after)) query=query.Where(x=>string.Compare(EF.Functions.Collate(x.DocumentNumber,"Latin1_General_100_BIN2"),after)>0);
        var rows=await query.OrderBy(x=>EF.Functions.Collate(x.DocumentNumber,"Latin1_General_100_BIN2"))
            .Select(x=>new {x.DocumentId,x.DocumentNumber,x.DocumentNumberKeyHash}).Take(take).ToArrayAsync(ct);
        return rows.Select(x=>{
            if(!x.DocumentNumberKeyHash.SequenceEqual(SHA256.HashData(Encoding.UTF8.GetBytes(x.DocumentNumber)))) throw new InvalidOperationException("Invalid document number evidence.");
            return new DeliveryDocumentOption(Unkey(x.DocumentId),x.DocumentNumber);
        }).ToArray();
    }
    public Task<SqlDeliveryMaterial?> ReadDeliveryInTransactionAsync(DbTransaction transaction,CompanyId company,DeliveryId id,CancellationToken ct=default)
    {
        if(db.Database.CurrentTransaction?.GetDbTransaction()!=transaction || transaction.Connection!=db.Database.GetDbConnection() || transaction.IsolationLevel!=IsolationLevel.Serializable) throw new InvalidOperationException("The active serializable Fulfillment transaction is required.");
        return ReadDeliveryInsideAsync(company,id.Value,1,ct);
    }
    private async Task<SqlDeliveryMaterial?> ReadDeliveryInsideAsync(CompanyId company,string id,int kind,CancellationToken ct)
    {
        var owner=Key(company.Value); var key=Key(id);
        var query=db.Deliveries.AsNoTracking().Where(x=>x.Company==owner);
        var hash=SHA256.HashData(Encoding.UTF8.GetBytes(id));
        query=kind switch { 0=>query.Where(x=>x.FulfillmentId==key),1=>query.Where(x=>x.Id==key),3=>query.Where(x=>x.DocumentNumberKeyHash==hash),_=>query.Where(x=>x.DocumentId==key) };
        var row=await query.SingleOrDefaultAsync(ct); if(row is null) return null;
        if(kind==3 && !StringComparer.Ordinal.Equals(row.DocumentNumber,id)) throw new InvalidOperationException("Inconsistent document number lookup.");
        var lines=await db.DeliveryLines.AsNoTracking().Where(x=>x.DeliveryId==row.Id).OrderBy(x=>x.Position).ToArrayAsync(ct);
        if(row.DocumentNumberKeyHash is not {Length:32} || lines.Where((x,i)=>x.Position!=i).Any()) throw new InvalidOperationException("Invalid delivery history.");
        var header=await db.Plans.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==owner && x.Id==row.FulfillmentId,ct);
        if(header is null || header.State!=2) throw new InvalidOperationException("Delivery has no completed Fulfillment.");
        var allocations=await db.PlanLines.AsNoTracking().Where(x=>x.FulfillmentId==row.FulfillmentId).ToArrayAsync(ct);
        if(allocations.Length!=lines.Length || allocations.Any(a=>!lines.Any(l=>l.LineId.SequenceEqual(a.Id) && l.SalesLineId.SequenceEqual(a.SalesLineId) && l.Uom.SequenceEqual(a.Uom) && Decimal(l.QuantityBits)==Decimal(a.QuantityBits)))) throw new InvalidOperationException("Delivery provenance does not match its Fulfillment.");
        var delivery=new SuccessfulDelivery(new(Unkey(row.Id)),company,new(Unkey(row.FulfillmentId)),row.Receiver,new(row.Destination),new(Unkey(row.Actor)),row.OccurredAt,
            lines.Select(x=>new DeliveryMaterialLine(new(Unkey(x.LineId)),Unkey(x.SalesLineId),new(Decimal(x.QuantityBits),new(Unkey(x.Uom))))));
        return new(delivery,new(new(Unkey(row.DocumentId)),new(row.DocumentNumber),delivery),row.DocumentNumberKeyHash.ToArray());
    }
}
