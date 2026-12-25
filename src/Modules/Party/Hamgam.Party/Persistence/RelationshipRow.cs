using System;
using Hamgam.Foundation.Contracts;
using Hamgam.Party.Domain;

namespace Hamgam.Party.Persistence;

// Non-production persistence representation; construction does not validate
// reference existence, scope, authorization, uniqueness, or command idempotency.
public sealed class RelationshipRow
{
    private byte[] _id = null!;
    private byte[] _companyKey = null!;
    private byte[] _partyKey = null!;
    private byte[] _version = null!;
    private RelationshipRow() { }
    public RelationshipRow(CustomerRelationshipId id, CompanyId company, PartyReference party, string? displayName = null)
    {
        ArgumentNullException.ThrowIfNull(id); ArgumentNullException.ThrowIfNull(company); ArgumentNullException.ThrowIfNull(party);
        _id = InternalIdentityKeyV1.Encode(id.Value); _companyKey = InternalIdentityKeyV1.Encode(company.Value);
        DisplayName = displayName; CustomerCode = id.Value;
        (PartyKind, _partyKey) = party switch
        {
            PartyReference.Person p => ((byte)1, InternalIdentityKeyV1.Encode(p.Id.Value)),
            PartyReference.Company c => ((byte)2, InternalIdentityKeyV1.Encode(c.Id.Value)),
            _ => throw new ArgumentException("Unknown Party variant.", nameof(party))
        };
    }
    public byte[] Id => (byte[])_id.Clone();
    public byte[] CompanyKey => (byte[])_companyKey.Clone();
    public byte PartyKind { get; private set; }
    public byte[] PartyKey => (byte[])_partyKey.Clone();
    public CustomerRelationshipState State { get; private set; } = CustomerRelationshipState.Active;
    public string? DisplayName { get; private set; }
    public string CustomerCode { get; private set; } = null!;
    public string? Phone { get; private set; }
    public string? Address { get; private set; }
    public string? NationalIdentifier { get; private set; }
    public void UpdateMasterData(CustomerMasterData data)
    {
        if (PartyKind != data.PartyKind) throw new ArgumentException("Party type cannot change.");
        DisplayName = data.Name;
        CustomerCode = data.Code;
        Phone = data.Phone;
        Address = data.Address;
        NationalIdentifier = data.NationalIdentifier;
    }
    public byte[] Version => (byte[])_version.Clone();
    internal void ChangeState(CustomerRelationshipState next) => State = next;
}

// Lifecycle facts cannot be modified or deleted through PartyDbContext.
// Database-level permissions against direct SQL remain a future decision.
public sealed class LifecycleRow
{
    private byte[] _relationshipId = null!;
    private LifecycleRow() { }
    internal LifecycleRow(byte[] relationshipId, CustomerRelationshipState state, ActorId actor, DateTimeOffset at)
    {
        _relationshipId = (byte[])relationshipId.Clone(); State = state; Actor = actor.Value; At = at;
    }
    public long Id { get; private set; }
    public byte[] RelationshipId => (byte[])_relationshipId.Clone();
    public CustomerRelationshipState State { get; private set; }
    public string Actor { get; private set; } = null!;
    public DateTimeOffset At { get; private set; }
}
