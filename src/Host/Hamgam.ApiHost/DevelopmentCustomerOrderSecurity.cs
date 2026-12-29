using Hamgam.ApiHost.G12;
using Hamgam.Application.Sales;
using Hamgam.Application.Security;
using FoundationActor = Hamgam.Foundation.Contracts.ActorId;
using FoundationCompany = Hamgam.Foundation.Contracts.CompanyId;

namespace Hamgam.ApiHost;

// A single explicitly configured Development identity. This is not a user
// directory and never creates Actor, Company or membership records.
public sealed class DevelopmentCustomerOrderSecurity : IExternalActorDirectory,IInstanceCompanyResolver,IActorCompanyResolver,ICustomerOrderCommandPolicy,ICustomerCreateReconciliationAuthorizer
{
    private readonly string issuer,subject;
    private readonly FoundationActor actor;
    private readonly FoundationCompany company;
    private readonly bool create,accept;
    private readonly IReadOnlySet<CustomerOrderCommand> additional;
    public bool AllowCreate => create;
    public bool AllowAccept => accept;
    private DevelopmentCustomerOrderSecurity(string issuer,string subject,FoundationActor actor,FoundationCompany company,bool create,bool accept,IReadOnlySet<CustomerOrderCommand> additional)
        => (this.issuer,this.subject,this.actor,this.company,this.create,this.accept,this.additional)=(issuer,subject,actor,company,create,accept,additional);

    // Diagnostics name configuration keys only; never include configured values.
    public static bool TryLoad(IConfiguration config,bool development,out DevelopmentCustomerOrderSecurity? mapping,out string diagnostic)
    {
        mapping=null; diagnostic="Development security is disabled.";
        if(!development || !bool.TryParse(config["CheckpointA:DevelopmentSecurity:Enabled"],out var enabled) || !enabled) return false;
        const string prefix="CheckpointA:DevelopmentSecurity";
        var authority=config[$"{prefix}:Authority"]; var audience=config[$"{prefix}:Audience"];
        if(!Uri.TryCreate(authority,UriKind.Absolute,out var uri) || uri.Scheme!=Uri.UriSchemeHttps || !string.IsNullOrEmpty(uri.UserInfo) || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment))
        { diagnostic=$"Configure a valid HTTPS {prefix}:Authority."; return false; }
        if(audience!=KeycloakReadAuthentication.ApiAudience) { diagnostic=$"Configure the approved {prefix}:Audience."; return false; }
        var entries=config.GetSection($"{prefix}:Mappings").GetChildren().ToArray();
        if(entries.Length!=1) { diagnostic=$"Configure exactly one explicit {prefix}:Mappings entry."; return false; }
        var entry=entries[0]; var subject=entry["Subject"]; var actor=entry["ActorId"]; var company=entry["CompanyId"];
        if(new[] { subject,actor,company }.Any(x=>string.IsNullOrWhiteSpace(x) || x.Contains('<') || x.Contains('>')))
        { diagnostic=$"Configure {prefix}:Mappings:0:Subject, ActorId and CompanyId."; return false; }
        if(!bool.TryParse(entry["AllowCreate"],out var create) || !bool.TryParse(entry["AllowAccept"],out var accept))
        { diagnostic=$"Configure explicit boolean {prefix}:Mappings:0:AllowCreate and AllowAccept values."; return false; }
        var fields=new (string Name,CustomerOrderCommand Action)[] { ("AllowCustomerMasterCreate",CustomerOrderCommand.CreateCustomerRelationship),("AllowCustomerMasterRead",CustomerOrderCommand.ReadCustomerMaster),("AllowCustomerMasterMaintain",CustomerOrderCommand.MaintainCustomerMaster),("AllowProductCreate",CustomerOrderCommand.CreateProduct),("AllowProductPriceRead",CustomerOrderCommand.ReadProductPrice),("AllowProductPriceMaintain",CustomerOrderCommand.MaintainProductPrice),("AllowDerive",CustomerOrderCommand.DeriveSalesOrder),("AllowPrice",CustomerOrderCommand.PriceSalesOrder),
            ("AllowCustomerRead",CustomerOrderCommand.ReadCustomerOrder),("AllowSalesRead",CustomerOrderCommand.ReadSalesOrderDraft),("AllowCommit",CustomerOrderCommand.CommitSalesOrder),("AllowPlan",CustomerOrderCommand.PlanFulfillment),
            ("AllowDestination",CustomerOrderCommand.ChangeDestination),("AllowDeparture",CustomerOrderCommand.DepartStock),("AllowDepartureRead",CustomerOrderCommand.ReadStockDeparture),("AllowDelivery",CustomerOrderCommand.DeliverFulfillment),("AllowDeliveryRead",CustomerOrderCommand.ReadDeliveryHistory),
            ("AllowReservationCreate",CustomerOrderCommand.CreateReservation),("AllowReservationRelease",CustomerOrderCommand.ReleaseReservation),("AllowReservationRead",CustomerOrderCommand.ReadReservation),("AllowReservationPolicy",CustomerOrderCommand.ManageReservationPolicy),
            ("AllowShipmentRecord",CustomerOrderCommand.RecordShipment),("AllowShipmentRead",CustomerOrderCommand.ReadShipment),
            ("AllowDirectSalesCreate",CustomerOrderCommand.CreateDirectSales),("AllowDirectSalesMaintain",CustomerOrderCommand.MaintainDirectSales),("AllowCustomerReject",CustomerOrderCommand.RejectCustomerOrder),("AllowFulfillmentCancel",CustomerOrderCommand.CancelFulfillment),
            ("AllowRelationshipInactivate",CustomerOrderCommand.InactivateRelationship),("AllowRelationshipReactivate",CustomerOrderCommand.ReactivateRelationship),("AllowRelationshipRead",CustomerOrderCommand.ReadRelationshipEligibility),("AllowSalesTerminate",CustomerOrderCommand.TerminateSales),("AllowSalesCancel",CustomerOrderCommand.CancelSales),("AllowSalesClose",CustomerOrderCommand.CloseSales), ("AllowApprovalPolicyRead",CustomerOrderCommand.ReadApprovalPolicy), ("AllowApprovalPolicyManage",CustomerOrderCommand.ManageApprovalPolicy), ("AllowApprovalRecord",CustomerOrderCommand.RecordApproval), ("AllowApprovalRevoke",CustomerOrderCommand.RevokeApproval), ("AllowApprovalApplicabilityRead",CustomerOrderCommand.ReadApprovalApplicability), ("AllowApprovalHistoryRead",CustomerOrderCommand.ReadApprovalHistory), ("AllowSalesAttentionRead",CustomerOrderCommand.ReadSalesAttention), ("AllowWarehouseAttentionRead",CustomerOrderCommand.ReadWarehouseAttention), ("AllowManagementVisibilityRead",CustomerOrderCommand.ReadManagementVisibility), ("AllowDeliveryAttentionRead",CustomerOrderCommand.ReadDeliveryAttention), ("AllowOperationsAttentionRead",CustomerOrderCommand.ReadOperationsAttention) };
        var grants=new HashSet<CustomerOrderCommand>();
        foreach(var (name,action) in fields)
        {
            var raw=entry[name]; if(raw is null) continue;
            if(!bool.TryParse(raw,out var allowed)) { diagnostic=$"Configure a boolean {prefix}:Mappings:0:{name}."; return false; }
            if(allowed) grants.Add(action);
        }
        var approval=entry["AdditionalGrantsOwnerApproved"];
        if(approval is not null && !bool.TryParse(approval,out _)) { diagnostic=$"Configure a boolean {prefix}:Mappings:0:AdditionalGrantsOwnerApproved."; return false; }
        if(grants.Count!=0 && !string.Equals(approval,"true",StringComparison.OrdinalIgnoreCase))
        { diagnostic=$"Additional action grants require {prefix}:Mappings:0:AdditionalGrantsOwnerApproved."; return false; }
        try { mapping=new(authority!,subject!,new FoundationActor(actor!),new FoundationCompany(company!),create,accept,grants); }
        catch(ArgumentException) { diagnostic=$"Configure valid {prefix}:Mappings:0:ActorId and CompanyId."; return false; }
        diagnostic="Development security mapping is configured."; return true;
    }
    public ValueTask<IReadOnlyList<ExternalActorMapping>> FindAsync(string issuer,string subject,CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        IReadOnlyList<ExternalActorMapping> result=StringComparer.Ordinal.Equals(this.issuer,issuer) && StringComparer.Ordinal.Equals(this.subject,subject)
            ? [new(this.issuer,this.subject,actor,true)] : [];
        return ValueTask.FromResult(result);
    }
    public ValueTask<FoundationCompany?> ResolveAsync(CancellationToken ct) { ct.ThrowIfCancellationRequested(); return ValueTask.FromResult<FoundationCompany?>(company); }
    public ValueTask<FoundationCompany?> ResolveAsync(FoundationActor value,CancellationToken ct) { ct.ThrowIfCancellationRequested(); return ValueTask.FromResult<FoundationCompany?>(value==actor?company:null); }
    public ValueTask<ReadPolicyDecision> EvaluateAsync(TrustedIdentity identity,CustomerOrderCommand operation,CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var allowed=identity.Actor==actor && identity.Company==company && (operation switch { CustomerOrderCommand.Create=>create,CustomerOrderCommand.Accept=>accept,_=>additional.Contains(operation) });
        return ValueTask.FromResult(allowed?ReadPolicyDecision.Allow:ReadPolicyDecision.Deny);
    }

    // This interface is bound only when the isolated demo closure grant is enabled.
    public ValueTask<bool> CanReconcileAsync(IEffectiveContext context,CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return ValueTask.FromResult(create && context.Actor==actor && context.Company==company);
    }
}
