using System;
using System.Data;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Hamgam.Sales.Persistence;

// The external value must be provisioned outside database backups and protected
// by deployment ACLs. This authority intentionally fails closed if unavailable.
public sealed class SqlCustomerCreateEnvironmentAuthority(SalesOrderPersistenceContext db,string? externalValue) : ICustomerCreateEnvironmentAuthority
{
    public async Task<bool> IsCurrentAsync(Guid requested,CancellationToken ct)
    {
        if (!Guid.TryParseExact(externalValue,"D",out var external) || external == Guid.Empty || external != requested) return false;
        var tx=db.Database.CurrentTransaction?.GetDbTransaction();
        if(tx is null || tx.Connection != db.Database.GetDbConnection() || tx.Connection.State != ConnectionState.Open || tx.IsolationLevel != IsolationLevel.Serializable) return false;
        // HOLDLOCK keeps retirement/rotation from committing until this command's
        // transaction ends. The admin transition uses an exclusive update lock.
        var marker=await db.CustomerCreateEnvironments.FromSqlRaw("SELECT * FROM [sales].[CustomerCreateEnvironment] WITH (HOLDLOCK) WHERE [Id]=1").AsNoTracking().SingleOrDefaultAsync(ct);
        return marker is not null && marker.Active && marker.Generation == external;
    }
}
