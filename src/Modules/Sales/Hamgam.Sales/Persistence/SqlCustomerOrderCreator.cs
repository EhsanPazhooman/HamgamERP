using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Contracts;
using Hamgam.Sales.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Hamgam.Sales.Persistence;

// Not registered by the host. Caller must provide trusted context and owner validation;
// this candidate is not a substitute for commit-consistent owner contracts or SQL tests.
public sealed class SqlCustomerOrderCreator(SalesOrderPersistenceContext db) : IAtomicCustomerOrderCreator
{
    // Read-only recovery: missing evidence is not proof of failure and never triggers creation.
    // Caller must establish and authorize the Company and Actor before calling this method.
    public async Task<AtomicOrderCreateResult> RecoverEmptyAsync(CompanyId company,
        CustomerRelationshipReference relationship, string key, CancellationToken ct = default)
        => await RecoverAsync(company, relationship, [], key, ct);

    // Reconstruct the original creation result from the matching request, not the
    // order's current mutable lines or relationship. This performs no writes.
    public async Task<AtomicOrderCreateResult> RecoverAsync(CompanyId company,
        CustomerRelationshipReference relationship, IReadOnlyList<CustomerOrderLine> lines, string key, CancellationToken ct = default)
        => await RecoverMatchingAsync(company,null,relationship,lines,key,ct);

    public async Task<AtomicOrderCreateResult> RecoverMatchingAsync(CompanyId company,ActorId? actor,
        CustomerRelationshipReference relationship,IReadOnlyList<CustomerOrderLine> lines,string key,CancellationToken ct=default)
    {
        ArgumentNullException.ThrowIfNull(company); ArgumentNullException.ThrowIfNull(relationship);
        ArgumentNullException.ThrowIfNull(lines); ArgumentException.ThrowIfNullOrWhiteSpace(key);
        var snapshot = ValidateLines(lines);
        var companyKey = InternalIdentityKeyV1.Encode(company.Value);
        var keyBytes = EncodeStrings(key); var hash = SHA256.HashData(keyBytes);
        var requestBytes = EncodeRequest(relationship, snapshot);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var previous = await db.Requests.AsNoTracking().SingleOrDefaultAsync(x => x.Company == companyKey && x.KeyHash == hash, ct);
        if (previous is null) return new(AtomicOrderCreateStatus.RecoveryUnavailable);
        if(actor is not null && previous.Actor is null)return new(AtomicOrderCreateStatus.LegacyRecoveryUnavailable);
        if(actor is not null && !previous.Actor!.SequenceEqual(InternalIdentityKeyV1.Encode(actor.Value)))return new(AtomicOrderCreateStatus.RecoveryUnavailable);
        if (!previous.KeyBytes.SequenceEqual(keyBytes) || !previous.RequestBytes.SequenceEqual(requestBytes))
            return new(AtomicOrderCreateStatus.Conflict);
        if(previous.OriginalVersion is not {Length:8}) return new(AtomicOrderCreateStatus.RecoveryUnavailable);
        var original = await db.Headers.AsNoTracking().SingleOrDefaultAsync(x => x.Id == previous.OrderId && x.Company == companyKey, ct);
        if (original is null) return new(AtomicOrderCreateStatus.RecoveryUnavailable);
        var replay = Construct(InternalIdentityKeyV1.Decode(original.Id), company, relationship, original.NumberSequence, snapshot);
        await transaction.CommitAsync(ct);
        return new(AtomicOrderCreateStatus.Replayed, replay,new(Convert.ToBase64String(previous.OriginalVersion)));
    }

    // Actor-scoped key lookup reconstructs the original result only from durable owner evidence.
    public async Task<AtomicOrderCreateResult> RecoverByActorAndKeyAsync(CompanyId company,ActorId actor,string key,CancellationToken ct=default)
    {
        ArgumentNullException.ThrowIfNull(company);ArgumentNullException.ThrowIfNull(actor);ArgumentException.ThrowIfNullOrWhiteSpace(key);
        var owner=InternalIdentityKeyV1.Encode(company.Value);var keyBytes=EncodeStrings(key);var hash=SHA256.HashData(keyBytes);
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var prior=await db.Requests.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==owner && x.KeyHash==hash,ct);
        if(prior is null || !prior.KeyBytes.SequenceEqual(keyBytes))return new(AtomicOrderCreateStatus.RecoveryUnavailable);
        if(prior.Actor is null)return new(AtomicOrderCreateStatus.LegacyRecoveryUnavailable);
        if(!prior.Actor.SequenceEqual(InternalIdentityKeyV1.Encode(actor.Value)) || prior.OriginalVersion is not {Length:8})return new(AtomicOrderCreateStatus.RecoveryUnavailable);
        try {
            var (relationship,lines)=DecodeRequest(prior.RequestBytes);
            if(!EncodeRequest(relationship,lines).SequenceEqual(prior.RequestBytes))return new(AtomicOrderCreateStatus.RecoveryUnavailable);
            var header=await db.Headers.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==owner && x.Id==prior.OrderId,ct);
            if(header is null || header.NumberSequence<1)return new(AtomicOrderCreateStatus.RecoveryUnavailable);
            var order=Construct(InternalIdentityKeyV1.Decode(header.Id),company,relationship,header.NumberSequence,lines);
            await tx.CommitAsync(ct);return new(AtomicOrderCreateStatus.Replayed,order,new(Convert.ToBase64String(prior.OriginalVersion)));
        } catch(Exception ex) when(ex is ArgumentException or EndOfStreamException or IOException or OverflowException) {return new(AtomicOrderCreateStatus.RecoveryUnavailable);}
    }

    public async Task<CustomerOrder?> FindOpenByIdAsync(CompanyId company, CustomerOrderId id, CancellationToken ct = default)
    {
        var companyKey = InternalIdentityKeyV1.Encode(company.Value);
        var idKey = InternalIdentityKeyV1.Encode(id.Value);
        var header = await db.Headers.AsNoTracking().SingleOrDefaultAsync(x => x.Company == companyKey && x.Id == idKey, ct);
        if (header is null) return null;
        if (header.State != (int)CustomerOrderState.Open) throw new InvalidOperationException("Lifecycle fact rehydration is not implemented.");
        var rows = await db.Lines.AsNoTracking().Where(x => x.OrderId == idKey).OrderBy(x => x.Position).ToArrayAsync(ct);
        var previousPosition = -1;
        var lines = rows.Select(row =>
        {
            if (row.Position < 0 || row.Position <= previousPosition || row.QuantityBits.Length != 16) throw new InvalidOperationException("Corrupt Customer Order line.");
            previousPosition = row.Position;
            using var reader = new BinaryReader(new MemoryStream(row.QuantityBits));
            var amount = new decimal(new[] { reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32() });
            return new CustomerOrderLine(new(InternalIdentityKeyV1.Decode(row.LineId)), new(InternalIdentityKeyV1.Decode(row.Product)),
                new Quantity(amount, new UomId(InternalIdentityKeyV1.Decode(row.Uom))));
        }).ToArray();
        return Construct(id.Value, company, new(InternalIdentityKeyV1.Decode(header.Relationship)), header.NumberSequence, lines);
    }

    public async Task<AtomicOrderCreateResult> CreateAsync(CompanyId company, CustomerOrderId orderId,
        CustomerRelationshipReference relationship, IReadOnlyList<CustomerOrderLine> lines, string key,
        Func<CancellationToken, Task<bool>> validateOwnerReferences, CancellationToken ct = default)
        => await CreateWithActorAsync(company,orderId,relationship,lines,key,validateOwnerReferences,null,ct);

    public async Task<AtomicOrderCreateResult> CreateWithActorAsync(CompanyId company, CustomerOrderId orderId,
        CustomerRelationshipReference relationship, IReadOnlyList<CustomerOrderLine> lines, string key,
        Func<CancellationToken, Task<bool>> validateOwnerReferences,ActorId? actor,CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(company); ArgumentNullException.ThrowIfNull(orderId);
        ArgumentNullException.ThrowIfNull(relationship); ArgumentNullException.ThrowIfNull(lines);
        ArgumentException.ThrowIfNullOrWhiteSpace(key); ArgumentNullException.ThrowIfNull(validateOwnerReferences);
        var snapshot = ValidateLines(lines);
        var companyKey = InternalIdentityKeyV1.Encode(company.Value);
        var keyBytes = EncodeStrings(key); var requestBytes = EncodeRequest(relationship, snapshot);
        var hash = SHA256.HashData(keyBytes);
        // Caller-owned EF transactions are never committed or disposed here.
        await using var owned = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct) : null;
        var transaction = db.Database.CurrentTransaction ?? throw new InvalidOperationException("An active transaction is required.");
        var underlying = transaction.GetDbTransaction();
        if (underlying.Connection != db.Database.GetDbConnection() || underlying.Connection.State != ConnectionState.Open || underlying.IsolationLevel != IsolationLevel.Serializable)
            throw new InvalidOperationException("An open serializable transaction on the Sales connection is required.");
        var counter = await db.Counters.SingleOrDefaultAsync(x => x.Company == companyKey, ct);
        var previous = await db.Requests.SingleOrDefaultAsync(x => x.Company == companyKey && x.KeyHash == hash, ct);
        if (previous is not null)
        {
            if(actor is not null && previous.Actor is null)return new(AtomicOrderCreateStatus.LegacyRecoveryUnavailable);
            if(actor is not null && !previous.Actor!.SequenceEqual(InternalIdentityKeyV1.Encode(actor.Value)))return new(AtomicOrderCreateStatus.RecoveryUnavailable);
            if (!previous.KeyBytes.SequenceEqual(keyBytes) || !previous.RequestBytes.SequenceEqual(requestBytes))
                return new(AtomicOrderCreateStatus.Conflict);
            if(previous.OriginalVersion is not {Length:8}) return new(AtomicOrderCreateStatus.RecoveryUnavailable);
            var original = await db.Headers.SingleAsync(x => x.Id == previous.OrderId && x.Company == companyKey, ct);
            var replay = Construct(InternalIdentityKeyV1.Decode(original.Id), company, relationship, original.NumberSequence, snapshot);
            if (owned is null) return new(AtomicOrderCreateStatus.PendingCommit);
            try { await owned.CommitAsync(ct); }
            catch(OperationCanceledException) { return new(AtomicOrderCreateStatus.PendingCommit); }
            return new(AtomicOrderCreateStatus.Replayed, replay,new(Convert.ToBase64String(previous.OriginalVersion)));
        }
        if (!await validateOwnerReferences(ct)) return new(AtomicOrderCreateStatus.ReferenceUnavailable);
        if (counter?.LastNumber == long.MaxValue) return new(AtomicOrderCreateStatus.NumberExhausted);
        var number = (counter?.LastNumber ?? 0) + 1;
        if (counter is null) db.Counters.Add(new SalesNumberCounter { Company = companyKey, LastNumber = number });
        else counter.LastNumber = number;
        var idBytes = InternalIdentityKeyV1.Encode(orderId.Value);
        var newHeader=new SalesOrderHeader { Id = idBytes, Company = companyKey, Relationship = InternalIdentityKeyV1.Encode(relationship.Value), NumberSequence = number, State = 0 };
        db.Headers.Add(newHeader);
        for (var i = 0; i < snapshot.Length; i++)
        {
            var line = snapshot[i];
            db.Lines.Add(new SalesOrderLine { OrderId = idBytes, Position = i, LineId = InternalIdentityKeyV1.Encode(line.Id.Value),
                Product = InternalIdentityKeyV1.Encode(line.Product.Value), Uom = InternalIdentityKeyV1.Encode(line.Quantity.Uom.Value), QuantityBits = DecimalBytes(line.Quantity.Amount) });
        }
        await db.SaveChangesAsync(ct);
        // Read the owner's rows within the same transaction before committing.
        // This establishes that the staged header and complete line set agree with
        // the decided result; it is not evidence that the later commit succeeded.
        var expected=Construct(orderId.Value, company, relationship, number, snapshot);
        var saved=await FindOpenByIdAsync(company,orderId,ct);
        if(saved is null || saved.Id!=expected.Id || saved.Company!=expected.Company || saved.Relationship!=expected.Relationship ||
            saved.BusinessNumber!=expected.BusinessNumber || saved.State!=CustomerOrderState.Open || !saved.Lines.SequenceEqual(expected.Lines))
            throw new InvalidOperationException("Customer Order owner readback differs from the creation result.");
        if(newHeader.Version is not {Length:8}) throw new InvalidOperationException("Customer Order version is unavailable.");
        var originalVersion=newHeader.Version.ToArray();
        db.Requests.Add(new SalesCreateRequest { Company=companyKey,KeyHash=hash,KeyBytes=keyBytes,RequestBytes=requestBytes,OrderId=idBytes,OriginalVersion=originalVersion,Actor=actor is null?null:InternalIdentityKeyV1.Encode(actor.Value),CommittedAt=DateTimeOffset.UtcNow });
        await db.SaveChangesAsync(ct);
        if (owned is null) return new(AtomicOrderCreateStatus.PendingCommit);
        // Cancellation during Commit cannot distinguish a rollback from a commit
        // acknowledged too late; force recovery with the original key.
        try { await owned.CommitAsync(ct); }
        catch(OperationCanceledException) { return new(AtomicOrderCreateStatus.PendingCommit); }
        return new(AtomicOrderCreateStatus.Created, saved,new(Convert.ToBase64String(originalVersion)));
    }

    private static CustomerOrder Construct(string id, CompanyId company, CustomerRelationshipReference relationship, long number, CustomerOrderLine[] lines)
    {
        var order = new CustomerOrder(new(id), company, relationship, new(CustomerOrderNumberPolicy.Format(number)));
        foreach (var line in lines) order = order.AddLine(line);
        return order;
    }

    private static CustomerOrderLine[] ValidateLines(IReadOnlyList<CustomerOrderLine> lines)
    {
        var snapshot = lines.ToArray();
        if (snapshot.Any(x => x is null) || snapshot.Select(x => x.Id).Distinct().Count() != snapshot.Length)
            throw new ArgumentException("Invalid line identity.", nameof(lines));
        return snapshot;
    }

    private static byte[] EncodeRequest(CustomerRelationshipReference relationship, CustomerOrderLine[] lines)
    {
        using var stream = new MemoryStream(); using var writer = new BinaryWriter(stream);
        writer.Write((byte)1); WriteString(writer, relationship.Value); writer.Write(lines.Length);
        foreach (var line in lines) { WriteString(writer, line.Id.Value); WriteString(writer, line.Product.Value); WriteString(writer, line.Quantity.Uom.Value); writer.Write(DecimalBytes(line.Quantity.Amount)); }
        return stream.ToArray();
    }
    private static (CustomerRelationshipReference Relationship,CustomerOrderLine[] Lines) DecodeRequest(byte[] value)
    {
        using var stream=new MemoryStream(value,false);using var reader=new BinaryReader(stream);
        if(reader.ReadByte()!=1)throw new InvalidDataException("Unsupported request encoding.");
        string ReadString() {var length=reader.ReadInt32();if(length is <1 or >128 || length>(stream.Length-stream.Position)/2)throw new InvalidDataException("Invalid identity.");var chars=new char[length];for(var i=0;i<length;i++)chars[i]=(char)reader.ReadUInt16();return new string(chars);}
        var relationship=new CustomerRelationshipReference(ReadString());var count=reader.ReadInt32();if(count<0 || count>10000 || count>(stream.Length-stream.Position)/28)throw new InvalidDataException("Invalid line count.");
        var lines=new CustomerOrderLine[count];for(var i=0;i<count;i++){var id=new CustomerOrderLineId(ReadString());var product=new CustomerOrderProductReference(ReadString());var uom=new UomId(ReadString());var amount=new decimal([reader.ReadInt32(),reader.ReadInt32(),reader.ReadInt32(),reader.ReadInt32()]);lines[i]=new(id,product,new Quantity(amount,uom));}
        if(stream.Position!=stream.Length)throw new InvalidDataException("Unexpected request data.");return (relationship,ValidateLines(lines));
    }
    private static byte[] EncodeStrings(string value) { using var stream = new MemoryStream(); using var writer = new BinaryWriter(stream); WriteString(writer, value); return stream.ToArray(); }
    private static void WriteString(BinaryWriter writer, string value) { writer.Write(value.Length); foreach (var c in value) writer.Write((ushort)c); }
    private static byte[] DecimalBytes(decimal value) { using var stream = new MemoryStream(); using var writer = new BinaryWriter(stream); foreach (var part in decimal.GetBits(value)) writer.Write(part); return stream.ToArray(); }
}
