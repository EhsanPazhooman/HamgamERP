using Hamgam.Application.Fulfillment;
using Hamgam.Application.Party;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Fulfillment.Domain;
using Xunit;

public class ReadDeliveryHistoryTests
{
    private sealed record Context(ActorId Actor, CompanyId Company) : IEffectiveContext;
    private sealed class Access : IEffectiveContextAccessor { public ValueTask<IEffectiveContext?> GetAsync(CancellationToken ct) => ValueTask.FromResult<IEffectiveContext?>(new Context(new("actor"), new("c"))); }
    private sealed class Auth(bool allowed) : IDeliveryHistoryAuthorizer { public ValueTask<bool> CanReadAsync(IEffectiveContext c, CancellationToken ct) => ValueTask.FromResult(allowed); }
    private sealed class Reader(DeliveryHistoryFacts? facts) : IDeliveryHistoryReader
    {
        public bool Throw;
        private ValueTask<DeliveryHistoryFacts?> Get(CancellationToken ct) { ct.ThrowIfCancellationRequested(); if (Throw) throw new InvalidOperationException(); return ValueTask.FromResult(facts); }
        public ValueTask<DeliveryHistoryFacts?> ByFulfillmentAsync(CompanyId c, FulfillmentId id, CancellationToken ct) => Get(ct);
        public ValueTask<DeliveryHistoryFacts?> ByDeliveryAsync(CompanyId c, DeliveryId id, CancellationToken ct) => Get(ct);
        public ValueTask<DeliveryHistoryFacts?> ByDocumentAsync(CompanyId c, DeliveryDocumentId id, CancellationToken ct) => Get(ct);
        public ValueTask<DeliveryHistoryFacts?> ByNumberAsync(CompanyId c, DeliveryDocumentNumber number, CancellationToken ct) => Get(ct);
    }
    private static SuccessfulDelivery Delivery(string company = "c", string id = "delivery", decimal quantity = 2) => new(new(id), new(company), new("f"), "receiver", new([1, 2]), new("actor"), DateTimeOffset.UnixEpoch, [new(new("line"), "source", new(quantity, new("kg")))]);
    [Fact] public async Task Owner_history_is_company_scoped_and_checks_document_material_consistency()
    {
        var d = Delivery(); var reader = new Reader(new(d, new(new("doc"), new("number"), d))); var service = new ReadDeliveryHistory(new Access(), new Auth(true), reader); var ct = TestContext.Current.CancellationToken;
        Assert.Equal(DeliveryReadCode.Success, (await service.ByDeliveryAsync(d.Id, ct)).Code);
        Assert.Equal(DeliveryReadCode.Success, (await service.ByNumberAsync(new("number"), ct)).Code);
        Assert.Equal(DeliveryReadCode.TechnicalFailure, (await service.ByNumberAsync(new("wrong"), ct)).Code);
        Assert.Equal(DeliveryReadCode.Unauthorized, (await new ReadDeliveryHistory(new Access(), new Auth(false), reader).ByNumberAsync(new("number"), ct)).Code);
        Assert.Equal(DeliveryReadCode.TechnicalFailure, (await service.ByDocumentAsync(new("wrong"), ct)).Code);
        var inconsistent = new ReadDeliveryHistory(new Access(), new Auth(true), new Reader(new(d, new(new("doc"), new("number"), Delivery(quantity: 3)))));
        Assert.Equal(DeliveryReadCode.TechnicalFailure, (await inconsistent.ByFulfillmentAsync(new("f"), ct)).Code);
        var foreign = Delivery("foreign"); Assert.Equal(DeliveryReadCode.NotFound, (await new ReadDeliveryHistory(new Access(), new Auth(true), new Reader(new(foreign, new(new("doc"), new("number"), foreign)))).ByDocumentAsync(new("doc"), ct)).Code);
        Assert.Equal(DeliveryReadCode.Unauthorized, (await new ReadDeliveryHistory(new Access(), new Auth(false), reader).ByDeliveryAsync(d.Id, ct)).Code);
    }
    [Fact] public async Task Unbound_failure_and_confirmed_absence_are_distinct_and_cancellation_propagates()
    {
        var ct = TestContext.Current.CancellationToken; var reader = new Reader(null);
        Assert.Equal(DeliveryReadCode.NotFound, (await new ReadDeliveryHistory(new Access(), new Auth(true), reader).ByFulfillmentAsync(new("f"), ct)).Code);
        Assert.Equal(DeliveryReadCode.TechnicalFailure, (await new ReadDeliveryHistory(new Access(), new Auth(true), null).ByFulfillmentAsync(new("f"), ct)).Code);
        reader.Throw = true; var service = new ReadDeliveryHistory(new Access(), new Auth(true), reader);
        Assert.Equal(DeliveryReadCode.TechnicalFailure, (await service.ByFulfillmentAsync(new("f"), ct)).Code);
        using var source = new CancellationTokenSource(); source.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await service.ByFulfillmentAsync(new("f"), source.Token));
    }
}
