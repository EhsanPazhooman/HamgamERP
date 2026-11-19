using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Contracts;
using Hamgam.Sales.Domain;
using Hamgam.Sales.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

public sealed class CustomerOrderWritePreparationTests
{
    private static byte[] Key(string value) => InternalIdentityKeyV1.Encode(value);
    private static CustomerOrderLine Line(string id, decimal amount = 1) => new(new(id), new("product"), new Quantity(amount, new UomId("unit")));
    private static (SalesOrderPersistenceContext Db, SalesOrderHeader Header, CustomerOrder Order) Setup()
    {
        var db = new SalesOrderPersistenceDesignTimeFactory().CreateDbContext([]);
        var header = new SalesOrderHeader { Id = Key("order"), Company = Key("company"), Relationship = Key("relationship"), NumberSequence = 1, State = 0, Version = [1,2,3,4,5,6,7,8] };
        db.Attach(header);
        return (db, header, new(new("order"), new("company"), new("relationship"), new("CO-000001")));
    }
    private static CustomerOrderVersion Version => new(Convert.ToBase64String([1,2,3,4,5,6,7,8]));
    [Fact] public void OpenEditStagesLineAndAdvancesHeaderVersionOnSave()
    {
        var (db, header, order) = Setup(); using (db)
        {
            CustomerOrderWritePreparation.Stage(db, header, [], [], new("company"), new("order"), Version, order.AddLine(Line("line", 2)));
            Assert.True(db.Entry(header).Property(x => x.Relationship).IsModified);
            var line = Assert.Single(db.ChangeTracker.Entries<SalesOrderLine>());
            Assert.Equal(EntityState.Added, line.State); Assert.Equal(Key("line"), line.Entity.LineId);
            Assert.Equal(16, line.Entity.QuantityBits.Length); Assert.Empty(db.ChangeTracker.Entries<SalesOrderFact>());
        }
    }
    [Theory] [InlineData(true)] [InlineData(false)]
    public void DecisionStagesAttributedFactWithoutChangingMaterial(bool accept)
    {
        var (db, header, empty) = Setup(); using (db)
        {
            var order = accept ? empty.AddLine(Line("line")) : empty;
            var rows = accept ? new[] { new SalesOrderLine { OrderId = header.Id, Position = 0, LineId = Key("line"), Product = Key("product"), Uom = Key("unit"), QuantityBits = DecimalBytes(1) } } : [];
            foreach (var row in rows) db.Attach(row);
            var updated = accept ? order.Accept(new("actor"), DateTimeOffset.UnixEpoch) : order.Reject(new("actor"), DateTimeOffset.UnixEpoch, "reason");
            CustomerOrderWritePreparation.Stage(db, header, rows, [], new("company"), new("order"), Version, updated);
            var fact = Assert.Single(db.ChangeTracker.Entries<SalesOrderFact>()).Entity;
            Assert.Equal((int)updated.State, header.State); Assert.Equal(Key("actor"), fact.Actor);
            Assert.Equal(DateTimeOffset.UnixEpoch, fact.At); Assert.Equal(accept ? null : "reason", fact.Reason);
        }
    }
    [Fact] public void WrongScopeStaleVersionAndDecisionMaterialChangeFailBeforeStaging()
    {
        var (db, header, order) = Setup(); using (db)
        {
            Assert.Throws<InvalidOperationException>(() => CustomerOrderWritePreparation.Stage(db, header, [], [], new("other"), new("order"), Version, order));
            Assert.Throws<InvalidOperationException>(() => CustomerOrderWritePreparation.Stage(db, header, [], [], new("company"), new("order"), new("stale"), order));
            var changed = order.AddLine(Line("line")).Accept(new("actor"), DateTimeOffset.UnixEpoch);
            Assert.Throws<InvalidOperationException>(() => CustomerOrderWritePreparation.Stage(db, header, [], [], new("company"), new("order"), Version, changed));
            Assert.Equal(EntityState.Unchanged, db.Entry(header).State); Assert.Empty(db.ChangeTracker.Entries<SalesOrderFact>());
        }
    }
    [Fact] public void ExistingLineEditPreservesIdentityAndStagesQuantity()
    {
        var (db, header, empty) = Setup(); using (db)
        {
            var row = new SalesOrderLine { OrderId = header.Id, Position = 0, LineId = Key("line"), Product = Key("product"), Uom = Key("unit"), QuantityBits = DecimalBytes(1) };
            db.Attach(row); var order = empty.AddLine(Line("line"));
            CustomerOrderWritePreparation.Stage(db, header, [row], [], new("company"), new("order"), Version, order.EditLine(Line("line", 3)));
            db.ChangeTracker.DetectChanges();
            Assert.Equal(EntityState.Modified, db.Entry(row).State); Assert.Equal(Key("line"), row.LineId);
            Assert.Equal(DecimalBytes(3), row.QuantityBits);
        }
    }
    [Fact] public void DeletingFirstLinePreservesRemainingPositionAndIdentity()
    {
        var (db, header, empty) = Setup(); using (db)
        {
            SalesOrderLine Row(string id, int position) => new() { OrderId = header.Id, Position = position, LineId = Key(id), Product = Key("product"), Uom = Key("unit"), QuantityBits = DecimalBytes(1) };
            var first = Row("first", 0); var second = Row("second", 1); db.Attach(first); db.Attach(second);
            var order = empty.AddLine(Line("first")).AddLine(Line("second"));
            CustomerOrderWritePreparation.Stage(db, header, [first, second], [], new("company"), new("order"), Version, order.DeleteLine(new("first")));
            Assert.Equal(EntityState.Deleted, db.Entry(first).State); Assert.Equal(1, second.Position); Assert.Equal(Key("second"), second.LineId);
        }
    }
    [Fact] public void DeleteLastLineAndChangeRelationshipAreStagedWithoutDecisionFact()
    {
        var (db, header, empty) = Setup(); using (db)
        {
            var row = new SalesOrderLine { OrderId = header.Id, Position = 3, LineId = Key("line"), Product = Key("product"), Uom = Key("unit"), QuantityBits = DecimalBytes(1) };
            db.Attach(row); var order = empty.AddLine(Line("line"));
            var updated = order.DeleteLine(new("line")).ChangeRelationship(new("other-relationship"));
            CustomerOrderWritePreparation.Stage(db, header, [row], [], new("company"), new("order"), Version, updated);
            Assert.Equal(EntityState.Deleted, db.Entry(row).State); Assert.Equal(Key("other-relationship"), header.Relationship);
            Assert.Empty(db.ChangeTracker.Entries<SalesOrderFact>());
        }
    }
    [Fact] public void RepeatedProductsWithDistinctLineIdsKeepTheirPositions()
    {
        var (db, header, empty) = Setup(); using (db)
        {
            var first = new SalesOrderLine { OrderId = header.Id, Position = 4, LineId = Key("first"), Product = Key("product"), Uom = Key("unit"), QuantityBits = DecimalBytes(1) };
            db.Attach(first); var updated = empty.AddLine(Line("first")).AddLine(Line("second"));
            CustomerOrderWritePreparation.Stage(db, header, [first], [], new("company"), new("order"), Version, updated);
            var added = Assert.Single(db.ChangeTracker.Entries<SalesOrderLine>(), x => x.State == EntityState.Added).Entity;
            Assert.Equal(4, first.Position); Assert.Equal(5, added.Position); Assert.Equal(first.Product, added.Product); Assert.NotEqual(first.LineId, added.LineId);
        }
    }
    [Fact] public void PositionOverflowFailsBeforeChangingTrackedOrder()
    {
        var (db, header, empty) = Setup(); using (db)
        {
            var row = new SalesOrderLine { OrderId = header.Id, Position = int.MaxValue, LineId = Key("first"), Product = Key("product"), Uom = Key("unit"), QuantityBits = DecimalBytes(1) };
            db.Attach(row); var updated = empty.AddLine(Line("first")).AddLine(Line("second"));
            Assert.Throws<OverflowException>(() => CustomerOrderWritePreparation.Stage(db, header, [row], [], new("company"), new("order"), Version, updated));
            Assert.Equal(EntityState.Unchanged, db.Entry(header).State); Assert.Equal(EntityState.Unchanged, db.Entry(row).State);
        }
    }
    private static byte[] DecimalBytes(decimal value)
    {
        using var stream = new MemoryStream(); using var writer = new BinaryWriter(stream);
        foreach (var part in decimal.GetBits(value)) writer.Write(part);
        return stream.ToArray();
    }
}
