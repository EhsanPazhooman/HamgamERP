using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Fulfillment;
using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Domain;
using Hamgam.Sales.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Hamgam.Application.Sales;

// This is a certificate of the bounded checkpoint lifecycle, not a fabricated
// termination fact. New Sales schema migrations require this reader to be
// deliberately revised to consult the authoritative termination owner.
public sealed class SqlCheckpointTerminationCoverageReader : ISalesTerminationCoverageReader
{
    private const string LastCoveredMigration="20261120132530_AddCheckpointCommitmentCoverage";
    public async Task<IReadOnlyDictionary<string,Quantity>?> ReadAsync(DbTransaction transaction,SalesOrderDraft order,CancellationToken ct)
    {
        if(transaction.Connection is not SqlConnection connection || connection.State!=ConnectionState.Open || transaction.IsolationLevel!=IsolationLevel.Serializable || order.Commitment is null) return null;
        var options=new DbContextOptionsBuilder<SalesOrderPersistenceContext>().UseSqlServer(connection,sql=>sql.MigrationsHistoryTable("__EFMigrationsHistory","sales")).Options;
        await using var db=new SalesOrderPersistenceContext(options);
        await db.Database.UseTransactionAsync(transaction,ct);
        var applied=(await db.Database.GetAppliedMigrationsAsync(ct)).ToArray();
        var expected=db.Database.GetMigrations().Where(x=>StringComparer.Ordinal.Compare(x,LastCoveredMigration)<=0).ToArray();
        if(!applied.Order(StringComparer.Ordinal).SequenceEqual(expected.Order(StringComparer.Ordinal),StringComparer.Ordinal) || !applied.Contains(LastCoveredMigration,StringComparer.Ordinal)) return null;
        var id=InternalIdentityKeyV1.Encode(order.Id.Value); var company=InternalIdentityKeyV1.Encode(order.Company.Value);
        var header=await db.DraftHeaders.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==id && x.Company==company && x.State==1,ct);
        var certificate=await db.CheckpointCoverage.AsNoTracking().SingleOrDefaultAsync(x=>x.OrderId==id,ct);
        if(header is null || certificate is null || header.Version is not {Length:8} || !header.Version.SequenceEqual(certificate.Version) ||
           certificate.SnapshotHash is not {Length:32} || !CryptographicOperations.FixedTimeEquals(certificate.SnapshotHash,SHA256.HashData(SqlSalesMaterialReplayStore.CaptureSnapshot(order))) ||
           order.Commitment.Lines.Count==0 || order.Commitment.Lines.Any(x=>x.ProductKind!=CommittedProductKind.Good)) return null;
        return order.Commitment.Lines.ToDictionary(x=>x.Id.Value,x=>new Quantity(0,x.Quantity.Uom),StringComparer.Ordinal);
    }
}
