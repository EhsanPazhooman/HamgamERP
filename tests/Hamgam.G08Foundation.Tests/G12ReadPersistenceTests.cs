using Hamgam.Sales.Domain;
using Hamgam.Sales.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;
using Hamgam.Foundation.Contracts;
using System.Data;
using System.Data.Common;

public class G12ReadPersistenceTests
{
    private sealed class UnenlistedTransaction : DbTransaction
    {
        public override IsolationLevel IsolationLevel=>IsolationLevel.Serializable;
        protected override DbConnection? DbConnection=>null;
        public override void Commit()=>throw new NotSupportedException();
        public override void Rollback()=>throw new NotSupportedException();
    }
    private sealed class UnusedReferences : ISalesDraftReferenceValidator
    {
        public bool Called;
        public Task<bool> ValidateAsync(DbTransaction tx,SalesOrderDraft order,CancellationToken ct) { Called=true; return Task.FromResult(true); }
    }
    [Fact] public void Material_reference_validation_requires_the_enlisted_sales_transaction()
    {
        using var db=new SalesOrderPersistenceContext(new DbContextOptionsBuilder<SalesOrderPersistenceContext>().UseSqlServer().Options);
        using var tx=new UnenlistedTransaction(); var references=new UnusedReferences();
        var store=new SqlSalesDraftStore(db,references); var order=G12SalesReadMapper.Sales(Row()).Order;
        Assert.Throws<InvalidOperationException>(()=>{ _=store.ValidateReferencesAsync(tx,order,TestContext.Current.CancellationToken); });
        Assert.False(references.Called);
    }
    [Fact] public void Sales_owner_rows_rehydrate_direct_and_reject_invalid_derived_provenance()
    {
        static byte[] Key(string value) => InternalIdentityKeyV1.Encode(value);
        var header=new SalesDraftHeader { Id=Key("so"),Company=Key("c"),Number="number",NumberKeyHash=new byte[32],Relationship=Key("rel"),Version=new byte[8] };
        var line=new SalesDraftLine { OrderId=header.Id,LineId=Key("line"),Product=Key("p"),Uom=Key("kg"),QuantityBits=new byte[] { 1,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0 } };
        var direct=SqlSalesDraftStore.Restore(header,[line]);
        Assert.Null(direct.Order!.Source); Assert.Null(Assert.Single(direct.Order.Lines).SourceLineId);
        header.SourceKind=1; header.SourceOrder=Key("co");
        Assert.Throws<ArgumentException>(()=>SqlSalesDraftStore.Restore(header,[line]));
        line.SourceLine=Key("source");
        Assert.Equal("source",Assert.Single(SqlSalesDraftStore.Restore(header,[line]).Order!.Lines).SourceLineId!.Value);
        header.SourceKind=0; header.SourceOrder=null;
        Assert.Throws<ArgumentException>(()=>SqlSalesDraftStore.Restore(header,[line]));
    }
    [Fact] public void Owner_context_rejects_line_provenance_changes_before_saving()
    {
        using var context=new SalesOrderPersistenceContext(new DbContextOptionsBuilder<SalesOrderPersistenceContext>().UseSqlServer().Options);
        var line=new SalesDraftLine { OrderId=InternalIdentityKeyV1.Encode("so"),LineId=InternalIdentityKeyV1.Encode("line"),SourceLine=InternalIdentityKeyV1.Encode("original") };
        context.Attach(line);
        line.SourceLine=InternalIdentityKeyV1.Encode("other");
        Assert.Throws<InvalidOperationException>(()=>context.SaveChanges());
    }
    [Fact] public void Sales_number_ownership_is_unique_per_company_and_counters_cannot_regress()
    {
        using var context=new SalesOrderPersistenceContext(new DbContextOptionsBuilder<SalesOrderPersistenceContext>().UseSqlServer().Options);
        var entity=context.Model.FindEntityType(typeof(SalesDraftHeader))!;
        Assert.Contains(entity.GetIndexes(), index => index.IsUnique && index.Properties.Select(x => x.Name).SequenceEqual(new[] { "Company", "NumberKeyHash" }));
        var counter=new SalesDraftNumberCounter { Company=InternalIdentityKeyV1.Encode("c"),LastNumber=4 };
        context.Attach(counter); counter.LastNumber=3;
        Assert.Throws<InvalidOperationException>(()=>context.SaveChanges());
    }
    [Fact] public void Sales_owner_commitment_read_uses_immutable_stored_facts()
    {
        static byte[] Key(string value) => InternalIdentityKeyV1.Encode(value);
        byte[] one=[1,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0];
        var h=new SalesDraftHeader { Id=Key("so"),Company=Key("c"),Number="number",NumberKeyHash=new byte[32],Relationship=Key("rel"),Version=new byte[8],State=1 };
        var line=new SalesDraftLine { OrderId=h.Id,LineId=Key("line"),Product=Key("p"),Uom=Key("kg"),QuantityBits=one,PriceBits=one,Currency="IRR" };
        var commitment=new SalesCommitmentRow { OrderId=h.Id,Actor=Key("actor"),At=DateTimeOffset.UnixEpoch,PartyKind=(int)CommittedPartyKind.Person,PartyId=Key("party") };
        var fact=new SalesCommitmentLineRow { OrderId=h.Id,LineId=line.LineId,Product=line.Product,Uom=line.Uom,QuantityBits=one,PriceBits=one,Currency="IRR",ProductKind=(int)CommittedProductKind.Good };
        var result=SqlSalesDraftStore.Restore(h,[line],commitment,[fact]);
        Assert.Equal("party",result.Order!.Commitment!.Party!.Id);
        Assert.Null(Assert.Single(result.Order.Commitment.Lines).SourceLineId);
        fact.Product=Key("other");
        Assert.Throws<ArgumentException>(()=>SqlSalesDraftStore.Restore(h,[line],commitment,[fact]));
        Assert.Throws<InvalidOperationException>(()=>SqlSalesDraftStore.Restore(h,[line]));
    }
    [Fact] public void Commitment_facts_are_restored_in_draft_line_order()
    {
        static byte[] Key(string value) => InternalIdentityKeyV1.Encode(value);
        byte[] one=[1,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0];
        var h=new SalesDraftHeader { Id=Key("so"),Company=Key("c"),Number="n",NumberKeyHash=new byte[32],Relationship=Key("rel"),Version=new byte[8],State=1 };
        SalesDraftLine Line(string id,int position) => new() { OrderId=h.Id,LineId=Key(id),Position=position,Product=Key("p"),Uom=Key("kg"),QuantityBits=one,PriceBits=one,Currency="IRR" };
        SalesCommitmentLineRow Fact(string id) => new() { OrderId=h.Id,LineId=Key(id),Product=Key("p"),Uom=Key("kg"),QuantityBits=one,PriceBits=one,Currency="IRR",ProductKind=(int)CommittedProductKind.Good };
        var header=new SalesCommitmentRow { OrderId=h.Id,Actor=Key("actor"),At=DateTimeOffset.UnixEpoch,PartyKind=(int)CommittedPartyKind.Person,PartyId=Key("party") };
        var result=SqlSalesDraftStore.Restore(h,[Line("z",0),Line("a",1)],header,[Fact("a"),Fact("z")]);
        Assert.Equal(new[] { "z", "a" },result.Order!.Commitment!.Lines.Select(x=>x.Id.Value));
    }
    private static G12SalesRow Row() => new() { Company="c",Id="so",Number="number",Version="opaque",SourceOrder="co",Relationship="rel",
        Lines=[new() { Company="c",OrderId="so",Id="line",Position=0,SourceLine="source",Product="p",Amount=2,Uom="kg",Price=5,Currency="IRR" }] };
    [Fact] public void Direct_and_derived_read_material_preserves_source_and_commitment_provenance()
    {
        var row=Row(); row.SourceOrder=null; row.Lines[0].SourceLine=null;
        var draft=G12SalesReadMapper.Sales(row).Order;
        Assert.Null(draft.Source); Assert.Null(Assert.Single(draft.Lines).SourceLineId);
        row.CommitActor="actor"; row.CommitAt=DateTimeOffset.UnixEpoch; row.PartyKind=CommittedPartyKind.Person; row.PartyId="party";
        var line=row.Lines[0]; line.CommittedProduct="p"; line.CommittedAmount=2; line.CommittedUom="kg"; line.CommittedPrice=5; line.CommittedCurrency="IRR"; line.ProductKind=CommittedProductKind.Good;
        var committed=G12SalesReadMapper.Sales(row).Order;
        Assert.Null(Assert.Single(committed.Commitment!.Lines).SourceLineId);
        line.CommittedSourceLine="invented"; Assert.Throws<ArgumentException>(()=>G12SalesReadMapper.Sales(row));
        line.CommittedSourceLine=null; row.SourceOrder="co"; Assert.Throws<ArgumentException>(()=>G12SalesReadMapper.Sales(row));
        row.SourceOrder=null; line.SourceLine="invented"; Assert.Throws<ArgumentException>(()=>G12SalesReadMapper.Sales(row));
        row=Row(); row.Lines.Clear(); Assert.Throws<ArgumentException>(()=>G12SalesReadMapper.Sales(row));
        row.SourceOrder=null; Assert.Empty(G12SalesReadMapper.Sales(row).Order.Lines);
    }
    [Fact] public void Committed_snapshot_is_rehydrated_from_historical_material_and_defensively_copied()
    {
        var row=Row(); row.CommitActor="actor";row.CommitAt=DateTimeOffset.UnixEpoch;row.PartyKind=CommittedPartyKind.Person;row.PartyId="party";
        var l=row.Lines[0];l.CommittedSourceLine="source";l.CommittedProduct="p";l.CommittedAmount=2;l.CommittedUom="kg";l.CommittedPrice=5;l.CommittedCurrency="IRR";l.ProductKind=CommittedProductKind.Good;
        var result=G12SalesReadMapper.Sales(row);Assert.Equal("opaque",result.Version);Assert.Equal("co",result.Order.Source!.Value);Assert.Equal("source",Assert.Single(result.Order.Commitment!.Lines).SourceLineId!.Value);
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
        var restored=G12SalesReadMapper.Sales(row).Order;Assert.Equal(new[]{"source","source2"},restored.Lines.Select(l=>l.SourceLineId!.Value));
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
