using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Foundation.Contracts;
using Hamgam.Party.Domain;
using Microsoft.EntityFrameworkCore;

namespace Hamgam.Party.Persistence;

public sealed class CustomerMasterStore(PartyDbContext db)
{
    public IQueryable<RelationshipRow> ActiveCustomers(CompanyId company, string search)
    {
        var key = InternalIdentityKeyV1.Encode(company.Value);
        return db.Set<RelationshipRow>().AsNoTracking().Where(r => r.CompanyKey == key && r.State == CustomerRelationshipState.Active &&
            (search == "" || EF.Functions.Collate(r.DisplayName!, "Latin1_General_100_CI_AS_SC").Contains(search) || r.CustomerCode.Contains(search)));
    }
    public Task<RelationshipRow?> FindAsync(CompanyId company, CustomerRelationshipId id, CancellationToken ct)
    {
        var companyKey = InternalIdentityKeyV1.Encode(company.Value);
        var key = InternalIdentityKeyV1.Encode(id.Value);
        return db.Set<RelationshipRow>().SingleOrDefaultAsync(r => r.CompanyKey == companyKey && r.Id == key, ct);
    }
    public async Task<RelationshipRow> CreateAsync(CompanyId company, CustomerMasterData data, CancellationToken ct)
    {
        var partyId = Guid.NewGuid().ToString("N");
        PartyReference party = data.PartyKind == 1 ? new PartyReference.Person(new(partyId)) : new PartyReference.Company(new(partyId));
        var row = new RelationshipRow(new(Guid.NewGuid().ToString("N")), company, party);
        row.UpdateMasterData(data);
        db.Add(row);
        await db.SaveChangesAsync(ct);
        return row;
    }
    public async Task UpdateAsync(RelationshipRow row, CustomerMasterData data, string? expectedVersion, CancellationToken ct)
    {
        if (row.State != CustomerRelationshipState.Active || Convert.ToBase64String(row.Version) != expectedVersion)
            throw new DbUpdateConcurrencyException("Customer changed.");
        row.UpdateMasterData(data);
        await db.SaveChangesAsync(ct);
    }
}
