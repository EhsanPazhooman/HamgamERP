using Hamgam.ApiHost.G12;
using FoundationActor = Hamgam.Foundation.Contracts.ActorId;
using FoundationCompany = Hamgam.Foundation.Contracts.CompanyId;

namespace Hamgam.ApiHost;

// A single explicitly configured Development identity. This is not a user
// directory and never creates Actor, Company or membership records.
public sealed class DevelopmentCustomerOrderSecurity : IExternalActorDirectory,IInstanceCompanyResolver,IActorCompanyResolver,ICustomerOrderCommandPolicy
{
    private readonly string issuer,subject;
    private readonly FoundationActor actor;
    private readonly FoundationCompany company;
    private readonly bool create,accept;
    public bool AllowCreate => create;
    public bool AllowAccept => accept;
    private DevelopmentCustomerOrderSecurity(string issuer,string subject,FoundationActor actor,FoundationCompany company,bool create,bool accept)
        => (this.issuer,this.subject,this.actor,this.company,this.create,this.accept)=(issuer,subject,actor,company,create,accept);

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
        try { mapping=new(authority!,subject!,new FoundationActor(actor!),new FoundationCompany(company!),create,accept); }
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
        var allowed=identity.Actor==actor && identity.Company==company && (operation switch { CustomerOrderCommand.Create=>create,CustomerOrderCommand.Accept=>accept,_=>false });
        return ValueTask.FromResult(allowed?ReadPolicyDecision.Allow:ReadPolicyDecision.Deny);
    }
}
