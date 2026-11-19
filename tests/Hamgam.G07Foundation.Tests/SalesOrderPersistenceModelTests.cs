using Hamgam.Sales.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Xunit;

public sealed class SalesOrderPersistenceModelTests
{
    [Fact]
    public void Model_contains_owned_tables_scoped_unique_number_and_rowversion()
    {
        using var db = new SalesOrderPersistenceDesignTimeFactory().CreateDbContext([]);
        var header = db.Model.FindEntityType(typeof(SalesOrderHeader))!;
        Assert.Equal("sales", header.GetSchema());
        Assert.Contains(header.GetIndexes(), i => i.IsUnique && i.Properties.Select(p => p.Name).SequenceEqual(new[] { "Company", "NumberSequence" }));
        Assert.True(header.FindProperty(nameof(SalesOrderHeader.Version))!.IsConcurrencyToken);
        Assert.NotNull(db.Model.FindEntityType(typeof(SalesOrderLine)));
        Assert.NotNull(db.Model.FindEntityType(typeof(SalesOrderFact)));
        Assert.NotNull(db.Model.FindEntityType(typeof(SalesNumberCounter)));
        Assert.NotNull(db.Model.FindEntityType(typeof(SalesCreateRequest)));
    }

    [Fact]
    public void Migration_script_is_offline_and_has_no_destructive_statements()
    {
        using var db = new SalesOrderPersistenceDesignTimeFactory().CreateDbContext([]);
        var sql = db.GetService<IMigrator>().GenerateScript();
        foreach (var name in new[] { "[sales].[CustomerOrders]", "[sales].[CustomerOrderLines]", "[sales].[CustomerOrderHistory]", "[sales].[CustomerOrderNumberCounters]", "[sales].[CustomerOrderCreateRequests]", "[sales].[__EFMigrationsHistory]" }) Assert.Contains(name, sql);
        Assert.DoesNotContain("DROP TABLE", sql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("DELETE FROM", sql, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void History_and_counter_deletion_are_rejected_before_sql()
    {
        using var db = new SalesOrderPersistenceDesignTimeFactory().CreateDbContext([]);
        var fact = new SalesOrderFact { Id = 7, OrderId = [1], Actor = [2], State = 1 };
        db.Attach(fact); db.Remove(fact);
        Assert.Throws<InvalidOperationException>(() => db.SaveChanges());
        db.Entry(fact).State = EntityState.Detached;
        var counter = new SalesNumberCounter { Company = [1], LastNumber = 5 };
        db.Attach(counter); counter.LastNumber = 4;
        Assert.Throws<InvalidOperationException>(() => db.SaveChanges());
    }
}
