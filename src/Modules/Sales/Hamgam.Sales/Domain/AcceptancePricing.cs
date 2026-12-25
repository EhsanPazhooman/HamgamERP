using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Hamgam.Foundation.Contracts;

namespace Hamgam.Sales.Domain;

public sealed record AcceptedLinePrice(string LineId, decimal UnitPrice);

// Creation-time financial evidence. The owner transaction must compare the reviewed
// prices with the authoritative Product prices before persisting this snapshot.
public sealed class AcceptancePricing
{
    public AcceptancePricing(IReadOnlyList<AcceptedLinePrice> lines, decimal discount)
    {
        ArgumentNullException.ThrowIfNull(lines);
        if (discount < 0 || lines.Count == 0 || lines.Any(l => l is null || string.IsNullOrWhiteSpace(l.LineId) || l.UnitPrice <= 0) ||
            lines.Select(l => l.LineId).Distinct(StringComparer.Ordinal).Count() != lines.Count)
            throw new ArgumentException("Invalid acceptance pricing.");
        Lines = Array.AsReadOnly(lines.OrderBy(l => l.LineId, StringComparer.Ordinal).Select(l => new AcceptedLinePrice(l.LineId, Normalize(l.UnitPrice))).ToArray());
        Discount = Normalize(discount);
    }
    public IReadOnlyList<AcceptedLinePrice> Lines { get; }
    public decimal Discount { get; }
    public MonetaryAmount Price(CustomerOrderLineId id) => new(Lines.Single(l => l.LineId == id.Value).UnitPrice, new("IRR"));
    public IReadOnlyList<DerivedSalesOrderLine> PricedLines(IReadOnlyList<CustomerOrderLine> lines)
    {
        if (lines.Count != Lines.Count || !lines.Select(l => l.Id.Value).ToHashSet(StringComparer.Ordinal).SetEquals(Lines.Select(l => l.LineId)))
            throw new ArgumentException("Prices must cover every order line exactly once.");
        return lines.Select(l => new DerivedSalesOrderLine(new(l.Id.Value), l.Id, l.Product, l.Quantity, Price(l.Id))).ToArray();
    }
    public SalesOrderAmounts.FinancialTotals Totals(IReadOnlyList<CustomerOrderLine> lines) =>
        SalesOrderAmounts.WithDiscount(PricedLines(lines), Discount) ?? throw new ArgumentException("Discount exceeds gross total.");
    public string Encode() => JsonSerializer.Serialize(this);
    public static AcceptancePricing Decode(string value) => JsonSerializer.Deserialize<AcceptancePricing>(value) ?? throw new ArgumentException("Missing acceptance pricing.");
    public static bool Equal(AcceptancePricing? a, AcceptancePricing? b) => a is null ? b is null : b is not null && a.Discount == b.Discount && a.Lines.SequenceEqual(b.Lines);
    private static decimal Normalize(decimal value) => decimal.Parse(value.ToString("0.############################",System.Globalization.CultureInfo.InvariantCulture),System.Globalization.CultureInfo.InvariantCulture);
}
