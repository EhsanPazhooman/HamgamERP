using System;
using System.Collections.Generic;
using System.Linq;
using System.Collections.ObjectModel;
using Hamgam.Foundation.Contracts;

namespace Hamgam.Sales.Domain;

public sealed record SalesOrderId
{
    public SalesOrderId(string value) { InternalIdentityKeyV1.Validate(value); Value = value; }
    public string Value { get; }
}
public sealed record SalesOrderLineId
{
    public SalesOrderLineId(string value) { InternalIdentityKeyV1.Validate(value); Value = value; }
    public string Value { get; }
}
public sealed record SalesOrderBusinessNumber
{
    public SalesOrderBusinessNumber(string value) { ArgumentException.ThrowIfNullOrWhiteSpace(value); Value = value; }
    public string Value { get; }
}
public sealed record DerivedSalesOrderLine(SalesOrderLineId Id, CustomerOrderLineId? SourceLineId,
    CustomerOrderProductReference Product, Quantity Quantity, MonetaryAmount? Price);
public enum SalesFinalState { Cancelled=2, Closed=3 }
public sealed record SalesFinalization(SalesFinalState State,ActorId Actor,DateTimeOffset At,string? Reason);

// Immutable draft. Source ownership across aggregate instances requires an authoritative Sales transaction.
public sealed class SalesOrderDraft
{
    private readonly ReadOnlyCollection<DerivedSalesOrderLine> lines;
    private SalesOrderDraft(SalesOrderId id, CompanyId company, SalesOrderBusinessNumber number,
        CustomerOrderId? source, CustomerRelationshipReference relationship, IEnumerable<DerivedSalesOrderLine> lines, SalesCommitment? commitment = null,SalesFinalization? finalization=null,decimal? discount=null)
    {
        Id = id; Company = company; BusinessNumber = number; Source = source; Relationship = relationship; Commitment = commitment; Finalization=finalization;
        this.lines = Array.AsReadOnly(lines.ToArray());
        if (discount is not null && (source is null || SalesOrderAmounts.WithDiscount(this.lines,discount.Value) is null)) throw new ArgumentException("Invalid accepted discount.");
        Discount = discount;
    }
    public SalesOrderId Id { get; }
    public CompanyId Company { get; }
    public SalesOrderBusinessNumber BusinessNumber { get; }
    public CustomerOrderId? Source { get; }
    public CustomerRelationshipReference Relationship { get; }
    public IReadOnlyList<DerivedSalesOrderLine> Lines => lines;
    public SalesCommitment? Commitment { get; }
    public SalesFinalization? Finalization { get; }
    public decimal? Discount { get; }

    // Historical rehydration validates stored facts without asking today's master data to
    // recreate an earlier authorization or inventing an Accepted Customer Order.
    public static SalesOrderDraft Restore(SalesOrderId id, CompanyId company, SalesOrderBusinessNumber number,
        CustomerOrderId? source, CustomerRelationshipReference relationship, IEnumerable<DerivedSalesOrderLine> material,
        ActorId? actor = null, DateTimeOffset? at = null, CommittedPartyReference? party = null,
        IEnumerable<CommittedSalesLine>? committedMaterial = null,SalesFinalization? finalization=null,decimal? discount=null,decimal? committedDiscount=null)
    {
        ArgumentNullException.ThrowIfNull(id); ArgumentNullException.ThrowIfNull(company); ArgumentNullException.ThrowIfNull(number);
        ArgumentNullException.ThrowIfNull(relationship); ArgumentNullException.ThrowIfNull(material);
        var copy = material.ToArray();
        if ((source is not null && copy.Length == 0) || copy.Any(l => l is null || l.Id is null || l.Product is null || l.Quantity is null || l.Quantity.Amount <= 0 || (source is null) != (l.SourceLineId is null)) ||
            copy.Select(l => l.Id).Distinct().Count() != copy.Length || (source is not null && copy.Select(l => l.SourceLineId).Distinct().Count() != copy.Length))
            throw new ArgumentException("Invalid Sales Order material.", nameof(material));
        if (actor is null && at is null && party is null && committedMaterial is null && finalization is null && committedDiscount is null) return new(id, company, number, source, relationship, copy,discount:discount);
        if (actor is null || at is null || party is null || string.IsNullOrWhiteSpace(party.Id) ||
            party.Kind is not CommittedPartyKind.Person and not CommittedPartyKind.Company || committedMaterial is null || committedDiscount != discount)
            throw new ArgumentException("Incomplete historical commitment.");
        var historical = committedMaterial.ToArray();
        if (historical.Length == 0 || historical.Length != copy.Length || historical.Any(l => l is null || l.Id is null || (source is null) != (l.SourceLineId is null) || l.Product is null || l.Quantity is null || l.Price is null || l.ProductKind is not CommittedProductKind.Good and not CommittedProductKind.Service) ||
            historical.Select(l => l.Id).Distinct().Count() != historical.Length || (source is not null && historical.Select(l => l.SourceLineId).Distinct().Count() != historical.Length) ||
            historical.Select(l => l.Price.Currency).Distinct().Count() != 1 || copy.Any(l => l.Price is null || !historical.Any(h => h.Id == l.Id && h.SourceLineId == l.SourceLineId && h.Product == l.Product && h.Quantity == l.Quantity && h.Price == l.Price)))
            throw new ArgumentException("Inconsistent historical commitment.", nameof(committedMaterial));
        if(finalization is not null && (finalization.Actor is null || finalization.At==default || finalization.State is not (SalesFinalState.Cancelled or SalesFinalState.Closed) || (finalization.State==SalesFinalState.Cancelled && string.IsNullOrWhiteSpace(finalization.Reason)))) throw new ArgumentException("Invalid Sales finalization.");
        return new(id, company, number, source, relationship, copy, new SalesCommitment(actor, at.Value, party, historical,committedDiscount),finalization,discount);
    }

    public static SalesOrderDraft CreateDirect(SalesOrderId id, CompanyId company, SalesOrderBusinessNumber number, CustomerRelationshipReference relationship) =>
        Restore(id, company, number, null, relationship, Array.Empty<DerivedSalesOrderLine>());

    public SalesOrderDraft ChangeRelationship(CustomerRelationshipReference relationship)
    {
        ArgumentNullException.ThrowIfNull(relationship);
        EnsureDirectDraft();
        return new(Id, Company, BusinessNumber, null, relationship, lines);
    }

    public SalesOrderDraft PutDirectLine(SalesOrderLineId id, CustomerOrderProductReference product, Quantity quantity, MonetaryAmount? price)
    {
        ArgumentNullException.ThrowIfNull(id); ArgumentNullException.ThrowIfNull(product); ArgumentNullException.ThrowIfNull(quantity);
        EnsureDirectDraft();
        if (quantity.Amount <= 0) throw new ArgumentException("Quantity must be positive.", nameof(quantity));
        var line = new DerivedSalesOrderLine(id, null, product, quantity, price);
        return new(Id, Company, BusinessNumber, null, Relationship,
            lines.Any(x => x.Id == id) ? lines.Select(x => x.Id == id ? line : x) : lines.Append(line));
    }

    public SalesOrderDraft RemoveDirectLine(SalesOrderLineId id)
    {
        ArgumentNullException.ThrowIfNull(id); EnsureDirectDraft();
        if (!lines.Any(x => x.Id == id)) throw new ArgumentException("Line not found.", nameof(id));
        return new(Id, Company, BusinessNumber, null, Relationship, lines.Where(x => x.Id != id));
    }

    private void EnsureDirectDraft()
    {
        if (Commitment is not null || Source is not null) throw new InvalidOperationException("Only direct drafts permit this edit.");
    }

    public static SalesOrderDraft Derive(SalesOrderId id, CompanyId company, SalesOrderBusinessNumber number,
        CustomerOrder source, IReadOnlyDictionary<CustomerOrderLineId, SalesOrderLineId> lineIds, IReadOnlyDictionary<CustomerOrderLineId, MonetaryAmount>? prices = null)
    {
        ArgumentNullException.ThrowIfNull(id); ArgumentNullException.ThrowIfNull(company);
        ArgumentNullException.ThrowIfNull(number); ArgumentNullException.ThrowIfNull(source); ArgumentNullException.ThrowIfNull(lineIds);
        if (source.State != CustomerOrderState.Accepted || source.Lines.Count == 0)
            throw new InvalidOperationException("An Accepted Customer Order with lines is required.");
        if (source.Company != company) throw new ArgumentException("Company mismatch.", nameof(company));
        if (lineIds.Count != source.Lines.Count || source.Lines.Any(x => !lineIds.ContainsKey(x.Id)) ||
            lineIds.Values.Any(x => x is null) || lineIds.Values.Distinct().Count() != lineIds.Count)
            throw new ArgumentException("A distinct identity is required for every source line.", nameof(lineIds));
        return new(id, company, number, source.Id, source.Relationship,
            source.Lines.Select(x => new DerivedSalesOrderLine(lineIds[x.Id], x.Id, x.Product, x.Quantity, source.Pricing is not null ? source.Pricing.Price(x.Id) : prices is null ? null : prices[x.Id])),discount:source.Pricing?.Discount);
    }
    public SalesOrderDraft SetPrice(SalesOrderLineId lineId, MonetaryAmount? price)
    {
        ArgumentNullException.ThrowIfNull(lineId);
        if (Commitment is not null || Discount is not null) throw new InvalidOperationException("Captured financial material is immutable.");
        if (!lines.Any(x => x.Id == lineId)) throw new ArgumentException("Line not found.", nameof(lineId));
        return new(Id, Company, BusinessNumber, Source, Relationship,
            lines.Select(x => x.Id == lineId ? x with { Price = price } : x));
    }
    // The application must revalidate authoritative Party, Product and CP-02 facts in its transaction.
    public SalesOrderDraft Commit(ActorId actor, DateTimeOffset at, SalesCommitmentContext context)
    {
        ArgumentNullException.ThrowIfNull(actor); ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(context.ValidProducts);
        if (Commitment is not null) throw new InvalidOperationException("Already committed.");
        if (context.Company != Company || context.Relationship != Relationship || !context.RelationshipActive || !context.PrerequisitesSatisfied)
            throw new InvalidOperationException("Current commitment prerequisites are not satisfied.");
        var expectedProducts = lines.Select(x => x.Product).Distinct().ToHashSet();
        if (context.Party is null || context.Party.Kind is not CommittedPartyKind.Person and not CommittedPartyKind.Company ||
            string.IsNullOrWhiteSpace(context.Party.Id) || context.ProductKinds is null ||
            context.ValidProducts.Count != expectedProducts.Count || context.ValidProducts.Distinct().Count() != expectedProducts.Count ||
            !expectedProducts.SetEquals(context.ValidProducts) || context.ProductKinds.Count != expectedProducts.Count ||
            !expectedProducts.SetEquals(context.ProductKinds.Keys) ||
            context.ProductKinds.Values.Any(x => x is not CommittedProductKind.Good and not CommittedProductKind.Service))
            throw new InvalidOperationException("Incomplete or inconsistent historical context.");
        if (lines.Select(x => x.Id).Distinct().Count() != lines.Count || (Source is not null && lines.Select(x => x.SourceLineId).Distinct().Count() != lines.Count))
            throw new InvalidOperationException("Invalid source provenance.");
        if (lines.Count == 0 || lines.Any(x => x.Price is null || x.Quantity.Amount <= 0 || !context.ValidProducts.Contains(x.Product)))
            throw new InvalidOperationException("Incomplete or invalid commitment lines.");
        if (lines.Select(x => x.Price!.Currency).Distinct().Count() != 1)
            throw new InvalidOperationException("Commitment requires one currency.");
        var fact = new SalesCommitment(actor, at, context.Party, lines.Select(x => new CommittedSalesLine(x.Id, x.SourceLineId, x.Product, x.Quantity, x.Price!, context.ProductKinds is not null && context.ProductKinds.TryGetValue(x.Product, out var kind) ? kind : null)),Discount);
        return new(Id, Company, BusinessNumber, Source, Relationship, lines, fact,discount:Discount);
    }
}
