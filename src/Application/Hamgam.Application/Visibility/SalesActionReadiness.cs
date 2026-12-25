using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Security;
using Hamgam.Application.Sales;
using Hamgam.Party.Contracts;
using Hamgam.Party.Domain;
using Hamgam.Product.Contracts;
using Hamgam.Product.Domain;
using Hamgam.Sales.Domain;

namespace Hamgam.Application.Visibility;

// This is an advisory composition of owner reads. The command repeats all
// authorization and invariant checks inside its own transaction.
internal static class SalesActionReadiness
{
    internal sealed record Blocker(string Code,string Correction,string ObjectType,string ObjectId,DateTimeOffset AsOf);
    private static object Result(string action,string type,string id,bool authorized,bool unavailable,List<Blocker> blockers,DateTimeOffset at)
    {
        // Owner reference reads and CP-02 do not establish every transaction-time
        // prerequisite (including Product/UoM and commitment context). Never
        // claim readiness solely from this projection.
        if(authorized && !unavailable && blockers.Count==0)
            blockers.Add(new("AdditionalValidationRequired","ReviewActionPrerequisites",type,id,at));
        var state=!authorized?"Unauthorized":unavailable?"Unavailable":blockers.Any(x=>x.Code!="AdditionalValidationRequired")?"Blocked":"Unknown";
        return new {action,objectType=type,objectId=id,asOf=at,advisory=true,consistency="Sales and approval read in one transaction; Party and Product read independently",state,
            blockers=authorized?blockers.ToArray():new[]{new Blocker("Unauthorized","ObtainAuthorization",type,id,at)}};
    }
    private static async Task<bool> References(IEffectiveContext context,string relationship,IEnumerable<string> products,bool acceptance,ICustomerRelationshipStore? relationships,IProductStore? productStore,List<Blocker> blockers,DateTimeOffset at,CancellationToken ct)
    {
        var unavailable=false;
        if(relationships is null)unavailable=true;
        else try {
            var rel=await relationships.FindByIdAsync(context.Company!,new CustomerRelationshipId(relationship),ct);
            if(rel is null || rel.Company!=context.Company || rel.Id.Value!=relationship || !(acceptance?rel.CanAcceptNewOrder:rel.CanCreateEffectiveCommitment))
                blockers.Add(new("RelationshipUnavailableOrInactive","ReviewCustomerRelationship","CustomerRelationship",relationship,at));
        } catch(OperationCanceledException){throw;}catch{unavailable=true;}
        if(productStore is null)unavailable=true;
        else foreach(var id in products.Distinct(StringComparer.Ordinal))try {
            var product=await productStore.FindAsync(context.Company!,new ProductId(id),ct);
            if(product is null || product.Company!=context.Company || product.Id.Value!=id)blockers.Add(new("ProductUnavailable","ReviewProduct","Product",id,at));
        } catch(OperationCanceledException){throw;}catch{unavailable=true;}
        return unavailable;
    }
    internal static async Task<object> CustomerAsync(IEffectiveContext context,CustomerOrder order,DbTransaction tx,ISalesOrderActionAuthorizer? authorizer,ICustomerRelationshipStore? relationships,IProductStore? products,SqlCheckpointApprovalPolicy? approval,TimeProvider clock,CancellationToken ct)
    {
        var now=clock.GetUtcNow();var action="CustomerOrderAcceptance";var type="CustomerOrder";var id=order.Id.Value;
        var allowed=authorizer is not null && await authorizer.CanAcceptAsync(context,ct);var blockers=new List<Blocker>();if(!allowed)return Result(action,type,id,false,false,blockers,now);
        if(order.State!=CustomerOrderState.Open)blockers.Add(new("CustomerOrderNotOpen","ReviewCustomerOrder",type,id,now));
        if(order.Lines.Count==0)blockers.Add(new("NoCustomerLines","AddCustomerLine",type,id,now));
        var unavailable=await References(context,order.Relationship.Value,order.Lines.Select(x=>x.Product.Value),true,relationships,products,blockers,now,ct);
        if(unavailable)blockers.Add(new("OwnerEvidenceUnavailable","RestoreOwnerEvidence",type,id,now));
        if(approval is null){unavailable=true;blockers.Add(new("ApprovalEvidenceUnavailable","RestoreApprovalEvidence",type,id,now));}
        else try {if(!await approval.IsEligibleAsync(tx,context.Company!,"SAL-04",ct,customer:order))blockers.Add(new("ApprovalPrerequisite","ReviewApproval",type,id,now));}catch(OperationCanceledException){throw;}catch{unavailable=true;blockers.Add(new("ApprovalEvidenceUnavailable","RestoreApprovalEvidence",type,id,now));}
        return Result(action,type,id,true,unavailable,blockers,now);
    }
    internal static async Task<object> SalesAsync(IEffectiveContext context,SalesOrderDraft order,DbTransaction tx,ICommitSalesOrderAuthorizer? authorizer,ICustomerRelationshipStore? relationships,IProductStore? products,SqlCheckpointApprovalPolicy? approval,TimeProvider clock,CancellationToken ct)
    {
        var now=clock.GetUtcNow();var action="SalesCommitment";var type="SalesOrder";var id=order.Id.Value;
        var allowed=authorizer is not null && await authorizer.CanCommitAsync(context,ct);var blockers=new List<Blocker>();if(!allowed)return Result(action,type,id,false,false,blockers,now);
        if(order.Commitment is not null)blockers.Add(new("AlreadyCommitted","ReviewSalesOrder",type,id,now));
        if(order.Lines.Count==0)blockers.Add(new("NoSalesLines","AddSalesLine",type,id,now));
        foreach(var line in order.Lines.Where(x=>x.Price is null))blockers.Add(new("MissingPrice","ResolveLegacyDraftPrice","SalesOrderLine",line.Id.Value,now));
        if(order.Lines.Where(x=>x.Price is not null).Select(x=>x.Price!.Currency).Distinct().Count()>1)blockers.Add(new("MixedCurrencies","UseSingleCurrency",type,id,now));
        var unavailable=await References(context,order.Relationship.Value,order.Lines.Select(x=>x.Product.Value),false,relationships,products,blockers,now,ct);
        if(unavailable)blockers.Add(new("OwnerEvidenceUnavailable","RestoreOwnerEvidence",type,id,now));
        if(approval is null){unavailable=true;blockers.Add(new("ApprovalEvidenceUnavailable","RestoreApprovalEvidence",type,id,now));}
        else try {if(!await approval.IsEligibleAsync(tx,context.Company!,"SAL-10",ct,sales:order))blockers.Add(new("ApprovalPrerequisite","ReviewApproval",type,id,now));}catch(OperationCanceledException){throw;}catch{unavailable=true;blockers.Add(new("ApprovalEvidenceUnavailable","RestoreApprovalEvidence",type,id,now));}
        return Result(action,type,id,true,unavailable,blockers,now);
    }
}
