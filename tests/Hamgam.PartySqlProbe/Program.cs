using System.Data;
using Hamgam.Foundation.Contracts;
using Hamgam.Party.Contracts;
using Hamgam.Party.Domain;
using Hamgam.Party.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

if (args.Length != 1 || args[0] != "--allow-party-rollback-writes")
{
    Console.Error.WriteLine("Explicit --allow-party-rollback-writes is required.");
    return 2;
}
var settings = new SqlConnectionStringBuilder { DataSource = "DESKTOP-6BCK795", InitialCatalog = "HamgamERP", IntegratedSecurity = true, Encrypt = SqlConnectionEncryptOption.Mandatory, TrustServerCertificate = true, Pooling = false };
await using var connection = new SqlConnection(settings.ConnectionString);
await connection.OpenAsync();
await using (var identity = connection.CreateCommand())
{
    identity.CommandText = "SELECT CASE WHEN DB_NAME() = N'HamgamERP' AND CAST(SERVERPROPERTY('ServerName') AS nvarchar(128)) = N'DESKTOP-6BCK795' AND DB_ID() > 4 THEN 1 ELSE 0 END";
    if (Convert.ToInt32(await identity.ExecuteScalarAsync()) != 1) throw new InvalidOperationException("Wrong SQL target.");
}
var suffix = Guid.NewGuid().ToString("N");
var company = new CompanyId("party-probe-company-" + suffix);
var id = new CustomerRelationshipId("party-probe-rel-" + suffix);
var party = new PartyReference.Person(new PersonId("party-probe-person-" + suffix));
var idBytes = InternalIdentityKeyV1.Encode(id.Value); var companyBytes = InternalIdentityKeyV1.Encode(company.Value);
async Task AssertAbsent()
{
    await using var command = connection.CreateCommand();
    command.CommandText = "SELECT (SELECT COUNT(*) FROM party.CustomerRelationships WHERE Id=@id OR CompanyKey=@company) + (SELECT COUNT(*) FROM party.CustomerRelationshipHistory WHERE RelationshipId=@id)";
    command.Parameters.Add("@id", SqlDbType.VarBinary, 258).Value = idBytes;
    command.Parameters.Add("@company", SqlDbType.VarBinary, 258).Value = companyBytes;
    if (Convert.ToInt32(await command.ExecuteScalarAsync()) != 0) throw new InvalidOperationException("Probe identifiers already exist.");
}
await AssertAbsent();
var options = new DbContextOptionsBuilder<PartyDbContext>().UseSqlServer(connection).Options;
await using (var db = new PartyDbContext(options))
{
    await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
    try
    {
        var store = new EfCustomerRelationshipStore(db);
        if (await store.TryCreateAsync(new CustomerRelationship(id, party, company), CancellationToken.None) != CreateRelationshipStoreResult.Created) throw new InvalidOperationException("Create failed.");
        var created = await store.FindByIdAsync(company, id, CancellationToken.None);
        if (created is null || created.State != CustomerRelationshipState.Active || created.Party != party || created.History.Count != 0) throw new InvalidOperationException("Created relationship mismatch.");
        if (await store.FindByIdAsync(new CompanyId("other-" + suffix), id, CancellationToken.None) is not null) throw new InvalidOperationException("Cross-company lookup returned a relationship.");
        var tracked = await db.Set<RelationshipRow>().SingleAsync(x => x.Id == idBytes);
        db.RecordTransition(tracked, CustomerRelationshipState.Inactive, new ActorId("party-probe-actor-" + suffix), DateTimeOffset.UtcNow);
        await db.SaveChangesAsync();
        var inactive = await store.FindByPartyAsync(company, party, CancellationToken.None);
        if (inactive is null || inactive.State != CustomerRelationshipState.Inactive || inactive.History.Count != 1 || inactive.History[0].State != CustomerRelationshipState.Inactive) throw new InvalidOperationException("History reconstruction mismatch.");
        var duplicate = await store.TryCreateAsync(new CustomerRelationship(new CustomerRelationshipId("party-probe-other-" + suffix), party, company), CancellationToken.None);
        if (duplicate != CreateRelationshipStoreResult.DuplicatePair) throw new InvalidOperationException("Inactive duplicate was not rejected.");
        Console.WriteLine("Party create, scoped reads, lifecycle history and inactive duplicate: PASSED");
    }
    finally { await tx.RollbackAsync(); }
}
await AssertAbsent();
Console.WriteLine("Rollback and probe identifiers absent: PASSED");
return 0;
