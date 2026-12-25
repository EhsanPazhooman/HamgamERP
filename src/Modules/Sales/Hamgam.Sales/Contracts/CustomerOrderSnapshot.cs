using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Domain;

namespace Hamgam.Sales.Contracts;

// Storage-neutral candidate, not a database schema, writer, transaction, or version-token policy.
// A caller must load all fields from the authoritative Sales owner before restoring.
internal sealed class CustomerOrderSnapshot
{
    private readonly ReadOnlyCollection<CustomerOrderLine> lines;

    public CustomerOrderSnapshot(CustomerOrderId id, CompanyId company, CustomerRelationshipReference relationship,
        CustomerOrderBusinessNumber number, IEnumerable<CustomerOrderLine> lines, CustomerOrderState state,
        CustomerOrderAcceptance? acceptance, CustomerOrderRejection? rejection, CustomerOrderVersion version, string? notes = null, AcceptancePricing? pricing = null)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(version);
        if (string.IsNullOrWhiteSpace(version.OpaqueValue)) throw new ArgumentException("A persisted version is required.", nameof(version));
        // Restore validates identity, lines, lifecycle and the corresponding actual decision fact.
        var order = CustomerOrder.Restore(id, company, relationship, number, lines, state, acceptance, rejection, notes, pricing);
        Id = order.Id; Company = order.Company; Relationship = order.Relationship; Number = order.BusinessNumber;
        State = order.State; Acceptance = order.Acceptance; Rejection = order.Rejection; Version = version; Notes = order.Notes; Pricing = order.Pricing;
        this.lines = Array.AsReadOnly(order.Lines.ToArray());
    }

    public CustomerOrderId Id { get; }
    public CompanyId Company { get; }
    public CustomerRelationshipReference Relationship { get; }
    public CustomerOrderBusinessNumber Number { get; }
    public IReadOnlyList<CustomerOrderLine> Lines => lines;
    public CustomerOrderState State { get; }
    public CustomerOrderAcceptance? Acceptance { get; }
    public CustomerOrderRejection? Rejection { get; }
    public CustomerOrderVersion Version { get; }
    public string? Notes { get; }
    public AcceptancePricing? Pricing { get; }

    public static CustomerOrderSnapshot Capture(CustomerOrder order, CustomerOrderVersion version)
    {
        ArgumentNullException.ThrowIfNull(order);
        return new(order.Id, order.Company, order.Relationship, order.BusinessNumber, order.Lines, order.State,
            order.Acceptance, order.Rejection, version, order.Notes, order.Pricing);
    }

    public CustomerOrder Restore() => CustomerOrder.Restore(Id, Company, Relationship, Number, lines, State, Acceptance, Rejection, Notes, Pricing);
}
