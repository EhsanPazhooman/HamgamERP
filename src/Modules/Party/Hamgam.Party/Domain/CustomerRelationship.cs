using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Hamgam.Foundation.Contracts;

namespace Hamgam.Party.Domain;

public sealed record CustomerRelationshipId
{
    public CustomerRelationshipId(string value) { InternalIdentityKeyV1.Validate(value); Value = value; }
    public string Value { get; }
}
public enum CustomerRelationshipState { Active, Inactive }
public sealed record LifecycleChange(CustomerRelationshipState State, ActorId Actor, DateTimeOffset At);

// Immutable in-memory state. Creation does not check existence, scope or uniqueness.
public sealed class CustomerRelationship
{
    private readonly ReadOnlyCollection<LifecycleChange> history;
    public CustomerRelationship(CustomerRelationshipId id, PartyReference party, CompanyId company, string? displayName = null)
        : this(id, party, company, CustomerRelationshipState.Active, Array.Empty<LifecycleChange>(), displayName, id.Value) { }
    private CustomerRelationship(CustomerRelationshipId id, PartyReference party, CompanyId company,
        CustomerRelationshipState state, LifecycleChange[] changes, string? displayName, string customerCode)
    {
        ArgumentNullException.ThrowIfNull(id); ArgumentNullException.ThrowIfNull(party); ArgumentNullException.ThrowIfNull(company);
        if (displayName?.Length > 200) throw new ArgumentException("Display name is too long.", nameof(displayName));
        Id = id; Party = party; Company = company; State = state; DisplayName = displayName; CustomerCode = customerCode;
        history = Array.AsReadOnly(changes);
    }
    // Rehydrate only complete, internally consistent persisted lifecycle facts.
    public static CustomerRelationship Restore(CustomerRelationshipId id, PartyReference party, CompanyId company, CustomerRelationshipState state, IReadOnlyList<LifecycleChange> changes, string? displayName = null, string? customerCode = null)
    {
        ArgumentNullException.ThrowIfNull(changes);
        var expected = CustomerRelationshipState.Active;
        var copy = new LifecycleChange[changes.Count];
        for (var i = 0; i < changes.Count; i++)
        {
            var fact = changes[i] ?? throw new ArgumentException("Null lifecycle fact.", nameof(changes));
            ArgumentNullException.ThrowIfNull(fact.Actor);
            expected = expected == CustomerRelationshipState.Active ? CustomerRelationshipState.Inactive : CustomerRelationshipState.Active;
            if (fact.State != expected) throw new ArgumentException("Invalid lifecycle history.", nameof(changes));
            copy[i] = fact;
        }
        if (state != expected) throw new ArgumentException("State does not match lifecycle history.", nameof(state));
        return new CustomerRelationship(id, party, company, state, copy, displayName, customerCode ?? id.Value);
    }
    public CustomerRelationshipId Id { get; }
    public PartyReference Party { get; }
    public CompanyId Company { get; }
    public CustomerRelationshipState State { get; }
    public string? DisplayName { get; }
    public string CustomerCode { get; }
    public IReadOnlyList<LifecycleChange> History => history;
    public bool CanAcceptNewOrder => State == CustomerRelationshipState.Active;
    public bool CanCreateEffectiveCommitment => State == CustomerRelationshipState.Active;
    public bool CanCaptureOpenOrder => true;
    public CustomerRelationship Inactivate(ActorId actor, TimeProvider clock) => Change(CustomerRelationshipState.Active, CustomerRelationshipState.Inactive, actor, clock);
    public CustomerRelationship Reactivate(ActorId actor, TimeProvider clock) => Change(CustomerRelationshipState.Inactive, CustomerRelationshipState.Active, actor, clock);
    private CustomerRelationship Change(CustomerRelationshipState required, CustomerRelationshipState next, ActorId actor, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(actor); ArgumentNullException.ThrowIfNull(clock);
        if (State != required) throw new InvalidOperationException("Invalid relationship transition.");
        var changes = new LifecycleChange[history.Count + 1];
        history.CopyTo(changes, 0);
        changes[^1] = new LifecycleChange(next, actor, clock.GetUtcNow());
        return new CustomerRelationship(Id, Party, Company, next, changes, DisplayName, CustomerCode);
    }
}
