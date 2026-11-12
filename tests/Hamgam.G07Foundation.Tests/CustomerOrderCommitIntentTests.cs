using Hamgam.Sales.Contracts;
using Hamgam.Sales.Domain;
using Hamgam.Sales.Persistence;
using Xunit;

public sealed class CustomerOrderCommitIntentTests
{
    private static CustomerOrderRecordSet Records(bool accept)
    {
        var order = new CustomerOrder(new("order"), new("company"), new("relationship"), new(" number "))
            .AddLine(new(new("line"), new("product"), new(2m, new("unit"))));
        var time = DateTimeOffset.Parse("2026-01-02T03:04:05+03:30");
        order = accept ? order.Accept(new("actor"), time) : order.Reject(new("actor"), time, " reason ");
        return CustomerOrderRecordMapper.Capture(CustomerOrderSnapshot.Capture(order, new("result\0version")));
    }

    [Theory] [InlineData(true)] [InlineData(false)]
    public void Intent_preserves_validated_records_versions_and_actual_decision(bool accept)
    {
        var records = Records(accept);
        var intent = new CustomerOrderCommitIntent(new("company"), new("order"), new(" expected\0version "),
            accept ? CustomerOrderMaterialOperation.Accept : CustomerOrderMaterialOperation.Reject, records);
        Assert.Same(records, intent.ResultingRecords);
        Assert.Equal(" expected\0version ", intent.ExpectedVersion.OpaqueValue);
        var restored = CustomerOrderRecordMapper.Restore(intent.ResultingRecords);
        Assert.Equal("result\0version", restored.Version.OpaqueValue);
        Assert.Equal("company", restored.Company.Value); Assert.Equal("order", restored.Id.Value);
        Assert.Equal(" number ", restored.Number.Value); Assert.Single(restored.Lines);
        Assert.Equal("actor", accept ? restored.Acceptance!.Actor.Value : restored.Rejection!.Actor.Value);
        Assert.Equal(DateTimeOffset.Parse("2026-01-02T03:04:05+03:30"), accept ? restored.Acceptance!.At : restored.Rejection!.At);
        if (!accept) Assert.Equal(" reason ", restored.Rejection!.Reason);
        Assert.Throws<NotSupportedException>(() => ((IList<CustomerOrderLineRecord>)intent.ResultingRecords.Lines).Clear());
    }

    [Fact] public void Intent_rejects_inconsistent_identity_version_operation_and_records()
    {
        var records = Records(true);
        Assert.Throws<ArgumentException>(() => new CustomerOrderCommitIntent(new("other"), new("order"), new("v"), CustomerOrderMaterialOperation.Accept, records));
        Assert.Throws<ArgumentException>(() => new CustomerOrderCommitIntent(new("company"), new("other"), new("v"), CustomerOrderMaterialOperation.Accept, records));
        Assert.Throws<ArgumentException>(() => new CustomerOrderCommitIntent(new("company"), new("order"), new(" "), CustomerOrderMaterialOperation.Accept, records));
        Assert.Throws<ArgumentException>(() => new CustomerOrderCommitIntent(new("company"), new("order"), new("v"), CustomerOrderMaterialOperation.Reject, records));
        Assert.Throws<ArgumentException>(() => new CustomerOrderCommitIntent(new("company"), new("order"), new("v"), (CustomerOrderMaterialOperation)99, records));
        var corrupt = new CustomerOrderRecordSet(records.Root, records.Lines, null);
        Assert.Throws<ArgumentException>(() => new CustomerOrderCommitIntent(new("company"), new("order"), new("v"), CustomerOrderMaterialOperation.Accept, corrupt));
    }

    [Fact] public void Intent_is_internal_and_has_no_public_mutators()
    {
        Assert.DoesNotContain(typeof(CustomerOrderCommitIntent), typeof(CustomerOrder).Assembly.GetExportedTypes());
        Assert.All(typeof(CustomerOrderCommitIntent).GetProperties(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic), p => Assert.False(p.CanWrite));
    }
}
