using System;
using System.Data;
using System.Data.Common;
using System.Diagnostics;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Foundation.Contracts;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;

namespace Hamgam.Fulfillment.Persistence;

public sealed record SqlPlanKeyResult(SqlPlanResult Result, JsonElement? OriginalRequest = null);

public sealed partial class SqlFulfillmentPlanStore
{
    public async Task<SqlPlanKeyResult> LookupCreateKeyAsync(CompanyId company, string source, byte[] key, bool closeUnused,
        DateTimeOffset now, CancellationToken ct)
    {
        var stage = "OpenTransaction";
        try
        {
            EnsureClean();
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            stage = "AcquireCommandKey";
            if (!await AcquireCommandKeyAsync(tx.GetDbTransaction(), "FulfillmentPlan", company, key, ct))
                return new(new(SqlPlanStatus.InProgress));

            stage = "LookupOriginalOutcome";
            var companyKey = Key(company.Value);
            var hash = SHA256.HashData(key);
            var row = await db.CreateRequests.AsNoTracking().SingleOrDefaultAsync(x => x.Company == companyKey && x.KeyHash == hash, ct);
            if (row is not null)
            {
                if (!row.KeyBytes.SequenceEqual(key)) return new(new(SqlPlanStatus.CorrelationConflict));
                using var original = JsonDocument.Parse(row.RequestBytes);
                if (!original.RootElement.TryGetProperty("source", out var target) || target.GetString() != source)
                    return new(new(closeUnused ? SqlPlanStatus.CorrelationConflict : SqlPlanStatus.UnknownOutcome));
                stage = "RestoreOriginalOutcome";
                var result = RestoreCreateOutcome(company, row);
                if (result.Plan?.SalesOrderId != source) return new(new(SqlPlanStatus.UnknownOutcome));
                return new(result, original.RootElement.Clone());
            }

            var closed = await ReadClosedKeyAsync(company, key, source, ct);
            if (closed is not null) return new(new(closed.Value));
            if (!closeUnused) return new(new(SqlPlanStatus.UnknownOutcome));

            stage = "PersistKeyClosure";
            db.ClosedCreateKeys.Add(new()
            {
                Company = companyKey, KeyHash = hash, KeyBytes = key, SalesOrderId = Key(source), ClosedAt = now
            });
            await db.SaveChangesAsync(ct);
            stage = "Commit";
            await tx.CommitAsync(ct);
            return new(new(SqlPlanStatus.NotApplied));
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception error)
        {
            LogCommandFailure(closeUnused ? "Reconcile" : "Recover", stage, error);
            var uncertain = stage == "RestoreOriginalOutcome" || stage == "Commit" ||
                (stage == "LookupOriginalOutcome" && error is JsonException or InvalidOperationException);
            return new(new(uncertain ? SqlPlanStatus.UnknownOutcome : SqlPlanStatus.TechnicalFailure));
        }
        finally { db.ChangeTracker.Clear(); }
    }

    private async Task<SqlPlanStatus?> ReadClosedKeyAsync(CompanyId company, byte[] key, string source, CancellationToken ct)
    {
        var companyKey = Key(company.Value);
        var hash = SHA256.HashData(key);
        var closed = await db.ClosedCreateKeys.AsNoTracking().SingleOrDefaultAsync(x => x.Company == companyKey && x.KeyHash == hash, ct);
        if (closed is null) return null;
        return closed.KeyBytes.SequenceEqual(key) && closed.SalesOrderId.SequenceEqual(Key(source))
            ? SqlPlanStatus.NotApplied : SqlPlanStatus.CorrelationConflict;
    }

    internal static async Task<bool> AcquireCommandKeyAsync(DbTransaction tx, string operation, CompanyId company, byte[] key, CancellationToken ct)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(Key(company.Value));
        hash.AppendData(key);
        await using var command = tx.Connection!.CreateCommand();
        command.Transaction = tx;
        command.CommandText = """
            DECLARE @result int;
            EXEC @result = sys.sp_getapplock @Resource = @resource, @LockMode = 'Exclusive',
                @LockOwner = 'Transaction', @LockTimeout = 0;
            SELECT @result;
            """;
        var resource = command.CreateParameter();
        resource.ParameterName = "@resource";
        resource.Value = operation + ":" + Convert.ToHexString(hash.GetHashAndReset());
        command.Parameters.Add(resource);
        var result = (int)(await command.ExecuteScalarAsync(ct) ?? -999);
        if (result >= 0) return true;
        if (result == -1) return false;
        ct.ThrowIfCancellationRequested();
        throw new InvalidOperationException("The Fulfillment command lock could not be acquired.");
    }

    private void LogCommandFailure(string operation, string stage, Exception error) =>
        logger?.LogWarning("Fulfillment {Operation} failed at {Stage}; TraceId={TraceId}, ExceptionType={ExceptionType}, SqlErrorNumber={SqlErrorNumber}",
            operation, stage, Activity.Current?.TraceId.ToString(), error.GetType().Name,
            (error as SqlException ?? error.InnerException as SqlException)?.Number);
}
