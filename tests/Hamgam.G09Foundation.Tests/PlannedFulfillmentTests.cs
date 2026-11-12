using Hamgam.Foundation.Contracts;
using Hamgam.Fulfillment.Domain;
using Xunit;

public class PlannedFulfillmentTests
{
    private static PlanningCapacity Capacity(decimal open = 0, bool good = true, string company = "c") => new("so", "line", new(company), true, good, new(100, new("kg")), new(open, new("kg")));
    private static FulfillmentAllocation Allocation(decimal amount = 30) => new(new("ful-line"), "line", new(amount, new("kg")));
    private static PlannedFulfillment Create(IEnumerable<FulfillmentAllocation> lines, IEnumerable<PlanningCapacity> capacity) => PlannedFulfillment.Create(new("f"), new("number"), new("c"), "so", "warehouse", lines, capacity);
    [Fact] public void Partial_plan_preserves_source_and_does_not_require_stock()
    {
        var input = new List<FulfillmentAllocation> { Allocation() }; var plan = Create(input, [Capacity()]); input.Clear();
        Assert.Equal("so", plan.SalesOrderId); Assert.Equal("line", Assert.Single(plan.Lines).SalesOrderLineId);
        Assert.Equal(30, plan.Lines[0].Quantity.Amount); Assert.Equal("kg", plan.Lines[0].Quantity.Uom.Value);
        Assert.Throws<NotSupportedException>(() => ((IList<FulfillmentAllocation>)plan.Lines).Clear());
    }
    [Fact] public void Rejects_overallocation_service_foreign_company_and_duplicate_lines()
    {
        Assert.Throws<InvalidOperationException>(() => Create([Allocation()], [Capacity(open: 80)]));
        Assert.Throws<InvalidOperationException>(() => Create([Allocation()], [Capacity(good: false)]));
        Assert.Throws<InvalidOperationException>(() => Create([Allocation()], [Capacity(company: "other")]));
        Assert.Throws<ArgumentException>(() => Create([Allocation(), new(new("other"), "line", new(1, new("kg")))], [Capacity()]));
        Assert.Throws<ArgumentException>(() => Create([], [Capacity()]));
    }
    [Fact] public void Rejects_invalid_source_or_units_and_preserves_remaining()
    {
        Assert.Throws<InvalidOperationException>(() => Create([Allocation(0)], [Capacity()]));
        Assert.Throws<InvalidOperationException>(() => Create([new(new("f"), "line", new(1, new("piece")))], [Capacity()]));
        Assert.Throws<InvalidOperationException>(() => Create([Allocation()], [Capacity() with { IsCommittedAndExecutable = false }]));
        Assert.Throws<InvalidOperationException>(() => Create([Allocation()], [Capacity() with { SalesOrderId = "other" }]));
    }
}
