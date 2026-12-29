using System.Security.Cryptography;
using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Contracts;
using Hamgam.Sales.Domain;
using Hamgam.Sales.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Xunit;

public sealed class CustomerOrderNotesTests
{
    private const string Notes = "تحویل در صبح\nبا هماهنگی مشتری";
    private static readonly CompanyId Company = new("company");
    private static readonly CustomerRelationshipReference Relationship = new("relationship");
    private static readonly ActorId Actor = new("actor");
    private static CustomerOrderLine Line() => new(new("line"), new("product"), new(2, new("EA")));

    [Fact]
    public void Notes_are_optional_and_preserved_by_domain_transitions_and_snapshots()
    {
        Assert.Null(new CustomerOrder(new("empty"), Company, Relationship, new("CO-1")).Notes);
        Assert.Null(new CustomerOrder(new("blank"), Company, Relationship, new("CO-2"), " \n ").Notes);
        var order = new CustomerOrder(new("id"), Company, Relationship, new("CO-3"), Notes).AddLine(Line());
        Assert.Equal(Notes, order.ChangeRelationship(new("different")).Notes);
        Assert.Equal(Notes, order.EditLine(Line()).Notes);
        Assert.Equal(Notes, order.DeleteLine(new("line")).Notes);
        Assert.Equal(Notes, order.Accept(Actor, DateTimeOffset.UtcNow).Notes);
        Assert.Equal(Notes, order.Reject(Actor, DateTimeOffset.UtcNow).Notes);
        Assert.Equal(Notes, CustomerOrderRecordMapper.Restore(CustomerOrderRecordMapper.Capture(CustomerOrderSnapshot.Capture(order,new("v")))).Restore().Notes);
        Assert.Equal(SqlCustomerOrderCreator.EncodeRequest(Relationship, [Line()]), SqlCustomerOrderCreator.EncodeRequest(Relationship, [Line()], " \n"));
        Assert.NotEqual(SqlCustomerOrderCreator.EncodeRequest(Relationship, [Line()]), SqlCustomerOrderCreator.EncodeRequest(Relationship, [Line()], Notes));
    }

    [Fact]
    public async Task Migration_preserves_legacy_orders_and_original_receipts_and_roundtrips_unicode_notes()
    {
        var server = Environment.GetEnvironmentVariable("HAMGAM_REFERENCE_SEARCH_SQL_SERVER");
        if (string.IsNullOrWhiteSpace(server)) Assert.Skip("Isolated SQL server opt-in required.");
        var catalog = "HamgamCustomerNotes_" + Guid.NewGuid().ToString("N");
        var options = new DbContextOptionsBuilder<SalesOrderPersistenceContext>().UseSqlServer($"Server={server};Database={catalog};Integrated Security=True;Encrypt=True;TrustServerCertificate=True;Pooling=False", sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "sales")).Options;
        await using var db = new SalesOrderPersistenceContext(options);
        var ct = TestContext.Current.CancellationToken;
        var legacyCompany = new CompanyId("legacy");
        var legacyId = new CustomerOrderId("old-order");
        var legacyKey = "old-key";
        try
        {
            await db.GetService<IMigrator>().MigrateAsync("20261220183834_CloseUnusedCustomerOrderAcceptanceKeys", ct);
            var company = InternalIdentityKeyV1.Encode(legacyCompany.Value);
            var id = InternalIdentityKeyV1.Encode(legacyId.Value);
            var relationship = InternalIdentityKeyV1.Encode(Relationship.Value);
            byte[] keyBytes;
            using(var stream=new MemoryStream()) { using var writer=new BinaryWriter(stream);writer.Write(legacyKey.Length);foreach(var c in legacyKey)writer.Write((ushort)c);keyBytes=stream.ToArray(); }
            var receipt=SqlCustomerOrderCreator.EncodeRequest(Relationship, []);
            Assert.Equal(1,receipt[0]);
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO sales.CustomerOrders (Id,Company,Relationship,NumberSequence,State) VALUES ({id},{company},{relationship},1,0)", ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO sales.CustomerOrderCreateRequests (Company,KeyHash,KeyBytes,RequestBytes,OrderId,OriginalVersion,Actor,CommittedAt) SELECT {company},{SHA256.HashData(keyBytes)},{keyBytes},{receipt},Id,Version,{InternalIdentityKeyV1.Encode(Actor.Value)},SYSDATETIMEOFFSET() FROM sales.CustomerOrders WHERE Id={id}", ct);
            await db.Database.MigrateAsync(ct);
            var creator = new SqlCustomerOrderCreator(db);
            var legacy = await creator.RecoverByActorAndKeyAsync(legacyCompany,Actor,legacyKey,ct);
            Assert.Equal(AtomicOrderCreateStatus.Replayed,legacy.Status);Assert.Null(legacy.Order!.Notes);
            var reader=new SqlCustomerOrderReader(db);
            Assert.Null((await reader.FindByIdAsync(legacyCompany,legacyId,ct))!.Notes);
            var created=await creator.CreateWithActorAsync(Company,new("with-notes"),Relationship,[Line()],"notes-key",_=>Task.FromResult(true),Actor,ct,Notes);
            Assert.Equal(AtomicOrderCreateStatus.Created,created.Status);Assert.Equal(Notes,created.Order!.Notes);
            Assert.Equal(Notes,(await reader.FindByIdAsync(Company,created.Order.Id,ct))!.Notes);
            Assert.Equal(Notes,(await reader.FindByNumberAsync(Company,created.Order.BusinessNumber,ct))!.Notes);
            var recovered=await creator.RecoverByActorAndKeyAsync(Company,Actor,"notes-key",ct);
            Assert.Equal(AtomicOrderCreateStatus.Replayed,recovered.Status);Assert.Equal(Notes,recovered.Order!.Notes);Assert.Equal(created.Version,recovered.Version);
            Assert.Equal(AtomicOrderCreateStatus.Replayed,(await creator.RecoverMatchingAsync(Company,Actor,Relationship,[Line()],"notes-key",ct,Notes)).Status);
            var retry=await creator.CreateWithActorAsync(Company,new("retry"),Relationship,[Line()],"notes-key",_=>Task.FromResult(true),Actor,ct,Notes);
            Assert.Equal(AtomicOrderCreateStatus.Replayed,retry.Status);
            Assert.Equal(created.Order.Id,retry.Order?.Id);
            Assert.Equal(created.Version,retry.Version);
            Assert.Null(await reader.FindByIdAsync(Company,new("retry"),ct));
            Assert.Equal(AtomicOrderCreateStatus.RecoveryUnavailable,(await creator.RecoverByActorAndKeyAsync(Company,new("other"),"notes-key",ct)).Status);
            Assert.Equal(AtomicOrderCreateStatus.RecoveryUnavailable,(await creator.RecoverByActorAndKeyAsync(new("other"),Actor,"notes-key",ct)).Status);
            Assert.Equal(AtomicOrderCreateStatus.Conflict,(await creator.RecoverMatchingAsync(Company,Actor,Relationship,[Line()],"notes-key",ct,"changed")).Status);
            Assert.Equal(AtomicOrderCreateStatus.Conflict,(await creator.CreateWithActorAsync(Company,new("duplicate"),Relationship,[Line()],"notes-key",_=>Task.FromResult(true),Actor,ct,null)).Status);
            var optional=await creator.CreateWithActorAsync(Company,new("optional"),Relationship,[Line()],"optional-key",_=>Task.FromResult(true),Actor,ct);
            Assert.Equal(AtomicOrderCreateStatus.Created,optional.Status);Assert.Null(optional.Order!.Notes);
            Assert.Null((await reader.FindByIdAsync(Company,optional.Order.Id,ct))!.Notes);
        }
        finally { await db.Database.EnsureDeletedAsync(CancellationToken.None); }
    }
}
