using System;
using System.Data;
using System.Data.Common;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Hamgam.Party.Persistence;

public interface ILifecycleBucketHash { byte[] Hash(byte[] fullScope); }
public sealed class Sha256LifecycleBucketHash : ILifecycleBucketHash { public byte[] Hash(byte[] fullScope) => SHA256.HashData(fullScope); }
public enum LifecycleLockResult { Acquired, Contended, Failed }
public interface ILifecycleBucketLock
{
    Task<LifecycleLockResult> AcquireAsync(PartyDbContext db, byte[] bucket, CancellationToken ct);
}
// Candidate only: requires EXECUTE permission on sp_getapplock in the Party DB.
public sealed class SqlLifecycleBucketLock(int timeoutMilliseconds = 0) : ILifecycleBucketLock
{
    public async Task<LifecycleLockResult> AcquireAsync(PartyDbContext db, byte[] bucket, CancellationToken ct)
    {
        if (timeoutMilliseconds < 0 || timeoutMilliseconds > 30000) throw new ArgumentOutOfRangeException(nameof(timeoutMilliseconds));
        var transaction = db.Database.CurrentTransaction ?? throw new InvalidOperationException("Transaction-owned lock requires an active Party transaction.");
        var connection = db.Database.GetDbConnection();
        if (connection.State != ConnectionState.Open) throw new InvalidOperationException("Transaction connection must already be open.");
        await using var command = connection.CreateCommand(); command.Transaction = transaction.GetDbTransaction();
        command.CommandText = "DECLARE @result int; EXEC @result = sys.sp_getapplock @Resource = @resource, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = @timeout; SELECT @result;";
        var resource = command.CreateParameter(); resource.ParameterName = "@resource"; resource.Value = "Hamgam.Party.Lifecycle." + Convert.ToHexString(bucket); command.Parameters.Add(resource);
        var timeout = command.CreateParameter(); timeout.ParameterName = "@timeout"; timeout.Value = timeoutMilliseconds; command.Parameters.Add(timeout);
        var result = Convert.ToInt32(await command.ExecuteScalarAsync(ct));
        return result >= 0 ? LifecycleLockResult.Acquired : result == -1 ? LifecycleLockResult.Contended : LifecycleLockResult.Failed;
    }
}
