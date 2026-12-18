using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Foundation.Contracts;
using Hamgam.Inventory.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;

namespace Hamgam.Inventory.Persistence;

public enum SqlDepartureStatus { Success, NotFound, Rejected, Conflict, TechnicalFailure, UnknownOutcome, ReservationConflict }
public sealed record SqlDepartureResult(SqlDepartureStatus Status,StockDeparture? Departure=null);
public sealed record InventoryDepartureDecision(StockDeparture Departure,Quantity Allocated);
public sealed record VersionedOnHand(Quantity Quantity,string Version);
public sealed record InventoryReservationBalance(string Id,string Fulfillment,string Line,Quantity Remaining);
public sealed record InventoryReservationRelease(string Id,Quantity Quantity);
public sealed record InventoryStockSituation(Quantity OnHand,Quantity ActiveReserved,Quantity Reservable,IReadOnlyList<InventoryReservationView> Reservations);
public sealed record InventoryReservationEvent(bool IsConsumption,string? DepartureId,Quantity Quantity,ActorId Actor,DateTimeOffset At);
public sealed record InventoryReservationView(string Id,CompanyId Company,string Fulfillment,string Line,string Warehouse,string Good,Quantity Original,Quantity Remaining,ActorId CreatedBy,DateTimeOffset CreatedAt,string Version,IReadOnlyList<InventoryReservationEvent> History)
{
    public Quantity Consumed => new(History.Where(x=>x.IsConsumption).Sum(x=>x.Quantity.Amount),Original.Uom);
    public Quantity Released => new(History.Where(x=>!x.IsConsumption).Sum(x=>x.Quantity.Amount),Original.Uom);
}

// Not registered: replay, reservation consumption and Fulfillment lifecycle must
// be coordinated by their owners in the supplied transaction before activation.
public sealed class SqlStockDepartureStore(InventoryDbContext db, ILogger<SqlStockDepartureStore>? logger = null)
{
    public async Task<SqlDepartureResult> ExecuteAsync(CompanyId company,string warehouse,string fulfillment,string line,
        Func<DbTransaction,CancellationToken,Task<bool>> begin,
        Func<DbTransaction,CancellationToken,Task<string?>> resolveGood,
        Func<DbTransaction,Quantity,Quantity,IReadOnlyList<InventoryReservationBalance>,CancellationToken,Task<InventoryDepartureDecision?>> decide,
        Func<DbTransaction,StockDeparture,CancellationToken,Task> complete,CancellationToken ct=default)
    {
        if(db.Database.CurrentTransaction is not null || db.ChangeTracker.Entries().Any()) throw new InvalidOperationException("An empty Inventory context is required.");
        var committing=false;
        var stage="OpenTransaction";
        try
        {
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct); var sql=tx.GetDbTransaction();
            stage="CheckCommandKey";
            if(!await begin(sql,ct)) return new(SqlDepartureStatus.Rejected);
            stage="LoadOwnerFacts";
            var good=await resolveGood(sql,ct);
            if(string.IsNullOrWhiteSpace(good)) return new(SqlDepartureStatus.NotFound);
            var owner=Key(company.Value); var wh=Key(warehouse); var product=Key(good); var fulfillmentKey=Key(fulfillment); var lineKey=Key(line);
            var stock=await db.OnHand.FromSqlInterpolated($"SELECT * FROM [inventory].[OnHand] WITH (UPDLOCK,HOLDLOCK) WHERE [Company] = {owner} AND [Warehouse] = {wh} AND [Good] = {product}").SingleOrDefaultAsync(ct);
            if(stock is null) return new(SqlDepartureStatus.NotFound);
            var unit=new UomId(Unkey(stock.Uom)); var onHand=new Quantity(Decimal(stock.AmountBits),unit);
            if(onHand.Amount<0 || stock.Version is not {Length:8}) throw new InvalidOperationException("Invalid on-hand record.");
            var existing=await db.Departures.AsNoTracking().Where(x=>x.Company==owner && x.Fulfillment==fulfillmentKey && x.Line==lineKey).ToArrayAsync(ct);
            if(existing.Any(x=>!x.Uom.SequenceEqual(stock.Uom) || !x.Good.SequenceEqual(product) || !x.Warehouse.SequenceEqual(wh) || Decimal(x.AmountBits)<=0)) throw new InvalidOperationException("Inconsistent departure history.");
            var departed=new Quantity(existing.Sum(x=>Decimal(x.AmountBits)),unit);
            var reservations=await db.Reservations.Where(x=>x.Company==owner && x.Warehouse==wh && x.Good==product).ToArrayAsync(ct);
            var active=new List<(InventoryReservationRow Row,decimal Remaining,int Next)>();
            foreach(var reservation in reservations)
            {
                if(!reservation.Uom.SequenceEqual(stock.Uom) || reservation.Version is not {Length:8}) throw new InvalidOperationException("Invalid reservation scope.");
                var events=await db.ReservationFacts.AsNoTracking().Where(x=>x.ReservationId==reservation.Id).OrderBy(x=>x.Sequence).ToArrayAsync(ct);
                var remaining=ReservationRemaining(Decimal(reservation.OriginalBits),events);
                await ValidateReservationFactsAsync(reservation,events,ct);
                if(remaining>0) active.Add((reservation,remaining,events.Length));
            }
            if(active.Sum(x=>x.Remaining)>onHand.Amount) throw new InvalidOperationException("Reservations exceed on-hand.");
            var applicable=active.Where(x=>x.Row.Fulfillment.SequenceEqual(fulfillmentKey) && x.Row.Line.SequenceEqual(lineKey))
                .Select(x=>new InventoryReservationBalance(Unkey(x.Row.Id),Unkey(x.Row.Fulfillment),Unkey(x.Row.Line),new(x.Remaining,unit))).ToArray();
            var outcome=await decide(sql,onHand,departed,applicable,ct);
            if(outcome is null) return new(SqlDepartureStatus.Rejected);
            var fact=outcome.Departure;
            if(fact.Company!=company || fact.FulfillmentId!=fulfillment || fact.LineId!=line || fact.GoodId!=good || fact.WarehouseId!=warehouse) throw new InvalidOperationException("Invalid departure scope.");
            var amounts=DepartureAmounts.Calculate(outcome.Allocated,departed,onHand,fact.Quantity);
            var consumed=fact.Consumption.Sum(x=>x.Quantity.Amount);
            if(active.Sum(x=>x.Remaining)-consumed>amounts.RemainingOnHand.Amount ||
                applicable.Sum(x=>x.Remaining.Amount)-consumed>amounts.RemainingUndeparted.Amount)
                return new(SqlDepartureStatus.ReservationConflict);
            stage="SaveDepartureAndReceipt";
            foreach(var mapping in fact.Consumption)
            {
                var selected=active.SingleOrDefault(x=>StringComparer.Ordinal.Equals(Unkey(x.Row.Id),mapping.ReservationId));
                if(selected.Row is null || !selected.Row.Fulfillment.SequenceEqual(fulfillmentKey) || !selected.Row.Line.SequenceEqual(lineKey) || mapping.Quantity.Uom!=unit || mapping.Quantity.Amount>selected.Remaining)
                    throw new InvalidOperationException("Reservation consumption is invalid.");
                selected.Row.Revision=checked(selected.Row.Revision+1);
                db.ReservationFacts.Add(new() { ReservationId=selected.Row.Id,Sequence=selected.Next,Kind=1,DepartureId=Key(fact.Id.Value),AmountBits=Bytes(mapping.Quantity.Amount),Actor=Key(fact.Actor.Value),At=fact.OccurredAt });
            }
            stock.AmountBits=Bytes(amounts.RemainingOnHand.Amount);
            var id=Key(fact.Id.Value);
            db.Departures.Add(new() { Id=id,Company=owner,Fulfillment=fulfillmentKey,Line=lineKey,Good=product,Warehouse=wh,Uom=Key(fact.Quantity.Uom.Value),AmountBits=Bytes(fact.Quantity.Amount),Actor=Key(fact.Actor.Value),OccurredAt=fact.OccurredAt });
            db.Consumptions.AddRange(fact.Consumption.Select((x,i)=>new InventoryConsumptionRow { DepartureId=id,Position=i,Reservation=Key(x.ReservationId),AmountBits=Bytes(x.Quantity.Amount),Uom=Key(x.Quantity.Uom.Value) }));
            await db.SaveChangesAsync(ct);
            var saved=await ReadInsideAsync(company,fact.Id,ct);
            if(!Same(fact,saved)) throw new InvalidOperationException("Inconsistent departure readback.");
            await complete(sql,saved!,ct); await db.SaveChangesAsync(ct);
            committing=true; stage="Commit"; await tx.CommitAsync(ct); return new(SqlDepartureStatus.Success,saved);
        }
        catch(DbUpdateConcurrencyException) when(!committing) { return new(SqlDepartureStatus.Conflict); }
        catch(OperationCanceledException) when(!committing) { throw; }
        catch(Exception error)
        {
            logger?.LogWarning("Stock departure unavailable at {Stage}; TraceId={TraceId}, ExceptionType={ExceptionType}, SqlErrorNumber={SqlErrorNumber}",
                stage, Activity.Current?.TraceId.ToString(), error.GetType().Name, (error as SqlException ?? error.InnerException as SqlException)?.Number);
            return new(committing?SqlDepartureStatus.UnknownOutcome:SqlDepartureStatus.TechnicalFailure);
        }
        finally { db.ChangeTracker.Clear(); }
    }
    public async Task<StockDeparture?> FindAsync(CompanyId company,StockDepartureId id,CancellationToken ct=default)
    {
        if(db.Database.CurrentTransaction is not null || db.ChangeTracker.Entries().Any()) throw new InvalidOperationException("An empty Inventory context is required.");
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var result=await ReadInsideAsync(company,id,ct); await tx.CommitAsync(ct); return result;
    }
    // Inventory owner operation: caller must enlist this context in the shared
    // serializable transaction and atomically commit the Fulfillment cancellation.
    // The caller must hold the authoritative Fulfillment and Product facts valid
    // through commit, including the supplied line's current undeparted quantity.
    public async Task<InventoryReservationView> CreateReservationAsync(DbTransaction transaction,CompanyId company,string id,string fulfillment,string line,string warehouse,string good,Quantity quantity,Quantity undeparted,ActorId actor,DateTimeOffset at,CancellationToken ct=default)
    {
        if(db.Database.CurrentTransaction?.GetDbTransaction()!=transaction || transaction.Connection!=db.Database.GetDbConnection() || transaction.IsolationLevel!=IsolationLevel.Serializable)
            throw new InvalidOperationException("The shared Inventory serializable transaction is required.");
        ArgumentNullException.ThrowIfNull(quantity); ArgumentNullException.ThrowIfNull(undeparted); ArgumentNullException.ThrowIfNull(actor);
        if(quantity.Amount<=0 || undeparted.Amount<0 || quantity.Uom!=undeparted.Uom) throw new InvalidOperationException("Invalid reservation quantity.");
        var owner=Key(company.Value); var stockWarehouse=Key(warehouse); var product=Key(good); var target=Key(fulfillment); var lineKey=Key(line);
        var stock=await db.OnHand.FromSqlInterpolated($"SELECT * FROM [inventory].[OnHand] WITH (UPDLOCK,HOLDLOCK) WHERE [Company] = {owner} AND [Warehouse] = {stockWarehouse} AND [Good] = {product}").SingleOrDefaultAsync(ct);
        if(stock is null || stock.Version is not {Length:8} || !stock.Uom.SequenceEqual(Key(quantity.Uom.Value))) throw new InvalidOperationException("Authoritative on-hand is unavailable.");
        var onHand=Decimal(stock.AmountBits); if(onHand<0) throw new InvalidOperationException("Invalid on-hand quantity.");
        var rows=await db.Reservations.Where(x=>x.Company==owner && ((x.Warehouse==stockWarehouse && x.Good==product) || x.Fulfillment==target)).ToArrayAsync(ct);
        decimal stockActive=0, lineActive=0;
        foreach(var row in rows)
        {
            if(row.Version is not {Length:8}) throw new InvalidOperationException("Invalid reservation version.");
            var facts=await db.ReservationFacts.AsNoTracking().Where(x=>x.ReservationId==row.Id).OrderBy(x=>x.Sequence).ToArrayAsync(ct);
            var remaining=ReservationRemaining(Decimal(row.OriginalBits),facts); await ValidateReservationFactsAsync(row,facts,ct);
            if(remaining==0) continue;
            if(row.Fulfillment.SequenceEqual(target) && !row.Warehouse.SequenceEqual(stockWarehouse)) throw new InvalidOperationException("Fulfillment has an active reservation in another warehouse.");
            if(row.Warehouse.SequenceEqual(stockWarehouse) && row.Good.SequenceEqual(product))
            {
                if(!row.Uom.SequenceEqual(stock.Uom)) throw new InvalidOperationException("Reservation unit mismatch.");
                stockActive+=remaining;
            }
            if(row.Fulfillment.SequenceEqual(target) && row.Line.SequenceEqual(lineKey))
            {
                if(!row.Good.SequenceEqual(product) || !row.Uom.SequenceEqual(stock.Uom)) throw new InvalidOperationException("Reservation line mismatch.");
                lineActive+=remaining;
            }
        }
        if(stockActive>onHand || quantity.Amount>onHand-stockActive || lineActive>undeparted.Amount || quantity.Amount>undeparted.Amount-lineActive)
            throw new InvalidOperationException("Insufficient stock or Fulfillment capacity for reservation.");
        var rowToAdd=new InventoryReservationRow { Id=Key(id),Company=owner,Fulfillment=target,Line=lineKey,Warehouse=stockWarehouse,Good=product,Uom=Key(quantity.Uom.Value),OriginalBits=Bytes(quantity.Amount),CreatedBy=Key(actor.Value),CreatedAt=at };
        db.Reservations.Add(rowToAdd); await db.SaveChangesAsync(ct);
        if(rowToAdd.Version is not {Length:8}) throw new InvalidOperationException("Reservation version is unavailable.");
        return new(id,company,fulfillment,line,warehouse,good,quantity,quantity,actor,at,Convert.ToBase64String(rowToAdd.Version),Array.Empty<InventoryReservationEvent>());
    }

    // The application coordinator owns authorization, replay and the transaction.
    // A release is an immutable quantity fact; it never changes on-hand stock.
    public async Task<InventoryReservationView> ReleaseReservationAsync(DbTransaction transaction,CompanyId company,string id,string expectedVersion,Quantity quantity,ActorId actor,DateTimeOffset at,CancellationToken ct=default)
    {
        if(db.Database.CurrentTransaction?.GetDbTransaction()!=transaction || transaction.Connection!=db.Database.GetDbConnection() || transaction.IsolationLevel!=IsolationLevel.Serializable)
            throw new InvalidOperationException("The shared Inventory serializable transaction is required.");
        ArgumentNullException.ThrowIfNull(company); ArgumentNullException.ThrowIfNull(quantity); ArgumentNullException.ThrowIfNull(actor);
        if(quantity.Amount<=0 || at==default || string.IsNullOrWhiteSpace(expectedVersion)) throw new InvalidOperationException("Invalid reservation release.");
        byte[] version;
        try { version=Convert.FromBase64String(expectedVersion); }
        catch(FormatException) { throw new InvalidOperationException("Invalid reservation version."); }
        if(version.Length!=8 || Convert.ToBase64String(version)!=expectedVersion) throw new InvalidOperationException("Invalid reservation version.");
        var owner=Key(company.Value); var key=Key(id);
        var row=await db.Reservations.FromSqlInterpolated($"SELECT * FROM [inventory].[Reservations] WITH (UPDLOCK,HOLDLOCK) WHERE [Company] = {owner} AND [Id] = {key}").SingleOrDefaultAsync(ct);
        if(row is null) throw new InvalidOperationException("Reservation not found.");
        if(row.Version is not {Length:8} || !row.Version.SequenceEqual(version)) throw new DbUpdateConcurrencyException("Reservation version changed.");
        var facts=await db.ReservationFacts.AsNoTracking().Where(x=>x.ReservationId==key).OrderBy(x=>x.Sequence).ToArrayAsync(ct);
        var original=Decimal(row.OriginalBits); var remaining=ReservationRemaining(original,facts);
        await ValidateReservationFactsAsync(row,facts,ct);
        var unit=new UomId(Unkey(row.Uom));
        if(quantity.Uom!=unit || quantity.Amount>remaining) throw new InvalidOperationException("Release exceeds the active reservation or has an incompatible unit.");
        db.ReservationFacts.Add(new() { ReservationId=row.Id,Sequence=facts.Length,Kind=2,AmountBits=Bytes(quantity.Amount),Actor=Key(actor.Value),At=at });
        row.Revision=checked(row.Revision+1);
        await db.SaveChangesAsync(ct);
        if(row.Version is not {Length:8}) throw new InvalidOperationException("Reservation version is unavailable.");
        var history=facts.Select(x=>new InventoryReservationEvent(x.Kind==1,x.DepartureId is null?null:Unkey(x.DepartureId),new(Decimal(x.AmountBits),unit),new(Unkey(x.Actor)),x.At)).ToList();
        history.Add(new(false,null,quantity,actor,at));
        return new(id,company,Unkey(row.Fulfillment),Unkey(row.Line),Unkey(row.Warehouse),Unkey(row.Good),new(original,unit),new(remaining-quantity.Amount,unit),new(Unkey(row.CreatedBy)),row.CreatedAt,Convert.ToBase64String(row.Version),history.AsReadOnly());
    }

    public async Task<IReadOnlyList<InventoryReservationRelease>> ReleaseForCancellationAsync(DbTransaction transaction,CompanyId company,string fulfillment,ActorId actor,DateTimeOffset at,CancellationToken ct=default)
    {
        if(db.Database.CurrentTransaction?.GetDbTransaction()!=transaction || transaction.Connection!=db.Database.GetDbConnection() || transaction.IsolationLevel!=IsolationLevel.Serializable)
            throw new InvalidOperationException("The shared Inventory serializable transaction is required.");
        var owner=Key(company.Value); var target=Key(fulfillment);
        var rows=await db.Reservations.Where(x=>x.Company==owner && x.Fulfillment==target).ToArrayAsync(ct);
        var releases=new List<InventoryReservationRelease>();
        foreach(var row in rows)
        {
            if(row.Version is not {Length:8}) throw new InvalidOperationException("Invalid reservation version.");
            var events=await db.ReservationFacts.AsNoTracking().Where(x=>x.ReservationId==row.Id).OrderBy(x=>x.Sequence).ToArrayAsync(ct);
            var remaining=ReservationRemaining(Decimal(row.OriginalBits),events);
            await ValidateReservationFactsAsync(row,events,ct);
            if(remaining==0) continue;
            var amount=new Quantity(remaining,new UomId(Unkey(row.Uom)));
            db.ReservationFacts.Add(new() { ReservationId=row.Id,Sequence=events.Length,Kind=2,AmountBits=Bytes(remaining),Actor=Key(actor.Value),At=at });
            row.Revision=checked(row.Revision+1);
            releases.Add(new(Unkey(row.Id),amount));
        }
        await db.SaveChangesAsync(ct);
        return releases.AsReadOnly();
    }
    public async Task<VersionedOnHand?> ReadOnHandAsync(CompanyId company,string warehouse,string good,CancellationToken ct=default)
    {
        if(db.Database.CurrentTransaction is not null || db.ChangeTracker.Entries().Any()) throw new InvalidOperationException("An empty Inventory context is required.");
        var owner=Key(company.Value); var wh=Key(warehouse); var product=Key(good);
        var row=await db.OnHand.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==owner && x.Warehouse==wh && x.Good==product,ct);
        if(row is null) return null;
        var amount=Decimal(row.AmountBits);
        if(amount<0 || row.Version is not {Length:8}) throw new InvalidOperationException("Invalid on-hand record.");
        return new(new(amount,new(Unkey(row.Uom))),Convert.ToBase64String(row.Version));
    }
    public async Task<InventoryReservationView?> ReadReservationAsync(CompanyId company,string id,CancellationToken ct=default)
    {
        if(db.Database.CurrentTransaction is not null || db.ChangeTracker.Entries().Any()) throw new InvalidOperationException("An empty Inventory context is required.");
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var owner=Key(company.Value); var key=Key(id);
        var row=await db.Reservations.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==owner && x.Id==key,ct);
        if(row is null) return null;
        var facts=await db.ReservationFacts.AsNoTracking().Where(x=>x.ReservationId==key).OrderBy(x=>x.Sequence).ToArrayAsync(ct);
        var amount=Decimal(row.OriginalBits); var unit=new UomId(Unkey(row.Uom));
        if(row.Version is not {Length:8}) throw new InvalidOperationException("Invalid reservation version.");
        var remaining=ReservationRemaining(amount,facts);
        await ValidateReservationFactsAsync(row,facts,ct);
        var history=facts.Select(x=>new InventoryReservationEvent(x.Kind==1,x.DepartureId is null?null:Unkey(x.DepartureId),new(Decimal(x.AmountBits),unit),new(Unkey(x.Actor)),x.At)).ToArray();
        var result=new InventoryReservationView(id,company,Unkey(row.Fulfillment),Unkey(row.Line),Unkey(row.Warehouse),Unkey(row.Good),new(amount,unit),new(remaining,unit),new(Unkey(row.CreatedBy)),row.CreatedAt,Convert.ToBase64String(row.Version),Array.AsReadOnly(history));
        await tx.CommitAsync(ct); return result;
    }
    public async Task<InventoryStockSituation?> ReadStockSituationAsync(CompanyId company,string warehouse,string good,CancellationToken ct=default)
    {
        if(db.Database.CurrentTransaction is not null || db.ChangeTracker.Entries().Any()) throw new InvalidOperationException("An empty Inventory context is required.");
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var result=await ReadStockSituationAsync(tx.GetDbTransaction(),company,warehouse,good,ct);
        await tx.CommitAsync(ct); return result;
    }
    public async Task<InventoryStockSituation?> ReadStockSituationAsync(DbTransaction transaction,CompanyId company,string warehouse,string good,CancellationToken ct=default)
    {
        if(db.Database.CurrentTransaction?.GetDbTransaction()!=transaction || transaction.Connection!=db.Database.GetDbConnection() || transaction.IsolationLevel!=IsolationLevel.Serializable) throw new InvalidOperationException("The shared Inventory serializable transaction is required.");
        var owner=Key(company.Value); var wh=Key(warehouse); var product=Key(good);
        var stock=await db.OnHand.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==owner && x.Warehouse==wh && x.Good==product,ct);
        if(stock is null) return null;
        var unit=new UomId(Unkey(stock.Uom)); var onHand=Decimal(stock.AmountBits);
        if(onHand<0 || stock.Version is not {Length:8}) throw new InvalidOperationException("Invalid on-hand record.");
        var rows=await db.Reservations.AsNoTracking().Where(x=>x.Company==owner && x.Warehouse==wh && x.Good==product).ToArrayAsync(ct);
        var views=new List<InventoryReservationView>();
        foreach(var row in rows) {
            if(!row.Uom.SequenceEqual(stock.Uom) || row.Version is not {Length:8}) throw new InvalidOperationException("Invalid reservation scope.");
            var events=await db.ReservationFacts.AsNoTracking().Where(x=>x.ReservationId==row.Id).OrderBy(x=>x.Sequence).ToArrayAsync(ct);
            var original=Decimal(row.OriginalBits); var remaining=ReservationRemaining(original,events); await ValidateReservationFactsAsync(row,events,ct);
            var history=events.Select(x=>new InventoryReservationEvent(x.Kind==1,x.DepartureId is null?null:Unkey(x.DepartureId),new(Decimal(x.AmountBits),unit),new(Unkey(x.Actor)),x.At)).ToArray();
            views.Add(new(Unkey(row.Id),company,Unkey(row.Fulfillment),Unkey(row.Line),warehouse,good,new(original,unit),new(remaining,unit),new(Unkey(row.CreatedBy)),row.CreatedAt,Convert.ToBase64String(row.Version),Array.AsReadOnly(history)));
        }
        var active=views.Sum(x=>x.Remaining.Amount);
        if(active>onHand) throw new InvalidOperationException("Reservations exceed on-hand.");
        return new(new(onHand,unit),new(active,unit),new(onHand-active,unit),views.AsReadOnly());
    }
    public async Task<IReadOnlyList<StockDeparture>> ReadLineHistoryAsync(CompanyId company,string fulfillment,string line,CancellationToken ct=default)
    {
        if(db.Database.CurrentTransaction is not null || db.ChangeTracker.Entries().Any()) throw new InvalidOperationException("An empty Inventory context is required.");
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var owner=Key(company.Value); var source=Key(fulfillment); var lineId=Key(line);
        var rows=await db.Departures.AsNoTracking().Where(x=>x.Company==owner && x.Fulfillment==source && x.Line==lineId).ToArrayAsync(ct);
        var result=new List<StockDeparture>(rows.Length);
        foreach(var row in rows.OrderBy(x=>x.OccurredAt).ThenBy(x=>Convert.ToBase64String(x.Id),StringComparer.Ordinal))
            result.Add(await ReadInsideAsync(company,new(Unkey(row.Id)),ct) ?? throw new InvalidOperationException("Departure history changed within transaction."));
        await tx.CommitAsync(ct); return result.AsReadOnly();
    }
    // The Fulfillment owner must hold its header lock before calling this method.
    // Serializable range locks protect the complete set of Inventory departure facts
    // until the shared material transaction commits or rolls back.
    public async Task<IReadOnlyList<StockDeparture>> ReadFulfillmentHistoryAsync(DbTransaction transaction,CompanyId company,string fulfillment,CancellationToken ct=default)
    {
        ArgumentNullException.ThrowIfNull(transaction);
        if(db.Database.CurrentTransaction?.GetDbTransaction()!=transaction || transaction.Connection!=db.Database.GetDbConnection() || transaction.IsolationLevel!=IsolationLevel.Serializable)
            throw new InvalidOperationException("The shared Inventory serializable transaction is required.");
        var owner=Key(company.Value); var source=Key(fulfillment);
        var rows=await db.Departures.AsNoTracking().Where(x=>x.Company==owner && x.Fulfillment==source).ToArrayAsync(ct);
        var result=new List<StockDeparture>(rows.Length);
        foreach(var row in rows.OrderBy(x=>x.OccurredAt).ThenBy(x=>Convert.ToBase64String(x.Id),StringComparer.Ordinal))
            result.Add(await ReadInsideAsync(company,new(Unkey(row.Id)),ct) ?? throw new InvalidOperationException("Departure history changed within transaction."));
        return result.AsReadOnly();
    }
    public async Task<IReadOnlyList<InventoryReservationView>> ReadFulfillmentReservationsAsync(DbTransaction transaction,CompanyId company,string fulfillment,CancellationToken ct=default)
    {
        if(db.Database.CurrentTransaction?.GetDbTransaction()!=transaction || transaction.Connection!=db.Database.GetDbConnection() || transaction.IsolationLevel!=IsolationLevel.Serializable)
            throw new InvalidOperationException("The shared Inventory serializable transaction is required.");
        var owner=Key(company.Value); var target=Key(fulfillment);
        var rows=await db.Reservations.AsNoTracking().Where(x=>x.Company==owner && x.Fulfillment==target).ToArrayAsync(ct);
        var views=new List<InventoryReservationView>();
        foreach(var row in rows) {
            if(row.Version is not {Length:8}) throw new InvalidOperationException("Invalid reservation version.");
            var events=await db.ReservationFacts.AsNoTracking().Where(x=>x.ReservationId==row.Id).OrderBy(x=>x.Sequence).ToArrayAsync(ct);
            var unit=new UomId(Unkey(row.Uom)); var original=Decimal(row.OriginalBits); var remaining=ReservationRemaining(original,events);
            await ValidateReservationFactsAsync(row,events,ct);
            var history=events.Select(x=>new InventoryReservationEvent(x.Kind==1,x.DepartureId is null?null:Unkey(x.DepartureId),new(Decimal(x.AmountBits),unit),new(Unkey(x.Actor)),x.At)).ToArray();
            views.Add(new(Unkey(row.Id),company,fulfillment,Unkey(row.Line),Unkey(row.Warehouse),Unkey(row.Good),new(original,unit),new(remaining,unit),new(Unkey(row.CreatedBy)),row.CreatedAt,Convert.ToBase64String(row.Version),Array.AsReadOnly(history)));
        }
        return views.AsReadOnly();
    }
    public async Task<StockDeparture?> ReadInsideAsync(CompanyId company,StockDepartureId id,CancellationToken ct)
    {
        if(db.Database.CurrentTransaction is null || db.Database.CurrentTransaction.GetDbTransaction().IsolationLevel!=IsolationLevel.Serializable) throw new InvalidOperationException("An enlisted serializable Inventory transaction is required.");
        var owner=Key(company.Value); var key=Key(id.Value);
        var row=await db.Departures.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==owner && x.Id==key,ct);
        if(row is null) return null;
        var mappings=await db.Consumptions.AsNoTracking().Where(x=>x.DepartureId==key).OrderBy(x=>x.Position).ToArrayAsync(ct);
        if(mappings.Where((x,i)=>x.Position!=i || !x.DepartureId.SequenceEqual(key)).Any()) throw new InvalidOperationException("Invalid consumption history.");
        return new(new(Unkey(row.Id)),new(Unkey(row.Company)),Unkey(row.Fulfillment),Unkey(row.Line),Unkey(row.Good),Unkey(row.Warehouse),
            new(Decimal(row.AmountBits),new(Unkey(row.Uom))),new(Unkey(row.Actor)),row.OccurredAt,
            mappings.Select(x=>new ReservationConsumption(Unkey(x.Reservation),new(Decimal(x.AmountBits),new(Unkey(x.Uom))))));
    }
    private async Task ValidateReservationFactsAsync(InventoryReservationRow reservation,InventoryReservationFactRow[] facts,CancellationToken ct)
    {
        var consumedIds=facts.Where(x=>x.Kind==1).Select(x=>Convert.ToBase64String(x.DepartureId!)).ToArray();
        if(consumedIds.Distinct(StringComparer.Ordinal).Count()!=consumedIds.Length) throw new InvalidOperationException("Duplicate reservation consumption.");
        foreach(var fact in facts.Where(x=>x.Kind==1))
        {
            var departureId=fact.DepartureId!;
            var departure=await db.Departures.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==departureId,ct);
            var mapping=await db.Consumptions.AsNoTracking().SingleOrDefaultAsync(x=>x.DepartureId==departureId && x.Reservation==reservation.Id,ct);
            if(departure is null || mapping is null || !departure.Company.SequenceEqual(reservation.Company) || !departure.Fulfillment.SequenceEqual(reservation.Fulfillment) ||
                !departure.Line.SequenceEqual(reservation.Line) || !departure.Warehouse.SequenceEqual(reservation.Warehouse) || !departure.Good.SequenceEqual(reservation.Good) ||
                !departure.Uom.SequenceEqual(reservation.Uom) || !mapping.Uom.SequenceEqual(reservation.Uom) || !mapping.AmountBits.SequenceEqual(fact.AmountBits) ||
                !departure.Actor.SequenceEqual(fact.Actor) || departure.OccurredAt!=fact.At) throw new InvalidOperationException("Reservation consumption provenance is inconsistent.");
        }
    }
    private static bool Same(StockDeparture a,StockDeparture? b)=>b is not null && a.Id==b.Id && a.Company==b.Company && a.FulfillmentId==b.FulfillmentId && a.LineId==b.LineId && a.GoodId==b.GoodId && a.WarehouseId==b.WarehouseId && a.Quantity==b.Quantity && a.Actor==b.Actor && a.OccurredAt==b.OccurredAt && a.Consumption.SequenceEqual(b.Consumption);
    internal static decimal ReservationRemaining(decimal original,InventoryReservationFactRow[] events)
    {
        if(original<=0 || events.Where((x,i)=>x.Sequence!=i || Decimal(x.AmountBits)<=0 || (x.Kind==1)!=(x.DepartureId is not null) || x.Kind is not (1 or 2)).Any()) throw new InvalidOperationException("Invalid reservation history.");
        var remaining=original-events.Sum(x=>Decimal(x.AmountBits));
        if(remaining<0) throw new InvalidOperationException("Reservation is over-consumed.");
        return remaining;
    }
    private static byte[] Key(string value)=>InternalIdentityKeyV1.Encode(value);
    private static string Unkey(byte[] value)=>InternalIdentityKeyV1.Decode(value);
    private static byte[] Bytes(decimal value) { using var s=new MemoryStream(); using var w=new BinaryWriter(s); foreach(var v in decimal.GetBits(value)) w.Write(v); return s.ToArray(); }
    private static decimal Decimal(byte[] value) { if(value.Length!=16) throw new InvalidOperationException("Invalid decimal."); using var r=new BinaryReader(new MemoryStream(value)); return new([r.ReadInt32(),r.ReadInt32(),r.ReadInt32(),r.ReadInt32()]); }
}
