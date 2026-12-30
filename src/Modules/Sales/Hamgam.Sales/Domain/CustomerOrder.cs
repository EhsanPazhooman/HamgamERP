using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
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
public sealed record CustomerOrderLineId
{
    public CustomerOrderLineId(string value) { InternalIdentityKeyV1.Validate(value); Value = value; }
    public string Value { get; }
}
public sealed record CustomerOrderProductReference
{
    public CustomerOrderProductReference(string value) { InternalIdentityKeyV1.Validate(value); Value = value; }
    public string Value { get; }
}
public sealed record CustomerOrderBundle
{
    public CustomerOrderBundle(Guid groupId, string code, string name)
    {
        if (groupId == Guid.Empty || string.IsNullOrWhiteSpace(code) || code.Length > 100 ||
            string.IsNullOrWhiteSpace(name) || name.Length > 200)
            throw new ArgumentException("Invalid bundle snapshot.");
        GroupId = groupId;
        Code = code;
        Name = name;
    }
    public Guid GroupId { get; }
    public string Code { get; }
    public string Name { get; }

    public static bool HasConsistentSnapshots(IEnumerable<CustomerOrderLine> items) => items
        .Where(x => x.Bundle is not null).Select(x => x.Bundle!).Distinct().GroupBy(x => x.GroupId).All(x => x.Count() == 1);
}

public sealed record CustomerOrderLine
{
    public CustomerOrderLine(CustomerOrderLineId id, CustomerOrderProductReference product, Quantity quantity, CustomerOrderBundle? bundle = null)
    {
        ArgumentNullException.ThrowIfNull(id); ArgumentNullException.ThrowIfNull(product); ArgumentNullException.ThrowIfNull(quantity);
        if (quantity.Amount <= 0) throw new ArgumentOutOfRangeException(nameof(quantity));
        Id = id; Product = product; Quantity = quantity; Bundle = bundle;
    }
    public CustomerOrderLineId Id { get; }
    public CustomerOrderProductReference Product { get; }
    public Quantity Quantity { get; }
    public CustomerOrderBundle? Bundle { get; }
}
public sealed record CustomerOrderAcceptance
{
    public CustomerOrderAcceptance(ActorId actor, DateTimeOffset at) { ArgumentNullException.ThrowIfNull(actor); Actor = actor; At = at; }
    public ActorId Actor { get; }
    public DateTimeOffset At { get; }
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

// Reference existence, Company scope and action-time eligibility require owner contracts.
public sealed class CustomerOrder
{
    private readonly ReadOnlyCollection<CustomerOrderLine> lines;
    public CustomerOrder(CustomerOrderId id, CompanyId company, CustomerRelationshipReference relationship, CustomerOrderBusinessNumber number, string? notes = null)
        : this(id, company, relationship, number, Array.Empty<CustomerOrderLine>(), null, null, notes) { }
    private CustomerOrder(CustomerOrderId id, CompanyId company, CustomerRelationshipReference relationship, CustomerOrderBusinessNumber number, IEnumerable<CustomerOrderLine> items, CustomerOrderAcceptance? acceptance, CustomerOrderRejection? rejection, string? notes, AcceptancePricing? pricing = null)
    {
        ArgumentNullException.ThrowIfNull(id); ArgumentNullException.ThrowIfNull(company);
        ArgumentNullException.ThrowIfNull(relationship); ArgumentNullException.ThrowIfNull(number);
        var copy = items.ToArray();
        if (copy.Any(x => x is null) || copy.Select(x => x.Id).Distinct().Count() != copy.Length || !CustomerOrderBundle.HasConsistentSnapshots(copy))
            throw new ArgumentException("Invalid lines or inconsistent bundle snapshots.", nameof(items));
        Id = id; Company = company; Relationship = relationship; BusinessNumber = number; Acceptance = acceptance; Rejection = rejection; Notes = NormalizeNotes(notes);
        if (pricing is not null) { if (acceptance is null) throw new ArgumentException("Pricing requires acceptance."); _ = pricing.Totals(copy); }
        Pricing = pricing;
        lines = Array.AsReadOnly(copy);
    }
    public CustomerOrderId Id { get; }
    public CompanyId Company { get; }
    public CustomerRelationshipReference Relationship { get; }
    public CustomerOrderBusinessNumber BusinessNumber { get; }
    public string? Notes { get; }
    public AcceptancePricing? Pricing { get; }
    public static string? NormalizeNotes(string? notes) => string.IsNullOrWhiteSpace(notes) ? null : notes;
    public IReadOnlyList<CustomerOrderLine> Lines => lines;
    public CustomerOrderAcceptance? Acceptance { get; }
    public CustomerOrderState State => Acceptance is not null ? CustomerOrderState.Accepted : Rejection is not null ? CustomerOrderState.Rejected : CustomerOrderState.Open;
    public CustomerOrderRejection? Rejection { get; }
    // Rehydrate recorded facts, not an action: current Party/Product/CP-02 eligibility is not re-evaluated.
    // The original decision and material data must be supplied together and remain internally consistent.
    internal static CustomerOrder Restore(CustomerOrderId id, CompanyId company, CustomerRelationshipReference relationship,
        CustomerOrderBusinessNumber number, IEnumerable<CustomerOrderLine> items, CustomerOrderState state,
        CustomerOrderAcceptance? acceptance, CustomerOrderRejection? rejection, string? notes = null, AcceptancePricing? pricing = null)
    {
        ArgumentNullException.ThrowIfNull(items);
        if (state == CustomerOrderState.Open && (acceptance is not null || rejection is not null) ||
            state == CustomerOrderState.Accepted && (acceptance is null || rejection is not null) ||
            state == CustomerOrderState.Rejected && (rejection is null || acceptance is not null) ||
            state is not CustomerOrderState.Open and not CustomerOrderState.Accepted and not CustomerOrderState.Rejected)
            throw new ArgumentException("State and recorded decision do not match.", nameof(state));
        var restored = new CustomerOrder(id, company, relationship, number, items, acceptance, rejection, notes, pricing);
        if (state == CustomerOrderState.Accepted && restored.lines.Count == 0)
            throw new ArgumentException("An Accepted Customer Order requires a line.", nameof(items));
        return restored;
    }
    private void RequireOpen() { if (State != CustomerOrderState.Open) throw new InvalidOperationException("Only an Open Customer Order can be changed."); }
    public CustomerOrder ChangeRelationship(CustomerRelationshipReference relationship)
    {
        RequireOpen(); ArgumentNullException.ThrowIfNull(relationship);
        return new(Id, Company, relationship, BusinessNumber, lines, null, null, Notes);
    }
    public CustomerOrder AddLine(CustomerOrderLine line)
    {
        RequireOpen(); ArgumentNullException.ThrowIfNull(line);
        return new(Id, Company, Relationship, BusinessNumber, lines.Append(line), null, null, Notes);
    }
    public CustomerOrder EditLine(CustomerOrderLine line)
    {
        RequireOpen(); ArgumentNullException.ThrowIfNull(line);
        if (!lines.Any(x => x.Id == line.Id)) throw new ArgumentException("Line not found.", nameof(line));
        return new(Id, Company, Relationship, BusinessNumber, lines.Select(x => x.Id == line.Id
            ? new CustomerOrderLine(line.Id, line.Product, line.Quantity, x.Bundle) : x), null, null, Notes);
    }
    public CustomerOrder DeleteLine(CustomerOrderLineId id)
    {
        RequireOpen(); ArgumentNullException.ThrowIfNull(id);
        if (!lines.Any(x => x.Id == id)) throw new ArgumentException("Line not found.", nameof(id));
        return new(Id, Company, Relationship, BusinessNumber, lines.Where(x => x.Id != id), null, null, Notes);
    }
    // Transaction coordinator must validate current Party, Product and CP-02 facts before commit.
    public CustomerOrder Accept(ActorId actor, DateTimeOffset at, AcceptancePricing? pricing = null)
    {
        RequireOpen(); ArgumentNullException.ThrowIfNull(actor);
        if (lines.Count == 0) throw new InvalidOperationException("Acceptance requires at least one line.");
        return new(Id, Company, Relationship, BusinessNumber, lines, new CustomerOrderAcceptance(actor, at), null, Notes, pricing);
    }
    public CustomerOrder Reject(ActorId actor, DateTimeOffset at, string? reason = null)
    {
        ArgumentNullException.ThrowIfNull(actor);
        if (State != CustomerOrderState.Open) throw new InvalidOperationException("Only an Open Customer Order can be rejected.");
        return new CustomerOrder(Id, Company, Relationship, BusinessNumber, lines, null, new CustomerOrderRejection(actor, at, reason), Notes);
    }
}
