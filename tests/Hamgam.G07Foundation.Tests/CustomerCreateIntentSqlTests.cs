using System.Data;
using System.Security.Cryptography;
using Hamgam.Foundation.Contracts;
using Hamgam.Application.Party;
using Hamgam.Application.Sales;
using Hamgam.Application.Security;
using Hamgam.Sales.Contracts;
using Hamgam.Sales.Domain;
using Hamgam.Sales.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

public sealed class CustomerCreateIntentSqlTests
{
    private sealed class TestAuthority(Guid current) : ICustomerCreateEnvironmentAuthority { public Task<bool> IsCurrentAsync(Guid candidate,CancellationToken ct) => Task.FromResult(candidate == current); }
    private sealed record TestContext(ActorId Actor,CompanyId Company) : IEffectiveContext;
    private sealed class TestAccess(IEffectiveContext context) : IEffectiveContextAccessor { public ValueTask<IEffectiveContext?> GetAsync(CancellationToken ct)=>ValueTask.FromResult<IEffectiveContext?>(context); }
    private sealed class TestReconciliationPermission(bool allow) : ICustomerCreateReconciliationAuthorizer { public ValueTask<bool> CanReconcileAsync(IEffectiveContext context,CancellationToken ct)=>ValueTask.FromResult(allow); }
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ExecuteAndReconciliationSerializeAtSqlLock(bool executeFirst)
    {
        if(Environment.GetEnvironmentVariable("HAMGAM_BUG001_SQL_TEST")!="1")Assert.Skip("Explicit SQL test opt-in is required.");
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(30));var ct=timeout.Token;
        const string connection="Server=DESKTOP-6BCK795;Database=HamgamERP;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;Pooling=False";
        var options=new DbContextOptionsBuilder<SalesOrderPersistenceContext>().UseSqlServer(connection).Options;var suffix=Guid.NewGuid().ToString("N");
        var company=new CompanyId("BUG001-TEST-"+suffix);var cb=InternalIdentityKeyV1.Encode(company.Value);var actor=new ActorId("BUG001-ACTOR-"+suffix);var ab=InternalIdentityKeyV1.Encode(actor.Value);var key="BUG001-TEST-"+suffix;var environment=Guid.NewGuid();var relationship=new CustomerRelationshipReference("relationship");
        using var buffer=new MemoryStream();using(var w=new BinaryWriter(buffer,System.Text.Encoding.UTF8,true)){w.Write(key.Length);foreach(var c in key)w.Write((ushort)c);}var kb=buffer.ToArray();var hash=SHA256.HashData(kb);
        await using var setup=new SalesOrderPersistenceContext(options);await setup.Database.OpenConnectionAsync(ct);
        await using(var cmd=setup.Database.GetDbConnection().CreateCommand()){cmd.CommandText="SELECT CASE WHEN @@SERVERNAME=N'DESKTOP-6BCK795' AND DB_NAME()=N'HamgamERP' THEN 1 ELSE 0 END";Assert.Equal(1,Convert.ToInt32(await cmd.ExecuteScalarAsync(ct)));}
        try {
            Assert.Equal(AtomicOrderCreateStatus.Prepared,await new SqlCustomerOrderCreator(setup,new TestAuthority(environment)).PrepareGuardedAsync(company,actor,relationship,[],key,environment,ct));
            await using var winner=new SalesOrderPersistenceContext(options);await using var winnerTx=await winner.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            if(executeFirst) {
                var staged=await new SqlCustomerOrderCreator(winner,new TestAuthority(environment)).CreateGuardedWithActorAsync(company,new("BUG001-ORDER-"+suffix),relationship,[],key,_=>Task.FromResult(true),actor,new(environment,0,1),ct);
                Assert.Equal(AtomicOrderCreateStatus.PendingCommit,staged.Status);
            } else Assert.True(await new CustomerCreateIntentStore(winner).FencePreparedAsync(cb,hash,kb,ab,environment,ct));
            await using var loser=new SalesOrderPersistenceContext(options);await loser.Database.OpenConnectionAsync(ct);int session;
            await using(var cmd=loser.Database.GetDbConnection().CreateCommand()){cmd.CommandText="SELECT @@SPID";session=Convert.ToInt32(await cmd.ExecuteScalarAsync(ct));}
            Task<AtomicOrderCreateStatus> competing;
            if(executeFirst) competing=new CustomerCreateReconciliation(new TestAccess(new TestContext(actor,company)),new TestReconciliationPermission(true),new SqlCustomerOrderCreator(loser,new TestAuthority(environment))).FencePreparedAsync(key,environment,ct);
            else competing=ExecuteLoser();
            async Task<AtomicOrderCreateStatus> ExecuteLoser() => (await new SqlCustomerOrderCreator(loser,new TestAuthority(environment)).CreateGuardedWithActorAsync(company,new("BUG001-ORDER-"+suffix),relationship,[],key,_=>Task.FromResult(true),actor,new(environment,0,1),ct)).Status;
            await using var observer=new SalesOrderPersistenceContext(options);await observer.Database.OpenConnectionAsync(ct);bool blocked=false;
            while(!blocked && !competing.IsCompleted){await using var cmd=observer.Database.GetDbConnection().CreateCommand();cmd.CommandText="SELECT COUNT(*) FROM sys.dm_exec_requests WHERE session_id=@session AND blocking_session_id<>0 AND wait_type LIKE 'LCK%'";var p=cmd.CreateParameter();p.ParameterName="@session";p.Value=session;cmd.Parameters.Add(p);blocked=Convert.ToInt32(await cmd.ExecuteScalarAsync(ct))==1;if(!blocked)await Task.Delay(30,ct);}
            Assert.True(blocked,"SQL Server did not report the competing key-range lock wait.");await winnerTx.CommitAsync(ct);
            Assert.Equal(executeFirst?AtomicOrderCreateStatus.Replayed:AtomicOrderCreateStatus.RecoveryUnavailable,await competing.WaitAsync(ct));
            await using var verify=new SalesOrderPersistenceContext(options);
            Assert.Equal(executeFirst?1:0,await verify.Headers.AsNoTracking().CountAsync(x=>x.Company==cb,ct));
            Assert.Equal(executeFirst?1:0,await verify.Requests.AsNoTracking().CountAsync(x=>x.Company==cb && x.KeyHash==hash,ct));
            Assert.True(await verify.CustomerCreateIntents.AsNoTracking().AnyAsync(x=>x.Company==cb && x.KeyHash==hash && x.State==(executeFirst?1:2),ct));
        } finally {
            await setup.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM [sales].[CustomerOrderCreateRequests] WHERE [Company]={cb} AND [KeyHash]={hash} AND [KeyBytes]={kb}",CancellationToken.None);
            await setup.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM [sales].[CustomerOrders] WHERE [Company]={cb}",CancellationToken.None);
            await setup.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM [sales].[CustomerOrderNumberCounters] WHERE [Company]={cb}",CancellationToken.None);
            await setup.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM [sales].[CustomerCreateIntents] WHERE [Company]={cb} AND [KeyHash]={hash} AND [KeyBytes]={kb}",CancellationToken.None);
        }
    }
    [Fact]
    public async Task ReconciliationRequiresIndependentPermissionAndPersistsFence()
    {
        if(Environment.GetEnvironmentVariable("HAMGAM_BUG001_SQL_TEST")!="1")Assert.Skip("Explicit SQL test opt-in is required.");
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(30));var ct=timeout.Token;
        const string connection="Server=DESKTOP-6BCK795;Database=HamgamERP;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;Pooling=False";
        var options=new DbContextOptionsBuilder<SalesOrderPersistenceContext>().UseSqlServer(connection).Options;var suffix=Guid.NewGuid().ToString("N");
        var company=new CompanyId("BUG001-TEST-"+suffix);var cb=InternalIdentityKeyV1.Encode(company.Value);var actor=new ActorId("BUG001-ACTOR-"+suffix);var key="BUG001-TEST-"+suffix;var environment=Guid.NewGuid();
        using var buffer=new MemoryStream();using(var w=new BinaryWriter(buffer,System.Text.Encoding.UTF8,true)){w.Write(key.Length);foreach(var c in key)w.Write((ushort)c);}var kb=buffer.ToArray();var hash=SHA256.HashData(kb);
        await using var db=new SalesOrderPersistenceContext(options);await db.Database.OpenConnectionAsync(ct);
        await using(var cmd=db.Database.GetDbConnection().CreateCommand()){cmd.CommandText="SELECT CASE WHEN @@SERVERNAME=N'DESKTOP-6BCK795' AND DB_NAME()=N'HamgamERP' THEN 1 ELSE 0 END";Assert.Equal(1,Convert.ToInt32(await cmd.ExecuteScalarAsync(ct)));}
        try {
            var writer=new SqlCustomerOrderCreator(db,new TestAuthority(environment));var context=new TestAccess(new TestContext(actor,company));
            Assert.Equal(AtomicOrderCreateStatus.Prepared,await writer.PrepareGuardedAsync(company,actor,new("relationship"),[],key,environment,ct));
            Assert.Equal(AtomicOrderCreateStatus.RecoveryUnavailable,await new CustomerCreateReconciliation(context,new TestReconciliationPermission(false),writer).FencePreparedAsync(key,environment,ct));
            Assert.Equal(AtomicOrderCreateStatus.Prepared,(await writer.RecoverGuardedAsync(company,actor,key,environment,ct)).Status);
            Assert.Equal(AtomicOrderCreateStatus.Fenced,await new CustomerCreateReconciliation(context,new TestReconciliationPermission(true),writer).FencePreparedAsync(key,environment,ct));
            Assert.Equal(AtomicOrderCreateStatus.Fenced,(await writer.RecoverGuardedAsync(company,actor,key,environment,ct)).Status);
            Assert.True(await db.CustomerCreateIntents.AsNoTracking().AnyAsync(x=>x.Company==cb && x.KeyHash==hash && x.State==2 && x.ReconciledBy!=null,ct));
            Assert.False(await db.Headers.AsNoTracking().AnyAsync(x=>x.Company==cb,ct));
        } finally {await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM [sales].[CustomerCreateIntents] WHERE [Company]={cb} AND [KeyHash]={hash} AND [KeyBytes]={kb}",CancellationToken.None);}
        Assert.False(await db.CustomerCreateIntents.AsNoTracking().AnyAsync(x=>x.Company==cb && x.KeyHash==hash,ct));
    }
    [Fact]
    public async Task RetirementWaitsForEnvironmentValidationTransaction()
    {
        if(Environment.GetEnvironmentVariable("HAMGAM_BUG001_SQL_TEST")!="1")Assert.Skip("Explicit SQL test opt-in is required.");
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(30));var ct=timeout.Token;
        const string connection="Server=DESKTOP-6BCK795;Database=HamgamERP;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;Pooling=False";
        var options=new DbContextOptionsBuilder<SalesOrderPersistenceContext>().UseSqlServer(connection).Options;var generation=Guid.NewGuid();var actor=InternalIdentityKeyV1.Encode("BUG001-TEST-"+Guid.NewGuid().ToString("N"));
        await using var db=new SalesOrderPersistenceContext(options);await db.Database.OpenConnectionAsync(ct);
        await using(var cmd=db.Database.GetDbConnection().CreateCommand()){cmd.CommandText="SELECT CASE WHEN @@SERVERNAME=N'DESKTOP-6BCK795' AND DB_NAME()=N'HamgamERP' THEN 1 ELSE 0 END";Assert.Equal(1,Convert.ToInt32(await cmd.ExecuteScalarAsync(ct)));}
        try {
            Assert.False(await db.CustomerCreateEnvironments.AsNoTracking().AnyAsync(ct));
            db.CustomerCreateEnvironments.Add(new(){Id=1,Generation=generation,Active=true,UpdatedAt=DateTimeOffset.UtcNow,UpdatedBy=actor});await db.SaveChangesAsync(ct);db.ChangeTracker.Clear();
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            Assert.True(await new SqlCustomerCreateEnvironmentAuthority(db,generation.ToString("D")).IsCurrentAsync(generation,ct));
            await using var other=new SalesOrderPersistenceContext(options);await other.Database.OpenConnectionAsync(ct);int session;
            await using(var cmd=other.Database.GetDbConnection().CreateCommand()){cmd.CommandText="SELECT @@SPID";session=Convert.ToInt32(await cmd.ExecuteScalarAsync(ct));}
            await using var retiring=await other.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            var attempt=CustomerCreateEnvironmentTransition.RetireAsync(other,generation,actor,ct);
            await using var observer=new SalesOrderPersistenceContext(options);await observer.Database.OpenConnectionAsync(ct);
            bool blocked=false;
            while(!blocked && !attempt.IsCompleted){await using var cmd=observer.Database.GetDbConnection().CreateCommand();cmd.CommandText="SELECT COUNT(*) FROM sys.dm_exec_requests WHERE session_id=@session AND blocking_session_id<>0 AND wait_type LIKE 'LCK%'";var p=cmd.CreateParameter();p.ParameterName="@session";p.Value=session;cmd.Parameters.Add(p);blocked=Convert.ToInt32(await cmd.ExecuteScalarAsync(ct))==1;if(!blocked)await Task.Delay(30,ct);}
            Assert.True(blocked,"SQL Server did not report the retirement lock wait.");
            await tx.CommitAsync(ct);Assert.True(await attempt);await retiring.CommitAsync(ct);
            await using var verify=new SalesOrderPersistenceContext(options);await using var verifyTx=await verify.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            Assert.False(await new SqlCustomerCreateEnvironmentAuthority(verify,generation.ToString("D")).IsCurrentAsync(generation,ct));await verifyTx.RollbackAsync(ct);
        } finally {await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM [sales].[CustomerCreateEnvironment] WHERE [Id]=1 AND [Generation]={generation} AND [UpdatedBy]={actor}",CancellationToken.None);}
        Assert.False(await db.CustomerCreateEnvironments.AsNoTracking().AnyAsync(ct));
    }
    [Fact]
    public async Task ConcreteEnvironmentAuthorityChecksMarkerAndRetirementInTransaction()
    {
        if (Environment.GetEnvironmentVariable("HAMGAM_BUG001_SQL_TEST") != "1") Assert.Skip("Explicit SQL test opt-in is required.");
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(30));var ct=timeout.Token;
        const string connection="Server=DESKTOP-6BCK795;Database=HamgamERP;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;Pooling=False";
        var options=new DbContextOptionsBuilder<SalesOrderPersistenceContext>().UseSqlServer(connection).Options;
        await using var db=new SalesOrderPersistenceContext(options);await db.Database.OpenConnectionAsync(ct);
        await using(var cmd=db.Database.GetDbConnection().CreateCommand()){cmd.CommandText="SELECT CASE WHEN @@SERVERNAME=N'DESKTOP-6BCK795' AND DB_NAME()=N'HamgamERP' THEN 1 ELSE 0 END";Assert.Equal(1,Convert.ToInt32(await cmd.ExecuteScalarAsync(ct)));}
        var generation=Guid.NewGuid();
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        Assert.False(await db.CustomerCreateEnvironments.AnyAsync(ct));
        Assert.False(await new SqlCustomerCreateEnvironmentAuthority(db,generation.ToString("D")).IsCurrentAsync(generation,ct));
        db.CustomerCreateEnvironments.Add(new(){Id=1,Generation=generation,Active=true,UpdatedAt=DateTimeOffset.UtcNow,UpdatedBy=[1]});await db.SaveChangesAsync(ct);
        Assert.False(await new SqlCustomerCreateEnvironmentAuthority(db,null).IsCurrentAsync(generation,ct));
        Assert.False(await new SqlCustomerCreateEnvironmentAuthority(db,"invalid").IsCurrentAsync(generation,ct));
        Assert.False(await new SqlCustomerCreateEnvironmentAuthority(db,Guid.NewGuid().ToString("D")).IsCurrentAsync(generation,ct));
        var otherGeneration=Guid.NewGuid();Assert.False(await new SqlCustomerCreateEnvironmentAuthority(db,otherGeneration.ToString("D")).IsCurrentAsync(otherGeneration,ct));
        var authority=new SqlCustomerCreateEnvironmentAuthority(db,generation.ToString("D"));
        Assert.False(await authority.IsCurrentAsync(Guid.NewGuid(),ct));Assert.True(await authority.IsCurrentAsync(generation,ct));
        var suffix=Guid.NewGuid().ToString("N");var company=new CompanyId("BUG001-TEST-"+suffix);var cb=InternalIdentityKeyV1.Encode(company.Value);var actor=new ActorId("BUG001-ACTOR-"+suffix);var key="BUG001-TEST-"+suffix;var relation=new CustomerRelationshipReference("relationship");
        var legacyValidated=false;
        var legacy=await new SqlCustomerOrderCreator(db).CreateWithActorAsync(company,new("BUG001-LEGACY-"+suffix),relation,[],key,_=>{legacyValidated=true;return Task.FromResult(true);},actor,ct);
        Assert.Equal(AtomicOrderCreateStatus.RecoveryUnavailable,legacy.Status);Assert.False(legacyValidated);
        using var buffer=new MemoryStream();using(var writer=new BinaryWriter(buffer,System.Text.Encoding.UTF8,true)){writer.Write(key.Length);foreach(var c in key)writer.Write((ushort)c);}var kb=buffer.ToArray();var hash=SHA256.HashData(kb);
        Assert.True(await new CustomerCreateIntentStore(db).PrepareAsync(new(){Company=cb,KeyHash=hash,KeyBytes=kb,Actor=InternalIdentityKeyV1.Encode(actor.Value),EnvironmentId=generation,State=0,Generation=0,BindingVersion=1,RequestBytes=SqlCustomerOrderCreator.EncodeRequest(relation,[]),CreatedAt=DateTimeOffset.UtcNow},ct));
        var created=await new SqlCustomerOrderCreator(db,authority).CreateGuardedWithActorAsync(company,new("BUG001-ORDER-"+suffix),relation,[],key,_=>Task.FromResult(true),actor,new(generation,0,1),ct);
        Assert.Equal(AtomicOrderCreateStatus.PendingCommit,created.Status);
        Assert.True(await db.Headers.AsNoTracking().AnyAsync(x=>x.Company==cb,ct));
        Assert.True(await CustomerCreateEnvironmentTransition.RetireAsync(db,generation,[1],ct));
        Assert.False(await authority.IsCurrentAsync(generation,ct));await tx.RollbackAsync(ct);
        await using var verify=new SalesOrderPersistenceContext(options);Assert.False(await verify.CustomerCreateEnvironments.AsNoTracking().AnyAsync(ct));Assert.False(await verify.Headers.AsNoTracking().AnyAsync(x=>x.Company==cb,ct));
    }
    [Fact]
    public async Task GuardedOuterTransactionRollbackLeavesPreparedIntentAndNoBusinessResult()
    {
        if (Environment.GetEnvironmentVariable("HAMGAM_BUG001_SQL_TEST") != "1") Assert.Skip("Explicit SQL test opt-in is required.");
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(30));var ct=timeout.Token;
        const string connection="Server=DESKTOP-6BCK795;Database=HamgamERP;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;Pooling=False";
        var options=new DbContextOptionsBuilder<SalesOrderPersistenceContext>().UseSqlServer(connection).Options;var suffix=Guid.NewGuid().ToString("N");
        var company=new CompanyId("BUG001-TEST-"+suffix);var cb=InternalIdentityKeyV1.Encode(company.Value);var actor=new ActorId("BUG001-ACTOR-"+suffix);var ab=InternalIdentityKeyV1.Encode(actor.Value);var key="BUG001-TEST-"+suffix;var env=Guid.NewGuid();var relationship=new CustomerRelationshipReference("relationship");
        using var buffer=new MemoryStream();using(var writer=new BinaryWriter(buffer,System.Text.Encoding.UTF8,true)){writer.Write(key.Length);foreach(var c in key)writer.Write((ushort)c);}var kb=buffer.ToArray();var hash=SHA256.HashData(kb);
        await using var db=new SalesOrderPersistenceContext(options);await db.Database.OpenConnectionAsync(ct);
        await using(var cmd=db.Database.GetDbConnection().CreateCommand()){cmd.CommandText="SELECT CASE WHEN @@SERVERNAME=N'DESKTOP-6BCK795' AND DB_NAME()=N'HamgamERP' THEN 1 ELSE 0 END";Assert.Equal(1,Convert.ToInt32(await cmd.ExecuteScalarAsync(ct)));}
        try {
            await using(var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct)){
                Assert.True(await new CustomerCreateIntentStore(db).PrepareAsync(new(){Company=cb,KeyHash=hash,KeyBytes=kb,Actor=ab,EnvironmentId=env,Generation=0,State=0,BindingVersion=1,RequestBytes=SqlCustomerOrderCreator.EncodeRequest(relationship,[]),CreatedAt=DateTimeOffset.UtcNow},ct));await tx.CommitAsync(ct);
            }
            await using(var work=new SalesOrderPersistenceContext(options))
            await using(var tx=await work.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct)){
                var result=await new SqlCustomerOrderCreator(work,new TestAuthority(env)).CreateGuardedWithActorAsync(company,new("BUG001-ORDER-"+suffix),relationship,[],key,_=>Task.FromResult(true),actor,new(env,0,1),ct);
                Assert.Equal(AtomicOrderCreateStatus.PendingCommit,result.Status);await tx.RollbackAsync(ct);
            }
            await using var verify=new SalesOrderPersistenceContext(options);
            Assert.False(await verify.Headers.AsNoTracking().AnyAsync(x=>x.Company==cb,ct));Assert.False(await verify.Requests.AsNoTracking().AnyAsync(x=>x.Company==cb,ct));Assert.False(await verify.Counters.AsNoTracking().AnyAsync(x=>x.Company==cb,ct));
            Assert.True(await verify.CustomerCreateIntents.AsNoTracking().AnyAsync(x=>x.Company==cb && x.KeyHash==hash && x.State==0,ct));
        } finally {await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM [sales].[CustomerCreateIntents] WHERE [Company]={cb} AND [KeyHash]={hash} AND [KeyBytes]={kb}",CancellationToken.None);}
        await using var check=new SalesOrderPersistenceContext(options);Assert.False(await check.CustomerCreateIntents.AsNoTracking().AnyAsync(x=>x.Company==cb && x.KeyHash==hash,ct));
    }
    [Fact]
    public async Task GuardedCommitAndReplayPreserveOneOrderAndOriginalOutcome()
    {
        if (Environment.GetEnvironmentVariable("HAMGAM_BUG001_SQL_TEST") != "1") Assert.Skip("Explicit SQL test opt-in is required.");
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(30));var ct=timeout.Token;
        const string connection="Server=DESKTOP-6BCK795;Database=HamgamERP;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;Pooling=False";
        var options=new DbContextOptionsBuilder<SalesOrderPersistenceContext>().UseSqlServer(connection).Options;
        var suffix=Guid.NewGuid().ToString("N");var company=new CompanyId("BUG001-TEST-"+suffix);var cb=InternalIdentityKeyV1.Encode(company.Value);
        var key="BUG001-TEST-"+suffix;var actor=new ActorId("BUG001-ACTOR-"+suffix);var ab=InternalIdentityKeyV1.Encode(actor.Value);var env=Guid.NewGuid();var relationship=new CustomerRelationshipReference("relationship");
        using var buffer=new MemoryStream();using(var writer=new BinaryWriter(buffer,System.Text.Encoding.UTF8,true)){writer.Write(key.Length);foreach(var c in key)writer.Write((ushort)c);}var kb=buffer.ToArray();var hash=SHA256.HashData(kb);
        await using var db=new SalesOrderPersistenceContext(options);await db.Database.OpenConnectionAsync(ct);
        await using(var cmd=db.Database.GetDbConnection().CreateCommand()){cmd.CommandText="SELECT CASE WHEN @@SERVERNAME=N'DESKTOP-6BCK795' AND DB_NAME()=N'HamgamERP' THEN 1 ELSE 0 END";Assert.Equal(1,Convert.ToInt32(await cmd.ExecuteScalarAsync(ct)));}
        try {
            var prepare=new SqlCustomerOrderCreator(db,new TestAuthority(env));
            Assert.Equal(AtomicOrderCreateStatus.Prepared,await prepare.PrepareGuardedAsync(company,actor,relationship,[],key,env,ct));
            Assert.Equal(AtomicOrderCreateStatus.Prepared,await prepare.PrepareGuardedAsync(company,actor,relationship,[],key,env,ct));
            Assert.Equal(AtomicOrderCreateStatus.Conflict,await prepare.PrepareGuardedAsync(company,actor,new("different-relationship"),[],key,env,ct));
            await using(var mismatchDb=new SalesOrderPersistenceContext(options)) {
                var mismatchWriter=new SqlCustomerOrderCreator(mismatchDb,new TestAuthority(env));
                Assert.Equal(AtomicOrderCreateStatus.RecoveryUnavailable,(await mismatchWriter.RecoverGuardedAsync(company,new("other-actor"),key,env,ct)).Status);
                Assert.Equal(AtomicOrderCreateStatus.RecoveryUnavailable,(await mismatchWriter.RecoverGuardedAsync(new("BUG001-OTHER-"+suffix),actor,key,env,ct)).Status);
                Assert.Equal(AtomicOrderCreateStatus.RecoveryUnavailable,(await mismatchWriter.RecoverGuardedAsync(company,actor,key,Guid.NewGuid(),ct)).Status);
            }
            await using var writerDb=new SalesOrderPersistenceContext(options);var writer=new SqlCustomerOrderCreator(writerDb,new TestAuthority(env));var validations=0;
            Task<bool> Validate(CancellationToken _){validations++;return Task.FromResult(true);}
            var result=await writer.CreateGuardedWithActorAsync(company,new("BUG001-ORDER-"+suffix),relationship,[],key,Validate,actor,new(env,0,1),ct);
            Assert.Equal(AtomicOrderCreateStatus.Created,result.Status);Assert.NotNull(result.Order);Assert.NotNull(result.Version);
            await using var replayDb=new SalesOrderPersistenceContext(options);
            var replay=await new SqlCustomerOrderCreator(replayDb,new TestAuthority(env)).CreateGuardedWithActorAsync(company,new("BUG001-OTHER-"+suffix),relationship,[],key,Validate,actor,new(env,0,1),ct);
            Assert.Equal(AtomicOrderCreateStatus.Replayed,replay.Status);Assert.Equal(result.Order.Id,replay.Order!.Id);Assert.Equal(result.Order.BusinessNumber,replay.Order.BusinessNumber);Assert.Equal(result.Version,replay.Version);Assert.Equal(1,validations);
            await using var recoveryDb=new SalesOrderPersistenceContext(options);
            var recovered=await new SqlCustomerOrderCreator(recoveryDb,new TestAuthority(env)).RecoverGuardedAsync(company,actor,key,env,ct);
            Assert.Equal(AtomicOrderCreateStatus.Replayed,recovered.Status);Assert.Equal(result.Order.Id,recovered.Order!.Id);Assert.Equal(result.Version,recovered.Version);Assert.Equal(1,validations);
            await using var fenceDb=new SalesOrderPersistenceContext(options);
            Assert.Equal(AtomicOrderCreateStatus.Replayed,await new SqlCustomerOrderCreator(fenceDb,new TestAuthority(env)).FencePreparedGuardedAsync(company,actor,key,env,ct));
            Assert.Equal(1,await db.Headers.AsNoTracking().CountAsync(x=>x.Company==cb,ct));Assert.Equal(1,await db.Requests.AsNoTracking().CountAsync(x=>x.Company==cb && x.KeyHash==hash,ct));Assert.Equal(1,await db.CustomerCreateIntents.AsNoTracking().CountAsync(x=>x.Company==cb && x.KeyHash==hash && x.State==1,ct));
        } finally {
            await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM [sales].[CustomerOrderCreateRequests] WHERE [Company]={cb} AND [KeyHash]={hash} AND [KeyBytes]={kb}",CancellationToken.None);
            await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM [sales].[CustomerOrders] WHERE [Company]={cb}",CancellationToken.None);
            await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM [sales].[CustomerOrderNumberCounters] WHERE [Company]={cb}",CancellationToken.None);
            await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM [sales].[CustomerCreateIntents] WHERE [Company]={cb} AND [KeyHash]={hash} AND [KeyBytes]={kb}",CancellationToken.None);
        }
        Assert.False(await db.Headers.AsNoTracking().AnyAsync(x=>x.Company==cb,ct));Assert.False(await db.Requests.AsNoTracking().AnyAsync(x=>x.Company==cb,ct));Assert.False(await db.CustomerCreateIntents.AsNoTracking().AnyAsync(x=>x.Company==cb,ct));
    }
    [Fact]
    public async Task ConcurrentIdenticalPrepareSerializesAcrossConnections()
    {
        if (Environment.GetEnvironmentVariable("HAMGAM_BUG001_SQL_TEST") != "1") Assert.Skip("Explicit SQL test opt-in is required.");
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(30));var ct=timeout.Token;
        const string connection="Server=DESKTOP-6BCK795;Database=HamgamERP;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;Pooling=False";
        var options=new DbContextOptionsBuilder<SalesOrderPersistenceContext>().UseSqlServer(connection).Options;
        var suffix=Guid.NewGuid().ToString("N");var cb=InternalIdentityKeyV1.Encode("BUG001-TEST-"+suffix);var key=System.Text.Encoding.UTF8.GetBytes("BUG001-TEST-"+suffix);var hash=SHA256.HashData(key);var actor=InternalIdentityKeyV1.Encode("BUG001-ACTOR-"+suffix);var environment=Guid.NewGuid();
        CustomerCreateIntentRow Row()=>new(){Company=cb,KeyHash=hash,KeyBytes=key,Actor=actor,EnvironmentId=environment,Generation=0,State=0,BindingVersion=1,RequestBytes=[1,2,3],CreatedAt=DateTimeOffset.UtcNow};
        await using var db=new SalesOrderPersistenceContext(options);await db.Database.OpenConnectionAsync(ct);
        await using(var cmd=db.Database.GetDbConnection().CreateCommand()){cmd.CommandText="SELECT CASE WHEN @@SERVERNAME=N'DESKTOP-6BCK795' AND DB_NAME()=N'HamgamERP' THEN 1 ELSE 0 END";Assert.Equal(1,Convert.ToInt32(await cmd.ExecuteScalarAsync(ct)));}
        try {
            await using var first=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            Assert.True(await new CustomerCreateIntentStore(db).PrepareAsync(Row(),ct));
            var ready=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var competing=Task.Run(async()=>{await using var other=new SalesOrderPersistenceContext(options);await using var tx=await other.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);ready.SetResult();var replay=await new CustomerCreateIntentStore(other).PrepareAsync(Row(),ct);await tx.CommitAsync(ct);return replay;},ct);
            await ready.Task.WaitAsync(ct);await first.CommitAsync(ct);Assert.True(await competing.WaitAsync(ct));
            Assert.Equal(1,await db.CustomerCreateIntents.AsNoTracking().CountAsync(x=>x.Company==cb && x.KeyHash==hash && x.State==0,ct));
        } finally {await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM [sales].[CustomerCreateIntents] WHERE [Company]={cb} AND [KeyHash]={hash} AND [KeyBytes]={key}",CancellationToken.None);}
        Assert.False(await db.CustomerCreateIntents.AsNoTracking().AnyAsync(x=>x.Company==cb && x.KeyHash==hash,ct));
    }
    [Fact]
    public async Task CommittedLegacyReceiptCannotBeReplacedByNegativeIdentity()
    {
        if (Environment.GetEnvironmentVariable("HAMGAM_BUG001_SQL_TEST") != "1") Assert.Skip("Explicit SQL test opt-in is required.");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30)); var ct=timeout.Token;
        const string connection="Server=DESKTOP-6BCK795;Database=HamgamERP;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;Pooling=False";
        var options=new DbContextOptionsBuilder<SalesOrderPersistenceContext>().UseSqlServer(connection).Options;
        var suffix=Guid.NewGuid().ToString("N");var company=new CompanyId("BUG001-TEST-"+suffix);var cb=InternalIdentityKeyV1.Encode(company.Value);
        var key="BUG001-TEST-"+suffix;var actor=new ActorId("BUG001-ACTOR-"+suffix);var ab=InternalIdentityKeyV1.Encode(actor.Value);
        using var buffer=new MemoryStream();using(var writer=new BinaryWriter(buffer,System.Text.Encoding.UTF8,true)){writer.Write(key.Length);foreach(var c in key)writer.Write((ushort)c);}var kb=buffer.ToArray();var hash=SHA256.HashData(kb);
        await using var db=new SalesOrderPersistenceContext(options);await db.Database.OpenConnectionAsync(ct);
        await using(var cmd=db.Database.GetDbConnection().CreateCommand()){cmd.CommandText="SELECT CASE WHEN @@SERVERNAME=N'DESKTOP-6BCK795' AND DB_NAME()=N'HamgamERP' THEN 1 ELSE 0 END";Assert.Equal(1,Convert.ToInt32(await cmd.ExecuteScalarAsync(ct)));}
        try {
            var created=await new SqlCustomerOrderCreator(db).CreateWithActorAsync(company,new("BUG001-ORDER-"+suffix),new("relationship"),[],key,_=>Task.FromResult(true),actor,ct);
            Assert.Equal(AtomicOrderCreateStatus.Created,created.Status);
            await using(var fenceDb=new SalesOrderPersistenceContext(options))
            await using(var tx=await fenceDb.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct)) {
                var store=new CustomerCreateIntentStore(fenceDb);
                Assert.False(await store.FenceNewIdentityAsync(cb,kb,ab,Guid.NewGuid(),ct));
                var proposed=new CustomerCreateIntentRow{Company=cb,KeyHash=hash,KeyBytes=kb,Actor=ab,EnvironmentId=Guid.NewGuid(),Generation=0,State=0,BindingVersion=1,RequestBytes=[1],CreatedAt=DateTimeOffset.UtcNow};
                Assert.False(await store.PrepareAsync(proposed,ct));await tx.CommitAsync(ct);
            }
            Assert.True(await db.Requests.AsNoTracking().AnyAsync(x=>x.Company==cb && x.KeyHash==hash,ct));
            Assert.True(await db.Headers.AsNoTracking().AnyAsync(x=>x.Company==cb,ct));
            Assert.False(await db.CustomerCreateIntents.AsNoTracking().AnyAsync(x=>x.Company==cb,ct));
        } finally {
            await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM [sales].[CustomerOrderCreateRequests] WHERE [Company]={cb} AND [KeyHash]={hash} AND [KeyBytes]={kb}",CancellationToken.None);
            await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM [sales].[CustomerOrders] WHERE [Company]={cb}",CancellationToken.None);
            await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM [sales].[CustomerOrderNumberCounters] WHERE [Company]={cb}",CancellationToken.None);
        }
        Assert.False(await db.Headers.AsNoTracking().AnyAsync(x=>x.Company==cb,ct));
        Assert.False(await db.Requests.AsNoTracking().AnyAsync(x=>x.Company==cb,ct));
        Assert.False(await db.Counters.AsNoTracking().AnyAsync(x=>x.Company==cb,ct));
    }
    [Fact]
    public async Task CommittedFenceBlocksBothLegacySqlWriters()
    {
        if (Environment.GetEnvironmentVariable("HAMGAM_BUG001_SQL_TEST") != "1") Assert.Skip("Explicit SQL test opt-in is required.");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var ct = timeout.Token;
        const string connection = "Server=DESKTOP-6BCK795;Database=HamgamERP;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;Pooling=False";
        var options = new DbContextOptionsBuilder<SalesOrderPersistenceContext>().UseSqlServer(connection).Options;
        var suffix = Guid.NewGuid().ToString("N");
        var company = new CompanyId("BUG001-TEST-" + suffix);
        var companyBytes = InternalIdentityKeyV1.Encode(company.Value);
        var key = "BUG001-TEST-" + suffix;
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, true)) { writer.Write(key.Length); foreach (var c in key) writer.Write((ushort)c); }
        var keyBytes = stream.ToArray(); var hash = SHA256.HashData(keyBytes);
        var actor = new ActorId("BUG001-ACTOR-" + suffix);
        var environment = Guid.NewGuid();
        await using var db = new SalesOrderPersistenceContext(options);
        await db.Database.OpenConnectionAsync(ct);
        await using (var command = db.Database.GetDbConnection().CreateCommand())
        {
            command.CommandText = "SELECT CASE WHEN @@SERVERNAME=N'DESKTOP-6BCK795' AND DB_NAME()=N'HamgamERP' THEN 1 ELSE 0 END";
            Assert.Equal(1, Convert.ToInt32(await command.ExecuteScalarAsync(ct)));
        }
        try
        {
            await using (var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct))
            {
                Assert.True(await new CustomerCreateIntentStore(db).FenceNewIdentityAsync(companyBytes,keyBytes,InternalIdentityKeyV1.Encode(actor.Value),environment,ct));
                await tx.CommitAsync(ct);
            }
            await using var other = new SalesOrderPersistenceContext(options);
            var creator = new SqlCustomerOrderCreator(other);
            var validated = false;
            Task<bool> Validate(CancellationToken _) { validated = true; return Task.FromResult(true); }
            var first = await creator.CreateAsync(company,new("BUG001-ORDER-" + suffix),new("relationship"),[],key,Validate,ct);
            var second = await creator.CreateWithActorAsync(company,new("BUG001-ORDER2-" + suffix),new("relationship"),[],key,Validate,actor,ct);
            Assert.Equal(AtomicOrderCreateStatus.RecoveryUnavailable,first.Status);
            Assert.Equal(AtomicOrderCreateStatus.RecoveryUnavailable,second.Status);
            Assert.False(validated);
            await using (var late = new SalesOrderPersistenceContext(options))
            await using (var tx = await late.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct))
            {
                var proposed = new CustomerCreateIntentRow { Company=companyBytes,KeyHash=hash,KeyBytes=keyBytes,Actor=InternalIdentityKeyV1.Encode(actor.Value),EnvironmentId=environment,Generation=0,State=0,BindingVersion=1,RequestBytes=[1],CreatedAt=DateTimeOffset.UtcNow };
                Assert.False(await new CustomerCreateIntentStore(late).PrepareAsync(proposed,ct));
                await tx.RollbackAsync(ct);
            }
            await using (var guarded = new SalesOrderPersistenceContext(options))
            {
                var result = await new SqlCustomerOrderCreator(guarded,new TestAuthority(environment)).CreateGuardedWithActorAsync(company,new("BUG001-ORDER3-" + suffix),new("relationship"),[],key,Validate,actor,new(environment,0,1),ct);
                Assert.Equal(AtomicOrderCreateStatus.RecoveryUnavailable,result.Status);
                Assert.False(validated);
            }
            Assert.False(await db.Headers.AsNoTracking().AnyAsync(x => x.Company == companyBytes,ct));
            Assert.False(await db.Requests.AsNoTracking().AnyAsync(x => x.Company == companyBytes,ct));
            Assert.True(await db.CustomerCreateIntents.AsNoTracking().AnyAsync(x => x.Company == companyBytes && x.KeyHash == hash && x.State == 2,ct));
        }
        finally
        {
            // Isolated synthetic identity; never delete other evidence.
            await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM [sales].[CustomerCreateIntents] WHERE [Company]={companyBytes} AND [KeyHash]={hash} AND [KeyBytes]={keyBytes}",CancellationToken.None);
        }
        Assert.False(await db.CustomerCreateIntents.AsNoTracking().AnyAsync(x=>x.Company==companyBytes && x.KeyHash==hash,ct));
    }
}
