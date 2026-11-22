using System;
using System.Data;
using System.Data.Common;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Party;
using Hamgam.Application.Security;
using Hamgam.Application.Workflow;
using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Domain;
using Hamgam.Sales.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Hamgam.Application.Sales;

// The authoritative check runs inside the business transaction. Unsupported
// material contexts remain fail-closed when approval is required.
public sealed class SqlCheckpointApprovalPolicy : ISalesCommitPrerequisites, ICustomerOrderAcceptancePrerequisites
{
    public ValueTask<bool> IsSatisfiedAsync(IEffectiveContext context,SalesOrderDraft draft,CancellationToken ct)
        => ValueTask.FromResult(context.Company is not null && context.Company==draft.Company);
    public ValueTask<bool> IsSatisfiedAsync(IEffectiveContext context,CustomerOrder order,CancellationToken ct)
        => ValueTask.FromResult(context.Company is not null && context.Company==order.Company);

    public async Task<bool> IsEligibleAsync(DbTransaction transaction,CompanyId company,string action,CancellationToken ct,CustomerOrder? customer=null,SalesOrderDraft? sales=null,Func<CancellationToken,Task<ApprovalMaterialContext?>>? readMaterial=null)
    {
        if(action is not ("SAL-04" or "SAL-10" or "SAL-13" or "SAL-14" or "SAL-15") || transaction.Connection is not SqlConnection connection ||
           connection.State!=ConnectionState.Open || transaction.IsolationLevel!=IsolationLevel.Serializable) return false;
        await using var db=new SalesOrderPersistenceContext(new DbContextOptionsBuilder<SalesOrderPersistenceContext>().UseSqlServer(connection).Options);
        await db.Database.UseTransactionAsync(transaction,ct);
        var key=InternalIdentityKeyV1.Encode(company.Value);
        var rows=await db.CheckpointApprovalPolicies.AsNoTracking().Where(x=>x.Company==key && x.Action==action).OrderBy(x=>x.Revision).ToArrayAsync(ct);
        if(rows.Where((x,i)=>x.Revision!=i+1 || x.Actor.Length==0 || x.At==default || x.Requirement is not (0 or 1)).Any()) return false;
        try { foreach(var row in rows) _=InternalIdentityKeyV1.Decode(row.Actor); }
        catch(ArgumentException) { return false; }
        if(rows.Length==0 || rows[^1].Requirement==0)return true;
        ApprovalMaterialContext? material=null;byte[]? target=null;
        if(action=="SAL-04" && customer is not null && customer.Company==company) {
            target=InternalIdentityKeyV1.Encode(customer.Id.Value);
            var header=await db.Headers.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==key && x.Id==target,ct);
            if(header?.Version is not {Length:8} || header.State!=0)return false;
            material=SqlApprovalMaterialContextReader.Customer(customer,Convert.ToBase64String(header.Version));
        } else if(action=="SAL-10" && sales is not null && sales.Company==company) {
            target=InternalIdentityKeyV1.Encode(sales.Id.Value);
            var header=await db.DraftHeaders.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==key && x.Id==target,ct);
            if(header?.Version is not {Length:8} || header.State!=0)return false;
            material=SqlApprovalMaterialContextReader.Sales(sales,Convert.ToBase64String(header.Version));
        }
        if(material is null && readMaterial is not null) {
            material=await readMaterial(ct);
            if(material is null || material.Action!=action)return false;
            target=InternalIdentityKeyV1.Encode(material.Target);
        }
        if(material is null || target is null)return false;
        var facts=await db.WorkflowDecisions.AsNoTracking().Where(x=>x.Company==key && x.Action==action && x.Target==target).OrderByDescending(x=>x.Sequence).ToArrayAsync(ct);
        var current=facts.FirstOrDefault(x=>x.Context.SequenceEqual(material.Canonical));
        return current is not null && current.Decision==1 && !await db.WorkflowRevocations.AsNoTracking().AnyAsync(x=>x.Company==key && x.DecisionId==current.Id,ct);
    }
}
