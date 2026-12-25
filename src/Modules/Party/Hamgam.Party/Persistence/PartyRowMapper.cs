using System;
using System.Collections.Generic;
using System.Linq;
using Hamgam.Foundation.Contracts;
using Hamgam.Party.Domain;

namespace Hamgam.Party.Persistence;

public static class PartyRowMapper
{
    public static CustomerRelationship ToDomain(RelationshipRow row, IEnumerable<LifecycleRow> history)
    {
        ArgumentNullException.ThrowIfNull(row); ArgumentNullException.ThrowIfNull(history);
        var party = row.PartyKind switch
        {
            1 => (PartyReference)new PartyReference.Person(new PersonId(InternalIdentityKeyV1.Decode(row.PartyKey))),
            2 => new PartyReference.Company(new CompanyId(InternalIdentityKeyV1.Decode(row.PartyKey))),
            _ => throw new InvalidOperationException("Unknown persisted Party kind.")
        };
        var facts = history.OrderBy(x => x.Id).ToArray();
        if (facts.Any(x => !x.RelationshipId.SequenceEqual(row.Id))) throw new InvalidOperationException("History belongs to another relationship.");
        return CustomerRelationship.Restore(new(InternalIdentityKeyV1.Decode(row.Id)), party,
            new(InternalIdentityKeyV1.Decode(row.CompanyKey)), row.State,
            facts.Select(x => new LifecycleChange(x.State, new ActorId(x.Actor), x.At)).ToArray(), row.DisplayName, row.CustomerCode);
    }
}
