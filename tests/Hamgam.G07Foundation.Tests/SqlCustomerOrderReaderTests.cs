using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Contracts;
using Hamgam.Sales.Domain;
using Hamgam.Sales.Persistence;
using Xunit;

public sealed class SqlCustomerOrderReaderTests
{
    private static byte[] Key(string value) => InternalIdentityKeyV1.Encode(value);
    private static SalesOrderHeader Header(int state) => new() { Id = Key("order"), Company = Key("company"), Relationship = Key("relationship"), NumberSequence = 1, State = state, Version = new byte[8] };
    private static SalesOrderLine Line() => new() { OrderId = Key("order"), Position = 0, LineId = Key("line"), Product = Key("product"), Uom = Key("unit"), QuantityBits = DecimalBytes(2.5m) };
    private static byte[] DecimalBytes(decimal value) { using var stream = new MemoryStream(); using var writer = new BinaryWriter(stream); foreach (var part in decimal.GetBits(value)) writer.Write(part); return stream.ToArray(); }

    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(2)]
    public void Restores_header_lines_version_and_actual_historical_fact(int state)
    {
        var facts = state == 0 ? Array.Empty<SalesOrderFact>() : [new SalesOrderFact { OrderId = Key("order"), State = state, Actor = Key("actor"), At = DateTimeOffset.UnixEpoch, Reason = state == 2 ? "reason" : null }];
        var material = SqlCustomerOrderReader.RestoreMaterial(Header(state), [Line()], facts);
        var restored = CustomerOrderReadMaterialMapper.Restore(material);
        Assert.Equal((CustomerOrderState)state, restored.Order.State);
        Assert.Equal("CO-000001", restored.Order.BusinessNumber.Value);
        Assert.Equal(2.5m, Assert.Single(restored.Order.Lines).Quantity.Amount);
        Assert.Equal(Convert.ToBase64String(new byte[8]), restored.Version.OpaqueValue);
        Assert.Equal(state == 1, restored.Order.Acceptance is not null);
        Assert.Equal(state == 2, restored.Order.Rejection is not null);
    }

    [Fact]
    public void Inconsistent_history_and_lines_fail_closed()
    {
        var invalid = Line(); invalid.Position = -1;
        Assert.Throws<InvalidOperationException>(() => SqlCustomerOrderReader.RestoreMaterial(Header(0), [invalid], []));
        Assert.Throws<ArgumentException>(() => SqlCustomerOrderReader.RestoreMaterial(Header(1), [Line()], []));
        Assert.Throws<InvalidOperationException>(() => SqlCustomerOrderReader.RestoreMaterial(Header(0), [], [new(), new()]));
    }
    [Fact] public void DeletedPositionsMayLeaveGapsWithoutLosingLineIdentity()
    {
        var first = Line(); first.Position = 3;
        var second = Line(); second.Position = 7; second.LineId = Key("second");
        var material = SqlCustomerOrderReader.RestoreMaterial(Header(0), [first, second], []);
        var order = CustomerOrderReadMaterialMapper.Restore(material).Order;
        Assert.Equal(new[] { "line", "second" }, order.Lines.Select(x => x.Id.Value));
        second.Position = 3;
        Assert.Throws<InvalidOperationException>(() => SqlCustomerOrderReader.RestoreMaterial(Header(0), [first, second], []));
    }
}
