using System.Data;
using System.Data.Common;
using System.Text.Json;
using Hamgam.Application.Fulfillment;
using Hamgam.Application.Inventory;
using Hamgam.Application.Party;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Fulfillment.Domain;
using Hamgam.Fulfillment.Persistence;
using Hamgam.Inventory.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Xunit;

public sealed class FulfillmentPlanningSqlTests
{
    [Fact]
    public async Task Recovery_denial_and_infrastructure_failure_do_not_confirm_a_missing_command()
    {
        var outage = new UnavailableConnection();
        await using var db = new FulfillmentDbContext(new DbContextOptionsBuilder<FulfillmentDbContext>()
            .UseSqlServer("Server=unused;Database=unused").AddInterceptors(outage).Options);
        var store = new SqlFulfillmentPlanStore(db);
        var access = new Access(new("actor"), new("company"));
        var ct = TestContext.Current.CancellationToken;
        var denied = new SqlFulfillmentCreateRecovery(store, access, new Permission(false));
        Assert.Equal("Unauthorized", (await denied.ReadAsync("sales", "key", ct)).Code);
        Assert.Equal("Unauthorized", (await denied.CloseUnusedAsync("sales", "key", ct)).Code);
        Assert.False(outage.OpenAttempted);

        var allowed = new SqlFulfillmentCreateRecovery(store, access, new Permission(true));
        Assert.Equal("RecoveryUnavailable", (await allowed.ReadAsync("sales", "key", ct)).Code);
        Assert.True(outage.OpenAttempted);
        Assert.Equal("RecoveryUnavailable", (await allowed.CloseUnusedAsync("sales", "key", ct)).Code);
    }

    [Fact]
    public async Task Current_inventory_schema_allows_atomic_planning_and_original_outcome_recovery()
    {
        var server = Environment.GetEnvironmentVariable("HAMGAM_BUG002_SQL_SERVER");
        if (string.IsNullOrWhiteSpace(server)) Assert.Skip("An isolated SQL fixture requires HAMGAM_BUG002_SQL_SERVER.");
        var settings = new SqlConnectionStringBuilder
        {
            DataSource = server,
            InitialCatalog = "HamgamBug002_" + Guid.NewGuid().ToString("N"),
            IntegratedSecurity = true,
            Encrypt = true,
            TrustServerCertificate = true,
            Pooling = false
        };
        var ct = TestContext.Current.CancellationToken;
        var inventoryOptions = new DbContextOptionsBuilder<InventoryDbContext>()
            .UseSqlServer(settings.ConnectionString, sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "inventory")).Options;
        var fulfillmentOptions = new DbContextOptionsBuilder<FulfillmentDbContext>()
            .UseSqlServer(settings.ConnectionString, sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "fulfillment")).Options;
        await using var inventory = new InventoryDbContext(inventoryOptions);
        await using var db = new FulfillmentDbContext(fulfillmentOptions);

        try
        {
            await inventory.Database.MigrateAsync(ct);
            await db.Database.MigrateAsync(ct);
            var store = new SqlFulfillmentPlanStore(db);
            var coverage = new SqlInventoryReservationCoverage();
            var company = new CompanyId("fixture-company");
            const string source = "fixture-sales";
            const string line = "fixture-sales-line";
            const string warehouse = "fixture-warehouse";
            const string key = "fixture-plan-command";
            var id = new FulfillmentId("fixture-fulfillment");
            var lineId = new FulfillmentLineId("fixture-fulfillment-line");
            var actor = new ActorId("fixture-actor");
            var request = JsonSerializer.SerializeToUtf8Bytes(new
            {
                source, version = "sales-v1", warehouse,
                lines = new[] { new { id = lineId.Value, source = line, amount = "50", uom = "EA" } },
                destinationContext = (string?)null, destinationAddress = (string?)null
            });
            var correlation = new FulfillmentCreateCorrelation(JsonSerializer.SerializeToUtf8Bytes(new[] { actor.Value, key }), request);
            var ea = new UomId("EA");
            var created = await store.CreateAsync(company, source, async (tx, token) =>
            {
                var number = await store.ReserveNumberAsync(tx, company, token);
                var plan = PlannedFulfillment.Create(id, number.Number, company, source, warehouse,
                    [new(lineId, line, new(50, ea))],
                    [new(source, line, company, true, true, new(50, ea), new(0, ea))]);
                return new(plan, number.NumberKeyHash);
            }, ct, correlation, (tx, plan, token) => coverage.EstablishAsync(tx, company, plan.Id, token));
            Assert.Equal(SqlPlanStatus.Success, created.Status);
            Assert.Equal("FUL-000001", created.Plan!.BusinessNumber.Value);
            Assert.Equal(1, await db.CreateRequests.CountAsync(ct));

            var changed = await store.MaintainAsync(company, id, created.Version!, (_, plan, _) =>
                Task.FromResult<PlannedFulfillment?>(plan.ReviseAllocations([new(lineId, line, new(25, ea))],
                    [new(source, line, company, true, true, new(50, ea), new(0, ea))])), ct);
            Assert.Equal(SqlPlanStatus.Success, changed.Status);
            Assert.NotEqual(created.Version, changed.Version);

            var recovery = new SqlFulfillmentCreateRecovery(store, new Access(actor, company), new Permission(true));
            var replay = await recovery.ReadAsync(source, key, ct);
            Assert.Equal("Success", replay.Code);
            Assert.Equal(created.Version, replay.Version);
            Assert.Equal(created.Plan.BusinessNumber, replay.Plan!.BusinessNumber);
            Assert.Equal(created.Plan.Lines, replay.Plan.Lines);
            Assert.Equal("sales-v1", replay.OriginalRequest!.Value.GetProperty("version").GetString());
            Assert.Equal("UnknownOutcome", (await recovery.ReadAsync(source, "missing-key", ct)).Code);
            Assert.Equal("UnknownOutcome", (await recovery.ReadAsync("different-source", key, ct)).Code);
            Assert.Equal("UnknownOutcome", (await new SqlFulfillmentCreateRecovery(store, new Access(actor, new("foreign")), new Permission(true)).ReadAsync(source, key, ct)).Code);
            Assert.Equal("UnknownOutcome", (await new SqlFulfillmentCreateRecovery(store, new Access(new("other-actor"), company), new Permission(true)).ReadAsync(source, key, ct)).Code);
            Assert.Equal("Unauthorized", (await new SqlFulfillmentCreateRecovery(store, new Access(actor, company), new Permission(false)).ReadAsync(source, key, ct)).Code);
            Assert.Equal("ContextUnavailable", (await new SqlFulfillmentCreateRecovery(store, null, new Permission(true)).ReadAsync(source, key, ct)).Code);

            var originalWins = await store.LookupCreateKeyAsync(company, source, correlation.KeyBytes, true, DateTimeOffset.UtcNow, ct);
            Assert.Equal(SqlPlanStatus.Success, originalWins.Result.Status);
            Assert.Equal(created.Version, originalWins.Result.Version);
            Assert.Equal(0, await db.ClosedCreateKeys.CountAsync(ct));

            var duplicate = await store.CreateAsync(company, source, (_, _) =>
                throw new InvalidOperationException("The original command already committed."), ct, correlation);
            Assert.True(duplicate.Replayed);
            var changedRequest = correlation with { RequestBytes = JsonSerializer.SerializeToUtf8Bytes(new { source, version = "wrong" }) };
            Assert.Equal(SqlPlanStatus.CorrelationConflict, (await store.CreateAsync(company, source,
                (_, _) => throw new InvalidOperationException("Conflicting requests cannot execute."), ct, changedRequest)).Status);
            Assert.Equal(1, await db.Plans.CountAsync(ct));
            Assert.Equal(1, await db.PlanLines.CountAsync(ct));
            Assert.Equal(1, await db.CreateRequests.CountAsync(ct));

            await using var competitorDb = new FulfillmentDbContext(fulfillmentOptions);
            var competitor = new SqlFulfillmentPlanStore(competitorDb);
            async Task<SqlPlanResult> CompeteAsync(SqlFulfillmentPlanStore contender, string contenderId) =>
                await contender.CreateAsync(company, source, async (tx, token) =>
                {
                    var history = await contender.ReadPlanningHistoryAsync(tx, company, source, null, token);
                    var open = history.Open.Sum(plan => plan.Lines.Sum(allocation => allocation.Quantity.Amount));
                    if (open + 25 > 50) return null;
                    var number = await contender.ReserveNumberAsync(tx, company, token);
                    var plan = PlannedFulfillment.Create(new(contenderId), number.Number, company, source, warehouse,
                        [new(new(contenderId + "-line"), line, new(25, ea))],
                        [new(source, line, company, true, true, new(50, ea), new(open, ea))]);
                    return new(plan, number.NumberKeyHash);
                }, ct, afterCreate: (tx, plan, token) => coverage.EstablishAsync(tx, company, plan.Id, token));
            var competitors = await Task.WhenAll(CompeteAsync(store, "contender-a"), CompeteAsync(competitor, "contender-b"));
            Assert.Single(competitors, result => result.Status == SqlPlanStatus.Success);
            Assert.Single(competitors, result => result.Status == SqlPlanStatus.Rejected);

            await inventory.Database.ExecuteSqlRawAsync(
                "INSERT INTO [inventory].[__EFMigrationsHistory] ([MigrationId], [ProductVersion]) VALUES (N'20991231000000_UnknownInventoryChange', N'10.0.14')", ct);
            const string otherSource = "another-fixture-sales";
            var rejected = await store.CreateAsync(company, otherSource, async (tx, token) =>
            {
                var number = await store.ReserveNumberAsync(tx, company, token);
                var plan = PlannedFulfillment.Create(new("different-plan"), number.Number, company, otherSource, warehouse,
                    [new(new("different-line"), line, new(25, ea))],
                    [new(otherSource, line, company, true, true, new(50, ea), new(0, ea))]);
                return new(plan, number.NumberKeyHash);
            }, ct, afterCreate: (tx, plan, token) => coverage.EstablishAsync(tx, company, plan.Id, token));
            Assert.Equal(SqlPlanStatus.TechnicalFailure, rejected.Status);
            Assert.Equal(2, await db.Plans.CountAsync(ct));
            Assert.Equal(2, await db.PlanLines.CountAsync(ct));
            Assert.Equal(1, await db.CreateRequests.CountAsync(ct));

            var rollback = new FulfillmentCreateCorrelation(JsonSerializer.SerializeToUtf8Bytes(new[] { actor.Value, "rollback-key" }), request);
            var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var active = store.CreateAsync(company, source, async (_, token) =>
            {
                entered.SetResult();
                await release.Task.WaitAsync(token);
                throw new InvalidOperationException("Isolated pre-commit failure.");
            }, ct, rollback);
            try
            {
                await entered.Task.WaitAsync(TimeSpan.FromSeconds(10), ct);
                var during = await competitor.LookupCreateKeyAsync(company, source, rollback.KeyBytes, true, DateTimeOffset.UtcNow, ct);
                Assert.Equal(SqlPlanStatus.InProgress, during.Result.Status);
            }
            finally { release.TrySetResult(); }
            Assert.Equal(SqlPlanStatus.TechnicalFailure, (await active).Status);
            var missing = await competitor.LookupCreateKeyAsync(company, source, rollback.KeyBytes, false, DateTimeOffset.UtcNow, ct);
            Assert.Equal(SqlPlanStatus.UnknownOutcome, missing.Result.Status);
            var closure = await competitor.LookupCreateKeyAsync(company, source, rollback.KeyBytes, true, DateTimeOffset.UtcNow, ct);
            Assert.Equal(SqlPlanStatus.NotApplied, closure.Result.Status);
            await using var reopenedDb = new FulfillmentDbContext(fulfillmentOptions);
            var reopened = new SqlFulfillmentPlanStore(reopenedDb);
            Assert.Equal(SqlPlanStatus.NotApplied, (await reopened.LookupCreateKeyAsync(company, source, rollback.KeyBytes, false, DateTimeOffset.UtcNow, ct)).Result.Status);
            Assert.Equal(SqlPlanStatus.NotApplied, (await reopened.LookupCreateKeyAsync(company, source, rollback.KeyBytes, true, DateTimeOffset.UtcNow, ct)).Result.Status);
            Assert.Equal(SqlPlanStatus.UnknownOutcome, (await reopened.LookupCreateKeyAsync(new("foreign"), source, rollback.KeyBytes, false, DateTimeOffset.UtcNow, ct)).Result.Status);
            Assert.Equal(SqlPlanStatus.CorrelationConflict, (await reopened.LookupCreateKeyAsync(company, otherSource, rollback.KeyBytes, true, DateTimeOffset.UtcNow, ct)).Result.Status);
            Assert.Equal(SqlPlanStatus.NotApplied, (await reopened.CreateAsync(company, source,
                (_, _) => throw new InvalidOperationException("A closed key must never execute."), ct, rollback)).Status);
            Assert.Equal(1, await reopenedDb.ClosedCreateKeys.CountAsync(ct));
            Assert.Equal(2, await reopenedDb.Plans.CountAsync(ct));
            await VerifyDestinationAsync(reopenedDb, reopened, inventory, company, actor, id, lineId, ct);
        }
        finally
        {
            await db.Database.EnsureDeletedAsync(CancellationToken.None);
        }
    }

    private static async Task VerifyDestinationAsync(FulfillmentDbContext db, SqlFulfillmentPlanStore store, InventoryDbContext inventory,
        CompanyId company, ActorId actor, FulfillmentId id, FulfillmentLineId lineId, CancellationToken ct)
    {
        var candidates = await store.ListPlannedAsync(company, "FUL-", null, 1, ct);
        Assert.Equal("FUL-000001", Assert.Single(candidates).Number);
        Assert.Equal("FUL-000002", Assert.Single(await store.ListPlannedAsync(company, "FUL-", candidates[0].Number, 1, ct)).Number);
        Assert.Empty(await store.ListPlannedAsync(new("foreign"), "FUL-", null, 25, ct));

        var original = await store.FindAsync(company, id, ct);
        var snapshots = new CheckpointDestinationSnapshot();
        var service = new ChangeFulfillmentDestination(new Access(actor, company), new DestinationPermission(true), store, TimeProvider.System, snapshots);
        var denied = new ChangeFulfillmentDestination(new Access(actor, company), new DestinationPermission(false), store, TimeProvider.System, snapshots);
        var first = CheckpointDestinationSnapshot.Create("Office", "Tehran", "Main street\nNo. 10");
        var second = CheckpointDestinationSnapshot.Create("Branch", "Tehran", "Second street");
        Assert.Equal(SqlPlanStatus.Unauthorized, (await denied.ExecuteCorrelatedAsync(id, new(original.Version!), first, "first", ct)).Status);
        var recorded = await service.ExecuteCorrelatedAsync(id, new(original.Version!), first, "first", ct);
        Assert.Equal(SqlPlanStatus.Success, recorded.Status);
        Assert.Equal(0, recorded.HistoryPosition);
        Assert.Equal(SqlPlanStatus.Stale, (await service.ExecuteCorrelatedAsync(id, new(original.Version!), second, "stale", ct)).Status);
        Assert.Equal(SqlPlanStatus.CorrelationConflict, (await service.ExecuteCorrelatedAsync(id, new(original.Version!), second, "first", ct)).Status);
        var changed = await service.ExecuteCorrelatedAsync(id, new(recorded.ResultVersion!), second, "edit", ct);
        Assert.Equal(SqlPlanStatus.Success, changed.Status);
        Assert.Equal(1, changed.HistoryPosition);

        var replay = await service.RecoverCorrelatedAsync(id, "first", ct);
        Assert.True(replay.Replayed);
        Assert.Equal(recorded.ResultVersion, replay.ResultVersion);
        Assert.Equal("FUL-000001", replay.BusinessNumber);
        Assert.Equal(recorded.Address, replay.Address);
        var duplicate = await service.ExecuteCorrelatedAsync(id, new(original.Version!), first, "first", ct);
        Assert.True(duplicate.Replayed);
        var foreign = new ChangeFulfillmentDestination(new Access(actor, new("foreign")), new DestinationPermission(true), store, TimeProvider.System, snapshots);
        Assert.Equal(SqlPlanStatus.UnknownOutcome, (await foreign.RecoverCorrelatedAsync(id, "first", ct)).Status);
        Assert.Equal(SqlPlanStatus.NotFound, (await foreign.ExecuteCorrelatedAsync(id, new(changed.ResultVersion!), first, "foreign", ct)).Status);
        var current = await store.FindAsync(company, id, ct);
        Assert.Equal(original.Plan!.Lines, current.Plan!.Lines);
        Assert.Equal(first, current.Plan.DestinationHistory[1].Previous);
        Assert.Equal(second, current.Plan.Destination);
        Assert.Equal(2, await db.DestinationRequests.CountAsync(ct));
        Assert.Equal(0, await inventory.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS [Value] FROM inventory.Reservations").SingleAsync(ct));
        Assert.Equal(0, await inventory.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS [Value] FROM inventory.StockDepartures").SingleAsync(ct));
        Assert.Equal(0, await inventory.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS [Value] FROM inventory.OnHand").SingleAsync(ct));

        // Use the same state transition that accompanies first departure in its owner coordinator.
        string version;
        await using (var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct))
        {
            version=await store.MarkDepartureInProgressAsync(tx.GetDbTransaction(),company,id,lineId,current.Version!,current.Plan.WarehouseId,ct);
            await tx.CommitAsync(ct);
        }
        db.ChangeTracker.Clear();
        Assert.Equal(SqlPlanStatus.Rejected, (await service.ExecuteCorrelatedAsync(id,new(version),first,"protected",ct)).Status);
        var protectedPlan = await store.FindAsync(company,id,ct);
        Assert.Equal(FulfillmentStoredState.InProgress, protectedPlan.State);
        Assert.Equal(second, protectedPlan.Plan!.Destination);
        Assert.Equal(2, protectedPlan.Plan.DestinationHistory.Count);
    }

    private sealed record Scope(ActorId Actor, CompanyId Company) : IEffectiveContext;
    private sealed class Access(ActorId actor, CompanyId company) : IEffectiveContextAccessor
    {
        public ValueTask<IEffectiveContext?> GetAsync(CancellationToken ct) => ValueTask.FromResult<IEffectiveContext?>(new Scope(actor, company));
    }
    private sealed class Permission(bool allowed) : IPlanFulfillmentAuthorizer
    {
        public ValueTask<bool> CanPlanAsync(IEffectiveContext context, CancellationToken ct) => ValueTask.FromResult(allowed);
    }
    private sealed class DestinationPermission(bool allowed) : IDestinationChangeAuthorizer
    {
        public ValueTask<bool> CanChangeDestinationAsync(IEffectiveContext context,CancellationToken ct) => ValueTask.FromResult(allowed);
    }
    private sealed class UnavailableConnection : DbConnectionInterceptor
    {
        public bool OpenAttempted { get; private set; }

        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(DbConnection connection, ConnectionEventData eventData,
            InterceptionResult result, CancellationToken cancellationToken = default)
        {
            OpenAttempted = true;
            throw new InvalidOperationException("Isolated SQL outage.");
        }
    }
}
