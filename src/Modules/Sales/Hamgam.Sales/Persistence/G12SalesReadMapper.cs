using System;
using System.Linq;
using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Contracts;
using Hamgam.Sales.Domain;

namespace Hamgam.Sales.Persistence;

public static class G12SalesReadMapper
{
    private static T[] Ordered<T>(System.Collections.Generic.IEnumerable<T> rows, Func<T,int> position)
    {
        var ordered = rows.OrderBy(position).ToArray();
        if (ordered.Where((row,index)=>position(row)!=index).Any()) throw new ArgumentException("Invalid line positions.");
        return ordered;
    }
    public static CustomerOrderReadMaterial Customer(G12CustomerRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (string.IsNullOrWhiteSpace(row.Version) || row.Lines is null || row.Lines.Any(l=>l is null || l.Company != row.Company || l.OrderId != row.Id)) throw new ArgumentException("Invalid customer order material.");
        var lines = Ordered(row.Lines,l=>l.Position).Select(l=>new CustomerOrderLine(new(l.Id),new(l.Product),new(l.Amount,new(l.Uom)))).ToArray();
        CustomerOrderAcceptance? acceptance = null; CustomerOrderRejection? rejection = null;
        if (row.State == CustomerOrderState.Accepted && row.DecisionActor is not null && row.DecisionAt is not null && row.RejectionReason is null) acceptance = new(new(row.DecisionActor),row.DecisionAt.Value);
        else if (row.State == CustomerOrderState.Rejected && row.DecisionActor is not null && row.DecisionAt is not null && row.RejectionReason is not null) rejection = new(new(row.DecisionActor),row.DecisionAt.Value,row.RejectionReason);
        else if (row.State != CustomerOrderState.Open || row.DecisionActor is not null || row.DecisionAt is not null || row.RejectionReason is not null) throw new ArgumentException("Invalid customer decision material.");
        var material = new CustomerOrderReadMaterial(new(row.Id),new(row.Company),new(row.Relationship),new(row.Number),Array.AsReadOnly(lines),row.State,acceptance,rejection,new(row.Version));
        CustomerOrderReadMaterialMapper.Restore(material); return material;
    }
    public static (SalesOrderDraft Order, string Version) Sales(G12SalesRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (string.IsNullOrWhiteSpace(row.Version) || row.Lines is null || row.Lines.Any(l=>l is null || l.Company != row.Company || l.OrderId != row.Id)) throw new ArgumentException("Invalid sales material.");
        var rows=Ordered(row.Lines,l=>l.Position);
        MonetaryAmount? Money(decimal? amount,string? currency) => amount is null && currency is null ? null : amount is not null && currency is not null ? new(amount.Value,new(currency)) : throw new ArgumentException("Incomplete money.");
        var source = row.SourceOrder is null ? null : new CustomerOrderId(row.SourceOrder);
        var lines=rows.Select(l=>new DerivedSalesOrderLine(new(l.Id),l.SourceLine is null ? null : new(l.SourceLine),new(l.Product),new(l.Amount,new(l.Uom)),Money(l.Price,l.Currency))).ToArray();
        var hasCommit = row.CommitActor is not null || row.CommitAt is not null || row.PartyKind is not null || row.PartyId is not null;
        var anyLineFact = rows.Any(l=>l.CommittedSourceLine is not null || l.CommittedProduct is not null || l.CommittedAmount is not null || l.CommittedUom is not null || l.CommittedPrice is not null || l.CommittedCurrency is not null || l.ProductKind is not null);
        if (!hasCommit && anyLineFact) throw new ArgumentException("Orphan commitment material.");
        if (!hasCommit) return (SalesOrderDraft.Restore(new(row.Id),new(row.Company),new(row.Number),source,new(row.Relationship),lines),row.Version);
        if (row.CommitActor is null || row.CommitAt is null || row.PartyKind is null || row.PartyId is null || rows.Any(l=>l.CommittedProduct is null || l.CommittedAmount is null || l.CommittedUom is null || l.CommittedPrice is null || l.CommittedCurrency is null || l.ProductKind is null)) throw new ArgumentException("Incomplete commitment material.");
        var committed=rows.Select(l=>new CommittedSalesLine(new(l.Id),l.CommittedSourceLine is null ? null : new(l.CommittedSourceLine),new(l.CommittedProduct!),new(l.CommittedAmount!.Value,new(l.CommittedUom!)),new(l.CommittedPrice!.Value,new(l.CommittedCurrency!)),l.ProductKind)).ToArray();
        return (SalesOrderDraft.Restore(new(row.Id),new(row.Company),new(row.Number),source,new(row.Relationship),lines,new(row.CommitActor),row.CommitAt,new(row.PartyKind.Value,row.PartyId),committed),row.Version);
    }
}
