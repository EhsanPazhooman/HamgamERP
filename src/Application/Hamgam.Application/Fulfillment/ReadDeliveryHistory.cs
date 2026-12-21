using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Party;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Fulfillment.Domain;

namespace Hamgam.Application.Fulfillment;

public enum DeliveryReadCode { Success, InvalidInput, ContextUnavailable, Unauthorized, NotFound, TechnicalFailure }
public sealed record DeliveryHistoryResult(DeliveryReadCode Code, SuccessfulDelivery? Delivery = null, DeliveryDocument? Document = null);
public sealed record DeliveryHistoryFacts(SuccessfulDelivery Delivery, DeliveryDocument Document);
public interface IDeliveryHistoryAuthorizer { ValueTask<bool> CanReadAsync(IEffectiveContext context, CancellationToken ct); }
// Authoritative owner returns the complete historical pair, or null only for authoritative
// absence. Number lookup applies the eventually approved Company/object-type matching policy;
// this interface does not specify collation or issuer behavior.
public interface IDeliveryHistoryReader
{
    ValueTask<DeliveryHistoryFacts?> ByFulfillmentAsync(CompanyId company, FulfillmentId fulfillment, CancellationToken ct);
    ValueTask<DeliveryHistoryFacts?> ByDeliveryAsync(CompanyId company, DeliveryId delivery, CancellationToken ct);
    ValueTask<DeliveryHistoryFacts?> ByDocumentAsync(CompanyId company, DeliveryDocumentId document, CancellationToken ct);
    ValueTask<DeliveryHistoryFacts?> ByNumberAsync(CompanyId company, DeliveryDocumentNumber number, CancellationToken ct);
}
public sealed class ReadDeliveryHistory(IEffectiveContextAccessor? contexts, IDeliveryHistoryAuthorizer? authorizer, IDeliveryHistoryReader? reader)
{
    public ValueTask<DeliveryHistoryResult> ByFulfillmentAsync(FulfillmentId? id, CancellationToken ct = default) =>
        ReadAsync(id is null ? null : (company, token) => reader!.ByFulfillmentAsync(company, id, token), facts => facts.Delivery.Fulfillment == id, ct);
    public ValueTask<DeliveryHistoryResult> ByDeliveryAsync(DeliveryId? id, CancellationToken ct = default) =>
        ReadAsync(id is null ? null : (company, token) => reader!.ByDeliveryAsync(company, id, token), facts => facts.Delivery.Id == id, ct);
    public ValueTask<DeliveryHistoryResult> ByDocumentAsync(DeliveryDocumentId? id, CancellationToken ct = default) =>
        ReadAsync(id is null ? null : (company, token) => reader!.ByDocumentAsync(company, id, token), facts => facts.Document.Id == id, ct);
    public ValueTask<DeliveryHistoryResult> ByNumberAsync(DeliveryDocumentNumber? number, CancellationToken ct = default) =>
        ReadAsync(number is null ? null : (company, token) => reader!.ByNumberAsync(company, number, token), facts => facts.Document.Number == number, ct);
    private async ValueTask<DeliveryHistoryResult> ReadAsync(Func<CompanyId, CancellationToken, ValueTask<DeliveryHistoryFacts?>>? lookup,
        Func<DeliveryHistoryFacts, bool> matches, CancellationToken ct)
    {
        if (contexts is null) return new(DeliveryReadCode.ContextUnavailable);
        IEffectiveContext? context;
        try { context = await contexts.GetAsync(ct); if (context?.Actor is null || context.Company is null) return new(DeliveryReadCode.ContextUnavailable);
            if (authorizer is null || !await authorizer.CanReadAsync(context, ct)) return new(DeliveryReadCode.Unauthorized); }
        catch (OperationCanceledException) { throw; } catch (Exception) { return new(DeliveryReadCode.TechnicalFailure); }
        if (lookup is null) return new(DeliveryReadCode.InvalidInput);
        if (reader is null) return new(DeliveryReadCode.TechnicalFailure);
        try
        {
            var facts = await lookup(context.Company, ct); if (facts is null) return new(DeliveryReadCode.NotFound);
            if (facts.Delivery is null || facts.Document is null || facts.Document.Delivery is null) return new(DeliveryReadCode.TechnicalFailure);
            var a = facts.Delivery; var b = facts.Document.Delivery;
            if (a.Company != context.Company) return new(DeliveryReadCode.NotFound);
            if (!matches(facts) || a.Id != b.Id || a.Company != b.Company || a.Fulfillment != b.Fulfillment || a.Receiver != b.Receiver || a.Actor != b.Actor || a.Occurrence != b.Occurrence ||
                !a.Lines.SequenceEqual(b.Lines) || !a.Destination.Content.SequenceEqual(b.Destination.Content)) return new(DeliveryReadCode.TechnicalFailure);
            return new(DeliveryReadCode.Success, a, facts.Document);
        }
        catch (OperationCanceledException) { throw; } catch (Exception) { return new(DeliveryReadCode.TechnicalFailure); }
    }
}
