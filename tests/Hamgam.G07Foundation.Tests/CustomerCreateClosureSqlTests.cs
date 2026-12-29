using System.Data.Common;
using Hamgam.Application.Party;
using Hamgam.Application.Sales;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Contracts;
using Hamgam.Sales.Domain;
using Hamgam.Sales.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;

public sealed class CustomerCreateClosureSqlTests
{
    private sealed record Scope(ActorId Actor,CompanyId Company) : IEffectiveContext;
    private sealed class Context(Scope scope) : IEffectiveContextAccessor
    {
        public ValueTask<IEffectiveContext?> GetAsync(CancellationToken ct) => ValueTask.FromResult<IEffectiveContext?>(scope);
    }
    private sealed class Grant : ICustomerCreateReconciliationAuthorizer
    {
        public ValueTask<bool> CanReconcileAsync(IEffectiveContext context,CancellationToken ct) => ValueTask.FromResult(true);
    }
    private sealed class IntentGate(bool insert) : DbCommandInterceptor
    {
        private readonly string statement=insert?"INSERT INTO [sales].[CustomerCreateIntents]":"WITH (UPDLOCK,HOLDLOCK)";
        public readonly TaskCompletionSource Entered=new(TaskCreationOptions.RunContinuationsAsynchronously);
        public readonly TaskCompletionSource Release=new(TaskCreationOptions.RunContinuationsAsynchronously);
        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData,InterceptionResult<DbDataReader> result,CancellationToken cancellationToken=default)
        {
            if(command.CommandText.Contains(statement,StringComparison.Ordinal))
            {
                Entered.TrySetResult();
                if(insert)await Release.Task.WaitAsync(cancellationToken);
            }
            return result;
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Legacy_key_closure_and_creation_serialize_without_duplicate_or_cross_scope_outcomes(bool createFirst)
    {
        var server=Environment.GetEnvironmentVariable("HAMGAM_BUG003_SQL_SERVER");
        if(string.IsNullOrWhiteSpace(server))Assert.Skip("Isolated Sales SQL server opt-in required.");
        var connection=$"Server={server};Database=HamgamCreateClosure_{Guid.NewGuid():N};Integrated Security=True;Encrypt=True;TrustServerCertificate=True;Pooling=False";
        DbContextOptions<SalesOrderPersistenceContext> Options(IntentGate? gate=null)
        {
            var builder=new DbContextOptionsBuilder<SalesOrderPersistenceContext>().UseSqlServer(connection,
                sql=>sql.MigrationsHistoryTable("__EFMigrationsHistory","sales"));
            if(gate is not null)builder.AddInterceptors(gate);
            return builder.Options;
        }
        var ct=TestContext.Current.CancellationToken;
        var scope=new Scope(new("actor"),new("company"));
        var relationship=new CustomerRelationshipReference("relationship");
        const string key="legacy-key";
        var line=new CustomerOrderLine(new("line"),new("product"),new(1,new("EA")));
        var enteredWrite=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseWrite=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var closureGate=new IntentGate(insert:!createFirst);
        var createGate=new IntentGate(insert:false);
        CustomerCreateReconciliation Reconciliation(SqlCustomerOrderCreator writer,Scope? owner=null) => new(new Context(owner??scope),new Grant(),writer);
        await using var verifyDb=new SalesOrderPersistenceContext(Options());
        try
        {
            await verifyDb.Database.MigrateAsync(ct);
            var reader=new SqlCustomerOrderCreator(verifyDb);
            Assert.Equal(AtomicOrderCreateStatus.RecoveryUnavailable,(await reader.RecoverByActorAndKeyAsync(scope.Company,scope.Actor,key,ct)).Status);
            Assert.Null(await new CustomerCreateReconciliation(new Context(scope),null,reader).CloseLegacyAsync(key,ct));
            await using var createDb=new SalesOrderPersistenceContext(Options(createGate));
            await using var closeDb=new SalesOrderPersistenceContext(Options(closureGate));
            var creator=new SqlCustomerOrderCreator(createDb);
            var closure=Reconciliation(new(closeDb));
            Task<AtomicOrderCreateResult> Create() => creator.CreateWithActorAsync(scope.Company,new("order"),relationship,[line],key,async token=>
            {
                enteredWrite.TrySetResult();
                if(createFirst)await releaseWrite.Task.WaitAsync(token);
                return true;
            },scope.Actor,ct);
            Task<AtomicOrderCreateResult> creation;
            Task<AtomicOrderCreateResult?> closing;
            if(createFirst)
            {
                creation=Create();
                try
                {
                    await enteredWrite.Task.WaitAsync(TimeSpan.FromSeconds(15),ct);
                    closing=closure.CloseLegacyAsync(key,ct);
                    await closureGate.Entered.Task.WaitAsync(TimeSpan.FromSeconds(15),ct);
                    Assert.False(closing.IsCompleted);
                }
                finally {releaseWrite.TrySetResult();}
            }
            else
            {
                closing=closure.CloseLegacyAsync(key,ct);
                try
                {
                    await closureGate.Entered.Task.WaitAsync(TimeSpan.FromSeconds(15),ct);
                    creation=Create();
                    await createGate.Entered.Task.WaitAsync(TimeSpan.FromSeconds(15),ct);
                    Assert.False(creation.IsCompleted);
                }
                finally {closureGate.Release.TrySetResult();}
            }
            var created=await creation;
            var resolved=Assert.IsType<AtomicOrderCreateResult>(await closing);
            var semanticResult=createFirst?AtomicOrderCreateStatus.Replayed:AtomicOrderCreateStatus.Fenced;
            Assert.Equal(semanticResult,resolved.Status);
            Assert.Equal(semanticResult,(await Reconciliation(reader).CloseLegacyAsync(key,ct))!.Status);
            Assert.Equal(semanticResult,(await reader.RecoverByActorAndKeyAsync(scope.Company,scope.Actor,key,ct)).Status);
            Assert.Equal(AtomicOrderCreateStatus.RecoveryUnavailable,(await reader.RecoverByActorAndKeyAsync(scope.Company,new("other"),key,ct)).Status);
            Assert.Equal(AtomicOrderCreateStatus.RecoveryUnavailable,(await reader.RecoverByActorAndKeyAsync(new("other"),scope.Actor,key,ct)).Status);
            Assert.Equal(AtomicOrderCreateStatus.RecoveryUnavailable,(await Reconciliation(reader,scope with {Actor=new("other")}).CloseLegacyAsync(key,ct))!.Status);

            var retry=await reader.CreateWithActorAsync(scope.Company,new("retry"),relationship,[line],key,_=>Task.FromResult(true),scope.Actor,ct);
            if(createFirst)
            {
                Assert.Equal(AtomicOrderCreateStatus.Created,created.Status);
                Assert.Equal(AtomicOrderCreateStatus.Replayed,retry.Status);
                Assert.Equal(created.Order?.Id,resolved.Order?.Id);
                Assert.Equal(created.Order?.Id,retry.Order?.Id);
                Assert.Equal(created.Version,resolved.Version);
                Assert.Equal(1,await verifyDb.Headers.CountAsync(ct));
                Assert.Equal(1,await verifyDb.Requests.CountAsync(ct));
                Assert.Empty(await verifyDb.CustomerCreateIntents.ToListAsync(ct));
            }
            else
            {
                Assert.Equal(AtomicOrderCreateStatus.RecoveryUnavailable,created.Status);
                Assert.Equal(AtomicOrderCreateStatus.RecoveryUnavailable,retry.Status);
                Assert.Equal(AtomicOrderCreateStatus.RecoveryUnavailable,
                    (await reader.CreateAsync(scope.Company,new("old-writer"),relationship,[line],key,_=>Task.FromResult(true),ct)).Status);
                Assert.Equal(AtomicOrderCreateStatus.RecoveryUnavailable,
                    (await reader.CreateGuardedWithActorAsync(scope.Company,new("guarded"),relationship,[line],key,_=>Task.FromResult(true),scope.Actor,new(Guid.NewGuid(),0,1),ct)).Status);
                Assert.False(enteredWrite.Task.IsCompleted);
                Assert.Empty(await verifyDb.Headers.ToListAsync(ct));
                Assert.Empty(await verifyDb.Requests.ToListAsync(ct));
                var fence=Assert.Single(await verifyDb.CustomerCreateIntents.ToListAsync(ct));
                Assert.Equal(2,fence.State);
                Assert.Equal(InternalIdentityKeyV1.Encode(scope.Actor.Value),fence.ReconciledBy);
            }
        }
        finally {await verifyDb.Database.EnsureDeletedAsync(CancellationToken.None);}
    }
}
