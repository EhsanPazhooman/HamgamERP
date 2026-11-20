using Hamgam.Foundation.Contracts;
using Hamgam.Application.Sales;
using Hamgam.Sales.Domain;
using Hamgam.Sales.Persistence;
using Xunit;

public class SalesOrderDraftTests
{
    [Fact] public void Material_replay_preserves_original_draft_and_commitment_snapshots()
    {
        Assert.NotEqual(SqlSalesMaterialReplayStore.Encode("ab","c"),SqlSalesMaterialReplayStore.Encode("a","bc"));
        Assert.NotEqual(SqlSalesMaterialReplayStore.Encode("order","V"),SqlSalesMaterialReplayStore.Encode("order","v"));
        var draft=Derive(Source(),Map());
        var draftBytes=SqlSalesMaterialReplayStore.CaptureSnapshot(draft);
        var priced=draft.SetPrice(new("x"),new(10,new("IRR"))).SetPrice(new("y"),new(20,new("IRR")));
        var context=new SalesCommitmentContext(new("company"),new("relationship"),true,true,[new("product")],
            new(CommittedPartyKind.Person,"person"),new Dictionary<CustomerOrderProductReference,CommittedProductKind> { [new("product")]=CommittedProductKind.Good });
        var committed=priced.Commit(new("actor"),DateTimeOffset.UnixEpoch,context);
        var replayedDraft=SqlSalesMaterialReplayStore.RestoreSnapshot(draftBytes);
        Assert.Null(replayedDraft.Commitment); Assert.All(replayedDraft.Lines,x=>Assert.Null(x.Price));
        Assert.Equal(draft.Lines,replayedDraft.Lines);
        var replayedCommit=SqlSalesMaterialReplayStore.RestoreSnapshot(SqlSalesMaterialReplayStore.CaptureSnapshot(committed));
        Assert.Equal(committed.Commitment!.Lines,replayedCommit.Commitment!.Lines);
        Assert.Equal(committed.Commitment.Party,replayedCommit.Commitment.Party);
        Assert.Equal(committed.Commitment.Actor,replayedCommit.Commitment.Actor);
    }
    [Fact] public void Sales_read_mapper_preserves_direct_source_and_committed_history()
    {
        var row=new G12SalesRow { Company="company",Id="so",Number="number",Relationship="relationship",Version="v",SourceOrder=null,
            Lines=[new() { Company="company",OrderId="so",Id="line",Position=0,SourceLine=null,Product="product",Amount=2,Uom="kg",Price=10,Currency="IRR" }] };
        var line=row.Lines[0]; row.CommitActor="actor";row.CommitAt=DateTimeOffset.UnixEpoch;row.PartyKind=CommittedPartyKind.Person;row.PartyId="person";
        line.CommittedProduct="product";line.CommittedAmount=2;line.CommittedUom="kg";line.CommittedPrice=10;line.CommittedCurrency="IRR";line.ProductKind=CommittedProductKind.Good;
        var order=G12SalesReadMapper.Sales(row).Order;
        Assert.Null(order.Source); Assert.Null(Assert.Single(order.Commitment!.Lines).SourceLineId);
        line.CommittedSourceLine="fabricated";Assert.Throws<ArgumentException>(()=>G12SalesReadMapper.Sales(row));
        line.CommittedSourceLine=null;row.SourceOrder="co";Assert.Throws<ArgumentException>(()=>G12SalesReadMapper.Sales(row));
    }
    [Fact] public void Direct_draft_edits_and_commit_preserve_direct_provenance()
    {
        var empty = SalesOrderDraft.CreateDirect(new("so"), new("company"), new("number"), new("old"));
        Assert.Null(empty.Source); Assert.Empty(empty.Lines); Assert.Null(empty.Commitment);
        var draft = empty.ChangeRelationship(new("relationship"))
            .PutDirectLine(new("line"), new("product"), new(2, new("kg")), null);
        Assert.Empty(empty.Lines); Assert.Null(draft.Lines[0].SourceLineId);
        var context = new SalesCommitmentContext(new("company"), new("relationship"), true, true,
            new[] { new CustomerOrderProductReference("product") }, new(CommittedPartyKind.Person, "person"),
            new Dictionary<CustomerOrderProductReference, CommittedProductKind> { [new("product")] = CommittedProductKind.Good });
        Assert.Throws<InvalidOperationException>(() => draft.Commit(new("actor"), DateTimeOffset.UnixEpoch, context));
        var committed = draft.SetPrice(new("line"), new(10, new("IRR"))).Commit(new("actor"), DateTimeOffset.UnixEpoch, context);
        Assert.Null(committed.Commitment!.Lines[0].SourceLineId);
        Assert.Throws<InvalidOperationException>(() => committed.RemoveDirectLine(new("line")));
        Assert.Empty(draft.RemoveDirectLine(new("line")).Lines);
        var derived = Derive(Source(), Map());
        Assert.Throws<InvalidOperationException>(() => derived.ChangeRelationship(new("other")));
        Assert.Throws<InvalidOperationException>(() => derived.PutDirectLine(new("extra"), new("product"), new(1, new("kg")), null));
    }
    private static CustomerOrder Source(bool accept = true)
    {
        var order = new CustomerOrder(new("co"), new("company"), new("relationship"), new("number"))
            .AddLine(new(new("a"), new("product"), new(2, new("kg"))))
            .AddLine(new(new("b"), new("product"), new(3, new("kg"))));
        return accept ? order.Accept(new("actor"), DateTimeOffset.UnixEpoch) : order;
    }
    private static Dictionary<CustomerOrderLineId, SalesOrderLineId> Map() => new() { [new("a")] = new("x"), [new("b")] = new("y") };
    private static SalesOrderDraft Derive(CustomerOrder source, Dictionary<CustomerOrderLineId, SalesOrderLineId> map) =>
        SalesOrderDraft.Derive(new("so"), new("company"), new("number"), source, map);
    [Fact] public void Derivation_preserves_distinct_lines_and_scope()
    {
        var source = Source(); var map = Map(); var draft = Derive(source, map); map.Clear();
        Assert.Equal(CustomerOrderState.Accepted, source.State); Assert.Equal(source.Id, draft.Source);
        Assert.Equal(source.Relationship, draft.Relationship); Assert.Equal(2, draft.Lines.Count);
        Assert.Equal(source.Lines.Select(x => x.Id), draft.Lines.Select(x => x.SourceLineId));
        Assert.Equal(source.Lines.Select(x => x.Quantity), draft.Lines.Select(x => x.Quantity));
        Assert.Equal(source.Lines.Select(x => x.Product), draft.Lines.Select(x => x.Product));
        Assert.All(draft.Lines, x => Assert.Null(x.Price));
    }
    [Fact] public void Rejects_open_foreign_and_incomplete_mapping()
    {
        Assert.Throws<InvalidOperationException>(() => Derive(Source(false), Map()));
        Assert.Throws<ArgumentException>(() => SalesOrderDraft.Derive(new("so"), new("foreign"), new("n"), Source(), Map()));
        var map = Map(); map.Remove(new("a")); Assert.Throws<ArgumentException>(() => Derive(Source(), map));
        map = Map(); map[new("b")] = new("x"); Assert.Throws<ArgumentException>(() => Derive(Source(), map));
    }
    [Fact] public void Pricing_returns_new_draft_without_changing_source_scope()
    {
        var draft = Derive(Source(), Map()); var priced = draft.SetPrice(new("x"), new(17, new("IRR")));
        Assert.Null(draft.Lines[0].Price); Assert.Equal(17, priced.Lines[0].Price!.Amount);
        Assert.Equal(draft.Lines[0].SourceLineId, priced.Lines[0].SourceLineId);
        Assert.Equal(draft.Lines[0].Quantity, priced.Lines[0].Quantity);
        Assert.Throws<ArgumentException>(() => draft.SetPrice(new("missing"), null));
    }
    [Fact] public void Explicit_commit_requires_complete_single_currency_and_preserves_snapshot()
    {
        var original = Derive(Source(), Map());
        var products = new List<CustomerOrderProductReference> { new("product") };
        var context = new SalesCommitmentContext(new("company"), new("relationship"), true, true, products, new(CommittedPartyKind.Person, "person"), new Dictionary<CustomerOrderProductReference, CommittedProductKind> { [new("product")] = CommittedProductKind.Good });
        Assert.Throws<InvalidOperationException>(() => original.Commit(new("actor"), DateTimeOffset.UnixEpoch, context));
        var mixed = original.SetPrice(new("x"), new(10, new("IRR"))).SetPrice(new("y"), new(20, new("USD")));
        Assert.Throws<InvalidOperationException>(() => mixed.Commit(new("actor"), DateTimeOffset.UnixEpoch, context));
        var ready = mixed.SetPrice(new("y"), new(20, new("IRR")));
        Assert.Throws<InvalidOperationException>(() => ready.Commit(new("actor"), DateTimeOffset.UnixEpoch, context with { RelationshipActive = false }));
        Assert.Throws<InvalidOperationException>(() => ready.Commit(new("actor"), DateTimeOffset.UnixEpoch, context with { PrerequisitesSatisfied = false }));
        var committed = ready.Commit(new("actor"), DateTimeOffset.UnixEpoch, context);
        products.Clear();
        Assert.Null(ready.Commitment); Assert.Equal(2, committed.Commitment!.Lines.Count);
        Assert.Equal("actor", committed.Commitment.Actor.Value); Assert.Equal(DateTimeOffset.UnixEpoch, committed.Commitment.At);
        Assert.Equal(10, committed.Commitment.Lines[0].Price.Amount);
        Assert.Throws<InvalidOperationException>(() => committed.SetPrice(new("x"), null));
        Assert.Throws<InvalidOperationException>(() => committed.Commit(new("actor"), DateTimeOffset.UnixEpoch, context));
        Assert.Throws<NotSupportedException>(() => ((IList<CommittedSalesLine>)committed.Commitment.Lines).Clear());
    }
    [Fact] public void Commit_rejects_missing_or_foreign_current_product_and_relationship()
    {
        var draft = Derive(Source(), Map()).SetPrice(new("x"), new(1, new("IRR"))).SetPrice(new("y"), new(2, new("IRR")));
        var context = new SalesCommitmentContext(new("company"), new("relationship"), true, true, Array.Empty<CustomerOrderProductReference>());
        Assert.Throws<InvalidOperationException>(() => draft.Commit(new("a"), DateTimeOffset.UnixEpoch, context));
        Assert.Throws<InvalidOperationException>(() => draft.Commit(new("a"), DateTimeOffset.UnixEpoch, context with { Company = new("other") }));
        Assert.Null(draft.Commitment);
    }    [Fact] public void Rejected_source_and_additional_line_mapping_are_rejected()
    {
        var rejected = Source(false).Reject(new("actor"), DateTimeOffset.UnixEpoch);
        Assert.Throws<InvalidOperationException>(() => Derive(rejected, Map()));
        var extra = Map(); extra.Add(new("other"), new("z"));
        Assert.Throws<ArgumentException>(() => Derive(Source(), extra));
    }
    [Fact] public void Source_and_snapshot_collections_do_not_allow_mutation()
    {
        var draft = Derive(Source(), Map());
        Assert.Throws<NotSupportedException>(() => ((IList<DerivedSalesOrderLine>)draft.Lines).Clear());
        var priced = draft.SetPrice(new("x"), new(1, new("IRR"))).SetPrice(new("y"), new(2, new("IRR")));
        Assert.Throws<ArgumentNullException>(() => priced.Commit(new("actor"), DateTimeOffset.UnixEpoch, null!));
        Assert.Null(priced.Commitment);
    }    [Fact] public void Commit_rejects_incomplete_and_unrelated_context_and_copies_snapshot()
    {
        var draft = Derive(Source(), Map()).SetPrice(new("x"), new(1, new("IRR"))).SetPrice(new("y"), new(2, new("IRR")));
        var items = new List<CustomerOrderProductReference> { new("product") };
        var kinds = new Dictionary<CustomerOrderProductReference, CommittedProductKind> { [new("product")] = CommittedProductKind.Good };
        var ctx = new SalesCommitmentContext(new("company"), new("relationship"), true, true, items, new(CommittedPartyKind.Person, "person"), kinds);
        Assert.Throws<InvalidOperationException>(() => draft.Commit(new("a"), DateTimeOffset.UnixEpoch, ctx with { Party = null }));
        Assert.Throws<InvalidOperationException>(() => draft.Commit(new("a"), DateTimeOffset.UnixEpoch, ctx with { ProductKinds = null }));
        items.Add(new("product")); Assert.Throws<InvalidOperationException>(() => draft.Commit(new("a"), DateTimeOffset.UnixEpoch, ctx)); items.RemoveAt(1);
        kinds.Add(new("other"), CommittedProductKind.Good); Assert.Throws<InvalidOperationException>(() => draft.Commit(new("a"), DateTimeOffset.UnixEpoch, ctx)); kinds.Remove(new("other"));
        var committed = draft.Commit(new("a"), DateTimeOffset.UnixEpoch, ctx); kinds.Clear(); items.Clear();
        Assert.Equal(CommittedProductKind.Good, committed.Commitment!.Lines[0].ProductKind);
        Assert.Equal("person", committed.Commitment.Party!.Id);
    }}
