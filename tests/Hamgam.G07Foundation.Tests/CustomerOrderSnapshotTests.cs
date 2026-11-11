using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Contracts;
using Hamgam.Sales.Domain;
using Xunit;

public sealed class CustomerOrderSnapshotTests
{
    [Fact] public void Snapshot_and_rehydration_are_not_public_sales_api()
    {
        var snapshotType = typeof(CustomerOrderSnapshot);
        var assembly = typeof(CustomerOrder).Assembly;
        Assert.False(snapshotType.IsPublic);
        Assert.DoesNotContain(snapshotType, assembly.GetExportedTypes());
        Assert.Null(typeof(CustomerOrder).GetMethod("Restore", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static));
        static bool Exposes(Type type, Type target) => type == target || type.HasElementType && Exposes(type.GetElementType()!, target) || type.IsGenericType && type.GetGenericArguments().Any(t => Exposes(t, target));
        foreach (var type in assembly.GetExportedTypes())
        {
            foreach (var method in type.GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.DeclaredOnly))
            {
                Assert.False(Exposes(method.ReturnType, snapshotType));
                Assert.DoesNotContain(method.GetParameters(), p => Exposes(p.ParameterType, snapshotType));
            }
            foreach (var constructor in type.GetConstructors())
                Assert.DoesNotContain(constructor.GetParameters(), p => Exposes(p.ParameterType, snapshotType));
            foreach (var field in type.GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.DeclaredOnly))
                Assert.False(Exposes(field.FieldType, snapshotType));
        }
    }
    private static CustomerOrder Empty() => new(new("order"), new("company"), new("relationship"), new("  Number\0 "));
    private static CustomerOrderLine Line(string id, decimal amount) => new(new(id), new("product"), new(amount, new("unit")));
    private static CustomerOrder Populated() => Empty().AddLine(Line("line-a", 1)).AddLine(Line("line-b", 2));

    [Fact] public void Open_populated_snapshot_round_trips_original_values_and_distinct_line_ids()
    {
        var order = Populated(); var snapshot = CustomerOrderSnapshot.Capture(order, new("opaque-version"));
        var restored = snapshot.Restore();
        Assert.Equal("order", restored.Id.Value); Assert.Equal("company", restored.Company.Value);
        Assert.Equal("relationship", restored.Relationship.Value); Assert.Equal("  Number\0 ", restored.BusinessNumber.Value);
        Assert.Equal("opaque-version", snapshot.Version.OpaqueValue); Assert.Equal(CustomerOrderState.Open, restored.State);
        Assert.Null(restored.Acceptance); Assert.Null(restored.Rejection); Assert.Equal(2, restored.Lines.Count);
        Assert.Equal("line-a", restored.Lines[0].Id.Value); Assert.Equal("line-b", restored.Lines[1].Id.Value);
        Assert.Equal(restored.Lines[0].Product, restored.Lines[1].Product);
        Assert.Equal(2m, restored.Lines[1].Quantity.Amount); Assert.Equal("unit", restored.Lines[1].Quantity.Uom.Value);
    }

    [Fact] public void Snapshot_copies_line_collection_and_empty_open_is_valid()
    {
        var input = new List<CustomerOrderLine> { Line("line-a", 1) };
        var snapshot = new CustomerOrderSnapshot(new("id"), new("company"), new("rel"), new("number"), input,
            CustomerOrderState.Open, null, null, new("v"));
        input.Clear(); Assert.Single(snapshot.Restore().Lines);
        Assert.Empty(CustomerOrderSnapshot.Capture(Empty(), new("v")).Restore().Lines);
        Assert.Throws<NotSupportedException>(() => ((IList<CustomerOrderLine>)snapshot.Lines).Clear());
    }

    [Theory] [InlineData(false)] [InlineData(true)]
    public void Final_decisions_round_trip_exactly_and_remain_final(bool accepted)
    {
        var actor = new ActorId("actor"); var time = DateTimeOffset.Parse("2026-01-02T03:04:05+03:30");
        var order = accepted ? Populated().Accept(actor, time) : Populated().Reject(actor, time, "  reason\0 ");
        var restored = CustomerOrderSnapshot.Capture(order, new("v2")).Restore();
        Assert.Equal(order.State, restored.State); Assert.Equal(order.Acceptance, restored.Acceptance); Assert.Equal(order.Rejection, restored.Rejection);
        Assert.Equal(accepted ? actor : restored.Rejection!.Actor, actor);
        Assert.Equal(time, accepted ? restored.Acceptance!.At : restored.Rejection!.At);
        if (!accepted) Assert.Equal("  reason\0 ", restored.Rejection!.Reason);
        Assert.Throws<InvalidOperationException>(() => restored.DeleteLine(new("line-a")));
        Assert.Throws<InvalidOperationException>(() => restored.Reject(actor, time));
    }

    [Fact] public void Inconsistent_or_incomplete_final_decisions_are_rejected_not_fabricated()
    {
        var actor = new ActorId("actor"); var time = DateTimeOffset.UnixEpoch;
        CustomerOrderSnapshot Make(CustomerOrderState state, CustomerOrderAcceptance? a, CustomerOrderRejection? r, IEnumerable<CustomerOrderLine> lines) =>
            new(new("id"), new("company"), new("rel"), new("number"), lines, state, a, r, new("v"));
        Assert.Throws<ArgumentException>(() => Make(CustomerOrderState.Accepted, null, null, new[] { Line("a", 1) }));
        Assert.Throws<ArgumentException>(() => Make(CustomerOrderState.Rejected, null, null, Array.Empty<CustomerOrderLine>()));
        Assert.Throws<ArgumentException>(() => Make(CustomerOrderState.Open, new(actor, time), null, new[] { Line("a", 1) }));
        Assert.Throws<ArgumentException>(() => Make(CustomerOrderState.Accepted, new(actor, time), new(actor, time, null), new[] { Line("a", 1) }));
        Assert.Throws<ArgumentException>(() => Make(CustomerOrderState.Accepted, new(actor, time), null, Array.Empty<CustomerOrderLine>()));
        Assert.Throws<ArgumentException>(() => Make((CustomerOrderState)99, null, null, Array.Empty<CustomerOrderLine>()));
        Assert.Throws<ArgumentException>(() => Make(CustomerOrderState.Open, null, null, new[] { Line("a", 1), Line("a", 2) }));
    }

    [Fact] public void Snapshot_requires_a_present_opaque_version_without_defining_its_format()
    {
        Assert.Throws<ArgumentException>(() => CustomerOrderSnapshot.Capture(Empty(), new(" ")));
        Assert.Throws<ArgumentNullException>(() => CustomerOrderSnapshot.Capture(Empty(), null!));
        Assert.Equal("any opaque token", CustomerOrderSnapshot.Capture(Empty(), new("any opaque token")).Version.OpaqueValue);
    }

    [Fact] public void Empty_rejected_order_retains_optional_absent_reason_without_acceptance()
    {
        var decision = new CustomerOrderRejection(new("actor"), DateTimeOffset.UnixEpoch, null);
        var snapshot = new CustomerOrderSnapshot(new("id"), new("company"), new("rel"), new("number"),
            Array.Empty<CustomerOrderLine>(), CustomerOrderState.Rejected, null, decision, new("version"));
        var restored = snapshot.Restore();
        Assert.Equal(CustomerOrderState.Rejected, restored.State); Assert.Empty(restored.Lines);
        Assert.Null(restored.Acceptance); Assert.NotNull(restored.Rejection); Assert.Null(restored.Rejection.Reason);
        Assert.Equal(decision.Actor, restored.Rejection.Actor); Assert.Equal(decision.At, restored.Rejection.At);
    }
}
