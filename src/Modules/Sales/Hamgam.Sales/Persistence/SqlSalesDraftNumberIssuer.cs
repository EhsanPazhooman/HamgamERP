using System;
using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Hamgam.Sales.Persistence;

// The project authority must supply a stable formatting and equality policy,
// including treatment of historical numbers. Equal numbers must yield identical
// nonempty keys. A hash collision rejects an allocation; it cannot duplicate one.
public interface ISalesDraftNumberPolicy
{
    SalesOrderBusinessNumber Format(long sequence);
    byte[] EqualityKey(SalesOrderBusinessNumber number);
}

// Checkpoint Development numbers are generated only by the transactional issuer.
// The stored display value is also its ordinal equality key; no aliases or
// normalization are inferred for historical or manually entered numbers.
public sealed class CheckpointSalesDraftNumberPolicy : ISalesDraftNumberPolicy
{
    public SalesOrderBusinessNumber Format(long sequence)
    {
        if(sequence <= 0) throw new ArgumentOutOfRangeException(nameof(sequence));
        return new("SO-" + sequence.ToString("D6", CultureInfo.InvariantCulture));
    }
    public byte[] EqualityKey(SalesOrderBusinessNumber number)
    {
        ArgumentNullException.ThrowIfNull(number);
        return Encoding.UTF8.GetBytes(number.Value);
    }
}

public sealed class SqlSalesDraftNumberIssuer(SalesOrderPersistenceContext db, ISalesDraftNumberPolicy policy) : ISalesDraftNumberIssuer
{
    public async Task<SalesDraftNumberAllocation> ReserveAsync(DbTransaction transaction, CompanyId company, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(transaction); ArgumentNullException.ThrowIfNull(company);
        if (db.Database.CurrentTransaction?.GetDbTransaction() != transaction || transaction.Connection != db.Database.GetDbConnection() ||
            transaction.Connection?.State != ConnectionState.Open || transaction.IsolationLevel != IsolationLevel.Serializable)
            throw new InvalidOperationException("The Sales serializable transaction is required.");
        var key = InternalIdentityKeyV1.Encode(company.Value);
        var counter = await db.DraftNumberCounters.SingleOrDefaultAsync(x => x.Company == key, ct);
        var next = checked((counter?.LastNumber ?? 0) + 1);
        var number = policy.Format(next) ?? throw new InvalidOperationException("Number policy returned no number.");
        var canonical = policy.EqualityKey(number);
        if (canonical is not { Length: > 0 }) throw new InvalidOperationException("Number equality key is unavailable.");
        if (counter is null) db.DraftNumberCounters.Add(new() { Company = key, LastNumber = next });
        else counter.LastNumber = next;
        // The owner transaction saves the counter and order together.
        return new(number, SHA256.HashData(canonical));
    }
}
