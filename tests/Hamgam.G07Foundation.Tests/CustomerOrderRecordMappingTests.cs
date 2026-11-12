using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Contracts;
using Hamgam.Sales.Domain;
using Hamgam.Sales.Persistence;
using Xunit;

public sealed class CustomerOrderRecordMappingTests
{
    private static CustomerOrder Empty() => new(new("order"), new("company"), new("relationship"), new("  A\0\ud800 "));
    private static CustomerOrder Populated() => Empty()
        .AddLine(new(new("line-2"), new("product"), new(1.25m, new("unit"))))
        .AddLine(new(new("line-1"), new("product"), new(3m, new("unit-2"))));
    private static CustomerOrderRecordSet Records(CustomerOrder order) => CustomerOrderRecordMapper.Capture(CustomerOrderSnapshot.Capture(order, new(" opaque\0version ")));

    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(2)] [InlineData(3)]
    public void Round_trip_preserves_all_recorded_facts(int scenario)
    {
        var time = DateTimeOffset.Parse("2026-01-02T03:04:05+03:30");
        var order = scenario switch { 0 => Empty(), 1 => Populated(), 2 => Populated().Accept(new("actor"), time), _ => Populated().Reject(new("actor"), time, "  reason\0 ") };
        var records = Records(order);
        var snapshot = CustomerOrderRecordMapper.Restore(records);
        var restored = snapshot.Restore();
        Assert.Equal(order.Id, restored.Id); Assert.Equal(order.Company, restored.Company);
        Assert.Equal(order.Relationship, restored.Relationship); Assert.Equal(order.BusinessNumber.Value, restored.BusinessNumber.Value);
        Assert.Equal(" opaque\0version ", snapshot.Version.OpaqueValue);
        Assert.Equal(order.State, restored.State); Assert.Equal(order.Lines, restored.Lines);
        Assert.Equal(order.Acceptance, restored.Acceptance); Assert.Equal(order.Rejection, restored.Rejection);
        if (scenario != 0) { Assert.Equal("line-2", restored.Lines[0].Id.Value); Assert.Equal("line-1", restored.Lines[1].Id.Value); Assert.Equal(restored.Lines[0].Product, restored.Lines[1].Product); }
        if (scenario == 2) { Assert.Equal("actor", restored.Acceptance!.Actor.Value); Assert.Equal(time, restored.Acceptance.At); }
        if (scenario == 3) { Assert.Equal("actor", restored.Rejection!.Actor.Value); Assert.Equal(time, restored.Rejection.At); Assert.Equal("  reason\0 ", restored.Rejection.Reason); }
    }

    [Fact] public void Record_collection_is_defensively_copied_and_positions_determine_order()
    {
        var captured = Records(Populated()); var input = captured.Lines.Reverse().ToList();
        var records = new CustomerOrderRecordSet(captured.Root, input, null); input.Clear();
        Assert.Equal(2, records.Lines.Count);
        Assert.Throws<NotSupportedException>(() => ((IList<CustomerOrderLineRecord>)records.Lines).Clear());
        Assert.Equal(new[] { "line-2", "line-1" }, CustomerOrderRecordMapper.Restore(records).Restore().Lines.Select(x => x.Id.Value));
    }

    [Fact] public void Invalid_root_line_and_linkage_are_rejected()
    {
        var good = Records(Populated()); var r = good.Root; var l = good.Lines.ToArray();
        void Bad(CustomerOrderRootRecord root, IEnumerable<CustomerOrderLineRecord> lines, CustomerOrderDecisionRecord? d = null) =>
            Assert.ThrowsAny<Exception>(() => CustomerOrderRecordMapper.Restore(new(root, lines, d)));
        Bad(r with { Id = null! }, l); Bad(r with { Company = "" }, l); Bad(r with { Relationship = "" }, l);
        Bad(r with { Number = " " }, l); Bad(r with { Number = null! }, l); Bad(r with { Version = " " }, l); Bad(r with { Version = null! }, l);
        Bad(r, new[] { l[0], l[1] with { Id = l[0].Id } });
        Bad(r, new[] { l[0], l[1] with { Position = 0 } }); Bad(r, new[] { l[0] with { Position = -1 }, l[1] });
        Bad(r, new[] { l[0], l[1] with { Position = 3 } }); Bad(r, new[] { l[0] with { OrderId = "other" }, l[1] });
        Bad(r, new[] { l[0] with { Company = "other" }, l[1] }); Bad(r, new[] { l[0] with { Id = "" }, l[1] });
        Bad(r, new[] { l[0] with { Product = "" }, l[1] }); Bad(r, new[] { l[0] with { Amount = 0 }, l[1] });
        Bad(r, new[] { l[0] with { Uom = "" }, l[1] });
    }

    [Fact] public void Invalid_or_missing_decisions_are_rejected_without_fabrication()
    {
        var good = Records(Populated()); var r = good.Root; var l = good.Lines;
        var decision = new CustomerOrderDecisionRecord(r.Id, r.Company, CustomerOrderState.Accepted, "actor", DateTimeOffset.UnixEpoch, null);
        void Bad(CustomerOrderRootRecord root, IEnumerable<CustomerOrderLineRecord> lines, CustomerOrderDecisionRecord? d) =>
            Assert.ThrowsAny<Exception>(() => CustomerOrderRecordMapper.Restore(new(root, lines, d)));
        Bad(r, l, decision); Bad(r with { State = CustomerOrderState.Accepted }, l, null);
        Bad(r with { State = CustomerOrderState.Rejected }, l, null);
        Bad(r with { State = CustomerOrderState.Accepted }, Array.Empty<CustomerOrderLineRecord>(), decision);
        Bad(r with { State = CustomerOrderState.Rejected }, l, decision);
        Bad(r with { State = CustomerOrderState.Accepted }, l, decision with { Company = "other" });
        Bad(r with { State = CustomerOrderState.Accepted }, l, decision with { OrderId = "other" });
        Bad(r with { State = CustomerOrderState.Accepted }, l, decision with { Actor = "" });
        Bad(r with { State = CustomerOrderState.Accepted }, l, decision with { Reason = "unexpected" });
        Bad(r with { State = (CustomerOrderState)99 }, l, null);
    }

    [Fact] public void Record_types_and_mapper_are_not_exported()
    {
        var exported = typeof(CustomerOrder).Assembly.GetExportedTypes();
        Assert.DoesNotContain(typeof(CustomerOrderRecordSet), exported);
        Assert.DoesNotContain(typeof(CustomerOrderRootRecord), exported);
        Assert.DoesNotContain(typeof(CustomerOrderLineRecord), exported);
        Assert.DoesNotContain(typeof(CustomerOrderDecisionRecord), exported);
        Assert.DoesNotContain(typeof(CustomerOrderRecordMapper), exported);
    }
}
