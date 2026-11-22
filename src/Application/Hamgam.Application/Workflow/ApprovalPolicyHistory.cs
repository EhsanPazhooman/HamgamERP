using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Hamgam.Application.Workflow;

internal sealed record ApprovalPolicyRevision(long Revision,string[] Prerequisites,CheckpointApprovalPolicyRow Row);
internal static class ApprovalPolicyHistory
{
    internal const string Legacy="legacy";
    internal static bool ValidIdentity(string? id)=>id is not null && Regex.IsMatch(id,"^[a-z][a-z0-9_-]{0,63}$",RegexOptions.CultureInvariant);
    internal static async Task<ApprovalPolicyRevision[]> LoadAsync(SalesOrderPersistenceContext db,byte[] company,string action,CancellationToken ct)
    {
        var rows=await db.CheckpointApprovalPolicies.AsNoTracking().Where(x=>x.Company==company && x.Action==action).OrderBy(x=>x.Revision).ToArrayAsync(ct);
        if(rows.Where((x,i)=>x.Revision!=i+1 || x.Requirement is not (0 or 1 or 2) || x.At==default).Any())throw new InvalidOperationException("Invalid CP-02 history.");
        foreach(var row in rows) _=InternalIdentityKeyV1.Decode(row.Actor);
        var result=new ApprovalPolicyRevision[rows.Length];
        for(var i=0;i<rows.Length;i++) {
            var row=rows[i];string[] ids;
            if(row.Requirement==0)ids=[];
            else if(row.Requirement==1)ids=[Legacy];
            else {
                var manifest=await db.ApprovalPolicyManifests.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==company && x.Action==action && x.Revision==row.Revision,ct);
                var items=await db.ApprovalPolicyItems.AsNoTracking().Where(x=>x.Company==company && x.Action==action && x.Revision==row.Revision).ToArrayAsync(ct);
                if(manifest is null || manifest.ItemCount!=items.Length || items.Any(x=>x.Kind!=1 || !ValidIdentity(x.Prerequisite)) || items.Select(x=>x.Prerequisite).Distinct(StringComparer.Ordinal).Count()!=items.Length)throw new InvalidOperationException("Incomplete CP-02 policy revision.");
                ids=items.Select(x=>x.Prerequisite).Order(StringComparer.Ordinal).ToArray();
            }
            result[i]=new(row.Revision,ids,row);
        }
        return result;
    }
    internal static string DecisionIdentity(WorkflowDecisionRow row)=>row.Prerequisite ?? Legacy;
}
