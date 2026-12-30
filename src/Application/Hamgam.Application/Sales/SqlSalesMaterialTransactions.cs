using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Contracts;
using Hamgam.Sales.Domain;
using Hamgam.Sales.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Hamgam.Application.Sales;

public enum SalesMaterialAction { Derive, Commit }
public enum SalesMaterialReplayStatus { New, Replay, Conflict, InProgress, Unknown }
public sealed record SalesMaterialReplay(SalesMaterialReplayStatus Status, SalesOrderDraft? Order = null, SalesOrderVersion? Version = null);

// Implementations must enlist in this exact transaction, bind action/company/actor,
// target/version and key to the approved canonical request, and atomically retain
// the original outcome and version. No policy or implementation is registered.
public interface ISalesMaterialReplayStore
{
    Task<SalesMaterialReplay> BeginAsync(DbTransaction tx, SalesMaterialAction action, CompanyId company, ActorId actor, string target, string version, string key, CancellationToken ct);
    Task CompleteAsync(DbTransaction tx, SalesMaterialAction action, CompanyId company, ActorId actor, string target, string version, string key, SalesOrderDraft order, SalesOrderVersion resultVersion, CancellationToken ct);
}
// Confirms all relevant owner facts (including CP-02 for Commit) and, for Commit,
// verifies the captured Party and Product facts against those owners. The facts
// must remain valid through the same commit boundary, independently of prechecks
// and authorization. A detached or eventually consistent read is insufficient.
public interface ISalesMaterialTransactionGuard
{
    Task<bool> ValidateAsync(DbTransaction tx, SalesMaterialAction action, SalesOrderDraft order, CancellationToken ct);
}

// Sales-owned durable outcomes. Replay uses the original material snapshot,
// not the current mutable Draft or current Product/Party master records.
public sealed class SqlSalesMaterialReplayStore(SalesOrderPersistenceContext db) : ISalesMaterialReplayStore
{
    private sealed record Line(string Id,string? Source,string Product,decimal Quantity,string Uom,decimal? Price,string? Currency,int? Kind);
    private sealed record Snapshot(int Schema,string Id,string Company,string Number,string? Source,string Relationship,Line[] Lines,string? Actor,DateTimeOffset? At,int? PartyKind,string? PartyId,Line[]? Committed,decimal? Discount=null,decimal? CommittedDiscount=null);

    public async Task<SalesMaterialReplay> BeginAsync(DbTransaction tx,SalesMaterialAction action,CompanyId company,ActorId actor,string target,string version,string key,CancellationToken ct)
    {
        if(action is not SalesMaterialAction.Derive and not SalesMaterialAction.Commit) throw new ArgumentOutOfRangeException(nameof(action));
        ValidateTransaction(tx); var owner=InternalIdentityKeyV1.Encode(company.Value); var keyBytes=Encode(key); var hash=SHA256.HashData(keyBytes);
        var row=await db.MaterialRequests.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==owner && x.Action==(int)action && x.KeyHash==hash,ct);
        if(row is null) return new(SalesMaterialReplayStatus.New);
        if(!row.KeyBytes.SequenceEqual(keyBytes) || !row.RequestBytes.SequenceEqual(Encode(target,version))) return new(SalesMaterialReplayStatus.Conflict);
        // Legacy derivation outcomes do not carry the actor who submitted them.
        // New records bind the trusted actor in the same owner transaction.
        if(action==SalesMaterialAction.Derive && (row.Actor is null || !row.Actor.SequenceEqual(InternalIdentityKeyV1.Encode(actor.Value)))) return new(SalesMaterialReplayStatus.Unknown);
        try {
            if(string.IsNullOrWhiteSpace(row.ResultVersion)) return new(SalesMaterialReplayStatus.Unknown);
            var order=RestoreSnapshot(row.Outcome);
            if(order.Company!=company || (action==SalesMaterialAction.Derive && (order.Source?.Value!=target || order.Commitment is not null)) ||
               (action==SalesMaterialAction.Commit && (order.Id.Value!=target || order.Commitment is null || order.Commitment.Actor!=actor))) return new(SalesMaterialReplayStatus.Unknown);
            return new(SalesMaterialReplayStatus.Replay,order,new(row.ResultVersion));
        } catch(Exception e) when(e is JsonException or ArgumentException or InvalidOperationException or NullReferenceException) { return new(SalesMaterialReplayStatus.Unknown); }
    }
    public Task CompleteAsync(DbTransaction tx,SalesMaterialAction action,CompanyId company,ActorId actor,string target,string version,string key,SalesOrderDraft order,SalesOrderVersion resultVersion,CancellationToken ct)
    {
        if(action is not SalesMaterialAction.Derive and not SalesMaterialAction.Commit) throw new ArgumentOutOfRangeException(nameof(action));
        ValidateTransaction(tx); ct.ThrowIfCancellationRequested();
        if(order.Company!=company || string.IsNullOrWhiteSpace(resultVersion.OpaqueValue) ||
           (action==SalesMaterialAction.Derive && (order.Source?.Value!=target || order.Commitment is not null)) ||
           (action==SalesMaterialAction.Commit && (order.Id.Value!=target || order.Commitment is null || order.Commitment.Actor!=actor))) throw new InvalidOperationException("Invalid Sales replay outcome.");
        var keyBytes=Encode(key);
        db.MaterialRequests.Add(new SalesMaterialRequest { Company=InternalIdentityKeyV1.Encode(company.Value),Action=(int)action,KeyHash=SHA256.HashData(keyBytes),KeyBytes=keyBytes,
            RequestBytes=Encode(target,version),Outcome=CaptureSnapshot(order),ResultVersion=resultVersion.OpaqueValue,CommittedAt=DateTimeOffset.UtcNow,Actor=InternalIdentityKeyV1.Encode(actor.Value) });
        return Task.CompletedTask;
    }
    private void ValidateTransaction(DbTransaction tx)
    {
        if(db.Database.CurrentTransaction?.GetDbTransaction()!=tx || tx.Connection!=db.Database.GetDbConnection() || tx.Connection?.State!=ConnectionState.Open || tx.IsolationLevel!=IsolationLevel.Serializable)
            throw new InvalidOperationException("An enlisted serializable Sales transaction is required.");
    }
    internal static byte[] Encode(params string[] values)
    {
        using var stream=new MemoryStream(); using var writer=new BinaryWriter(stream); writer.Write((byte)1);
        foreach(var value in values) { ArgumentException.ThrowIfNullOrWhiteSpace(value); writer.Write(value.Length); foreach(var c in value) writer.Write((ushort)c); }
        return stream.ToArray();
    }
    private static Snapshot Capture(SalesOrderDraft order)
    {
        var commitment=order.Commitment;
        return new(1,order.Id.Value,order.Company.Value,order.BusinessNumber.Value,order.Source?.Value,order.Relationship.Value,
            order.Lines.Select(x=>new Line(x.Id.Value,x.SourceLineId?.Value,x.Product.Value,x.Quantity.Amount,x.Quantity.Uom.Value,x.Price?.Amount,x.Price?.Currency.Value,null)).ToArray(),
            commitment?.Actor.Value,commitment?.At,(int?)commitment?.Party?.Kind,commitment?.Party?.Id,
            commitment?.Lines.Select(x=>new Line(x.Id.Value,x.SourceLineId?.Value,x.Product.Value,x.Quantity.Amount,x.Quantity.Uom.Value,x.Price.Amount,x.Price.Currency.Value,(int?)x.ProductKind)).ToArray(),order.Discount,commitment?.Discount);
    }
    internal static byte[] CaptureSnapshot(SalesOrderDraft order) => JsonSerializer.SerializeToUtf8Bytes(Capture(order));
    internal static bool MatchesCoverageSnapshot(SalesOrderDraft order, byte[] hash)
    {
        var current = CaptureSnapshot(order);
        if (CryptographicOperations.FixedTimeEquals(hash, SHA256.HashData(current))) return true;
        // Commitments made before acceptance pricing used the same fields in
        // the same order, without the two optional discount properties.
        if (order.Discount is not null || order.Commitment?.Discount is not null) return false;
        using var json = JsonDocument.Parse(current);
        using var legacy = new MemoryStream();
        using (var writer = new Utf8JsonWriter(legacy))
        {
            writer.WriteStartObject();
            foreach (var property in json.RootElement.EnumerateObject())
            {
                if (property.Name is nameof(Snapshot.Discount) or nameof(Snapshot.CommittedDiscount)) continue;
                writer.WritePropertyName(property.Name);
                writer.WriteRawValue(property.Value.GetRawText());
            }
            writer.WriteEndObject();
        }
        return CryptographicOperations.FixedTimeEquals(hash, SHA256.HashData(legacy.ToArray()));
    }
    internal static SalesOrderDraft RestoreSnapshot(byte[] bytes)
    {
        var snapshot=JsonSerializer.Deserialize<Snapshot>(bytes);
        if(snapshot is null || snapshot.Schema!=1) throw new InvalidOperationException("Unsupported Sales replay snapshot.");
        return Restore(snapshot);
    }
    private static SalesOrderDraft Restore(Snapshot value)
    {
        if(value.Lines is null) throw new InvalidOperationException("Replay lines are missing.");
        var lines=value.Lines.Select(x=>new DerivedSalesOrderLine(new(x.Id),x.Source is null?null:new(x.Source),new(x.Product),new(x.Quantity,new(x.Uom)),
            x.Price is null && x.Currency is null?null:x.Price is not null && x.Currency is not null?new(x.Price.Value,new(x.Currency)):throw new InvalidOperationException("Replay price is incomplete."))).ToArray();
        var committed=value.Committed?.Select(x=>new CommittedSalesLine(new(x.Id),x.Source is null?null:new(x.Source),new(x.Product),new(x.Quantity,new(x.Uom)),
            x.Price is not null && x.Currency is not null?new(x.Price.Value,new(x.Currency)):throw new InvalidOperationException("Replay commitment price is incomplete."),
            x.Kind is null?null:(CommittedProductKind)x.Kind.Value)).ToArray();
        return SalesOrderDraft.Restore(new(value.Id),new(value.Company),new(value.Number),value.Source is null?null:new(value.Source),new(value.Relationship),lines,
            value.Actor is null?null:new(value.Actor),value.At,value.PartyKind is null || value.PartyId is null?null:new((CommittedPartyKind)value.PartyKind.Value,value.PartyId),committed,discount:value.Discount,committedDiscount:value.CommittedDiscount);
    }
}

// These implementations are intentionally unregistered until replay and owner-consistency
// bindings exist. Both the SQL mutations and the recorded outcome share one transaction.
public sealed class SqlDeriveSalesOrderTransaction(SalesOrderPersistenceContext db, SqlSalesDraftStore drafts,
    ISalesDraftNumberIssuer issuer, ISalesMaterialReplayStore replay, ISalesMaterialTransactionGuard guard) : IDerivedOrderTransaction
{
    public async ValueTask<DerivedOrderResult> ExecuteAsync(CompanyId company, ActorId actor, CustomerOrderId source, CustomerOrderVersion version, string key,
        Func<CustomerOrder, DerivedOrderAllocation, CancellationToken, ValueTask<DerivedOrderResult>> decide, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is not null || db.ChangeTracker.Entries().Any()) return new(DerivedOrderCode.TechnicalFailure);
        var committing = false;
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            var sql = tx.GetDbTransaction();
            var prior = await replay.BeginAsync(sql, SalesMaterialAction.Derive, company, actor, source.Value, version.OpaqueValue, key, ct);
            if (prior.Status != SalesMaterialReplayStatus.New) return prior.Status switch {
                SalesMaterialReplayStatus.Replay when prior.Order is not null && prior.Version is not null => new(DerivedOrderCode.Success, prior.Order, true, prior.Version),
                SalesMaterialReplayStatus.Conflict => new(DerivedOrderCode.IdempotencyConflict), SalesMaterialReplayStatus.InProgress => new(DerivedOrderCode.InProgress), _ => new(DerivedOrderCode.UnknownOutcome) };
            var sourceId = InternalIdentityKeyV1.Encode(source.Value); var companyId = InternalIdentityKeyV1.Encode(company.Value);
            var header = await db.Headers.AsNoTracking().SingleOrDefaultAsync(x => x.Id == sourceId && x.Company == companyId, ct);
            if (header is null) return new(DerivedOrderCode.NotFound);
            var sourceLines = await db.Lines.AsNoTracking().Where(x => x.OrderId == sourceId).OrderBy(x => x.Position).ToArrayAsync(ct);
            var facts = await db.Facts.AsNoTracking().Where(x => x.OrderId == sourceId).ToArrayAsync(ct);
            var current = CustomerOrderReadMaterialMapper.Restore(SqlCustomerOrderReader.RestoreMaterial(header, sourceLines, facts));
            if (!StringComparer.Ordinal.Equals(current.Version.OpaqueValue, version.OpaqueValue)) return new(DerivedOrderCode.StaleConflict);
            if (current.Order.State != CustomerOrderState.Accepted || current.Order.Lines.Count == 0) return new(DerivedOrderCode.BusinessPrecondition);
            if (await db.DraftHeaders.AnyAsync(x => x.Company == companyId && x.SourceOrder == sourceId, ct)) return new(DerivedOrderCode.DuplicateSource);
            var allocation = await issuer.ReserveAsync(sql, company, ct);
            if (allocation?.Number is null || allocation.EqualityKeyHash is not { Length: 32 }) throw new InvalidOperationException("Invalid number allocation.");
            var id = new SalesOrderId(Guid.NewGuid().ToString("N"));
            var lineIds = current.Order.Lines.ToDictionary(x => x.Id, _ => new SalesOrderLineId(Guid.NewGuid().ToString("N")));
            var decision = await decide(current.Order, new(id, allocation.Number, lineIds), ct);
            if (decision.Code != DerivedOrderCode.Success) return new(decision.Code);
            if (decision.Order is null || decision.Order.Lines.Any(x => x.SourceLineId is null || x.Price is null)) return new(DerivedOrderCode.MissingProductPrice);
            var prices = decision.Order.Lines.ToDictionary(x => x.SourceLineId!, x => x.Price!);
            var expected = SalesOrderDraft.Derive(id, company, allocation.Number, current.Order, lineIds, prices);
            if (!SalesOrderFacts.Equal(expected, decision.Order)) return new(DerivedOrderCode.TechnicalFailure);
            if (!await drafts.ValidateReferencesAsync(sql,expected,ct) || !await guard.ValidateAsync(sql, SalesMaterialAction.Derive, expected, ct)) return new(DerivedOrderCode.BusinessPrecondition);
            var orderId = InternalIdentityKeyV1.Encode(id.Value);
            db.DraftHeaders.Add(new SalesDraftHeader { Id = orderId, Company = companyId, Number = allocation.Number.Value,
                NumberKeyHash = allocation.EqualityKeyHash.ToArray(), SourceKind = 1, SourceOrder = sourceId,
                Relationship = InternalIdentityKeyV1.Encode(expected.Relationship.Value), State = 0, DiscountBits=expected.Discount is decimal discount?SqlSalesDraftStore.Bytes(discount):null });
            db.DraftLines.AddRange(expected.Lines.Select((line, position) => SqlSalesDraftStore.Row(orderId, line, position)));
            await db.SaveChangesAsync(ct);
            var saved = await drafts.ReadSavedAsync(company, id, ct);
            if (!SalesOrderFacts.Equal(expected, saved.Order) || string.IsNullOrWhiteSpace(saved.Version)) throw new InvalidOperationException("Inconsistent derived order readback.");
            var resultVersion = new SalesOrderVersion(saved.Version);
            await replay.CompleteAsync(sql, SalesMaterialAction.Derive, company, actor, source.Value, version.OpaqueValue, key, saved.Order!, resultVersion, ct);
            await db.SaveChangesAsync(ct);
            committing = true; await tx.CommitAsync(ct);
            return new(DerivedOrderCode.Success, saved.Order, false, resultVersion);
        }
        catch (DbUpdateConcurrencyException) when (!committing) { return new(DerivedOrderCode.StaleConflict); }
        catch (OperationCanceledException) when (!committing) { throw; }
        catch (Exception) { return new(committing ? DerivedOrderCode.UnknownOutcome : DerivedOrderCode.TechnicalFailure); }
        finally { db.ChangeTracker.Clear(); }
    }
}

public sealed class SqlCommitSalesOrderTransaction(SalesOrderPersistenceContext db, SqlSalesDraftStore drafts,
    ISalesMaterialReplayStore replay, ISalesMaterialTransactionGuard guard) : ICommitSalesOrderTransaction
{
    public async ValueTask<CommitSalesOrderResult> ExecuteAsync(CompanyId company, ActorId actor, SalesOrderId id, SalesOrderVersion version, string key,
        Func<SalesOrderDraft, CancellationToken, ValueTask<CommitSalesOrderResult>> decide, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is not null || db.ChangeTracker.Entries().Any()) return new(CommitSalesOrderCode.TechnicalFailure);
        var committing = false;
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            var sql = tx.GetDbTransaction();
            var prior = await replay.BeginAsync(sql, SalesMaterialAction.Commit, company, actor, id.Value, version.OpaqueValue, key, ct);
            if (prior.Status != SalesMaterialReplayStatus.New) return prior.Status switch {
                SalesMaterialReplayStatus.Replay when prior.Order is not null && prior.Version is not null => new(CommitSalesOrderCode.Success, prior.Order, true, prior.Version),
                SalesMaterialReplayStatus.Conflict => new(CommitSalesOrderCode.IdempotencyConflict), SalesMaterialReplayStatus.InProgress => new(CommitSalesOrderCode.InProgress), _ => new(CommitSalesOrderCode.UnknownOutcome) };
            var orderId = InternalIdentityKeyV1.Encode(id.Value); var companyId = InternalIdentityKeyV1.Encode(company.Value);
            var header = await db.DraftHeaders.SingleOrDefaultAsync(x => x.Id == orderId && x.Company == companyId, ct);
            if (header is null) return new(CommitSalesOrderCode.NotFound);
            var lines = await db.DraftLines.AsNoTracking().Where(x => x.OrderId == orderId).OrderBy(x => x.Position).ToArrayAsync(ct);
            var loaded = await drafts.RestoreWithFactsAsync(header, lines, ct); var before = loaded.Order!;
            await drafts.ValidateSourceAsync(before, ct);
            if (!StringComparer.Ordinal.Equals(loaded.Version, version.OpaqueValue)) return new(CommitSalesOrderCode.StaleConflict);
            if (before.Commitment is not null) return new(CommitSalesOrderCode.BusinessPrecondition);
            var decision = await decide(before, ct);
            if (decision.Code != CommitSalesOrderCode.Success) return new(decision.Code);
            var after = decision.Order; var fact = after?.Commitment;
            if (after is null || fact?.Party is null || fact.Actor != actor || after.Id != before.Id || after.Company != before.Company ||
                after.BusinessNumber != before.BusinessNumber || after.Source != before.Source || after.Relationship != before.Relationship || !after.Lines.SequenceEqual(before.Lines) || after.Discount!=before.Discount || fact.Discount!=before.Discount)
                return new(CommitSalesOrderCode.TechnicalFailure);
            if (!await drafts.ValidateReferencesAsync(sql,after,ct) || !await guard.ValidateAsync(sql, SalesMaterialAction.Commit, after, ct)) return new(CommitSalesOrderCode.BusinessPrecondition);
            header.State = 1;
            db.Commitments.Add(new SalesCommitmentRow { OrderId = orderId, Actor = InternalIdentityKeyV1.Encode(fact.Actor.Value), At = fact.At,
                PartyKind = (int)fact.Party.Kind, PartyId = InternalIdentityKeyV1.Encode(fact.Party.Id), DiscountBits=fact.Discount is decimal discount?SqlSalesDraftStore.Bytes(discount):null });
            db.CommitmentLines.AddRange(fact.Lines.Select(line => new SalesCommitmentLineRow { OrderId = orderId,
                LineId = InternalIdentityKeyV1.Encode(line.Id.Value), SourceLine = line.SourceLineId is null ? null : InternalIdentityKeyV1.Encode(line.SourceLineId.Value),
                Product = InternalIdentityKeyV1.Encode(line.Product.Value), QuantityBits = SqlSalesDraftStore.Bytes(line.Quantity.Amount),
                Uom = InternalIdentityKeyV1.Encode(line.Quantity.Uom.Value), PriceBits = SqlSalesDraftStore.Bytes(line.Price.Amount),
                Currency = line.Price.Currency.Value, ProductKind = (int)line.ProductKind! }));
            await db.SaveChangesAsync(ct);
            var saved = await drafts.ReadSavedAsync(company, id, ct);
            if (!SalesOrderFacts.Equal(after, saved.Order) || string.IsNullOrWhiteSpace(saved.Version)) throw new InvalidOperationException("Inconsistent commitment readback.");
            var resultVersion = new SalesOrderVersion(saved.Version);
            // This certificate covers only this bounded Good-only lifecycle. Any
            // future termination or finalization writer must advance the Sales
            // header version in its transaction before recording its facts.
            if (saved.Order!.Commitment!.Lines.All(x => x.ProductKind == CommittedProductKind.Good))
                db.CheckpointCoverage.Add(new SalesCheckpointCoverageRow { OrderId=orderId, Version=Convert.FromBase64String(saved.Version),
                    SnapshotHash=SHA256.HashData(SqlSalesMaterialReplayStore.CaptureSnapshot(saved.Order)) });
            await replay.CompleteAsync(sql, SalesMaterialAction.Commit, company, actor, id.Value, version.OpaqueValue, key, saved.Order!, resultVersion, ct);
            await db.SaveChangesAsync(ct);
            committing = true; await tx.CommitAsync(ct);
            return new(CommitSalesOrderCode.Success, saved.Order, false, resultVersion);
        }
        catch (DbUpdateConcurrencyException) when (!committing) { return new(CommitSalesOrderCode.StaleConflict); }
        catch (OperationCanceledException) when (!committing) { throw; }
        catch (Exception) { return new(committing ? CommitSalesOrderCode.UnknownOutcome : CommitSalesOrderCode.TechnicalFailure); }
        finally { db.ChangeTracker.Clear(); }
    }
}
