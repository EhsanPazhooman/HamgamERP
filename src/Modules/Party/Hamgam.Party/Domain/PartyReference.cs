using System;
using Hamgam.Foundation.Contracts;

namespace Hamgam.Party.Domain;

public sealed record PersonId
{
    public PersonId(string value) { InternalIdentityKeyV1.Validate(value); Value = value; }
    public string Value { get; }
}

// Closed variants preserve the distinction even when opaque values coincide.
public abstract record PartyReference
{
    private PartyReference() { }
    public sealed record Person : PartyReference
    {
        public Person(PersonId id) { ArgumentNullException.ThrowIfNull(id); Id = id; }
        public PersonId Id { get; }
    }
    public sealed record Company : PartyReference
    {
        public Company(CompanyId id) { ArgumentNullException.ThrowIfNull(id); Id = id; }
        public CompanyId Id { get; }
    }
}
