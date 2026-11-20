using System;
using System.Data;
using System.Data.Common;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Hamgam.Application.Inventory;

// Configuration-owned CP-01 history is read under the caller's serializable
// transaction. An absent decision means the approved Optional baseline.
public sealed class SqlCheckpointReservationPolicy
{
    public async Task<ReservationPolicy?> ReadAsync(DbTransaction transaction,CompanyId company,CancellationToken ct)
    {
        if(transaction.Connection is not SqlConnection connection || connection.State!=ConnectionState.Open || transaction.IsolationLevel!=IsolationLevel.Serializable) return null;
        await using var db=new SalesOrderPersistenceContext(new DbContextOptionsBuilder<SalesOrderPersistenceContext>().UseSqlServer(connection).Options);
        await db.Database.UseTransactionAsync(transaction,ct);
        var key=InternalIdentityKeyV1.Encode(company.Value);
        var rows=await db.CheckpointReservationPolicies.AsNoTracking().Where(x=>x.Company==key).OrderBy(x=>x.Revision).ToArrayAsync(ct);
        if(rows.Where((x,i)=>x.Revision!=i+1 || x.Actor.Length==0 || x.Requirement is not (0 or 1)).Any()) return null;
        try { foreach(var row in rows) _=InternalIdentityKeyV1.Decode(row.Actor); }
        catch(ArgumentException) { return null; }
        return rows.Length==0 || rows[^1].Requirement==0 ? ReservationPolicy.Optional : ReservationPolicy.Required;
    }
}
