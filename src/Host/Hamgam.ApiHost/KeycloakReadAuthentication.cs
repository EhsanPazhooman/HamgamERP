using System.Security.Claims;
using System.IdentityModel.Tokens.Jwt;
using Hamgam.Foundation.Contracts;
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
