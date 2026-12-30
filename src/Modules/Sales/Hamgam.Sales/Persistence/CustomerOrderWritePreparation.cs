using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Contracts;
using Hamgam.Sales.Domain;
using Microsoft.EntityFrameworkCore;

namespace Hamgam.Sales.Persistence;

// Stages owner rows only. The caller must hold the appropriate transaction and
// owner-reference locks, enforce authorization and atomically record any required
// command outcome. This type neither saves nor commits and is not a transaction.
internal static class CustomerOrderWritePreparation
{
    internal static void Stage(SalesOrderPersistenceContext db, SalesOrderHeader header,
        IReadOnlyList<SalesOrderLine> existingLines, IReadOnlyList<SalesOrderFact> existingFacts,
        CompanyId company, CustomerOrderId id, CustomerOrderVersion expectedVersion, CustomerOrder updated)
    {
        ArgumentNullException.ThrowIfNull(db); ArgumentNullException.ThrowIfNull(header);
        ArgumentNullException.ThrowIfNull(existingLines); ArgumentNullException.ThrowIfNull(existingFacts);
        ArgumentNullException.ThrowIfNull(company); ArgumentNullException.ThrowIfNull(id);
        ArgumentNullException.ThrowIfNull(expectedVersion); ArgumentNullException.ThrowIfNull(updated);
        if (db.Entry(header).State != EntityState.Unchanged || existingLines.Any(x => db.Entry(x).State != EntityState.Unchanged))
            throw new InvalidOperationException("The current header and lines must be tracked and unchanged.");
        var ordered = existingLines.OrderBy(x => x.Position).ToArray();
        var current = CustomerOrderReadMaterialMapper.Restore(SqlCustomerOrderReader.RestoreMaterial(header, ordered, existingFacts.ToArray()));
        var before = current.Order;
        if (before.Company != company || before.Id != id || updated.Company != company || updated.Id != id)
            throw new InvalidOperationException("Order identity or company mismatch.");
        if (!string.Equals(current.Version.OpaqueValue, expectedVersion.OpaqueValue, StringComparison.Ordinal))
            throw new InvalidOperationException("Stale order version.");
        if (before.State != CustomerOrderState.Open || updated.BusinessNumber != before.BusinessNumber || updated.Notes != before.Notes)
            throw new InvalidOperationException("Only an Open order may be changed, and its number is immutable.");
        if (updated.State != CustomerOrderState.Open &&
            (updated.Relationship != before.Relationship || !updated.Lines.SequenceEqual(before.Lines)))
            throw new InvalidOperationException("A decision cannot change material data.");

        // Build all values before touching tracked state so invalid input fails closed.
        var relationship = InternalIdentityKeyV1.Encode(updated.Relationship.Value);
        var oldById = ordered.ToDictionary(row => InternalIdentityKeyV1.Decode(row.LineId), StringComparer.Ordinal);
        var retainedIds = updated.Lines.Where(line => oldById.ContainsKey(line.Id.Value)).Select(line => line.Id.Value).ToArray();
        var expectedIds = ordered.Select(row => InternalIdentityKeyV1.Decode(row.LineId)).Where(idValue => retainedIds.Contains(idValue, StringComparer.Ordinal)).ToArray();
        if (!retainedIds.SequenceEqual(expectedIds, StringComparer.Ordinal) ||
            updated.Lines.Skip(retainedIds.Length).Any(line => oldById.ContainsKey(line.Id.Value)))
            throw new InvalidOperationException("Line reordering is not supported.");
        var lastPosition = ordered.Length == 0 ? -1 : ordered[^1].Position;
        var rows = updated.Lines.Select(line => new SalesOrderLine
        {
            OrderId = header.Id.ToArray(), Position = oldById.TryGetValue(line.Id.Value, out var old) ? old.Position : checked(++lastPosition),
            LineId = InternalIdentityKeyV1.Encode(line.Id.Value), Product = InternalIdentityKeyV1.Encode(line.Product.Value),
            Uom = InternalIdentityKeyV1.Encode(line.Quantity.Uom.Value), QuantityBits = DecimalBytes(line.Quantity.Amount),
            BundleGroupId = line.Bundle?.GroupId, BundleCode = line.Bundle?.Code, BundleName = line.Bundle?.Name
        }).ToArray();
        SalesOrderFact? fact = updated.Acceptance is { } acceptance
            ? new() { OrderId = header.Id.ToArray(), State = (int)CustomerOrderState.Accepted, Actor = InternalIdentityKeyV1.Encode(acceptance.Actor.Value), At = acceptance.At }
            : updated.Rejection is { } rejection
                ? new() { OrderId = header.Id.ToArray(), State = (int)CustomerOrderState.Rejected, Actor = InternalIdentityKeyV1.Encode(rejection.Actor.Value), At = rejection.At, Reason = rejection.Reason }
                : null;

        header.Relationship = relationship;
        header.State = (int)updated.State;
        if (updated.State == CustomerOrderState.Accepted && updated.Pricing is not null) header.AcceptedPricing = updated.Pricing.Encode();
        // Even line-only edits must update the header so SQL rowversion advances.
        db.Entry(header).Property(x => x.Relationship).IsModified = true;
        var newIds = updated.Lines.Select(line => line.Id.Value).ToHashSet(StringComparer.Ordinal);
        foreach (var old in ordered)
        {
            var oldId = InternalIdentityKeyV1.Decode(old.LineId);
            if (!newIds.Contains(oldId)) { db.Remove(old); continue; }
            var row = rows.Single(x => x.Position == old.Position);
            old.Product = row.Product; old.Uom = row.Uom; old.QuantityBits = row.QuantityBits;
            old.BundleGroupId = row.BundleGroupId; old.BundleCode = row.BundleCode; old.BundleName = row.BundleName;
        }
        foreach (var row in rows.Where(row => !oldById.ContainsKey(InternalIdentityKeyV1.Decode(row.LineId)))) db.Add(row);
        if (fact is not null) db.Add(fact);
    }

    private static byte[] DecimalBytes(decimal value)
    {
        using var stream = new MemoryStream(); using var writer = new BinaryWriter(stream);
        foreach (var part in decimal.GetBits(value)) writer.Write(part);
        return stream.ToArray();
    }
}
