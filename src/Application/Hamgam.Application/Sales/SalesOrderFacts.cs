using System.Linq;
using Hamgam.Sales.Domain;

namespace Hamgam.Application.Sales;

// Compare all currently represented material and historical facts, not object identity.
internal static class SalesOrderFacts
{
    internal static bool Equal(SalesOrderDraft? left, SalesOrderDraft? right)
    {
        if (left is null || right is null || left.Id != right.Id || left.Company != right.Company ||
            left.BusinessNumber != right.BusinessNumber || left.Source != right.Source || left.Relationship != right.Relationship || left.Finalization!=right.Finalization || left.Discount!=right.Discount ||
            !left.Lines.SequenceEqual(right.Lines)) return false;
        var a = left.Commitment; var b = right.Commitment;
        if (a is null || b is null) return a is null && b is null;
        return a.Actor == b.Actor && a.At == b.At && a.Party == b.Party && a.Discount==b.Discount && a.Lines.SequenceEqual(b.Lines);
    }
}
