using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Domain;
using Hamgam.Sales.Persistence;
using Xunit;

public sealed class AcceptanceFinancialTests
{
    private static CustomerOrder Order() => new CustomerOrder(new("customer"),new("company"),new("rel"),new("CO-1")).AddLine(new(new("line"),new("product"),new(2.5m,new("EA"))));
    [Fact]
    public void Exact_totals_and_discount_rules_preserve_accepted_prices()
    {
        var order=Order();var pricing=new AcceptancePricing([new("line",12.345m)],0.01m);
        var totals=pricing.Totals(order.Lines);
        Assert.Equal("30.8625",totals.Gross.Amount);Assert.Equal("0.01",totals.Discount.Amount);Assert.Equal("30.8525",totals.Net.Amount);
        Assert.Throws<ArgumentException>(()=>new AcceptancePricing([new("line",12)],-1));
        Assert.Throws<ArgumentException>(()=>new AcceptancePricing([new("line",0)],0));
        Assert.Throws<ArgumentException>(()=>new AcceptancePricing([new("line",12)],31).Totals(order.Lines));
        Assert.Throws<ArgumentException>(()=>new AcceptancePricing([new("wrong",12)],0).Totals(order.Lines));
        Assert.Equal("0",new AcceptancePricing([new("line",12)],30).Totals(order.Lines).Net.Amount);
        var accepted=order.Accept(new("actor"),DateTimeOffset.UtcNow,pricing);
        Assert.True(AcceptancePricing.Equal(pricing,AcceptancePricing.Decode(pricing.Encode())));
        var derived=SalesOrderDraft.Derive(new("sales"),order.Company,new("SO-1"),accepted,new Dictionary<CustomerOrderLineId,SalesOrderLineId>{{new("line"),new("sales-line")}},new Dictionary<CustomerOrderLineId,MonetaryAmount>{{new("line"),new(999,new("IRR"))}});
        Assert.Equal(12.345m,derived.Lines[0].Price!.Amount);Assert.Equal(0.01m,derived.Discount);
        Assert.Throws<InvalidOperationException>(()=>derived.SetPrice(new("sales-line"),new(1,new("IRR"))));
        Assert.Null(order.Accept(new("actor"),DateTimeOffset.UtcNow).Pricing);
    }
}
