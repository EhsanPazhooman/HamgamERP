using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Foundation.Contracts;
using Hamgam.Party.Domain;
using Microsoft.EntityFrameworkCore;

namespace Hamgam.Party.Persistence;

// Low-level persistence primitive only: it is not an idempotent material-command
// transaction and must not be wired to IPartyLifecycleTransaction. Use a dedicated
// context and discard it after any failure or uncertain save outcome.
public sealed class EfLifecyclePrimitive(PartyDbContext db)
{
    public async Task<RelationshipRow?> LoadAsync(CompanyId company, CustomerRelationshipId id, CancellationToken ct)
    {
        var c = InternalIdentityKeyV1.Encode(company.Value); var key = InternalIdentityKeyV1.Encode(id.Value);
        return await db.Set<RelationshipRow>().SingleOrDefaultAsync(x => x.CompanyKey == c && x.Id == key, ct);
    }
    public static bool MatchesVersion(RelationshipRow row, byte[] expected) => row.Version.AsSpan().SequenceEqual(expected);
    // Stages state and fact in the caller's unit of work; does not commit and
    // does not implement idempotency or authorize a business action.
    public LifecyclePreparationResult Prepare(RelationshipRow row, byte[] expected, CustomerRelationshipState next, ActorId actor, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(row); ArgumentNullException.ThrowIfNull(expected); ArgumentNullException.ThrowIfNull(actor);
        if (!MatchesVersion(row, expected)) return LifecyclePreparationResult.StaleConflict;
        if (row.State == next || (next != CustomerRelationshipState.Active && next != CustomerRelationshipState.Inactive)) return LifecyclePreparationResult.InvalidState;
        db.Entry(row).Property(x => x.Version).OriginalValue = (byte[])expected.Clone();
        db.RecordTransition(row, next, actor, at);
        return LifecyclePreparationResult.Prepared;
    }
    public async Task<LifecycleSaveResult> TransitionAsync(RelationshipRow row, byte[] expected, CustomerRelationshipState next, ActorId actor, DateTimeOffset at, CancellationToken ct)
    {
        var result = Prepare(row, expected, next, actor, at);
        if (result == LifecyclePreparationResult.StaleConflict) return LifecycleSaveResult.StaleConflict;
        if (result == LifecyclePreparationResult.InvalidState) return LifecycleSaveResult.InvalidState;
        try { await db.SaveChangesAsync(ct); return LifecycleSaveResult.Saved; }
        catch (DbUpdateConcurrencyException) { return LifecycleSaveResult.StaleConflict; }
    }
}
public enum LifecycleSaveResult { Saved, InvalidState, StaleConflict }

public enum LifecyclePreparationResult { Prepared, InvalidState, StaleConflict }
