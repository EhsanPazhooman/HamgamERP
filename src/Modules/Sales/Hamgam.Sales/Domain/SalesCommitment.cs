using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Hamgam.Foundation.Contracts;

namespace Hamgam.Sales.Domain;

// Controlled action-time facts. The caller must obtain and validate these through owner contracts
// inside the owner transaction; these values alone do not establish authority or atomicity.
public sealed record SalesCommitmentContext(CompanyId Company, CustomerRelationshipReference Relationship,
    bool RelationshipActive, bool PrerequisitesSatisfied, IReadOnlyCollection<CustomerOrderProductReference> ValidProducts,
    CommittedPartyReference? Party = null, IReadOnlyDictionary<CustomerOrderProductReference, CommittedProductKind>? ProductKinds = null);
public enum CommittedPartyKind { Person, Company }
public enum CommittedProductKind { Good, Service }
public sealed record CommittedPartyReference(CommittedPartyKind Kind, string Id);
public sealed record CommittedSalesLine(SalesOrderLineId Id, CustomerOrderLineId? SourceLineId,
    CustomerOrderProductReference Product, Quantity Quantity, MonetaryAmount Price, CommittedProductKind? ProductKind);
public sealed class SalesCommitment
{
    internal SalesCommitment(ActorId actor, DateTimeOffset at, CommittedPartyReference? party, IEnumerable<CommittedSalesLine> lines,decimal? discount=null)
    { Actor = actor; At = at; Party = party; Lines = Array.AsReadOnly(lines.ToArray()); Discount=discount; }
    public ActorId Actor { get; }
    public DateTimeOffset At { get; }
    public CommittedPartyReference? Party { get; }
    public IReadOnlyList<CommittedSalesLine> Lines { get; }
    public decimal? Discount { get; }
}
