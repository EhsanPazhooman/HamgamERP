using System;
using System.Data;
using System.Data.Common;
using System.IO;
using System.Globalization;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Foundation.Contracts;
using Hamgam.Fulfillment.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;

namespace Hamgam.Fulfillment.Persistence;

public enum SqlPlanStatus { Success, NotFound, Stale, Rejected, TechnicalFailure, UnknownOutcome, CorrelationConflict, Unauthorized, InvalidInput, ContextUnavailable, InProgress, NotApplied }
public enum FulfillmentStoredState { Planned, InProgress, Completed, Cancelled }
public sealed record SqlPlanResult(SqlPlanStatus Status, PlannedFulfillment? Plan=null, string? Version=null, FulfillmentStoredState? State=null, bool Replayed=false);
public sealed record DestinationReplayResult(SqlPlanStatus Status,string? FulfillmentId=null,string? ActorId=null,string? ExpectedVersion=null,string? ResultVersion=null,byte[]? Context=null,byte[]? Address=null,byte[]? PreviousContext=null,byte[]? PreviousAddress=null,int? HistoryPosition=null,DateTimeOffset? RecordedAt=null,bool Replayed=false,string? BusinessNumber=null);
public sealed record FulfillmentCreateCorrelation(byte[] KeyBytes,byte[] RequestBytes);
public sealed record FulfillmentPlanCreation(PlannedFulfillment Plan, byte[] NumberKeyHash);
public sealed record FulfillmentNumberAllocation(FulfillmentBusinessNumber Number,byte[] NumberKeyHash);
public sealed record FulfillmentDepartureMaterial(PlannedFulfillment Fulfillment,FulfillmentAllocation Line,string Version,bool InProgress);
public sealed class StaleFulfillmentVersionException() : InvalidOperationException("Fulfillment version is stale.");
public sealed class FulfillmentDepartureStateException() : InvalidOperationException("Fulfillment is not executable.");
public sealed record FulfillmentPlanningHistory(IReadOnlyList<PlannedFulfillment> Open, IReadOnlyList<SuccessfulDelivery> Delivered);
public sealed record FulfillmentSourceSnapshot(PlannedFulfillment Plan,FulfillmentStoredState State,string Version,SqlDeliveryMaterial? Delivery);

// All source/capacity/warehouse/number checks supplied by the caller must use the
// supplied transaction and remain valid until commit. Not a security boundary.
public sealed partial class SqlFulfillmentPlanStore(FulfillmentDbContext db, ILogger<SqlFulfillmentPlanStore>? logger = null)
{
    // The caller's Fulfillment transaction persists this counter with the plan.
    // The Company key range remains locked under serializable isolation.
    public async Task<FulfillmentNumberAllocation> ReserveNumberAsync(DbTransaction transaction,CompanyId company,CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(transaction); ArgumentNullException.ThrowIfNull(company);
        if(db.Database.CurrentTransaction?.GetDbTransaction()!=transaction || transaction.Connection!=db.Database.GetDbConnection() || transaction.IsolationLevel!=IsolationLevel.Serializable)
            throw new InvalidOperationException("The active Fulfillment serializable transaction is required.");
        var key=Key(company.Value);
        var counter=await db.NumberCounters.SingleOrDefaultAsync(x=>x.Company==key,ct);
        var next=checked((counter?.LastNumber ?? 0)+1);
        if(counter is null) db.NumberCounters.Add(new() { Company=key,LastNumber=next }); else counter.LastNumber=next;
        var number=FormatNumber(next);
        return new(number,SHA256.HashData(Encoding.UTF8.GetBytes(number.Value)));
    }
    internal static FulfillmentBusinessNumber FormatNumber(long sequence)
    {
        if(sequence<=0) throw new ArgumentOutOfRangeException(nameof(sequence));
        return new("FUL-"+sequence.ToString("D6",CultureInfo.InvariantCulture));
    }
    // Called only by a trusted material-action coordinator after enlisting this
    // owner context in the Inventory transaction. No transaction is committed here.
    public async Task<FulfillmentDepartureMaterial?> ReadForDepartureAsync(DbTransaction transaction,CompanyId company,FulfillmentId id,FulfillmentLineId line,string expectedVersion,string? warehouse,CancellationToken ct)
    {
        if(db.Database.CurrentTransaction?.GetDbTransaction()!=transaction || transaction.Connection!=db.Database.GetDbConnection() || transaction.IsolationLevel!=IsolationLevel.Serializable)
            throw new InvalidOperationException("The shared serializable transaction is required.");
        var owner=Key(company.Value); var key=Key(id.Value);
        var header=await LoadForUpdateAsync(owner,key,ct);
        if(header is null) return null;
        await LockSourceAsync(company,Unkey(header.SalesOrderId),ct);
        if(header.Version is not {Length:8}) throw new InvalidOperationException("Fulfillment version is invalid.");
        if(!StringComparer.Ordinal.Equals(Convert.ToBase64String(header.Version),expectedVersion)) throw new StaleFulfillmentVersionException();
        if(header.State is not (0 or 1)) throw new FulfillmentDepartureStateException();
        if(warehouse is not null && !header.WarehouseId.SequenceEqual(Key(warehouse))) throw new InvalidOperationException("Fulfillment is not executable from this warehouse.");
        var lines=await db.PlanLines.AsNoTracking().Where(x=>x.FulfillmentId==key).OrderBy(x=>x.Position).ToArrayAsync(ct);
        var warehouses=await db.WarehouseHistory.AsNoTracking().Where(x=>x.FulfillmentId==key).OrderBy(x=>x.Position).ToArrayAsync(ct);
        var destinations=await db.DestinationHistory.AsNoTracking().Where(x=>x.FulfillmentId==key).OrderBy(x=>x.Position).ToArrayAsync(ct);
        var cancelled=await db.Cancellations.AsNoTracking().SingleOrDefaultAsync(x=>x.FulfillmentId==key,ct);
        var material=new FulfillmentPlanRow { Id=header.Id,Company=header.Company,SalesOrderId=header.SalesOrderId,Number=header.Number,NumberKeyHash=header.NumberKeyHash,
            WarehouseId=header.WarehouseId,State=0,DestinationContext=header.DestinationContext,Destination=header.Destination,Version=header.Version };
        var plan=Restore(material,lines,warehouses,destinations,cancelled).Plan!;
        var allocation=plan.Lines.SingleOrDefault(x=>x.Id==line);
        if(allocation is null) return null;
        return new(plan,allocation,Convert.ToBase64String(header.Version),header.State==1);
    }

    // The coordinator must first validate Product, destination completeness,
    // stock, reservations and replay against current owners in this transaction.
    public async Task<string> MarkDepartureInProgressAsync(DbTransaction transaction,CompanyId company,FulfillmentId id,FulfillmentLineId line,string expectedVersion,string warehouse,CancellationToken ct)
    {
        var current=await ReadForDepartureAsync(transaction,company,id,line,expectedVersion,warehouse,ct);
        if(current is null || current.Fulfillment.Destination is null) throw new InvalidOperationException("Fulfillment destination or line is unavailable.");
        var owner=Key(company.Value); var key=Key(id.Value);
        var header=await db.Plans.SingleAsync(x=>x.Company==owner && x.Id==key,ct);
        header.State=1; db.Entry(header).Property(x=>x.State).IsModified=true;
        await db.SaveChangesAsync(ct);
        if(header.Version is not {Length:8}) throw new InvalidOperationException("Fulfillment version is unavailable.");
        return Convert.ToBase64String(header.Version);
    }
    // Call only after CreateAsync/MaintainAsync acquired the source lock. These
    // are owner records, not a projection or an on-hand stock query.
    public async Task<IReadOnlyList<PlannedFulfillment>> ReadOpenForSourceAsync(DbTransaction transaction,CompanyId company,string salesOrderId,FulfillmentId? exclude,CancellationToken ct)
    {
        if(db.Database.CurrentTransaction?.GetDbTransaction()!=transaction || transaction.Connection!=db.Database.GetDbConnection() || transaction.IsolationLevel!=IsolationLevel.Serializable)
            throw new InvalidOperationException("The active Fulfillment serializable transaction is required.");
        var owner=Key(company.Value); var source=Key(salesOrderId);
        var headers=await db.Plans.AsNoTracking().Where(x=>x.Company==owner && x.SalesOrderId==source).ToArrayAsync(ct);
        if(headers.Any(x=>x.State is not (0 or 3))) throw new InvalidOperationException("Execution and final-state allocation facts are unavailable.");
        var plans=new List<PlannedFulfillment>();
        foreach(var header in headers)
        {
            if(exclude is not null && header.Id.SequenceEqual(Key(exclude.Value))) continue;
            var rows=await db.PlanLines.AsNoTracking().Where(x=>x.FulfillmentId==header.Id).OrderBy(x=>x.Position).ToArrayAsync(ct);
            var history=await db.WarehouseHistory.AsNoTracking().Where(x=>x.FulfillmentId==header.Id).OrderBy(x=>x.Position).ToArrayAsync(ct);
            var destinations=await db.DestinationHistory.AsNoTracking().Where(x=>x.FulfillmentId==header.Id).OrderBy(x=>x.Position).ToArrayAsync(ct);
            var cancellation=await db.Cancellations.AsNoTracking().SingleOrDefaultAsync(x=>x.FulfillmentId==header.Id,ct);
            var plan=Restore(header,rows,history,destinations,cancellation).Plan!;
            if(plan.Cancellation is null) plans.Add(plan);
        }
        return plans.AsReadOnly();
    }
    // Read only after the source lock is held. Reconcile completed plans with their
    // immutable delivery and document before using them as capacity evidence.
    public async Task<FulfillmentPlanningHistory> ReadPlanningHistoryAsync(DbTransaction transaction,CompanyId company,string salesOrderId,FulfillmentId? exclude,CancellationToken ct)
    {
        if(db.Database.CurrentTransaction?.GetDbTransaction()!=transaction || transaction.Connection!=db.Database.GetDbConnection() || transaction.IsolationLevel!=IsolationLevel.Serializable)
            throw new InvalidOperationException("The active Fulfillment serializable transaction is required.");
        var owner=Key(company.Value); var source=Key(salesOrderId);
        var headers=await db.Plans.AsNoTracking().Where(x=>x.Company==owner && x.SalesOrderId==source).ToArrayAsync(ct);
        var open=new List<PlannedFulfillment>(); var delivered=new List<SuccessfulDelivery>();
        foreach(var header in headers)
        {
            var id=new FulfillmentId(Unkey(header.Id));
            var result=await ReadInsideAsync(company,id,ct);
            if(result.Plan is null || result.State is null) throw new InvalidOperationException("Fulfillment history is incomplete.");
            if(result.State==FulfillmentStoredState.Completed)
            {
                var material=await ReadDeliveryInsideAsync(company,id.Value,0,ct);
                if(material is null) throw new InvalidOperationException("Completed Fulfillment has no delivery.");
                delivered.Add(material.Delivery);
            }
            else if(result.State is FulfillmentStoredState.Planned or FulfillmentStoredState.InProgress)
            {
                if(exclude is null || id!=exclude) open.Add(result.Plan);
            }
        }
        return new(open.AsReadOnly(),delivered.AsReadOnly());
    }
    // Read-only source lock participates in the same lock protocol as planning and
    // execution. Serializable range locking also covers a source without a row.
    public async Task<IReadOnlyList<FulfillmentSourceSnapshot>> ReadSourceSnapshotAsync(DbTransaction transaction,CompanyId company,string salesOrderId,CancellationToken ct)
    {
        if(db.Database.CurrentTransaction?.GetDbTransaction()!=transaction || transaction.Connection!=db.Database.GetDbConnection() || transaction.IsolationLevel!=IsolationLevel.Serializable)
            throw new InvalidOperationException("The active Fulfillment serializable transaction is required.");
        var owner=Key(company.Value); var source=Key(salesOrderId);
        _=await db.SourceLocks.FromSqlInterpolated($"SELECT * FROM [fulfillment].[PlanningSourceLocks] WITH (HOLDLOCK) WHERE [Company] = {owner} AND [SalesOrderId] = {source}").AsNoTracking().ToArrayAsync(ct);
        var headers=await db.Plans.AsNoTracking().Where(x=>x.Company==owner && x.SalesOrderId==source).ToArrayAsync(ct);
        var snapshots=new List<FulfillmentSourceSnapshot>();
        foreach(var header in headers) {
            var id=new FulfillmentId(Unkey(header.Id)); var result=await ReadInsideAsync(company,id,ct);
            if(result.Plan is null || result.State is null || string.IsNullOrWhiteSpace(result.Version)) throw new InvalidOperationException("Fulfillment history is incomplete.");
            var delivery=result.State==FulfillmentStoredState.Completed ? await ReadDeliveryInsideAsync(company,id.Value,0,ct) : null;
            if(result.State==FulfillmentStoredState.Completed && delivery is null) throw new InvalidOperationException("Completed Fulfillment has no delivery.");
            snapshots.Add(new(result.Plan,result.State.Value,result.Version,delivery));
        }
        return snapshots.AsReadOnly();
    }
    public async Task<SqlPlanResult> CreateAsync(CompanyId company,string salesOrderId,
        Func<DbTransaction,CancellationToken,Task<FulfillmentPlanCreation?>> decide,CancellationToken ct=default,FulfillmentCreateCorrelation? correlation=null,
        Func<DbTransaction,PlannedFulfillment,CancellationToken,Task>? afterCreate=null)
    {
        EnsureClean(); var committing=false;
        var stage = "OpenTransaction";
        try
        {
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            if(correlation is not null)
            {
                stage = "AcquireCommandKey";
                if (!await AcquireCommandKeyAsync(tx.GetDbTransaction(), "FulfillmentPlan", company, correlation.KeyBytes, ct))
                    return new(SqlPlanStatus.InProgress);
                var prior=await ReadCreateRequestAsync(company,correlation,ct);
                if(prior is not null) return prior;
                var closed = await ReadClosedKeyAsync(company, correlation.KeyBytes, salesOrderId, ct);
                if (closed is not null) return new(closed.Value);
            }
            stage = "ValidateAndWritePlan";
            await LockSourceAsync(company,salesOrderId,ct);
            var created=await decide(tx.GetDbTransaction(),ct);
            if(created is null) return new(SqlPlanStatus.Rejected);
            var plan=created.Plan;
            if(plan is null || plan.Company!=company || plan.SalesOrderId!=salesOrderId || plan.Cancellation is not null || plan.WarehouseHistory.Count!=0 || created.NumberKeyHash is not { Length:32 }) throw new InvalidOperationException("Invalid planning outcome.");
            var id=Key(plan.Id.Value);
            db.Plans.Add(new() { Id=id,Company=Key(company.Value),SalesOrderId=Key(salesOrderId),Number=plan.BusinessNumber.Value,NumberKeyHash=created.NumberKeyHash.ToArray(),WarehouseId=Key(plan.WarehouseId),State=0,DestinationContext=plan.Destination?.Context.ToArray(),Destination=plan.Destination?.Address.ToArray() });
            db.PlanLines.AddRange(plan.Lines.Select((line,index)=>Row(id,line,index)));
            db.DestinationHistory.AddRange(plan.DestinationHistory.Select((fact,index)=>DestinationRow(id,fact,index)));
            await db.SaveChangesAsync(ct);
            var saved=await ReadInsideAsync(company,plan.Id,ct);
            if(!Same(plan,saved.Plan)) throw new InvalidOperationException("Inconsistent planning readback.");
            stage = "EstablishInventoryCoverage";
            if(afterCreate is not null) await afterCreate(tx.GetDbTransaction(),saved.Plan!,ct);
            stage = "PersistOriginalOutcome";
            if(correlation is not null)
            {
                if(string.IsNullOrWhiteSpace(saved.Version)) throw new InvalidOperationException("Missing creation version.");
                db.CreateRequests.Add(new() { Company=Key(company.Value),KeyHash=SHA256.HashData(correlation.KeyBytes),KeyBytes=correlation.KeyBytes.ToArray(),RequestBytes=correlation.RequestBytes.ToArray(),FulfillmentId=id,Outcome=CaptureCreation(plan),ResultVersion=Convert.FromBase64String(saved.Version) });
                await db.SaveChangesAsync(ct);
            }
            stage = "Commit";
            committing=true; await tx.CommitAsync(ct); return saved;
        }
        catch(OperationCanceledException) when(!committing) { throw; }
        catch(Exception error)
        {
            LogCommandFailure("Submit", stage, error);
            return new(committing?SqlPlanStatus.UnknownOutcome:SqlPlanStatus.TechnicalFailure);
        }
        finally { db.ChangeTracker.Clear(); }
    }
    public async Task<SqlPlanResult> RecoverCreateAsync(CompanyId company,FulfillmentCreateCorrelation correlation,CancellationToken ct=default)
    {
        EnsureClean();
        try {
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            if (!await AcquireCommandKeyAsync(tx.GetDbTransaction(), "FulfillmentPlan", company, correlation.KeyBytes, ct))
                return new(SqlPlanStatus.InProgress);
            var result=await ReadCreateRequestAsync(company,correlation,ct);
            if (result is null)
            {
                using var request = JsonDocument.Parse(correlation.RequestBytes);
                var source = request.RootElement.GetProperty("source").GetString()!;
                result = new(await ReadClosedKeyAsync(company, correlation.KeyBytes, source, ct) ?? SqlPlanStatus.UnknownOutcome);
            }
            await tx.CommitAsync(ct); return result;
        } finally { db.ChangeTracker.Clear(); }
    }
    private sealed record CreationLine(string Id,string Source,decimal Amount,string Uom);
    private sealed record CreationSnapshot(string Id,string Company,string Number,string Source,string Warehouse,CreationLine[] Lines,byte[]? Context,byte[]? Address,string? Actor,DateTimeOffset? At);
    private static byte[] CaptureCreation(PlannedFulfillment p)
    {
        if(p.DestinationHistory.Count>1 || p.WarehouseHistory.Count!=0 || p.Cancellation is not null) throw new InvalidOperationException("Invalid creation snapshot.");
        var change=p.DestinationHistory.SingleOrDefault();
        return JsonSerializer.SerializeToUtf8Bytes(new CreationSnapshot(p.Id.Value,p.Company.Value,p.BusinessNumber.Value,p.SalesOrderId,p.WarehouseId,
            p.Lines.Select(x=>new CreationLine(x.Id.Value,x.SalesOrderLineId,x.Quantity.Amount,x.Quantity.Uom.Value)).ToArray(),p.Destination?.Context.ToArray(),p.Destination?.Address.ToArray(),change?.Actor.Value,change?.At));
    }
    private async Task<SqlPlanResult?> ReadCreateRequestAsync(CompanyId company,FulfillmentCreateCorrelation correlation,CancellationToken ct)
    {
        if(correlation.KeyBytes is not {Length:>0} || correlation.RequestBytes is not {Length:>0}) throw new ArgumentException("Invalid creation correlation.");
        var owner=Key(company.Value); var hash=SHA256.HashData(correlation.KeyBytes);
        var row=await db.CreateRequests.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==owner && x.KeyHash==hash,ct);
        if(row is null) return null;
        if(!row.KeyBytes.SequenceEqual(correlation.KeyBytes) || !row.RequestBytes.SequenceEqual(correlation.RequestBytes)) return new(SqlPlanStatus.CorrelationConflict);
        try {
            return RestoreCreateOutcome(company, row);
        } catch(Exception e) when(e is JsonException or ArgumentException or InvalidOperationException or NullReferenceException) {
            LogCommandFailure("Replay", "RestoreOriginalOutcome", e);
            return new(SqlPlanStatus.UnknownOutcome);
        }
    }

    private static SqlPlanResult RestoreCreateOutcome(CompanyId company, FulfillmentCreateRequestRow row)
    {
        var s=JsonSerializer.Deserialize<CreationSnapshot>(row.Outcome) ?? throw new InvalidOperationException();
        var destination=s.Context is null && s.Address is null ? null : s.Context is not null && s.Address is not null ? new FulfillmentDestination(s.Context,s.Address) : throw new InvalidOperationException();
        var changes=destination is null && s.Actor is null && s.At is null ? Array.Empty<DestinationChange>() : destination is not null && s.Actor is not null && s.At is not null ? [new DestinationChange(null,destination,new(s.Actor),s.At.Value)] : throw new InvalidOperationException();
        var plan=PlannedFulfillment.Restore(new(s.Id),new(s.Number),new(s.Company),s.Source,s.Warehouse,s.Lines.Select(x=>new FulfillmentAllocation(new(x.Id),x.Source,new(x.Amount,new(x.Uom)))),[],null,destination,changes);
        if(plan.Company!=company || !Key(plan.Id.Value).SequenceEqual(row.FulfillmentId) || row.ResultVersion.Length!=8) throw new InvalidOperationException();
        return new(SqlPlanStatus.Success,plan,Convert.ToBase64String(row.ResultVersion),FulfillmentStoredState.Planned,true);
    }
    public async Task<SqlPlanResult> MaintainAsync(CompanyId company,FulfillmentId id,string version,
        Func<DbTransaction,PlannedFulfillment,CancellationToken,Task<PlannedFulfillment?>> change,CancellationToken ct=default)
    {
        EnsureClean(); var committing=false;
        try
        {
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            var key=Key(id.Value); var owner=Key(company.Value);
            var header=await LoadForUpdateAsync(owner,key,ct);
            if(header is null) return new(SqlPlanStatus.NotFound);
            await LockSourceAsync(company,Unkey(header.SalesOrderId),ct);
            if(header.Version is not {Length:8}) throw new InvalidOperationException("Invalid fulfillment version.");
            if(!StringComparer.Ordinal.Equals(Convert.ToBase64String(header.Version),version)) return new(SqlPlanStatus.Stale);
            if(header.State!=0) return new(SqlPlanStatus.Rejected);
            var existing=await db.PlanLines.Where(x=>x.FulfillmentId==key).OrderBy(x=>x.Position).ToArrayAsync(ct);
            var history=await db.WarehouseHistory.AsNoTracking().Where(x=>x.FulfillmentId==key).OrderBy(x=>x.Position).ToArrayAsync(ct);
            var destinations=await db.DestinationHistory.AsNoTracking().Where(x=>x.FulfillmentId==key).OrderBy(x=>x.Position).ToArrayAsync(ct);
            var cancellation=await db.Cancellations.AsNoTracking().SingleOrDefaultAsync(x=>x.FulfillmentId==key,ct);
            var current=Restore(header,existing,history,destinations,cancellation);
            var updated=await change(tx.GetDbTransaction(),current.Plan!,ct);
            if(updated is null) return new(SqlPlanStatus.Rejected);
            if(updated.Id!=id || updated.Company!=company || updated.SalesOrderId!=current.Plan!.SalesOrderId || updated.BusinessNumber!=current.Plan.BusinessNumber ||
                updated.WarehouseId!=current.Plan.WarehouseId || updated.Cancellation is not null || !updated.WarehouseHistory.SequenceEqual(current.Plan.WarehouseHistory) || !Equals(updated.Destination,current.Plan.Destination) || !updated.DestinationHistory.SequenceEqual(current.Plan.DestinationHistory)) throw new InvalidOperationException("Invalid plan mutation.");
            var old=existing.ToDictionary(x=>Convert.ToBase64String(x.Id),StringComparer.Ordinal);
            var next=updated.Lines.Select((line,index)=>Row(key,line,index)).ToArray();
            var retained=next.Select(x=>Convert.ToBase64String(x.Id)).ToHashSet(StringComparer.Ordinal);
            foreach(var row in existing.Where(x=>!retained.Contains(Convert.ToBase64String(x.Id)))) db.PlanLines.Remove(row);
            foreach(var row in next)
            {
                if(!old.TryGetValue(Convert.ToBase64String(row.Id),out var previous)) { db.PlanLines.Add(row); continue; }
                if(!previous.SalesLineId.SequenceEqual(row.SalesLineId)) throw new InvalidOperationException("Line provenance changed.");
                previous.Position=row.Position; previous.QuantityBits=row.QuantityBits; previous.Uom=row.Uom;
            }
            db.Entry(header).Property(x=>x.WarehouseId).IsModified=true;
            await db.SaveChangesAsync(ct);
            var saved=await ReadInsideAsync(company,id,ct);
            if(!Same(updated,saved.Plan)) throw new InvalidOperationException("Inconsistent maintenance readback.");
            committing=true; await tx.CommitAsync(ct); return saved;
        }
        catch(DbUpdateConcurrencyException) when(!committing) { return new(SqlPlanStatus.Stale); }
        catch(OperationCanceledException) when(!committing) { throw; }
        catch(Exception) { return new(committing?SqlPlanStatus.UnknownOutcome:SqlPlanStatus.TechnicalFailure); }
        finally { db.ChangeTracker.Clear(); }
    }
    public async Task<SqlPlanResult> ChangeWarehouseAsync(CompanyId company,FulfillmentId id,string version,
        Func<DbTransaction,PlannedFulfillment,CancellationToken,Task<PlannedFulfillment?>> change,CancellationToken ct=default)
    {
        EnsureClean(); var committing=false;
        try
        {
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            var key=Key(id.Value); var owner=Key(company.Value);
            var header=await LoadForUpdateAsync(owner,key,ct);
            if(header is null) return new(SqlPlanStatus.NotFound);
            await LockSourceAsync(company,Unkey(header.SalesOrderId),ct);
            if(header.Version is not {Length:8}) throw new InvalidOperationException("Invalid fulfillment version.");
            if(!StringComparer.Ordinal.Equals(Convert.ToBase64String(header.Version),version)) return new(SqlPlanStatus.Stale);
            if(header.State!=0) return new(SqlPlanStatus.Rejected);
            var lines=await db.PlanLines.AsNoTracking().Where(x=>x.FulfillmentId==key).OrderBy(x=>x.Position).ToArrayAsync(ct);
            var history=await db.WarehouseHistory.AsNoTracking().Where(x=>x.FulfillmentId==key).OrderBy(x=>x.Position).ToArrayAsync(ct);
            var destinations=await db.DestinationHistory.AsNoTracking().Where(x=>x.FulfillmentId==key).OrderBy(x=>x.Position).ToArrayAsync(ct);
            var cancellation=await db.Cancellations.AsNoTracking().SingleOrDefaultAsync(x=>x.FulfillmentId==key,ct);
            var before=Restore(header,lines,history,destinations,cancellation).Plan!;
            var after=await change(tx.GetDbTransaction(),before,ct);
            if(after is null) return new(SqlPlanStatus.Rejected);
            if(after.Id!=before.Id || after.Company!=before.Company || after.BusinessNumber!=before.BusinessNumber || after.SalesOrderId!=before.SalesOrderId ||
                after.Cancellation is not null || !after.Lines.SequenceEqual(before.Lines) || !Equals(after.Destination,before.Destination) || !after.DestinationHistory.SequenceEqual(before.DestinationHistory) || after.WarehouseHistory.Count<before.WarehouseHistory.Count ||
                after.WarehouseHistory.Count>before.WarehouseHistory.Count+1 || !after.WarehouseHistory.Take(before.WarehouseHistory.Count).SequenceEqual(before.WarehouseHistory) ||
                ((after.WarehouseId==before.WarehouseId) != (after.WarehouseHistory.Count==before.WarehouseHistory.Count))) throw new InvalidOperationException("Invalid warehouse change.");
            if(after.WarehouseHistory.Count>before.WarehouseHistory.Count)
            {
                var fact=after.WarehouseHistory[^1];
                if(fact.Previous!=before.WarehouseId || fact.Current!=after.WarehouseId) throw new InvalidOperationException("Invalid warehouse history.");
                db.WarehouseHistory.Add(new() { FulfillmentId=key,Position=history.Length,Previous=Key(fact.Previous),Current=Key(fact.Current),Actor=Key(fact.Actor.Value),At=fact.At });
                header.WarehouseId=Key(after.WarehouseId);
            }
            else db.Entry(header).Property(x=>x.WarehouseId).IsModified=true;
            await db.SaveChangesAsync(ct);
            var saved=await ReadInsideAsync(company,id,ct);
            if(!Same(after,saved.Plan)) throw new InvalidOperationException("Inconsistent warehouse change readback.");
            committing=true; await tx.CommitAsync(ct); return saved;
        }
        catch(DbUpdateConcurrencyException) when(!committing) { return new(SqlPlanStatus.Stale); }
        catch(OperationCanceledException) when(!committing) { throw; }
        catch(Exception) { return new(committing?SqlPlanStatus.UnknownOutcome:SqlPlanStatus.TechnicalFailure); }
        finally { db.ChangeTracker.Clear(); }
    }
    public async Task<SqlPlanResult> FindAsync(CompanyId company,FulfillmentId id,CancellationToken ct=default)
    {
        EnsureClean(); await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var result=await ReadInsideAsync(company,id,ct); await tx.CommitAsync(ct); return result;
    }
    // Replay, reservation releases and the original outcome must be recorded by
    // owner bindings in this exact transaction; no unsafe binding is registered.
    public async Task<SqlPlanResult> CancelAsync(CompanyId company,FulfillmentId id,string version,
        Func<DbTransaction,CancellationToken,Task<bool>> begin,
        Func<DbTransaction,PlannedFulfillment,CancellationToken,Task<PlannedFulfillment?>> decide,
        Func<DbTransaction,PlannedFulfillment,string,CancellationToken,Task> complete,CancellationToken ct=default)
    {
        EnsureClean(); var committing=false;
        try
        {
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct); var sql=tx.GetDbTransaction();
            if(!await begin(sql,ct)) return new(SqlPlanStatus.Rejected);
            var key=Key(id.Value); var owner=Key(company.Value);
            var header=await LoadForUpdateAsync(owner,key,ct);
            if(header is null) return new(SqlPlanStatus.NotFound);
            await LockSourceAsync(company,Unkey(header.SalesOrderId),ct);
            if(header.Version is not {Length:8}) throw new InvalidOperationException("Invalid fulfillment version.");
            if(!StringComparer.Ordinal.Equals(Convert.ToBase64String(header.Version),version)) return new(SqlPlanStatus.Stale);
            if(header.State!=0) return new(SqlPlanStatus.Rejected);
            var lines=await db.PlanLines.AsNoTracking().Where(x=>x.FulfillmentId==key).OrderBy(x=>x.Position).ToArrayAsync(ct);
            var warehouses=await db.WarehouseHistory.AsNoTracking().Where(x=>x.FulfillmentId==key).OrderBy(x=>x.Position).ToArrayAsync(ct);
            var destinations=await db.DestinationHistory.AsNoTracking().Where(x=>x.FulfillmentId==key).OrderBy(x=>x.Position).ToArrayAsync(ct);
            var existing=await db.Cancellations.AsNoTracking().SingleOrDefaultAsync(x=>x.FulfillmentId==key,ct);
            var before=Restore(header,lines,warehouses,destinations,existing).Plan!;
            var after=await decide(sql,before,ct);
            if(after is null) return new(SqlPlanStatus.Rejected);
            if(after.Id!=before.Id || after.Company!=before.Company || after.BusinessNumber!=before.BusinessNumber || after.SalesOrderId!=before.SalesOrderId ||
                after.WarehouseId!=before.WarehouseId || !after.Lines.SequenceEqual(before.Lines) || !after.WarehouseHistory.SequenceEqual(before.WarehouseHistory) ||
                !Equals(after.Destination,before.Destination) || !after.DestinationHistory.SequenceEqual(before.DestinationHistory) || after.Cancellation is null)
                throw new InvalidOperationException("Invalid cancellation outcome.");
            var fact=after.Cancellation;
            db.Cancellations.Add(new() { FulfillmentId=key,Actor=Key(fact.Actor.Value),At=fact.At,Reason=fact.Reason });
            header.State=3; await db.SaveChangesAsync(ct);
            var saved=await ReadInsideAsync(company,id,ct);
            if(!Same(after,saved.Plan) || string.IsNullOrWhiteSpace(saved.Version)) throw new InvalidOperationException("Inconsistent cancellation readback.");
            await complete(sql,saved.Plan!,saved.Version,ct); await db.SaveChangesAsync(ct);
            committing=true; await tx.CommitAsync(ct); return saved;
        }
        catch(DbUpdateConcurrencyException) when(!committing) { return new(SqlPlanStatus.Stale); }
        catch(OperationCanceledException) when(!committing) { throw; }
        catch(Exception) { return new(committing?SqlPlanStatus.UnknownOutcome:SqlPlanStatus.TechnicalFailure); }
        finally { db.ChangeTracker.Clear(); }
    }
    // Key bytes include the trusted Actor. The canonical request is a fixed-order
    // array of versioned strings, not serialization of an arbitrary JSON object.
    private static byte[] DestinationKey(ActorId actor,string key)=>JsonSerializer.SerializeToUtf8Bytes(new[] { "destination-key-v1",actor.Value,key });
    private static byte[] DestinationRequest(FulfillmentId id,string version,FulfillmentDestination destination)=>JsonSerializer.SerializeToUtf8Bytes(new[] { "destination-request-v1",id.Value,version,Convert.ToBase64String(destination.Context.ToArray()),Convert.ToBase64String(destination.Address.ToArray()) });
    private static DestinationReplayResult DestinationOutcome(FulfillmentDestinationRequestRow row,bool replayed,string? number)
    {
        var request=JsonSerializer.Deserialize<string[]>(row.RequestBytes);
        if(string.IsNullOrWhiteSpace(number) || request is not { Length:5 } || request[0]!="destination-request-v1" || row.ResultVersion.Length!=8 || request[1]!=Unkey(row.FulfillmentId) || request[3]!=Convert.ToBase64String(row.CurrentContext) || request[4]!=Convert.ToBase64String(row.CurrentAddress)) throw new InvalidOperationException("Invalid destination outcome.");
        return new(SqlPlanStatus.Success,request[1],Unkey(row.Actor),request[2],Convert.ToBase64String(row.ResultVersion),row.CurrentContext,row.CurrentAddress,row.PreviousContext,row.PreviousAddress,row.HistoryPosition,row.RecordedAt,replayed,number);
    }
    private Task<string?> DestinationOwnerNumberAsync(FulfillmentDestinationRequestRow row,CancellationToken ct) =>
        db.Plans.AsNoTracking().Where(plan=>plan.Company==row.Company && plan.Id==row.FulfillmentId)
            .Select(plan=>(string?)plan.Number).SingleOrDefaultAsync(ct);
    public async Task<DestinationReplayResult> RecoverDestinationAsync(CompanyId company,ActorId actor,FulfillmentId id,string requestKey,CancellationToken ct=default)
    {
        var stage = "AcquireCommandKey";
        try { var keyBytes=DestinationKey(actor,requestKey);var owner=Key(company.Value);var hash=SHA256.HashData(keyBytes);
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            if(!await AcquireCommandKeyAsync(tx.GetDbTransaction(),"FulfillmentDestination",company,keyBytes,ct)) return new(SqlPlanStatus.InProgress);
            stage = "ReadOutcome";
            var row=await db.DestinationRequests.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==owner && x.KeyHash==hash,ct);
            if(row is null) return new(SqlPlanStatus.UnknownOutcome);
            if(!row.KeyBytes.SequenceEqual(keyBytes) || !row.Actor.SequenceEqual(Key(actor.Value)) || !row.FulfillmentId.SequenceEqual(Key(id.Value))) return new(SqlPlanStatus.UnknownOutcome);
            var number=await DestinationOwnerNumberAsync(row,ct);
            stage = "RestoreOutcome";
            return DestinationOutcome(row,true,number);
        } catch(OperationCanceledException) { throw; }
        catch(Exception error) { LogCommandFailure("DestinationRecovery",stage,error); return new(stage=="RestoreOutcome"?SqlPlanStatus.UnknownOutcome:SqlPlanStatus.TechnicalFailure); }
    }
    public async Task<DestinationReplayResult> ChangeDestinationCorrelatedAsync(CompanyId company,FulfillmentId id,string version,FulfillmentDestination destination,ActorId actor,string requestKey,DateTimeOffset at,CancellationToken ct=default)
    {
        EnsureClean();var committing=false;
        var stage = "AcquireCommandKey";
        try {
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            var keyBytes=DestinationKey(actor,requestKey);var request=DestinationRequest(id,version,destination);var hash=SHA256.HashData(keyBytes);var owner=Key(company.Value);var key=Key(id.Value);
            if(!await AcquireCommandKeyAsync(tx.GetDbTransaction(),"FulfillmentDestination",company,keyBytes,ct)) return new(SqlPlanStatus.InProgress);
            stage = "ReadOutcome";
            var existing=await db.DestinationRequests.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==owner && x.KeyHash==hash,ct);
            if(existing is not null) {
                if(!existing.KeyBytes.SequenceEqual(keyBytes) || !existing.RequestBytes.SequenceEqual(request) || !existing.Actor.SequenceEqual(Key(actor.Value)) || !existing.FulfillmentId.SequenceEqual(key)) return new(SqlPlanStatus.CorrelationConflict);
                return DestinationOutcome(existing,true,await DestinationOwnerNumberAsync(existing,ct));
            }
            stage = "ValidateAndWriteDestination";
            var header=await LoadForUpdateAsync(owner,key,ct);if(header is null)return new(SqlPlanStatus.NotFound);
            await LockSourceAsync(company,Unkey(header.SalesOrderId),ct);
            if(header.Version is not {Length:8})throw new InvalidOperationException("Invalid fulfillment version.");
            if(!StringComparer.Ordinal.Equals(Convert.ToBase64String(header.Version),version))return new(SqlPlanStatus.Stale);
            if(header.State!=0)return new(SqlPlanStatus.Rejected);
            await using(var command=tx.GetDbTransaction().Connection!.CreateCommand()) {
                command.Transaction=tx.GetDbTransaction();command.CommandText="SELECT TOP (1) 1 FROM [inventory].[StockDepartures] WITH (HOLDLOCK) WHERE [Company]=@company AND [Fulfillment]=@fulfillment";
                var cp=command.CreateParameter();cp.ParameterName="@company";cp.Value=owner;command.Parameters.Add(cp);var fp=command.CreateParameter();fp.ParameterName="@fulfillment";fp.Value=key;command.Parameters.Add(fp);
                if(await command.ExecuteScalarAsync(ct) is not null)return new(SqlPlanStatus.Rejected);
            }
            var lines=await db.PlanLines.AsNoTracking().Where(x=>x.FulfillmentId==key).OrderBy(x=>x.Position).ToArrayAsync(ct);
            var warehouses=await db.WarehouseHistory.AsNoTracking().Where(x=>x.FulfillmentId==key).OrderBy(x=>x.Position).ToArrayAsync(ct);
            var history=await db.DestinationHistory.AsNoTracking().Where(x=>x.FulfillmentId==key).OrderBy(x=>x.Position).ToArrayAsync(ct);
            var cancellation=await db.Cancellations.AsNoTracking().SingleOrDefaultAsync(x=>x.FulfillmentId==key,ct);
            var before=Restore(header,lines,warehouses,history,cancellation).Plan!;var after=before.ChangeDestination(destination,actor,at);int? position=null;
            if(after.DestinationHistory.Count>history.Length) {position=history.Length;db.DestinationHistory.Add(DestinationRow(key,after.DestinationHistory[^1],history.Length));header.DestinationContext=destination.Context.ToArray();header.Destination=destination.Address.ToArray();}
            else db.Entry(header).Property(x=>x.Destination).IsModified=true;
            await db.SaveChangesAsync(ct);var saved=await ReadInsideAsync(company,id,ct);if(!Same(after,saved.Plan) || saved.Version is null)throw new InvalidOperationException("Inconsistent destination readback.");
            var row=new FulfillmentDestinationRequestRow {Company=owner,KeyHash=hash,KeyBytes=keyBytes,Actor=Key(actor.Value),FulfillmentId=key,RequestBytes=request,ResultVersion=Convert.FromBase64String(saved.Version),PreviousContext=before.Destination?.Context.ToArray(),PreviousAddress=before.Destination?.Address.ToArray(),CurrentContext=destination.Context.ToArray(),CurrentAddress=destination.Address.ToArray(),HistoryPosition=position,RecordedAt=at};
            stage = "PersistOriginalOutcome";
            db.DestinationRequests.Add(row);await db.SaveChangesAsync(ct);var outcome=DestinationOutcome(row,false,saved.Plan!.BusinessNumber.Value);
            stage = "Commit";committing=true;await tx.CommitAsync(ct);return outcome;
        } catch(DbUpdateConcurrencyException) when(!committing) {return new(SqlPlanStatus.Stale);} catch(OperationCanceledException) when(!committing) {throw;}
        catch(Exception error) { LogCommandFailure("DestinationSubmit",stage,error); return new(committing?SqlPlanStatus.UnknownOutcome:SqlPlanStatus.TechnicalFailure); }
        finally {db.ChangeTracker.Clear();}
    }
    public async Task<SqlPlanResult> ChangeDestinationAsync(CompanyId company,FulfillmentId id,string version,FulfillmentDestination destination,ActorId actor,DateTimeOffset at,CancellationToken ct=default)
    {
        EnsureClean(); var committing=false;
        try
        {
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            var key=Key(id.Value); var owner=Key(company.Value);
            var header=await LoadForUpdateAsync(owner,key,ct);
            if(header is null) return new(SqlPlanStatus.NotFound);
            await LockSourceAsync(company,Unkey(header.SalesOrderId),ct);
            if(header.Version is not {Length:8}) throw new InvalidOperationException("Invalid fulfillment version.");
            if(!StringComparer.Ordinal.Equals(Convert.ToBase64String(header.Version),version)) return new(SqlPlanStatus.Stale);
            if(header.State!=0) return new(SqlPlanStatus.Rejected);
            // The Fulfillment state and immutable Inventory facts must agree.
            // Hold the Inventory range through commit under serializable isolation.
            await using(var command=tx.GetDbTransaction().Connection!.CreateCommand())
            {
                command.Transaction=tx.GetDbTransaction();
                command.CommandText="SELECT TOP (1) 1 FROM [inventory].[StockDepartures] WITH (HOLDLOCK) WHERE [Company]=@company AND [Fulfillment]=@fulfillment";
                var companyParameter=command.CreateParameter(); companyParameter.ParameterName="@company"; companyParameter.Value=owner; command.Parameters.Add(companyParameter);
                var fulfillmentParameter=command.CreateParameter(); fulfillmentParameter.ParameterName="@fulfillment"; fulfillmentParameter.Value=key; command.Parameters.Add(fulfillmentParameter);
                if(await command.ExecuteScalarAsync(ct) is not null) return new(SqlPlanStatus.Rejected);
            }
            var lines=await db.PlanLines.AsNoTracking().Where(x=>x.FulfillmentId==key).OrderBy(x=>x.Position).ToArrayAsync(ct);
            var warehouses=await db.WarehouseHistory.AsNoTracking().Where(x=>x.FulfillmentId==key).OrderBy(x=>x.Position).ToArrayAsync(ct);
            var history=await db.DestinationHistory.AsNoTracking().Where(x=>x.FulfillmentId==key).OrderBy(x=>x.Position).ToArrayAsync(ct);
            var cancellation=await db.Cancellations.AsNoTracking().SingleOrDefaultAsync(x=>x.FulfillmentId==key,ct);
            var before=Restore(header,lines,warehouses,history,cancellation).Plan!;
            var after=before.ChangeDestination(destination,actor,at);
            if(after.DestinationHistory.Count>history.Length)
            {
                db.DestinationHistory.Add(DestinationRow(key,after.DestinationHistory[^1],history.Length));
                header.DestinationContext=destination.Context.ToArray(); header.Destination=destination.Address.ToArray();
            }
            else db.Entry(header).Property(x=>x.Destination).IsModified=true;
            await db.SaveChangesAsync(ct);
            var saved=await ReadInsideAsync(company,id,ct);
            if(!Same(after,saved.Plan)) throw new InvalidOperationException("Inconsistent destination readback.");
            committing=true; await tx.CommitAsync(ct); return saved;
        }
        catch(DbUpdateConcurrencyException) when(!committing) { return new(SqlPlanStatus.Stale); }
        catch(OperationCanceledException) when(!committing) { throw; }
        catch(Exception) { return new(committing?SqlPlanStatus.UnknownOutcome:SqlPlanStatus.TechnicalFailure); }
        finally { db.ChangeTracker.Clear(); }
    }
    private async Task LockSourceAsync(CompanyId company,string source,CancellationToken ct)
    {
        var owner=Key(company.Value); var id=Key(source);
        var row=await db.SourceLocks.FromSqlInterpolated($"SELECT * FROM [fulfillment].[PlanningSourceLocks] WITH (UPDLOCK,HOLDLOCK) WHERE [Company] = {owner} AND [SalesOrderId] = {id}").SingleOrDefaultAsync(ct);
        if(row is null) db.SourceLocks.Add(new() { Company=owner,SalesOrderId=id,Revision=1 });
        else row.Revision=checked(row.Revision+1);
        await db.SaveChangesAsync(ct);
    }
    public Task LockSourceForActionAsync(DbTransaction transaction,CompanyId company,string source,CancellationToken ct)
    {
        if(db.Database.CurrentTransaction?.GetDbTransaction()!=transaction || transaction.Connection!=db.Database.GetDbConnection() || transaction.IsolationLevel!=IsolationLevel.Serializable) throw new InvalidOperationException("The shared serializable Fulfillment transaction is required.");
        return LockSourceAsync(company,source,ct);
    }
    private Task<FulfillmentPlanRow?> LoadForUpdateAsync(byte[] company,byte[] id,CancellationToken ct)=>
        db.Plans.FromSqlInterpolated($"SELECT * FROM [fulfillment].[Fulfillments] WITH (UPDLOCK,HOLDLOCK) WHERE [Company] = {company} AND [Id] = {id}").SingleOrDefaultAsync(ct);
    private async Task<SqlPlanResult> ReadInsideAsync(CompanyId company,FulfillmentId id,CancellationToken ct)
    {
        var owner=Key(company.Value); var key=Key(id.Value);
        var header=await db.Plans.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==owner && x.Id==key,ct);
        if(header is null) return new(SqlPlanStatus.NotFound);
        var lines=await db.PlanLines.AsNoTracking().Where(x=>x.FulfillmentId==key).OrderBy(x=>x.Position).ToArrayAsync(ct);
        var history=await db.WarehouseHistory.AsNoTracking().Where(x=>x.FulfillmentId==key).OrderBy(x=>x.Position).ToArrayAsync(ct);
        var destinations=await db.DestinationHistory.AsNoTracking().Where(x=>x.FulfillmentId==key).OrderBy(x=>x.Position).ToArrayAsync(ct);
        var cancellation=await db.Cancellations.AsNoTracking().SingleOrDefaultAsync(x=>x.FulfillmentId==key,ct);
        var delivery=await db.Deliveries.AsNoTracking().SingleOrDefaultAsync(x=>x.FulfillmentId==key,ct);
        if(delivery is not null && !delivery.Company.SequenceEqual(owner)) throw new InvalidOperationException("Invalid delivery company.");
        if(delivery is not null && await ReadDeliveryInsideAsync(company,id.Value,0,ct) is null) throw new InvalidOperationException("Delivery history is unavailable.");
        return Restore(header,lines,history,destinations,cancellation,delivery is not null);
    }
    public Task<SqlPlanResult> ReadInTransactionAsync(DbTransaction transaction,CompanyId company,FulfillmentId id,CancellationToken ct)
    {
        if(db.Database.CurrentTransaction?.GetDbTransaction()!=transaction || transaction.Connection!=db.Database.GetDbConnection() || transaction.IsolationLevel!=IsolationLevel.Serializable) throw new InvalidOperationException("The shared Fulfillment serializable transaction is required.");
        return ReadInsideAsync(company,id,ct);
    }
    internal static SqlPlanResult Restore(FulfillmentPlanRow header,FulfillmentPlanLineRow[] rows,FulfillmentWarehouseHistoryRow[]? history=null,FulfillmentDestinationHistoryRow[]? destinations=null,FulfillmentCancellationRow? cancellation=null,bool hasDelivery=false)
    {
        history ??= [];
        destinations ??= [];
        if(header.State is not (0 or 1 or 2 or 3) || (header.State==2)!=hasDelivery || (header.State is 0 or 1 or 2 && cancellation is not null) || (header.State==3 && (cancellation is null || !cancellation.FulfillmentId.SequenceEqual(header.Id))) || header.Version is not {Length:8} || header.NumberKeyHash is not {Length:32} || rows.Where((x,i)=>x.Position!=i || !x.FulfillmentId.SequenceEqual(header.Id)).Any() || history.Where((x,i)=>x.Position!=i || !x.FulfillmentId.SequenceEqual(header.Id)).Any() || destinations.Where((x,i)=>x.Position!=i || !x.FulfillmentId.SequenceEqual(header.Id)).Any())
            throw new InvalidOperationException("Unsupported or invalid persisted fulfillment.");
        static FulfillmentDestination? Destination(byte[]? context,byte[]? address)=>context is null && address is null ? null : context is not null && address is not null ? new(context,address) : throw new InvalidOperationException("Incomplete destination storage.");
        var plan=PlannedFulfillment.Restore(new(Unkey(header.Id)),new(header.Number),new(Unkey(header.Company)),Unkey(header.SalesOrderId),Unkey(header.WarehouseId),
            rows.Select(x=>new FulfillmentAllocation(new(Unkey(x.Id)),Unkey(x.SalesLineId),new(Decimal(x.QuantityBits),new(Unkey(x.Uom))))),history.Select(x=>new WarehouseChange(Unkey(x.Previous),Unkey(x.Current),new(Unkey(x.Actor)),x.At)),cancellation is null?null:new(new(Unkey(cancellation.Actor)),cancellation.At,cancellation.Reason),
            Destination(header.DestinationContext,header.Destination),destinations.Select(x=>new DestinationChange(Destination(x.PreviousContext,x.PreviousAddress),Destination(x.CurrentContext,x.CurrentAddress)!,new(Unkey(x.Actor)),x.At)));
        var state=header.State switch { 0=>FulfillmentStoredState.Planned,1=>FulfillmentStoredState.InProgress,2=>FulfillmentStoredState.Completed,3=>FulfillmentStoredState.Cancelled,_=>throw new InvalidOperationException() };
        return new(SqlPlanStatus.Success,plan,Convert.ToBase64String(header.Version),state);
    }
    private static bool Same(PlannedFulfillment a,PlannedFulfillment? b)=>b is not null && a.Id==b.Id && a.Company==b.Company && a.BusinessNumber==b.BusinessNumber && a.SalesOrderId==b.SalesOrderId && a.WarehouseId==b.WarehouseId && a.Lines.SequenceEqual(b.Lines) && a.Cancellation==b.Cancellation && a.WarehouseHistory.SequenceEqual(b.WarehouseHistory) && Equals(a.Destination,b.Destination) && a.DestinationHistory.SequenceEqual(b.DestinationHistory);
    private void EnsureClean() { if(db.Database.CurrentTransaction is not null || db.ChangeTracker.Entries().Any()) throw new InvalidOperationException("An empty Fulfillment context is required."); }
    private static FulfillmentPlanLineRow Row(byte[] id,FulfillmentAllocation line,int position)=>new() { FulfillmentId=id,Id=Key(line.Id.Value),Position=position,SalesLineId=Key(line.SalesOrderLineId),QuantityBits=Bytes(line.Quantity.Amount),Uom=Key(line.Quantity.Uom.Value) };
    private static FulfillmentDestinationHistoryRow DestinationRow(byte[] id,DestinationChange fact,int position)=>new() { FulfillmentId=id,Position=position,
        PreviousContext=fact.Previous?.Context.ToArray(),PreviousAddress=fact.Previous?.Address.ToArray(),CurrentContext=fact.Current.Context.ToArray(),CurrentAddress=fact.Current.Address.ToArray(),Actor=Key(fact.Actor.Value),At=fact.At };
    private static byte[] Key(string value)=>InternalIdentityKeyV1.Encode(value);
    private static string Unkey(byte[] value)=>InternalIdentityKeyV1.Decode(value);
    private static byte[] Bytes(decimal value) { using var s=new MemoryStream(); using var w=new BinaryWriter(s); foreach(var part in decimal.GetBits(value)) w.Write(part); return s.ToArray(); }
    private static decimal Decimal(byte[] value) { if(value.Length!=16) throw new InvalidOperationException("Invalid quantity."); using var r=new BinaryReader(new MemoryStream(value)); return new([r.ReadInt32(),r.ReadInt32(),r.ReadInt32(),r.ReadInt32()]); }
}
