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
public sealed record DerivedSalesOrderLine(SalesOrderLineId Id, CustomerOrderLineId SourceLineId,
    CustomerOrderProductReference Product, Quantity Quantity, MonetaryAmount? Price);

// Immutable draft. Source ownership across aggregate instances requires an authoritative Sales transaction.
public sealed class SalesOrderDraft
{
    private readonly ReadOnlyCollection<DerivedSalesOrderLine> lines;
    private SalesOrderDraft(SalesOrderId id, CompanyId company, SalesOrderBusinessNumber number,
        CustomerOrderId source, CustomerRelationshipReference relationship, IEnumerable<DerivedSalesOrderLine> lines, SalesCommitment? commitment = null)
    {
        Id = id; Company = company; BusinessNumber = number; Source = source; Relationship = relationship; Commitment = commitment;
        this.lines = Array.AsReadOnly(lines.ToArray());
    }
    public SalesOrderId Id { get; }
    public CompanyId Company { get; }
    public SalesOrderBusinessNumber BusinessNumber { get; }
    public CustomerOrderId Source { get; }
    public CustomerRelationshipReference Relationship { get; }
    public IReadOnlyList<DerivedSalesOrderLine> Lines => lines;
    public SalesCommitment? Commitment { get; }

    public static SalesOrderDraft Derive(SalesOrderId id, CompanyId company, SalesOrderBusinessNumber number,
        CustomerOrder source, IReadOnlyDictionary<CustomerOrderLineId, SalesOrderLineId> lineIds)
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
            source.Lines.Select(x => new DerivedSalesOrderLine(lineIds[x.Id], x.Id, x.Product, x.Quantity, null)));
    }
    public SalesOrderDraft SetPrice(SalesOrderLineId lineId, MonetaryAmount? price)
    {
        ArgumentNullException.ThrowIfNull(lineId);
        if (Commitment is not null) throw new InvalidOperationException("Committed material is immutable.");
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
        if (lines.Select(x => x.Id).Distinct().Count() != lines.Count || lines.Select(x => x.SourceLineId).Distinct().Count() != lines.Count)
            throw new InvalidOperationException("Invalid source provenance.");
        if (lines.Count == 0 || lines.Any(x => x.Price is null || x.Quantity.Amount <= 0 || !context.ValidProducts.Contains(x.Product)))
            throw new InvalidOperationException("Incomplete or invalid commitment lines.");
        if (lines.Select(x => x.Price!.Currency).Distinct().Count() != 1)
            throw new InvalidOperationException("Commitment requires one currency.");
        var fact = new SalesCommitment(actor, at, context.Party, lines.Select(x => new CommittedSalesLine(x.Id, x.SourceLineId, x.Product, x.Quantity, x.Price!, context.ProductKinds is not null && context.ProductKinds.TryGetValue(x.Product, out var kind) ? kind : null)));
        return new(Id, Company, BusinessNumber, Source, Relationship, lines, fact);
    }
}
