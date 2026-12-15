using System;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Hamgam.Sales.Persistence;

// Administrative primitive only. No public endpoint or operational permission
// is granted. Provisioning must protect and rotate the external value separately.
internal static class CustomerCreateEnvironmentTransition
{
    internal static async Task<bool> RetireAsync(SalesOrderPersistenceContext db,Guid expected,byte[] actor,CancellationToken ct)
    {
        var tx=db.Database.CurrentTransaction?.GetDbTransaction();
        if(tx is null || tx.Connection != db.Database.GetDbConnection() || tx.Connection.State != ConnectionState.Open || tx.IsolationLevel != IsolationLevel.Serializable) throw new InvalidOperationException("Serializable transaction required.");
        if(expected==Guid.Empty || actor.Length==0)throw new ArgumentException("Invalid transition evidence.");
        var marker=await db.CustomerCreateEnvironments.FromSqlRaw("SELECT * FROM [sales].[CustomerCreateEnvironment] WITH (UPDLOCK,HOLDLOCK) WHERE [Id]=1").SingleOrDefaultAsync(ct);
        if(marker is null || !marker.Active || marker.Generation!=expected)return false;
        marker.Active=false;marker.UpdatedBy=actor.ToArray();marker.UpdatedAt=DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);return true;
    }
}
