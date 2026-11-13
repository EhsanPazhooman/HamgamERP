using Hamgam.Application.Fulfillment;
using Hamgam.Application.Party;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Xunit;

public class ReadFulfillmentProgressTests
{
    private sealed record Context(ActorId Actor, CompanyId Company) : IEffectiveContext;
    private sealed class Access : IEffectiveContextAccessor { public ValueTask<IEffectiveContext?> GetAsync(CancellationToken ct) => ValueTask.FromResult<IEffectiveContext?>(new Context(new("actor"), new("c"))); }
    private sealed class Auth(bool allow) : IFulfillmentProgressAuthorizer { public ValueTask<bool> CanReadAsync(IEffectiveContext c, CancellationToken ct) => ValueTask.FromResult(allow); }
    private sealed class Reader(FulfillmentProgressFacts facts) : IFulfillmentProgressReader { public ValueTask<FulfillmentProgressFacts?> ReadAsync(CompanyId c, string so, string line, CancellationToken ct) => ValueTask.FromResult<FulfillmentProgressFacts?>(facts); }
    private static Quantity Q(decimal n) => new(n, new("kg"));
    private static FulfillmentProgressFacts Facts() => new(new("c"), "so", "line", Q(100), Q(0), Q(0), [new(new("f1"), new("l1"), FulfillmentProgressState.Planned, Q(30), Q(0)), new(new("f2"), new("l2"), FulfillmentProgressState.InProgress, Q(40), Q(20))]);
    [Fact] public async Task Open_allocations_do_not_count_as_delivery_and_all_plans_are_counted()
    {
        var result = await new ReadFulfillmentProgress(new Access(), new Auth(true), new Reader(Facts())).ExecuteAsync("so", "line", TestContext.Current.CancellationToken);
        Assert.Equal(PlanFulfillmentCode.Success, result.Code); Assert.Equal(100, result.View!.Remaining.Amount); Assert.Equal(70, result.View.OpenAllocated.Amount); Assert.Equal(30, result.View.Unallocated.Amount); Assert.Equal(0, result.View.Delivered.Amount);
        Assert.Equal(2, result.View.Parts.Count); Assert.Equal(20, result.View.Parts[1].Departed.Amount);
    }
    [Fact] public async Task Contradictory_or_foreign_facts_and_missing_authority_are_rejected()
    {
        var ct = TestContext.Current.CancellationToken; var f = Facts();
        Assert.Equal(PlanFulfillmentCode.TechnicalFailure, (await new ReadFulfillmentProgress(new Access(), new Auth(true), new Reader(f with { Delivered = Q(40) })).ExecuteAsync("so", "line", ct)).Code);
        Assert.Equal(PlanFulfillmentCode.NotFound, (await new ReadFulfillmentProgress(new Access(), new Auth(true), new Reader(f with { Company = new("other") })).ExecuteAsync("so", "line", ct)).Code);
        Assert.Equal(PlanFulfillmentCode.Unauthorized, (await new ReadFulfillmentProgress(new Access(), new Auth(false), new Reader(f)).ExecuteAsync("so", "line", ct)).Code);
        Assert.Equal(PlanFulfillmentCode.TechnicalFailure, (await new ReadFulfillmentProgress(new Access(), new Auth(true), null).ExecuteAsync("so", "line", ct)).Code);
    }
}
