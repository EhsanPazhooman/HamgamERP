using Hamgam.Sales.Domain;
using Hamgam.Sales.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

public class G12ReadPersistenceTests
{
    private static G12SalesRow Row() => new() { Company="c",Id="so",Number="number",Version="opaque",SourceOrder="co",Relationship="rel",
        Lines=[new() { Company="c",OrderId="so",Id="line",Position=0,SourceLine="source",Product="p",Amount=2,Uom="kg",Price=5,Currency="IRR" }] };
    [Fact] public void Committed_snapshot_is_rehydrated_from_historical_material_and_defensively_copied()
    {
        var row=Row(); row.CommitActor="actor";row.CommitAt=DateTimeOffset.UnixEpoch;row.PartyKind=CommittedPartyKind.Person;row.PartyId="party";
        var l=row.Lines[0];l.CommittedSourceLine="source";l.CommittedProduct="p";l.CommittedAmount=2;l.CommittedUom="kg";l.CommittedPrice=5;l.CommittedCurrency="IRR";l.ProductKind=CommittedProductKind.Good;
        var result=G12SalesReadMapper.Sales(row);Assert.Equal("opaque",result.Version);Assert.Equal("co",result.Order.Source.Value);Assert.Equal("source",Assert.Single(result.Order.Commitment!.Lines).SourceLineId.Value);
        l.CommittedProduct="changed";Assert.Throws<ArgumentException>(()=>G12SalesReadMapper.Sales(row));row.Lines.Clear();Assert.Equal("p",Assert.Single(result.Order.Commitment.Lines).Product.Value);
        Assert.Throws<InvalidOperationException>(()=>result.Order.SetPrice(new("line"),null));
    }
    [Fact] public void Draft_restores_without_commit_and_missing_or_inconsistent_material_fails()
    {
        var row=Row(); Assert.Null(G12SalesReadMapper.Sales(row).Order.Commitment);
        row.Version="";Assert.Throws<ArgumentException>(()=>G12SalesReadMapper.Sales(row));row.Version="v";
        row.Lines[0].CommittedProduct="p";Assert.Throws<ArgumentException>(()=>G12SalesReadMapper.Sales(row));row.Lines[0].CommittedProduct=null;
        row.Lines[0].Company="other";Assert.Throws<ArgumentException>(()=>G12SalesReadMapper.Sales(row));
    }
    [Fact] public void Repeated_products_keep_distinct_source_lines_and_duplicate_provenance_fails()
    {
        var row=Row();row.Lines.Add(new(){Company="c",OrderId="so",Id="line2",Position=1,SourceLine="source2",Product="p",Amount=3,Uom="kg"});
        var restored=G12SalesReadMapper.Sales(row).Order;Assert.Equal(new[]{"source","source2"},restored.Lines.Select(l=>l.SourceLineId.Value));
        row.Lines[1].SourceLine="source";Assert.Throws<ArgumentException>(()=>G12SalesReadMapper.Sales(row));
    }
    [Fact] public void Customer_snapshot_requires_owner_version_and_valid_decision()
    {
        var row=new G12CustomerRow { Company="c",Id="co",Number="CO",Relationship="rel",Version="v",State=CustomerOrderState.Accepted,DecisionActor="a",DecisionAt=DateTimeOffset.UnixEpoch,
            Lines=[new(){Company="c",OrderId="co",Id="line",Position=0,Product="p",Amount=2,Uom="kg"}] };
        var value=G12SalesReadMapper.Customer(row);Assert.Equal("v",value.Version.OpaqueValue);Assert.Equal("line",Assert.Single(value.Lines).Id.Value);
        row.DecisionActor=null;Assert.Throws<ArgumentException>(()=>G12SalesReadMapper.Customer(row));row.DecisionActor="a";row.Version="";Assert.Throws<ArgumentException>(()=>G12SalesReadMapper.Customer(row));
    }
    [Fact] public void Metadata_exposes_separate_order_and_line_models_without_opening_database()
    {
        using var context=new G12SalesReadContext(new DbContextOptionsBuilder<G12SalesReadContext>().UseSqlServer().Options);
        Assert.NotNull(context.Model.FindEntityType(typeof(G12CustomerRow)));Assert.NotNull(context.Model.FindEntityType(typeof(G12SalesLineRow)));
        Assert.Throws<InvalidOperationException>(()=>context.SaveChanges());
    }
    [Fact] public async Task Cancelled_reader_exits_before_any_database_operation()
    {
        using var context=new G12SalesReadContext(new DbContextOptionsBuilder<G12SalesReadContext>().UseSqlServer().Options);
        using var cancellation=new CancellationTokenSource(); cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async()=>await new G12CustomerMaterialSource(context).FindAsync(new("c"),new("co"),cancellation.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async()=>await new Hamgam.Application.Sales.G12SalesOrderStoreReader(context).FindAsync(new("c"),new("so"),cancellation.Token));
    }
}
