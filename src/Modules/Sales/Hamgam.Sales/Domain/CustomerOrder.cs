using System;
using Hamgam.Foundation.Contracts;

namespace Hamgam.Sales.Domain;

public sealed record CustomerOrderId
{
    public CustomerOrderId(string value) { InternalIdentityKeyV1.Validate(value); Value = value; }
    public string Value { get; }
}
public sealed record CustomerRelationshipReference
{
    public CustomerRelationshipReference(string value) { InternalIdentityKeyV1.Validate(value); Value = value; }
    public string Value { get; }
}
public sealed record CustomerOrderBusinessNumber
{
    public CustomerOrderBusinessNumber(string value) { ArgumentException.ThrowIfNullOrWhiteSpace(value); Value = value; }
    public string Value { get; }
}
public enum CustomerOrderState { Open, Accepted, Rejected }
public sealed record CustomerOrderRejection
{
    public CustomerOrderRejection(ActorId actor, DateTimeOffset at, string? reason)
    { ArgumentNullException.ThrowIfNull(actor); Actor = actor; At = at; Reason = reason; }
    public ActorId Actor { get; }
    public DateTimeOffset At { get; }
    public string? Reason { get; }
}

// This constructor represents empty capture; it does not validate the referenced Party entity.
public sealed class CustomerOrder
{
    public CustomerOrder(CustomerOrderId id, CompanyId company, CustomerRelationshipReference relationship, CustomerOrderBusinessNumber number)
        : this(id, company, relationship, number, null) { }
    private CustomerOrder(CustomerOrderId id, CompanyId company, CustomerRelationshipReference relationship, CustomerOrderBusinessNumber number, CustomerOrderRejection? rejection)
    {
        ArgumentNullException.ThrowIfNull(id); ArgumentNullException.ThrowIfNull(company);
        ArgumentNullException.ThrowIfNull(relationship); ArgumentNullException.ThrowIfNull(number);
        Id = id; Company = company; Relationship = relationship; BusinessNumber = number; Rejection = rejection;
    }
    public CustomerOrderId Id { get; }
    public CompanyId Company { get; }
    public CustomerRelationshipReference Relationship { get; }
    public CustomerOrderBusinessNumber BusinessNumber { get; }
    public CustomerOrderState State => Rejection is null ? CustomerOrderState.Open : CustomerOrderState.Rejected;
    public CustomerOrderRejection? Rejection { get; }
    public CustomerOrder Reject(ActorId actor, DateTimeOffset at, string? reason = null)
    {
        ArgumentNullException.ThrowIfNull(actor);
        if (State != CustomerOrderState.Open) throw new InvalidOperationException("Only an Open Customer Order can be rejected.");
        return new CustomerOrder(Id, Company, Relationship, BusinessNumber, new CustomerOrderRejection(actor, at, reason));
    }
}
