using System.Data.Common;
using System.Security.Cryptography;
using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Contracts;
using Hamgam.Sales.Domain;
using Hamgam.Sales.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Xunit;

public sealed class AcceptanceRecoverySqlTests
{
    private sealed class ClosureGate : DbCommandInterceptor
    {
        public readonly TaskCompletionSource Entered=new(TaskCreationOptions.RunContinuationsAsynchronously);
        public readonly TaskCompletionSource Release=new(TaskCreationOptions.RunContinuationsAsynchronously);
        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,CommandEventData eventData,InterceptionResult<DbDataReader> result,CancellationToken cancellationToken=default)
        {
            if(command.CommandText.Contains("INSERT INTO [sales].[ClosedCustomerOrderAcceptanceKeys]",StringComparison.Ordinal))
            {Entered.TrySetResult();await Release.Task.WaitAsync(cancellationToken);}
            return result;
        }
    }

    [Fact]
    public async Task Migration_preserves_legacy_receipt_and_fences_original_and_retry_against_closure()
    {
        var server=Environment.GetEnvironmentVariable("HAMGAM_BUG003_SQL_SERVER");
        if(string.IsNullOrWhiteSpace(server)) Assert.Skip("Isolated BUG-003 SQL server opt-in required.");
        var catalog="HamgamAcceptance_"+Guid.NewGuid().ToString("N");
        var connection=$"Server={server};Database={catalog};Integrated Security=True;Encrypt=True;TrustServerCertificate=True;Pooling=False";
        DbContextOptions<SalesOrderPersistenceContext> Options(ClosureGate? gate=null){var builder=new DbContextOptionsBuilder<SalesOrderPersistenceContext>().UseSqlServer(connection,x=>x.MigrationsHistoryTable("__EFMigrationsHistory","sales"));if(gate is not null)builder.AddInterceptors(gate);return builder.Options;}
        var ct=TestContext.Current.CancellationToken; var company=new CompanyId("company");var actor=new ActorId("actor");var other=new ActorId("other");
        await using var db=new SalesOrderPersistenceContext(Options());
        async Task<(CustomerOrderId Id,CustomerOrderVersion Version)> Create(string id){var target=new CustomerOrderId(id);var result=await new SqlCustomerOrderCreator(db).CreateWithActorAsync(company,target,new("relationship"),[new(new("line-"+id),new("product"),new(1,new("EA")))],"create-"+id,_=>Task.FromResult(true),actor,ct);Assert.NotNull(result.Version);db.ChangeTracker.Clear();return (target,result.Version!);}
        Task<SqlMaintenanceResult> Accept(SqlCustomerOrderMaintenance writer,(CustomerOrderId Id,CustomerOrderVersion Version) order,string key,Func<Task>? gate=null,bool fail=false,ActorId? who=null) => writer.AcceptAsync(company,who??actor,order.Id,order.Version,key,
            async (_,_)=>{if(gate is not null)await gate();return true;},(current,_)=>Task.FromResult<CustomerOrder?>(current.Accept(who??actor,DateTimeOffset.UtcNow)),(_,_,_)=>Task.FromResult(true),(_,_,_,_)=>fail?Task.FromException(new InvalidOperationException("Injected rollback")):Task.CompletedTask,ct);
        try {
            await db.GetService<IMigrator>().MigrateAsync("20261129192628_AddCustomerCreateEnvironment",ct);
            // Seed with the historical columns because the current EF model
            // includes Notes and AcceptedPricing from later migrations.
            var oldId=new CustomerOrderId("legacy");
            var owner=InternalIdentityKeyV1.Encode(company.Value);var target=InternalIdentityKeyV1.Encode(oldId.Value);
            var relationship=InternalIdentityKeyV1.Encode("relationship");
            var line=InternalIdentityKeyV1.Encode("line-legacy");
            var product=InternalIdentityKeyV1.Encode("product");
            var unit=InternalIdentityKeyV1.Encode("EA");
            var quantity=new byte[16];quantity[0]=1;
            CustomerOrderVersion oldVersion;
            byte[] originalResultVersion;
            await using(var tx=await db.Database.BeginTransactionAsync(ct)) {
                await db.Database.ExecuteSqlInterpolatedAsync($"""
                    INSERT INTO sales.CustomerOrderNumberCounters (Company,LastNumber) VALUES ({owner},1);
                    INSERT INTO sales.CustomerOrders (Id,Company,Relationship,NumberSequence,State) VALUES ({target},{owner},{relationship},1,0);
                    INSERT INTO sales.CustomerOrderLines (OrderId,Position,LineId,Product,Uom,QuantityBits) VALUES ({target},0,{line},{product},{unit},{quantity});
                    """,ct);
                var previousVersion=await db.Database.SqlQuery<byte[]>($"SELECT Version AS Value FROM sales.CustomerOrders WHERE Id={target}").SingleAsync(ct);
                oldVersion=new(Convert.ToBase64String(previousVersion));
                var actorKey=InternalIdentityKeyV1.Encode(actor.Value);
                var acceptedAt=DateTimeOffset.UtcNow;
                await db.Database.ExecuteSqlInterpolatedAsync($"""
                    UPDATE sales.CustomerOrders SET State=1 WHERE Id={target};
                    INSERT INTO sales.CustomerOrderHistory (OrderId,State,Actor,At) VALUES ({target},1,{actorKey},{acceptedAt});
                    """,ct);
                originalResultVersion=await db.Database.SqlQuery<byte[]>($"SELECT Version AS Value FROM sales.CustomerOrders WHERE Id={target}").SingleAsync(ct);
                var keyBytes=SqlCustomerOrderMaintenance.Encode("legacy-key");
                db.AcceptanceRequests.Add(new(){Company=owner,OrderId=target,KeyBytes=keyBytes,KeyHash=SHA256.HashData(keyBytes),RequestBytes=SqlCustomerOrderMaintenance.Encode(oldId.Value,oldVersion.OpaqueValue),ResultVersion=originalResultVersion,CommittedAt=acceptedAt});
                await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
            }
            db.ChangeTracker.Clear();
            await db.Database.MigrateAsync(ct);
            var writer=new SqlCustomerOrderMaintenance(db);
            var legacy=await writer.RecoverAcceptanceAsync(company,actor,oldId,oldVersion,"legacy-key",ct,true);
            Assert.Equal(SqlMaintenanceStatus.Replayed,legacy.Status);Assert.Equal(Convert.ToBase64String(originalResultVersion),legacy.Version!.OpaqueValue);
            Assert.Empty(await db.ClosedAcceptanceKeys.ToListAsync(ct));

            var rollback=await Create("rollback");Assert.Equal(SqlMaintenanceStatus.TechnicalFailure,(await Accept(writer,rollback,"rollback-key",fail:true)).Status);
            Assert.Equal(SqlMaintenanceStatus.UnknownOutcome,(await writer.RecoverAcceptanceAsync(company,actor,rollback.Id,rollback.Version,"rollback-key",ct)).Status);
            Assert.Equal(SqlMaintenanceStatus.Committed,(await Accept(writer,rollback,"rollback-key")).Status);
            Assert.Equal(SqlMaintenanceStatus.Replayed,(await Accept(writer,rollback,"rollback-key")).Status);
            Assert.Equal(SqlMaintenanceStatus.UnknownOutcome,(await writer.RecoverAcceptanceAsync(company,other,rollback.Id,rollback.Version,"rollback-key",ct)).Status);

            Assert.Equal(SqlMaintenanceStatus.UnknownOutcome,(await writer.RecoverAcceptanceAsync(company,other,rollback.Id,new("changed"),"rollback-key",ct)).Status);
            Assert.Equal(SqlMaintenanceStatus.IdempotencyConflict,(await writer.RecoverAcceptanceAsync(company,actor,rollback.Id,new("changed"),"rollback-key",ct)).Status);

            var first=await Create("execution-first");var entered=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);var release=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            await using var executionDb=new SalesOrderPersistenceContext(Options());
            var execution=Accept(new(executionDb),first,"first-key",async()=>{entered.TrySetResult();await release.Task.WaitAsync(ct);});
            try {await entered.Task.WaitAsync(ct);Assert.Equal(SqlMaintenanceStatus.InProgress,(await writer.RecoverAcceptanceAsync(company,actor,first.Id,first.Version,"first-key",ct,true)).Status);}
            finally{release.TrySetResult();}
            Assert.Equal(SqlMaintenanceStatus.Committed,(await execution).Status);
            Assert.Equal(SqlMaintenanceStatus.Replayed,(await writer.RecoverAcceptanceAsync(company,actor,first.Id,first.Version,"first-key",ct,true)).Status);

            var second=await Create("closure-first");var gate=new ClosureGate();await using var closureDb=new SalesOrderPersistenceContext(Options(gate));
            var closure=new SqlCustomerOrderMaintenance(closureDb).RecoverAcceptanceAsync(company,actor,second.Id,second.Version,"second-key",ct,true);
            try {await gate.Entered.Task.WaitAsync(TimeSpan.FromSeconds(15),ct);Assert.Equal(SqlMaintenanceStatus.InProgress,(await Accept(writer,second,"second-key")).Status);}
            finally{gate.Release.TrySetResult();}
            Assert.Equal(SqlMaintenanceStatus.NotApplied,(await closure).Status);
            Assert.Equal(SqlMaintenanceStatus.NotApplied,(await Accept(writer,second,"second-key")).Status);
            Assert.Equal(SqlMaintenanceStatus.NotApplied,(await writer.RecoverAcceptanceAsync(company,actor,second.Id,second.Version,"second-key",ct)).Status);
            Assert.Equal(SqlMaintenanceStatus.UnknownOutcome,(await Accept(writer,second,"second-key",who:other)).Status);
            Assert.Equal(SqlMaintenanceStatus.IdempotencyConflict,(await writer.RecoverAcceptanceAsync(company,actor,second.Id,new("changed"),"second-key",ct)).Status);
            Assert.Equal(SqlMaintenanceStatus.NotFound,(await writer.RecoverAcceptanceAsync(new("foreign"),actor,second.Id,second.Version,"second-key",ct,true)).Status);
            Assert.Equal(0,(await db.Headers.AsNoTracking().SingleAsync(x=>x.Id==InternalIdentityKeyV1.Encode(second.Id.Value),ct)).State);
            Assert.Single(await db.ClosedAcceptanceKeys.ToListAsync(ct));Assert.Equal(3,await db.AcceptanceRequests.CountAsync(ct));
        } finally {await db.Database.EnsureDeletedAsync(CancellationToken.None);}
    }
}
