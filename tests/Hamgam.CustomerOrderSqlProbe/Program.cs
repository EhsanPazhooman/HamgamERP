using System.Data;
using Hamgam.Foundation.Contracts;
using Hamgam.Party.Domain;
using Hamgam.Party.Persistence;
using Hamgam.Sales.Contracts;
using Hamgam.Sales.Domain;
using Hamgam.Sales.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Diagnostics;

if (args.Length != 1 || args[0] != "--allow-rollback-writes")
{
    Console.Error.WriteLine("Explicit --allow-rollback-writes is required.");
    return 2;
}

// This probe deliberately accepts no target overrides or arbitrary SQL.
var settings = new SqlConnectionStringBuilder { DataSource = "DESKTOP-6BCK795", InitialCatalog = "HamgamERP", IntegratedSecurity = true, Encrypt = SqlConnectionEncryptOption.Mandatory, TrustServerCertificate = true, Pooling = false };
await using var connection = new SqlConnection(settings.ConnectionString);
await connection.OpenAsync();
await using (var identity = connection.CreateCommand())
{
    identity.CommandText = "SELECT CASE WHEN DB_NAME() = N'HamgamERP' AND CAST(SERVERPROPERTY('ServerName') AS nvarchar(128)) = N'DESKTOP-6BCK795' AND DB_ID() > 4 THEN 1 ELSE 0 END";
    if (Convert.ToInt32(await identity.ExecuteScalarAsync()) != 1) throw new InvalidOperationException("Wrong SQL target.");
}
var suffix = Guid.NewGuid().ToString("N");
var company = new CompanyId("probe-company-" + suffix);
var relationship = new CustomerRelationshipId("probe-rel-" + suffix);
var person = new PersonId("probe-person-" + suffix);
var order = new CustomerOrderId("probe-order-" + suffix);
var relationshipBytes = InternalIdentityKeyV1.Encode(relationship.Value);
var companyBytes = InternalIdentityKeyV1.Encode(company.Value);
var orderBytes = InternalIdentityKeyV1.Encode(order.Value);

async Task AssertNoProbeRowsAsync()
{
    await using var command = connection.CreateCommand();
    command.CommandText = "SELECT (SELECT COUNT(*) FROM party.CustomerRelationships WHERE Id=@relationship OR CompanyKey=@company) + (SELECT COUNT(*) FROM party.CustomerRelationshipHistory WHERE RelationshipId=@relationship) + (SELECT COUNT(*) FROM sales.CustomerOrders WHERE Id=@order OR Company=@company) + (SELECT COUNT(*) FROM sales.CustomerOrderLines WHERE OrderId=@order) + (SELECT COUNT(*) FROM sales.CustomerOrderHistory WHERE OrderId=@order) + (SELECT COUNT(*) FROM sales.CustomerOrderNumberCounters WHERE Company=@company) + (SELECT COUNT(*) FROM sales.CustomerOrderCreateRequests WHERE Company=@company OR OrderId=@order)";
    command.Parameters.Add("@relationship", SqlDbType.VarBinary, 258).Value = relationshipBytes;
    command.Parameters.Add("@company", SqlDbType.VarBinary, 258).Value = companyBytes;
    command.Parameters.Add("@order", SqlDbType.VarBinary, 258).Value = orderBytes;
    if (Convert.ToInt32(await command.ExecuteScalarAsync()) != 0) throw new InvalidOperationException("Probe identifiers are present.");
}

await AssertNoProbeRowsAsync();
Console.WriteLine("Preflight probe identifiers absent: PASSED");
var salesOptions = new DbContextOptionsBuilder<SalesOrderPersistenceContext>().UseSqlServer(connection).Options;
await using (var sales = new SalesOrderPersistenceContext(salesOptions))
{
    await using var tx = await sales.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
    try
    {
        try
        {
            await new SqlCustomerOrderCreator(sales).CreateAsync(company, order, new CustomerRelationshipReference(relationship.Value), [], "invalid-isolation", _ => Task.FromResult(true));
            throw new Exception("Non-serializable transaction was accepted.");
        }
        catch (InvalidOperationException) { Console.WriteLine("Non-serializable caller transaction rejected: PASSED"); }
    }
    finally { await tx.RollbackAsync(); }
}
await using (var sales = new SalesOrderPersistenceContext(salesOptions))
{
    var writer = new CoordinatedCustomerOrderCreator(new SqlCustomerOrderCreator(sales), sales);
    var missing = await writer.CreateAsync(company, order, new CustomerRelationshipReference(relationship.Value), [], "probe-" + suffix, _ => Task.FromResult(true));
    if (missing.Status != AtomicOrderCreateStatus.ReferenceUnavailable) throw new InvalidOperationException("Missing relationship was not rejected.");
    Console.WriteLine("Missing relationship rejected by coordinator: PASSED");
}
await AssertNoProbeRowsAsync();

Task<AtomicOrderCreateResult>? competing = null;
using var concurrentCancellation = new CancellationTokenSource(TimeSpan.FromSeconds(15));
var concurrentOptions = new DbContextOptionsBuilder<SalesOrderPersistenceContext>().UseSqlServer(settings.ConnectionString).Options;
await using var concurrentSales = new SalesOrderPersistenceContext(concurrentOptions);
await using (var sales = new SalesOrderPersistenceContext(salesOptions))
{
    await using var tx = await sales.Database.BeginTransactionAsync(IsolationLevel.Serializable);
    try
    {
        var partyOptions = new DbContextOptionsBuilder<PartyDbContext>().UseSqlServer(connection).Options;
        await using var party = new PartyDbContext(partyOptions);
        await party.Database.UseTransactionAsync(tx.GetDbTransaction());
        var store = new EfCustomerRelationshipStore(party);
        var result = await store.TryCreateAsync(new CustomerRelationship(relationship, new PartyReference.Person(person), company), CancellationToken.None);
        if (result != Hamgam.Party.Contracts.CreateRelationshipStoreResult.Created) throw new InvalidOperationException("Party fixture creation failed.");
        var reference = new CustomerRelationshipReference(relationship.Value);
        if (!await CoordinatedCustomerOrderCreator.PartyExistsWithinTransactionAsync(sales, company, reference)) throw new InvalidOperationException("Valid Party relationship was not found.");
        if (await CoordinatedCustomerOrderCreator.PartyExistsWithinTransactionAsync(sales, new CompanyId("other-" + suffix), reference)) throw new InvalidOperationException("Cross-company relationship accepted.");
        if (await CoordinatedCustomerOrderCreator.PartyExistsWithinTransactionAsync(sales, company, new CustomerRelationshipReference("missing-" + suffix))) throw new InvalidOperationException("Missing relationship accepted.");
        Console.WriteLine("Transactional Party owner validation and Company scope: PASSED");
        var creator = new SqlCustomerOrderCreator(sales);
        var coordinated = new CoordinatedCustomerOrderCreator(creator, sales);
        var key = "probe-key-" + suffix;
        var created = await coordinated.CreateAsync(company, order, reference, [], key, _ => Task.FromResult(true));
        if (created.Status != AtomicOrderCreateStatus.PendingCommit || created.Order is not null) throw new InvalidOperationException("Caller-owned transaction exposed a committed result.");
        var reader = new SqlCustomerOrderReader(sales);
        var material = await reader.FindAsync(company, order, CancellationToken.None);
        var reconstructed = material is null ? null : CustomerOrderReadMaterialMapper.Restore(material).Order;
        if (reconstructed is null || reconstructed.BusinessNumber.Value != "CO-000001" || reconstructed.Company != company || reconstructed.Lines.Count != 0 || string.IsNullOrWhiteSpace(material!.Version.OpaqueValue)) throw new InvalidOperationException("Order reconstruction mismatch.");
        if (await reader.FindByIdAsync(new CompanyId("other-" + suffix), order, CancellationToken.None) is not null) throw new InvalidOperationException("Cross-company order returned.");
        await using (var verify = connection.CreateCommand())
        {
            verify.Transaction = (SqlTransaction)tx.GetDbTransaction();
            verify.CommandText = "SELECT (SELECT COUNT(*) FROM sales.CustomerOrders WHERE Id=@order AND Company=@company AND NumberSequence=1) + (SELECT COUNT(*) FROM sales.CustomerOrderNumberCounters WHERE Company=@company AND LastNumber=1) + (SELECT COUNT(*) FROM sales.CustomerOrderCreateRequests WHERE Company=@company AND OrderId=@order)";
            verify.Parameters.Add("@order", SqlDbType.VarBinary, 258).Value = orderBytes;
            verify.Parameters.Add("@company", SqlDbType.VarBinary, 258).Value = companyBytes;
            if (Convert.ToInt32(await verify.ExecuteScalarAsync()) != 3) throw new InvalidOperationException("Order, counter or idempotency record missing.");
        }
        var replay = await coordinated.CreateAsync(company, new CustomerOrderId("other-order-" + suffix), reference, [], key, _ => Task.FromResult(true));
        if (replay.Status != AtomicOrderCreateStatus.PendingCommit || replay.Order is not null) throw new InvalidOperationException("Uncommitted replay was treated as committed.");
        var conflict = await coordinated.CreateAsync(company, new CustomerOrderId("other-order-" + suffix), new CustomerRelationshipReference("different-" + suffix), [], key, _ => Task.FromResult(true));
        if (conflict.Status != AtomicOrderCreateStatus.Conflict) throw new InvalidOperationException("Conflicting request was not rejected.");
        Console.WriteLine("Outer transaction: order, number, request, scoped read, pending replay and conflict: PASSED");
        var competitor = new CoordinatedCustomerOrderCreator(new SqlCustomerOrderCreator(concurrentSales), concurrentSales);
        await concurrentSales.Database.OpenConnectionAsync();
        competing = competitor.CreateAsync(company, new CustomerOrderId("competitor-" + suffix), reference, [], "competitor-key-" + suffix, _ => Task.FromResult(true), concurrentCancellation.Token);
        var blocked = false;
        for (var attempt = 0; attempt < 30 && !blocked; attempt++)
        {
            await Task.Delay(100);
            if (competing.IsCompleted) throw new InvalidOperationException("Concurrent writer completed before rollback.");
            await using var check = connection.CreateCommand();
            check.Transaction = (SqlTransaction)tx.GetDbTransaction();
            check.CommandText = "SELECT blocking_session_id FROM sys.dm_exec_requests WHERE session_id=@session";
            check.Parameters.Add("@session", SqlDbType.Int).Value = ((SqlConnection)concurrentSales.Database.GetDbConnection()).ServerProcessId;
            blocked = Convert.ToInt32(await check.ExecuteScalarAsync()) == connection.ServerProcessId;
        }
        if (!blocked) throw new InvalidOperationException("SQL blocking was not observed.");
        Console.WriteLine("Concurrent writer blocked by the first SQL transaction: PASSED");
    }
    finally { await tx.RollbackAsync(); }
}
if (competing is null || (await competing).Status != AtomicOrderCreateStatus.ReferenceUnavailable)
    throw new InvalidOperationException("Concurrent writer did not reject the rolled-back Party reference.");
Console.WriteLine("Concurrent writer rejected reference after rollback: PASSED");
await AssertNoProbeRowsAsync();
Console.WriteLine("Rollback and probe identifiers absent: PASSED");
var failureOptions = new DbContextOptionsBuilder<SalesOrderPersistenceContext>().UseSqlServer(connection).AddInterceptors(new FailAfterSave()).Options;
await using (var sales = new SalesOrderPersistenceContext(failureOptions))
{
    await using var tx = await sales.Database.BeginTransactionAsync(IsolationLevel.Serializable);
    try
    {
        var partyOptions = new DbContextOptionsBuilder<PartyDbContext>().UseSqlServer(connection).Options;
        await using var party = new PartyDbContext(partyOptions);
        await party.Database.UseTransactionAsync(tx.GetDbTransaction());
        var store = new EfCustomerRelationshipStore(party);
        await store.TryCreateAsync(new CustomerRelationship(relationship, new PartyReference.Person(person), company), CancellationToken.None);
        var writer = new CoordinatedCustomerOrderCreator(new SqlCustomerOrderCreator(sales), sales);
        try
        {
            await writer.CreateAsync(company, order, new CustomerRelationshipReference(relationship.Value), [], "failure-" + suffix, _ => Task.FromResult(true));
            throw new InvalidOperationException("Injected failure was not observed.");
        }
        catch (InjectedFailureException) { Console.WriteLine("Injected post-save failure observed: PASSED"); }
    }
    finally { await tx.RollbackAsync(); }
}
await AssertNoProbeRowsAsync();
Console.WriteLine("Failure rollback and probe identifiers absent: PASSED");
Console.WriteLine("Committed creation, committed replay, concurrent committed creations, unknown-outcome recovery: NOT EXECUTED");
return 0;

sealed class InjectedFailureException : Exception;
sealed class FailAfterSave : SaveChangesInterceptor
{
    public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
        => throw new InjectedFailureException();
}
