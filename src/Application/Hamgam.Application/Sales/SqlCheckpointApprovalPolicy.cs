using System;
using System.Data;
using System.Data.Common;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Party;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Domain;
using Hamgam.Sales.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Hamgam.Application.Sales;

// The authoritative check runs inside the business transaction. A configured
// prerequisite cannot be satisfied here until a Workflow owner is available.
public sealed class SqlCheckpointApprovalPolicy : ISalesCommitPrerequisites, ICustomerOrderAcceptancePrerequisites
{
    public ValueTask<bool> IsSatisfiedAsync(IEffectiveContext context,SalesOrderDraft draft,CancellationToken ct)
        => ValueTask.FromResult(context.Company is not null && context.Company==draft.Company);
    public ValueTask<bool> IsSatisfiedAsync(IEffectiveContext context,CustomerOrder order,CancellationToken ct)
        => ValueTask.FromResult(context.Company is not null && context.Company==order.Company);

    public async Task<bool> IsEligibleAsync(DbTransaction transaction,CompanyId company,string action,CancellationToken ct)
    {
        if(action is not ("SAL-04" or "SAL-10" or "SAL-13" or "SAL-14" or "SAL-15") || transaction.Connection is not SqlConnection connection ||
           connection.State!=ConnectionState.Open || transaction.IsolationLevel!=IsolationLevel.Serializable) return false;
        await using var db=new SalesOrderPersistenceContext(new DbContextOptionsBuilder<SalesOrderPersistenceContext>().UseSqlServer(connection).Options);
        await db.Database.UseTransactionAsync(transaction,ct);
        var key=InternalIdentityKeyV1.Encode(company.Value);
        var rows=await db.CheckpointApprovalPolicies.AsNoTracking().Where(x=>x.Company==key && x.Action==action).OrderBy(x=>x.Revision).ToArrayAsync(ct);
        if(rows.Where((x,i)=>x.Revision!=i+1 || x.Actor.Length==0 || x.Requirement is not (0 or 1)).Any()) return false;
        // 0 is the approved no-custom-approval baseline; 1 requires an
        // authoritative Workflow decision, which is not inferred here.
        return rows.Length==0 || rows[^1].Requirement==0;
    }
}
