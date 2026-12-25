using Hamgam.Application.Visibility;
using Hamgam.Application.Foundation;
using Hamgam.Application.Workflow;
using System.Security.Claims;
using System.IdentityModel.Tokens.Jwt;
using Hamgam.Foundation.Contracts;
using Hamgam.Application.Party;
using Hamgam.Application.Sales;
using Hamgam.Application.Fulfillment;
using Hamgam.Application.Inventory;
using Hamgam.Application.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Microsoft.IdentityModel.JsonWebTokens;
using FoundationActor = Hamgam.Foundation.Contracts.ActorId;
using FoundationCompany = Hamgam.Foundation.Contracts.CompanyId;

namespace Hamgam.ApiHost.G12;

public sealed record KeycloakReadSettings(string Authority, string Audience);
// A successful result certifies exactly one active Actor for the complete (issuer, subject) key.
// Implementations must reject absent, inactive, ambiguous and inconsistent mappings.
public interface IExternalActorResolver { ValueTask<FoundationActor?> ResolveAsync(string issuer, string subject, CancellationToken ct); }
// The authoritative source returns every mapping for the exact external identity,
// including inactive records; filtering before uniqueness checks is unsafe.
public sealed record ExternalActorMapping(string Issuer, string Subject, FoundationActor Actor, bool Active);
public interface IExternalActorDirectory { ValueTask<IReadOnlyList<ExternalActorMapping>> FindAsync(string issuer, string subject, CancellationToken ct); }
public sealed class AuthoritativeActorResolver(IExternalActorDirectory? directory) : IExternalActorResolver
{
    public async ValueTask<FoundationActor?> ResolveAsync(string issuer, string subject, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (directory is null) throw new InvalidOperationException("Actor directory is unavailable.");
        if (string.IsNullOrWhiteSpace(issuer) || string.IsNullOrWhiteSpace(subject)) return null;
        var matches = await directory.FindAsync(issuer, subject, ct);
        if (matches is null) throw new InvalidOperationException("Actor directory returned no decision.");
        if (matches.Count != 1) return null;
        var match = matches[0];
        if (match is null || match.Actor is null || !match.Active ||
            !StringComparer.Ordinal.Equals(match.Issuer, issuer) || !StringComparer.Ordinal.Equals(match.Subject, subject)) return null;
        return match.Actor;
    }
}
public interface IInstanceCompanyResolver { ValueTask<FoundationCompany?> ResolveAsync(CancellationToken ct); }
// Return the single authorized instance Company only on a positive authoritative access decision;
// absent, ambiguous, inconsistent or undecidable access must not return a Company.
public interface IActorCompanyResolver { ValueTask<FoundationCompany?> ResolveAsync(FoundationActor actor, CancellationToken ct); }

public static class KeycloakReadAuthentication
{
    public const string Scheme = "G12KeycloakRead";
    public const string ApiAudience = "hamgam-api";
    public const string AllowedClient = "hamgam-web";
    // Explicit opt-in only. Production startup never invokes this method.
    public static AuthenticationBuilder AddG12KeycloakRead(this IServiceCollection services, KeycloakReadSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (!Uri.TryCreate(settings.Authority,UriKind.Absolute,out var authority) || authority.Scheme != Uri.UriSchemeHttps ||
            !string.IsNullOrEmpty(authority.UserInfo) || !string.IsNullOrEmpty(authority.Query) || !string.IsNullOrEmpty(authority.Fragment) ||
            settings.Audience != ApiAudience) throw new ArgumentException("A trusted HTTPS authority and approved API audience are required.",nameof(settings));
        return services.AddAuthentication().AddJwtBearer(Scheme, options => {
            options.Authority = settings.Authority; options.Audience = settings.Audience; options.RequireHttpsMetadata = true; options.MapInboundClaims = false;
            options.TokenValidationParameters = new TokenValidationParameters { ValidateIssuer = true, ValidIssuer = settings.Authority, ValidateAudience = true,
                ValidAudience = settings.Audience, IgnoreTrailingSlashWhenValidatingAudience = false, ValidateLifetime = true, RequireExpirationTime = true, ValidateIssuerSigningKey = true,
                RequireSignedTokens = true, ValidTypes = ["at+jwt"], ClockSkew = TimeSpan.Zero };
            options.Events = new JwtBearerEvents { OnTokenValidated = context => {
                var subjects = context.Principal?.FindAll("sub").Select(c=>c.Value).ToArray();
                var clients = context.Principal?.FindAll("azp").Select(c=>c.Value).ToArray();
                var tokenType = context.SecurityToken switch { JsonWebToken json => json.Typ, JwtSecurityToken jwt => jwt.Header.Typ, _ => null };
                if (subjects is null || subjects.Length != 1 || string.IsNullOrWhiteSpace(subjects[0]) || clients is null || clients.Length != 1 || clients[0] != AllowedClient || tokenType != "at+jwt") context.Fail("Invalid access token.");
                return Task.CompletedTask;
            }};
        });
    }
}

// Uses only the named scheme's successful result, never arbitrary request headers or HttpContext.User.
public sealed class KeycloakPrincipalSource(IHttpContextAccessor? contexts) : IG12ValidatedPrincipalSource
{
    public async ValueTask<PrincipalResolution> ResolveAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (contexts?.HttpContext is not { } context) return new(PrincipalStatus.Unavailable);
        var result = await context.AuthenticateAsync(KeycloakReadAuthentication.Scheme);
        ct.ThrowIfCancellationRequested();
        return result.Succeeded && result.Principal is not null ? new(PrincipalStatus.Validated,result.Principal) : new(PrincipalStatus.Unauthenticated);
    }
}
public sealed class KeycloakIdentityMapper(IExternalActorResolver? actors, IInstanceCompanyResolver? instance, IActorCompanyResolver? membership) : IG12IdentityMapper
{
    public async ValueTask<TrustedIdentity?> MapAsync(ClaimsPrincipal principal, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (actors is null || instance is null || membership is null) throw new InvalidOperationException("Identity mapping dependencies are unavailable.");
        var subjects = principal.FindAll("sub").Select(x=>x.Value).ToArray();
        var issuers = principal.FindAll("iss").Select(x=>x.Value).Distinct(StringComparer.Ordinal).ToArray();
        if (subjects.Length != 1 || issuers.Length != 1 || string.IsNullOrWhiteSpace(subjects[0]) || string.IsNullOrWhiteSpace(issuers[0])) return null;
        var actor = await actors.ResolveAsync(issuers[0],subjects[0],ct); if (actor is null) return null;
        var company = await instance.ResolveAsync(ct); if (company is null) return null;
        var eligible = await membership.ResolveAsync(actor,ct);
        return eligible == company ? new(actor,company) : null;
    }
}

// The Security owner supplies an explicit decision for each operation and the
// already established Actor/Company. JWT roles and request fields are not grants.
public enum CustomerOrderCommand { Create, Accept, DeriveSalesOrder, PriceSalesOrder, ReadCustomerOrder, ReadSalesOrderDraft, CommitSalesOrder, PlanFulfillment, ChangeDestination, DepartStock, ReadStockDeparture, DeliverFulfillment, ReadDeliveryHistory, CreateReservation, ReleaseReservation, ReadReservation, ManageReservationPolicy, RecordShipment, ReadShipment, CreateDirectSales, MaintainDirectSales, RejectCustomerOrder, CancelFulfillment, InactivateRelationship, ReactivateRelationship, ReadRelationshipEligibility, TerminateSales, CancelSales, CloseSales, ReadApprovalPolicy, ManageApprovalPolicy, RecordApproval, RevokeApproval, ReadApprovalApplicability, ReadApprovalHistory, ReadSalesAttention, ReadWarehouseAttention, ReadManagementVisibility, ReadDeliveryAttention, ReadOperationsAttention, CreateProduct, ReadProductPrice, MaintainProductPrice, CreateCustomerRelationship, ReadCustomerMaster, MaintainCustomerMaster }
public interface ICustomerOrderCommandPolicy
{
    ValueTask<ReadPolicyDecision> EvaluateAsync(TrustedIdentity identity,CustomerOrderCommand operation,CancellationToken ct);
}

// One scoped bridge serves both application context and its per-action checks.
// Identity is resolved again for authorization and must match the supplied context.
public sealed class KeycloakCustomerOrderSecurity(IG12TrustedIdentityProvider? identities,ICustomerOrderCommandPolicy? policy)
    : IEffectiveContextAccessor,ISalesCreateAuthorizer,ISalesOrderActionAuthorizer,IDerivedOrderAuthorizer,ISalesDraftAuthorizer,ICommitSalesOrderAuthorizer,IPlanFulfillmentAuthorizer,IDestinationChangeAuthorizer,IDepartureAuthorizer,IStockDepartureHistoryAuthorizer,IDeliveryAuthorizer,IDeliveryHistoryAuthorizer,IG12ReadAuthorizer,IReservationAuthorizer,IShipmentAuthorizer,IDirectSalesDraftAuthorizer,IDirectSalesDraftMaintenanceAuthorizer,ICustomerOrderRejectionAuthorizer,ICancelFulfillmentAuthorizer,IPartyOperationAuthorizer,ISalesTerminationAuthorizer,ISalesFinalizationAuthorizer,IWorkflowAuthorizer,IVisibilityAuthorizer,IMasterDataAuthorizer
{
    public async ValueTask<IEffectiveContext?> GetAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if(identities is null) return null;
        var result=await identities.ResolveAsync(ct);
        return result is { Status:IdentityStatus.Authenticated,Identity.Actor:not null,Identity.Company:not null } ? result.Identity : null;
    }
    public ValueTask<bool> CanCreateCustomerOrderAsync(IEffectiveContext context,CancellationToken ct)=>AllowedAsync(context,CustomerOrderCommand.Create,ct);
    public ValueTask<bool> CanAcceptAsync(IEffectiveContext context,CancellationToken ct)=>AllowedAsync(context,CustomerOrderCommand.Accept,ct);
    public ValueTask<bool> CanMaintainAsync(IEffectiveContext context,CancellationToken ct)=>ValueTask.FromResult(false);
    public ValueTask<bool> CanDeriveAsync(IEffectiveContext context,CancellationToken ct)=>AllowedAsync(context,CustomerOrderCommand.DeriveSalesOrder,ct);
    ValueTask<bool> ISalesDraftAuthorizer.CanMaintainAsync(IEffectiveContext context,CancellationToken ct)=>AllowedAsync(context,CustomerOrderCommand.PriceSalesOrder,ct);
    ValueTask<bool> ISalesDraftAuthorizer.CanReadAsync(IEffectiveContext context,CancellationToken ct)=>AllowedAsync(context,CustomerOrderCommand.ReadSalesOrderDraft,ct);
    public ValueTask<bool> CanCommitAsync(IEffectiveContext context,CancellationToken ct)=>AllowedAsync(context,CustomerOrderCommand.CommitSalesOrder,ct);
    public ValueTask<bool> CanPlanAsync(IEffectiveContext context,CancellationToken ct)=>AllowedAsync(context,CustomerOrderCommand.PlanFulfillment,ct);
    public ValueTask<bool> CanChangeDestinationAsync(IEffectiveContext context,CancellationToken ct)=>AllowedAsync(context,CustomerOrderCommand.ChangeDestination,ct);
    public ValueTask<bool> CanDepartAsync(IEffectiveContext context,CancellationToken ct)=>AllowedAsync(context,CustomerOrderCommand.DepartStock,ct);
    public ValueTask<bool> CanCreateAsync(IEffectiveContext context,CancellationToken ct)=>AllowedAsync(context,CustomerOrderCommand.CreateReservation,ct);
    public ValueTask<bool> CanReleaseAsync(IEffectiveContext context,CancellationToken ct)=>AllowedAsync(context,CustomerOrderCommand.ReleaseReservation,ct);
    ValueTask<bool> IReservationAuthorizer.CanReadAsync(IEffectiveContext context,CancellationToken ct)=>AllowedAsync(context,CustomerOrderCommand.ReadReservation,ct);
    public ValueTask<bool> CanManagePolicyAsync(IEffectiveContext context,CancellationToken ct)=>AllowedAsync(context,CustomerOrderCommand.ManageReservationPolicy,ct);
    public ValueTask<bool> CanRecordAsync(IEffectiveContext context,CancellationToken ct)=>AllowedAsync(context,CustomerOrderCommand.RecordShipment,ct);
    ValueTask<bool> IShipmentAuthorizer.CanReadAsync(IEffectiveContext context,CancellationToken ct)=>AllowedAsync(context,CustomerOrderCommand.ReadShipment,ct);
    ValueTask<bool> IDirectSalesDraftAuthorizer.CanCreateAsync(IEffectiveContext context,CancellationToken ct)=>AllowedAsync(context,CustomerOrderCommand.CreateDirectSales,ct);
    public ValueTask<bool> CanMaintainDirectAsync(IEffectiveContext context,CancellationToken ct)=>AllowedAsync(context,CustomerOrderCommand.MaintainDirectSales,ct);
    public ValueTask<bool> CanRejectAsync(IEffectiveContext context,CancellationToken ct)=>AllowedAsync(context,CustomerOrderCommand.RejectCustomerOrder,ct);
    public ValueTask<bool> CanCancelAsync(IEffectiveContext context,CancellationToken ct)=>AllowedAsync(context,CustomerOrderCommand.CancelFulfillment,ct);
    public ValueTask<bool> CanTerminateAsync(IEffectiveContext context,CancellationToken ct)=>AllowedAsync(context,CustomerOrderCommand.TerminateSales,ct);
    ValueTask<bool> ISalesFinalizationAuthorizer.CanCancelAsync(IEffectiveContext context,CancellationToken ct)=>AllowedAsync(context,CustomerOrderCommand.CancelSales,ct);
    public ValueTask<bool> CanCloseAsync(IEffectiveContext context,CancellationToken ct)=>AllowedAsync(context,CustomerOrderCommand.CloseSales,ct);
    public ValueTask<bool> IsAllowedAsync(IEffectiveContext context,PartyOperation operation,CancellationToken ct)=>operation switch { PartyOperation.CreateRelationship=>AllowedAsync(context,CustomerOrderCommand.CreateCustomerRelationship,ct),PartyOperation.ReadRelationships=>AllowedAsync(context,CustomerOrderCommand.ReadCustomerMaster,ct),PartyOperation.MaintainCustomerMaster=>AllowedAsync(context,CustomerOrderCommand.MaintainCustomerMaster,ct),PartyOperation.InactivateRelationship=>AllowedAsync(context,CustomerOrderCommand.InactivateRelationship,ct),PartyOperation.ReactivateRelationship=>AllowedAsync(context,CustomerOrderCommand.ReactivateRelationship,ct),PartyOperation.ReadEligibility=>AllowedAsync(context,CustomerOrderCommand.ReadRelationshipEligibility,ct),_=>ValueTask.FromResult(false) };
    ValueTask<bool> IStockDepartureHistoryAuthorizer.CanReadAsync(IEffectiveContext context,CancellationToken ct)=>AllowedAsync(context,CustomerOrderCommand.ReadStockDeparture,ct);
    public ValueTask<bool> CanDeliverAsync(IEffectiveContext context,CancellationToken ct)=>AllowedAsync(context,CustomerOrderCommand.DeliverFulfillment,ct);
    ValueTask<bool> IDeliveryHistoryAuthorizer.CanReadAsync(IEffectiveContext context,CancellationToken ct)=>AllowedAsync(context,CustomerOrderCommand.ReadDeliveryHistory,ct);
    public ValueTask<bool> CanReadAsync(TrustedIdentity context,G12ReadResource resource,CancellationToken ct)=>resource switch {
        G12ReadResource.CustomerOrder=>AllowedAsync(context,CustomerOrderCommand.ReadCustomerOrder,ct),
        G12ReadResource.SalesOrder=>AllowedAsync(context,CustomerOrderCommand.ReadSalesOrderDraft,ct),
        G12ReadResource.DeliveryDocument=>AllowedAsync(context,CustomerOrderCommand.ReadDeliveryHistory,ct),_=>ValueTask.FromResult(false) };
    public ValueTask<bool> CanReadOperationsAttentionAsync(IEffectiveContext context,CancellationToken ct)=>AllowedAsync(context,CustomerOrderCommand.ReadOperationsAttention,ct);
    public ValueTask<bool> CanReadDeliveryAttentionAsync(IEffectiveContext context,CancellationToken ct)=>AllowedAsync(context,CustomerOrderCommand.ReadDeliveryAttention,ct);
    public ValueTask<bool> CanReadManagementAsync(IEffectiveContext context,CancellationToken ct)=>AllowedAsync(context,CustomerOrderCommand.ReadManagementVisibility,ct);
    public ValueTask<bool> CanReadWarehouseAttentionAsync(IEffectiveContext context,CancellationToken ct)=>AllowedAsync(context,CustomerOrderCommand.ReadWarehouseAttention,ct);
    public ValueTask<bool> CanReadSalesAttentionAsync(IEffectiveContext context,CancellationToken ct)=>AllowedAsync(context,CustomerOrderCommand.ReadSalesAttention,ct);
    public ValueTask<bool> CanReadCustomerOrdersAsync(IEffectiveContext context,CancellationToken ct)=>AllowedAsync(context,CustomerOrderCommand.ReadCustomerOrder,ct);
    public ValueTask<bool> IsAllowedAsync(IEffectiveContext context,WorkflowPermission permission,CancellationToken ct)=>permission switch {
        WorkflowPermission.ReadPolicy=>AllowedAsync(context,CustomerOrderCommand.ReadApprovalPolicy,ct), WorkflowPermission.ManagePolicy=>AllowedAsync(context,CustomerOrderCommand.ManageApprovalPolicy,ct),
        WorkflowPermission.RecordDecision=>AllowedAsync(context,CustomerOrderCommand.RecordApproval,ct), WorkflowPermission.RevokeDecision=>AllowedAsync(context,CustomerOrderCommand.RevokeApproval,ct),
        WorkflowPermission.ReadApplicability=>AllowedAsync(context,CustomerOrderCommand.ReadApprovalApplicability,ct), WorkflowPermission.ReadHistory=>AllowedAsync(context,CustomerOrderCommand.ReadApprovalHistory,ct), _=>ValueTask.FromResult(false) };
    public ValueTask<bool> IsAllowedAsync(IEffectiveContext context, MasterOperation operation, CancellationToken ct) => operation switch {
        MasterOperation.CreateProduct => AllowedAsync(context, CustomerOrderCommand.CreateProduct, ct),
        MasterOperation.ReadProductPrice => AllowedAsync(context, CustomerOrderCommand.ReadProductPrice, ct),
        MasterOperation.MaintainProductPrice => AllowedAsync(context, CustomerOrderCommand.MaintainProductPrice, ct),
        MasterOperation.ReadProduct => AllowedAsync(context, CustomerOrderCommand.ReadProductPrice, ct),
        _ => ValueTask.FromResult(false) };
    private async ValueTask<bool> AllowedAsync(IEffectiveContext context,CustomerOrderCommand operation,CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if(context?.Actor is null || context.Company is null || policy is null) return false;
        var current=await GetAsync(ct);
        if(current?.Actor!=context.Actor || current.Company!=context.Company) return false;
        return await policy.EvaluateAsync(new TrustedIdentity(current.Actor,current.Company),operation,ct)==ReadPolicyDecision.Allow;
    }
}

public static class KeycloakCustomerOrderComposition
{
    // Explicit composition only: the caller must supply approved Security and
    // Instance owners. This method neither registers routes nor enables writes.
    public static IServiceCollection AddKeycloakCustomerOrderSecurity(this IServiceCollection services,KeycloakReadSettings settings)
    {
        ArgumentNullException.ThrowIfNull(services);
        var required=new[] { typeof(IExternalActorDirectory),typeof(IInstanceCompanyResolver),typeof(IActorCompanyResolver),typeof(ICustomerOrderCommandPolicy) };
        if(required.Any(type=>!services.Any(x=>x.ServiceType==type))) throw new InvalidOperationException("Approved Actor, Company, membership and command policy owners are required.");
        var exclusive=new[] { typeof(IVisibilityAuthorizer),typeof(IWorkflowAuthorizer),typeof(IEffectiveContextAccessor),typeof(IPartyOperationAuthorizer),typeof(ISalesTerminationAuthorizer),typeof(ISalesFinalizationAuthorizer),typeof(ISalesCreateAuthorizer),typeof(ISalesOrderActionAuthorizer),typeof(ICustomerOrderRejectionAuthorizer),typeof(ICancelFulfillmentAuthorizer),typeof(IDerivedOrderAuthorizer),typeof(IDirectSalesDraftAuthorizer),typeof(IDirectSalesDraftMaintenanceAuthorizer),typeof(ISalesDraftAuthorizer),typeof(ICommitSalesOrderAuthorizer),typeof(IPlanFulfillmentAuthorizer),typeof(IDestinationChangeAuthorizer),typeof(IDepartureAuthorizer),typeof(IReservationAuthorizer),typeof(IShipmentAuthorizer),typeof(IStockDepartureHistoryAuthorizer),typeof(IDeliveryAuthorizer),typeof(IDeliveryHistoryAuthorizer),typeof(IG12ReadAuthorizer),typeof(IG12ValidatedPrincipalSource),typeof(IG12IdentityMapper),typeof(IG12TrustedIdentityProvider),typeof(IExternalActorResolver) };
        if(exclusive.Any(type=>services.Any(x=>x.ServiceType==type))) throw new InvalidOperationException("Conflicting identity or command security bindings are not permitted.");
        services.AddG12KeycloakRead(settings); services.AddHttpContextAccessor();
        services.AddScoped<IExternalActorResolver,AuthoritativeActorResolver>();
        services.AddScoped<IG12ValidatedPrincipalSource,KeycloakPrincipalSource>();
        services.AddScoped<IG12IdentityMapper,KeycloakIdentityMapper>();
        services.AddScoped<IG12TrustedIdentityProvider,ValidatedPrincipalIdentityProvider>();
        services.AddScoped<KeycloakCustomerOrderSecurity>();
        services.AddScoped<IVisibilityAuthorizer>(s=>s.GetRequiredService<KeycloakCustomerOrderSecurity>());
        services.AddScoped<IMasterDataAuthorizer>(s=>s.GetRequiredService<KeycloakCustomerOrderSecurity>());
        services.AddScoped<IWorkflowAuthorizer>(s=>s.GetRequiredService<KeycloakCustomerOrderSecurity>());
        services.AddScoped<IEffectiveContextAccessor>(s=>s.GetRequiredService<KeycloakCustomerOrderSecurity>());
        services.AddScoped<ISalesCreateAuthorizer>(s=>s.GetRequiredService<KeycloakCustomerOrderSecurity>());
        services.AddScoped<ISalesOrderActionAuthorizer>(s=>s.GetRequiredService<KeycloakCustomerOrderSecurity>());
        services.AddScoped<IDerivedOrderAuthorizer>(s=>s.GetRequiredService<KeycloakCustomerOrderSecurity>());
        services.AddScoped<ISalesDraftAuthorizer>(s=>s.GetRequiredService<KeycloakCustomerOrderSecurity>());
        services.AddScoped<ICommitSalesOrderAuthorizer>(s=>s.GetRequiredService<KeycloakCustomerOrderSecurity>());
        services.AddScoped<IPlanFulfillmentAuthorizer>(s=>s.GetRequiredService<KeycloakCustomerOrderSecurity>());
        services.AddScoped<IDestinationChangeAuthorizer>(s=>s.GetRequiredService<KeycloakCustomerOrderSecurity>());
        services.AddScoped<IDepartureAuthorizer>(s=>s.GetRequiredService<KeycloakCustomerOrderSecurity>());
        services.AddScoped<IReservationAuthorizer>(s=>s.GetRequiredService<KeycloakCustomerOrderSecurity>());
        services.AddScoped<IShipmentAuthorizer>(s=>s.GetRequiredService<KeycloakCustomerOrderSecurity>());
        services.AddScoped<IDirectSalesDraftAuthorizer>(s=>s.GetRequiredService<KeycloakCustomerOrderSecurity>());
        services.AddScoped<IDirectSalesDraftMaintenanceAuthorizer>(s=>s.GetRequiredService<KeycloakCustomerOrderSecurity>());
        services.AddScoped<ICustomerOrderRejectionAuthorizer>(s=>s.GetRequiredService<KeycloakCustomerOrderSecurity>());
        services.AddScoped<ICancelFulfillmentAuthorizer>(s=>s.GetRequiredService<KeycloakCustomerOrderSecurity>());
        services.AddScoped<IPartyOperationAuthorizer>(s=>s.GetRequiredService<KeycloakCustomerOrderSecurity>());
        services.AddScoped<ISalesTerminationAuthorizer>(s=>s.GetRequiredService<KeycloakCustomerOrderSecurity>());
        services.AddScoped<ISalesFinalizationAuthorizer>(s=>s.GetRequiredService<KeycloakCustomerOrderSecurity>());
        services.AddScoped<IStockDepartureHistoryAuthorizer>(s=>s.GetRequiredService<KeycloakCustomerOrderSecurity>());
        services.AddScoped<IDeliveryAuthorizer>(s=>s.GetRequiredService<KeycloakCustomerOrderSecurity>());
        services.AddScoped<IDeliveryHistoryAuthorizer>(s=>s.GetRequiredService<KeycloakCustomerOrderSecurity>());
        services.AddScoped<IG12ReadAuthorizer>(s=>s.GetRequiredService<KeycloakCustomerOrderSecurity>());
        return services;
    }
}
