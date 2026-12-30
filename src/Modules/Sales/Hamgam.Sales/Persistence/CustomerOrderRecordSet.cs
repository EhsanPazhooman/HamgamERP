using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Contracts;
using Hamgam.Sales.Domain;

namespace Hamgam.Sales.Persistence;

// Inactive logical records only: no SQL schema, persistence, or number policy.
internal sealed record CustomerOrderRootRecord(string Id, string Company, string Relationship, string Number,
    CustomerOrderState State, string Version, string? Notes = null, AcceptancePricing? Pricing = null);
internal sealed record CustomerOrderLineRecord(string OrderId, string Company, int Position, string Id,
    string Product, decimal Amount, string Uom, CustomerOrderBundle? Bundle = null);
internal sealed record CustomerOrderDecisionRecord(string OrderId, string Company, CustomerOrderState Kind,
    string Actor, DateTimeOffset At, string? Reason);

internal sealed class CustomerOrderRecordSet
{
    private readonly ReadOnlyCollection<CustomerOrderLineRecord> lines;
    internal CustomerOrderRecordSet(CustomerOrderRootRecord root, IEnumerable<CustomerOrderLineRecord> lines,
        CustomerOrderDecisionRecord? decision)
    {
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(lines);
        Root = root;
        this.lines = Array.AsReadOnly(lines.ToArray());
        Decision = decision;
    }
    internal CustomerOrderRootRecord Root { get; }
    internal IReadOnlyList<CustomerOrderLineRecord> Lines => lines;
    internal CustomerOrderDecisionRecord? Decision { get; }
}

internal static class CustomerOrderRecordMapper
{
    internal static CustomerOrderRecordSet Capture(CustomerOrderSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var root = new CustomerOrderRootRecord(snapshot.Id.Value, snapshot.Company.Value, snapshot.Relationship.Value,
            snapshot.Number.Value, snapshot.State, snapshot.Version.OpaqueValue, snapshot.Notes, snapshot.Pricing);
        var lines = snapshot.Lines.Select((line, index) => new CustomerOrderLineRecord(root.Id, root.Company, index,
            line.Id.Value, line.Product.Value, line.Quantity.Amount, line.Quantity.Uom.Value, line.Bundle));
        CustomerOrderDecisionRecord? decision = snapshot.Acceptance is { } a
            ? new(root.Id, root.Company, CustomerOrderState.Accepted, a.Actor.Value, a.At, null)
            : snapshot.Rejection is { } r ? new(root.Id, root.Company, CustomerOrderState.Rejected, r.Actor.Value, r.At, r.Reason) : null;
        return new(root, lines, decision);
    }

    internal static CustomerOrderSnapshot Restore(CustomerOrderRecordSet records)
    {
        ArgumentNullException.ThrowIfNull(records);
        var root = records.Root;
        var id = new CustomerOrderId(root.Id);
        var company = new CompanyId(root.Company);
        var relationship = new CustomerRelationshipReference(root.Relationship);
        var number = new CustomerOrderBusinessNumber(root.Number);
        var ordered = records.Lines.ToArray();
        if (ordered.Any(line => line is null || line.OrderId != root.Id || line.Company != root.Company))
            throw new ArgumentException("Invalid line ownership.", nameof(records));
        Array.Sort(ordered, (left, right) => left.Position.CompareTo(right.Position));
        if (ordered.Where((line, position) => line.Position != position).Any())
            throw new ArgumentException("Invalid line positions.", nameof(records));
        var lines = ordered.Select(line => new CustomerOrderLine(new(line.Id), new(line.Product),
            new Quantity(line.Amount, new UomId(line.Uom)), line.Bundle)).ToArray();
        CustomerOrderAcceptance? acceptance = null;
        CustomerOrderRejection? rejection = null;
        if (records.Decision is { } decision)
        {
            if (decision.OrderId != root.Id || decision.Company != root.Company)
                throw new ArgumentException("Invalid decision ownership.", nameof(records));
            if (decision.Kind == CustomerOrderState.Accepted && decision.Reason is null)
                acceptance = new(new ActorId(decision.Actor), decision.At);
            else if (decision.Kind == CustomerOrderState.Rejected)
                rejection = new(new ActorId(decision.Actor), decision.At, decision.Reason);
            else throw new ArgumentException("Invalid decision kind or fields.", nameof(records));
        }
        return new(id, company, relationship, number, lines, root.State, acceptance, rejection, new(root.Version), root.Notes, root.Pricing);
    }
}
