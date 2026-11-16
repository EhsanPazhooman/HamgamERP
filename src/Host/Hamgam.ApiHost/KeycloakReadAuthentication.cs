using System.Security.Claims;
using Hamgam.Foundation.Contracts;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using FoundationActor = Hamgam.Foundation.Contracts.ActorId;
using FoundationCompany = Hamgam.Foundation.Contracts.CompanyId;

namespace Hamgam.ApiHost.G12;

public sealed record KeycloakReadSettings(string Authority, string Audience);
// The approved integration must distinguish access tokens from ID tokens after signature validation.
// Its exact token profile is not selected; absence or uncertainty must reject the token.
public interface IAccessTokenClassifier { ValueTask<bool> IsAccessTokenAsync(ClaimsPrincipal principal, SecurityToken token, CancellationToken ct); }
public interface IExternalActorResolver { ValueTask<FoundationActor?> ResolveAsync(string issuer, string subject, CancellationToken ct); }
public interface IInstanceCompanyResolver { ValueTask<FoundationCompany?> ResolveAsync(CancellationToken ct); }
public interface IActorCompanyResolver { ValueTask<FoundationCompany?> ResolveAsync(FoundationActor actor, CancellationToken ct); }

public static class KeycloakReadAuthentication
{
    public const string Scheme = "G12KeycloakRead";
    // Explicit opt-in only. Production startup never invokes this method.
    public static AuthenticationBuilder AddG12KeycloakRead(this IServiceCollection services, KeycloakReadSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (!Uri.TryCreate(settings.Authority,UriKind.Absolute,out var authority) || authority.Scheme != Uri.UriSchemeHttps ||
            !string.IsNullOrEmpty(authority.UserInfo) || !string.IsNullOrEmpty(authority.Query) || !string.IsNullOrEmpty(authority.Fragment) ||
            string.IsNullOrWhiteSpace(settings.Audience)) throw new ArgumentException("A trusted HTTPS authority and audience are required.",nameof(settings));
        return services.AddAuthentication().AddJwtBearer(Scheme, options => {
            options.Authority = settings.Authority; options.Audience = settings.Audience; options.RequireHttpsMetadata = true; options.MapInboundClaims = false;
            options.TokenValidationParameters = new TokenValidationParameters { ValidateIssuer = true, ValidIssuer = settings.Authority, ValidateAudience = true,
                ValidAudience = settings.Audience, ValidateLifetime = true, RequireExpirationTime = true, ValidateIssuerSigningKey = true,
                RequireSignedTokens = true, ClockSkew = TimeSpan.Zero };
            options.Events = new JwtBearerEvents { OnTokenValidated = async context => {
                var classifier = context.HttpContext.RequestServices.GetService<IAccessTokenClassifier>();
                var subjects = context.Principal?.FindAll("sub").Select(c=>c.Value).ToArray();
                if (classifier is null || subjects is null || subjects.Length != 1 || string.IsNullOrWhiteSpace(subjects[0]) || context.SecurityToken is null ||
                    !await classifier.IsAccessTokenAsync(context.Principal!,context.SecurityToken,context.HttpContext.RequestAborted)) context.Fail("Invalid access token.");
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
