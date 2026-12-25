using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Foundation.Contracts;
using Hamgam.Party.Contracts;
using Hamgam.Party.Domain;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Hamgam.Party.Persistence;

// Non-production adapter. The caller supplies the scoped, authorized Company and
// an approved reference reader; this repository does not establish either.
public sealed class EfCustomerRelationshipStore(PartyDbContext db) : ICustomerRelationshipStore
{
    public IQueryable<RelationshipRow> ById(CompanyId company, CustomerRelationshipId id)
    {
        var c = InternalIdentityKeyV1.Encode(company.Value); var key = InternalIdentityKeyV1.Encode(id.Value);
        return db.Set<RelationshipRow>().AsNoTracking().Where(x => x.CompanyKey == c && x.Id == key);
    }
    public IQueryable<RelationshipRow> ByParty(CompanyId company, PartyReference party)
    {
        var c = InternalIdentityKeyV1.Encode(company.Value);
        var (kind, key) = PartyKey(party);
        return db.Set<RelationshipRow>().AsNoTracking().Where(x => x.CompanyKey == c && x.PartyKind == kind && x.PartyKey == key);
    }
    // Strip the V1 length prefix so SQL binary ordering follows ordinal UTF-16,
    // including prefix ordering. TOP bounds the database result, not just the view.
    public IQueryable<RelationshipRow> ListQuery(CompanyId company, CustomerRelationshipState? state, int limit)
    {
        if (limit < 1 || limit > 100) throw new ArgumentOutOfRangeException(nameof(limit));
        if (state is not null && state is not CustomerRelationshipState.Active and not CustomerRelationshipState.Inactive) throw new ArgumentOutOfRangeException(nameof(state));
        var c = InternalIdentityKeyV1.Encode(company.Value); var filter = state is null ? -1 : (int)state.Value;
        return db.Set<RelationshipRow>().FromSqlInterpolated($"SELECT TOP ({limit}) * FROM [party].[CustomerRelationships] WHERE [CompanyKey] = {c} AND ({filter} = -1 OR [State] = {filter}) ORDER BY SUBSTRING([Id], 3, 256), DATALENGTH([Id]), [Id]").AsNoTracking();
    }
    // One statement avoids an application-level gap between state and history reads.
    // A statement-consistent database isolation level is still required.
    public IQueryable<RelationshipWithFact> WithHistory(IQueryable<RelationshipRow> relationships) =>
        from relationship in relationships
        join fact in db.Set<LifecycleRow>().AsNoTracking() on relationship.Id equals fact.RelationshipId into facts
        from fact in facts.DefaultIfEmpty()
        select new RelationshipWithFact(relationship, fact);

    public async ValueTask<CustomerRelationship?> FindByIdAsync(CompanyId company, CustomerRelationshipId id, CancellationToken cancellationToken)
    {
        return await ReadConsistentlyAsync(async () => MapRows(await WithHistory(ById(company, id)).ToListAsync(cancellationToken)).SingleOrDefault(), cancellationToken);
    }
    public async ValueTask<CustomerRelationship?> FindByPartyAsync(CompanyId company, PartyReference party, CancellationToken cancellationToken)
    {
        return await ReadConsistentlyAsync(async () => MapRows(await WithHistory(ByParty(company, party)).ToListAsync(cancellationToken)).SingleOrDefault(), cancellationToken);
    }
    public async ValueTask<IReadOnlyList<CustomerRelationship>> ListAsync(CompanyId company, CustomerRelationshipState? state, int limit, CancellationToken cancellationToken)
    {
        return await ReadConsistentlyAsync(async () => MapRows(await WithHistory(ListQuery(company, state, limit)).ToListAsync(cancellationToken)), cancellationToken);
    }
    public IQueryable<RelationshipRow> ActivePageQuery(CompanyId company, string name, CustomerRelationshipId? after, int limit)
    {
        if (limit is < 1 or > 100) throw new ArgumentOutOfRangeException(nameof(limit));
        if (name.Length > 100) throw new ArgumentException("Invalid display name search.", nameof(name));
        var companyKey = InternalIdentityKeyV1.Encode(company.Value);
        var key = after is null ? Array.Empty<byte>() : InternalIdentityKeyV1.Encode(after.Value).AsSpan(2).ToArray();
        return db.Set<RelationshipRow>().FromSqlInterpolated($"""
            SELECT TOP ({limit}) r.* FROM [party].[CustomerRelationships] r
            WHERE [CompanyKey] = {companyKey} AND [State] = {(int)CustomerRelationshipState.Active}
              AND ({name.Length} = 0 OR CHARINDEX({name}, [DisplayName] COLLATE Latin1_General_100_CI_AS_SC) > 0
                OR CHARINDEX({name}, [CustomerCode] COLLATE Latin1_General_100_CI_AS_SC) > 0)
              AND ({key.Length} = 0 OR SUBSTRING([Id], 3, 256) > {key}
                OR (SUBSTRING([Id], 3, 256) = {key} AND DATALENGTH([Id]) > {key.Length + 2}))
            ORDER BY SUBSTRING([Id], 3, 256), DATALENGTH([Id]), [Id]
            """).AsNoTracking();
    }

    public async ValueTask<IReadOnlyList<CustomerRelationship>> PageActiveAsync(CompanyId company, string name, CustomerRelationshipId? after, int limit, CancellationToken ct)
        => await ReadConsistentlyAsync(async () => MapRows(await WithHistory(ActivePageQuery(company, name, after, limit)).ToListAsync(ct)), ct);
    private async Task<T> ReadConsistentlyAsync<T>(Func<Task<T>> read, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is { } current)
        {
            if (current.GetDbTransaction().IsolationLevel != IsolationLevel.Serializable)
                throw new InvalidOperationException("A serializable Party transaction is required for consistent history reads.");
            return await read();
        }
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var result = await read();
        await transaction.CommitAsync(ct);
        return result;
    }
    // SQL ordering inside TOP selects the window; explicit ordinal sorting here
    // preserves output order after the outer history join.
    public static IReadOnlyList<CustomerRelationship> MapRows(IEnumerable<RelationshipWithFact> rows) =>
        rows.GroupBy(x => InternalIdentityKeyV1.Decode(x.Relationship.Id), StringComparer.Ordinal)
            .Select(group => PartyRowMapper.ToDomain(group.First().Relationship,
                group.Where(x => x.Fact is not null).Select(x => x.Fact!)))
            .OrderBy(x => x.Id.Value, StringComparer.Ordinal).ToArray();
    public async ValueTask<CreateRelationshipStoreResult> TryCreateAsync(CustomerRelationship relationship, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(relationship);
        if (relationship.State != CustomerRelationshipState.Active || relationship.History.Count != 0) throw new ArgumentException("Only a new active relationship can be created.", nameof(relationship));
        var row = new RelationshipRow(relationship.Id, relationship.Company, relationship.Party, relationship.DisplayName);
        db.Add(row);
        try { await db.SaveChangesAsync(cancellationToken); return CreateRelationshipStoreResult.Created; }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            db.Entry(row).State = EntityState.Detached;
            if (await ByParty(relationship.Company, relationship.Party).AnyAsync(cancellationToken)) return CreateRelationshipStoreResult.DuplicatePair;
            var id = InternalIdentityKeyV1.Encode(relationship.Id.Value);
            if (await db.Set<RelationshipRow>().AsNoTracking().AnyAsync(x => x.Id == id, cancellationToken)) return CreateRelationshipStoreResult.DuplicateId;
            throw;
        }
    }
    private static (byte Kind, byte[] Key) PartyKey(PartyReference party) => party switch
    {
        PartyReference.Person p => (1, InternalIdentityKeyV1.Encode(p.Id.Value)),
        PartyReference.Company c => (2, InternalIdentityKeyV1.Encode(c.Id.Value)),
        _ => throw new ArgumentException("Unknown Party variant.", nameof(party))
    };
}

public sealed record RelationshipWithFact(RelationshipRow Relationship, LifecycleRow? Fact);
