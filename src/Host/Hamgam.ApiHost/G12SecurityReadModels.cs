using Hamgam.Foundation.Contracts;
using Microsoft.EntityFrameworkCore;
using FoundationActor = Hamgam.Foundation.Contracts.ActorId;
using FoundationCompany = Hamgam.Foundation.Contracts.CompanyId;

namespace Hamgam.ApiHost.G12.SecurityPersistence;

// Read models owned by Security. Unregistered and not an approved database schema.
public sealed class ActorRow { public string Id { get; set; } = ""; public bool Active { get; set; } }
public sealed class ExternalIdentityRow { public string Id { get; set; } = ""; public string Issuer { get; set; } = ""; public string Subject { get; set; } = ""; public string ActorId { get; set; } = ""; }
public sealed class ActorAccessRow { public string ActorId { get; set; } = ""; public string Company { get; set; } = ""; public bool CompanyAccess { get; set; } public bool CustomerRead { get; set; } public bool SalesRead { get; set; } }
public sealed class SecurityReadContext(DbContextOptions<SecurityReadContext> options) : DbContext(options)
{
    public DbSet<ActorRow> Actors => Set<ActorRow>(); public DbSet<ExternalIdentityRow> Identities => Set<ExternalIdentityRow>(); public DbSet<ActorAccessRow> Access => Set<ActorAccessRow>();
    protected override void OnModelCreating(ModelBuilder b) {
        b.HasDefaultSchema("security"); b.Entity<ActorRow>().ToTable("G12ActorRead").HasKey(x=>x.Id);
        b.Entity<ExternalIdentityRow>().ToTable("G12ExternalIdentityRead").HasKey(x=>x.Id);
        b.Entity<ActorAccessRow>().ToTable("G12ActorAccessRead").HasKey(x=>new { x.ActorId,x.Company });
    }
    public override int SaveChanges(bool acceptAllChangesOnSuccess) => throw new InvalidOperationException("Read-only model.");
    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess,CancellationToken ct=default) => throw new InvalidOperationException("Read-only model.");
}
// Separate ERP Instance owner model; no selection of production instance configuration is implied.
public sealed class InstanceCompanyRow { public string InstanceId { get; set; } = ""; public string Company { get; set; } = ""; }
public sealed class InstanceReadContext(DbContextOptions<InstanceReadContext> options) : DbContext(options)
{
    public DbSet<InstanceCompanyRow> Instances => Set<InstanceCompanyRow>();
    protected override void OnModelCreating(ModelBuilder b) { b.HasDefaultSchema("foundation"); b.Entity<InstanceCompanyRow>().ToTable("G12InstanceCompanyRead").HasKey(x=>x.InstanceId); }
    public override int SaveChanges(bool acceptAllChangesOnSuccess) => throw new InvalidOperationException("Read-only model.");
    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess,CancellationToken ct=default) => throw new InvalidOperationException("Read-only model.");
}

// All adapters are unregistered. Database comparison, isolation, and durable uniqueness need verification.
public sealed class SecurityActorDirectory(SecurityReadContext db) : IExternalActorDirectory
{
    public async ValueTask<IReadOnlyList<ExternalActorMapping>> FindAsync(string issuer,string subject,CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var rows=await (from identity in db.Identities.AsNoTracking() join actor in db.Actors.AsNoTracking() on identity.ActorId equals actor.Id into actors
            from actor in actors.DefaultIfEmpty() where identity.Issuer==issuer && identity.Subject==subject select new { identity,actor }).ToArrayAsync(ct);
        if (rows.Any(r=>r.actor is null || !StringComparer.Ordinal.Equals(r.identity.Issuer,issuer) || !StringComparer.Ordinal.Equals(r.identity.Subject,subject) || !StringComparer.Ordinal.Equals(r.identity.ActorId,r.actor.Id))) throw new InvalidOperationException("Inconsistent identity lookup.");
        return rows.Select(r=>new ExternalActorMapping(r.identity.Issuer,r.identity.Subject,new(r.actor!.Id),r.actor.Active)).ToArray();
    }
}
public sealed class InstanceCompanyReader(InstanceReadContext db,string instanceId) : IInstanceCompanyResolver
{
    public async ValueTask<FoundationCompany?> ResolveAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested(); if(string.IsNullOrWhiteSpace(instanceId)) throw new InvalidOperationException("Instance identity is unavailable.");
        var row=await db.Instances.AsNoTracking().SingleOrDefaultAsync(x=>x.InstanceId==instanceId,ct);
        if(row is null) return null; if(!StringComparer.Ordinal.Equals(row.InstanceId,instanceId)) throw new InvalidOperationException("Inconsistent instance lookup."); return new(row.Company);
    }
}
public sealed class ActorCompanyAccessReader(SecurityReadContext db,IInstanceCompanyResolver instance) : IActorCompanyResolver
{
    public async ValueTask<FoundationCompany?> ResolveAsync(FoundationActor actor,CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var company=await instance.ResolveAsync(ct); if(company is null) return null;
        var row=await db.Access.AsNoTracking().SingleOrDefaultAsync(x=>x.ActorId==actor.Value && x.Company==company.Value,ct);
        if(row is null) return null; if(!StringComparer.Ordinal.Equals(row.ActorId,actor.Value) || !StringComparer.Ordinal.Equals(row.Company,company.Value)) throw new InvalidOperationException("Inconsistent access lookup.");
        return row.CompanyAccess ? company : null;
    }
}
public sealed class SecurityReadPolicy(SecurityReadContext db) : IG12ReadPolicy
{
    public async ValueTask<ReadPolicyDecision> EvaluateAsync(TrustedIdentity identity,G12ReadResource resource,CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested(); var row=await db.Access.AsNoTracking().SingleOrDefaultAsync(x=>x.ActorId==identity.Actor.Value && x.Company==identity.Company.Value,ct);
        if(row is null) return ReadPolicyDecision.Deny;
        if(!StringComparer.Ordinal.Equals(row.ActorId,identity.Actor.Value) || !StringComparer.Ordinal.Equals(row.Company,identity.Company.Value)) return ReadPolicyDecision.Unavailable;
        if(!row.CompanyAccess) return ReadPolicyDecision.Deny;
        return resource switch { G12ReadResource.CustomerOrder when row.CustomerRead => ReadPolicyDecision.Allow, G12ReadResource.SalesOrder when row.SalesRead => ReadPolicyDecision.Allow, _ => ReadPolicyDecision.Deny };
    }
}
