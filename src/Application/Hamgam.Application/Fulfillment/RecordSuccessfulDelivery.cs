using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Party;
using Hamgam.Application.Inventory;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Fulfillment.Domain;

namespace Hamgam.Application.Fulfillment;

public enum DeliveryCode { Success, InvalidInput, ContextUnavailable, Unauthorized, NotFound, BusinessPrecondition, StaleConflict, IdempotencyConflict, InProgress, TechnicalFailure, UnknownOutcome, InvalidReceiver, InvalidOccurrence, NotApplied }
internal static class DeliveryInput
{
    public static bool ValidReceiver(string? receiver) =>
        !string.IsNullOrWhiteSpace(receiver) && receiver.Length <= 200 && !receiver.Any(char.IsControl);

    public static bool ValidOccurrence(DateTimeOffset value, TimeProvider clock) => DepartureOccurrence.IsValid(value, clock);
}
public sealed record DeliverySourceLine(FulfillmentLineId Id, string SalesOrderLineId, Quantity Allocated, Quantity Departed);
public sealed record DeliveryOwnerFacts(CompanyId Company, FulfillmentId Fulfillment, bool InProgress, bool HasDelivery,
    IReadOnlyList<DeliverySourceLine> Lines, DeliveryId NewDeliveryId, DeliveryDocumentId NewDocumentId, DeliveryDocumentNumber? NewDocumentNumber,HistoricalDestinationSnapshot? Destination=null);
public sealed record DeliveryResult(DeliveryCode Code, SuccessfulDelivery? Delivery = null, DeliveryDocument? Document = null, FulfillmentVersion? Version = null, bool Completed = false, bool Replayed = false);
public interface IDeliveryAuthorizer { ValueTask<bool> CanDeliverAsync(IEffectiveContext context, CancellationToken ct); }
// Provides the actual verified historical content, not only an eligibility assertion. The
// authority owns schema and completeness; no production implementation is provided here.
public interface IHistoricalDestinationAuthority { ValueTask<HistoricalDestinationSnapshot?> ReadVerifiedAsync(CompanyId company, FulfillmentId fulfillment, CancellationToken ct); }
// The owner revalidates version, uniqueness, source facts and prerequisite authorities inside
// its transaction. Delivery, document, fulfilled quantities, completion and original recorded
// outcome/version must commit together. Replay never invokes the callback; no durable binding exists.
public interface IDeliveryTransaction
{
    ValueTask<DeliveryResult> ExecuteAsync(CompanyId company, ActorId actor, FulfillmentId fulfillment, FulfillmentVersion expected,
        string key, string receiver, DateTimeOffset occurrence, Func<DeliveryOwnerFacts, CancellationToken, ValueTask<DeliveryResult>> decide, CancellationToken ct);
}
public sealed class RecordSuccessfulDelivery(IEffectiveContextAccessor? contexts, IDeliveryAuthorizer? authorizer,
    IHistoricalDestinationAuthority? destinations, IDeliveryTransaction? transaction, TimeProvider? clock = null)
{
    public async ValueTask<DeliveryResult> ExecuteAsync(FulfillmentId? fulfillment, FulfillmentVersion? version, string? key, string? receiver,
        DateTimeOffset occurrence, CancellationToken ct = default)
    {
        if (contexts is null) return new(DeliveryCode.ContextUnavailable);
        IEffectiveContext? context;
        try { context = await contexts.GetAsync(ct); if (context?.Company is null || context.Actor is null) return new(DeliveryCode.ContextUnavailable);
            if (authorizer is null || !await authorizer.CanDeliverAsync(context, ct)) return new(DeliveryCode.Unauthorized); }
        catch (OperationCanceledException) { throw; } catch (Exception) { return new(DeliveryCode.TechnicalFailure); }
        if (fulfillment is null || version is null || string.IsNullOrWhiteSpace(version.OpaqueValue) || string.IsNullOrWhiteSpace(key) || key.Length > 200 || string.IsNullOrWhiteSpace(receiver) || occurrence==default) return new(DeliveryCode.InvalidInput);
        if (destinations is null || transaction is null) return new(DeliveryCode.TechnicalFailure);
        try
        {
            SuccessfulDelivery? expected = null; DeliveryDocument? expectedDocument = null; var invocations = 0;
            var result = await transaction.ExecuteAsync(context.Company, context.Actor, fulfillment, version, key, receiver, occurrence, async (facts, token) =>
            {
                Interlocked.Increment(ref invocations);
                token.ThrowIfCancellationRequested();
                if (!DeliveryInput.ValidReceiver(receiver)) return new(DeliveryCode.InvalidReceiver);
                if (!DeliveryInput.ValidOccurrence(occurrence, clock ?? TimeProvider.System)) return new(DeliveryCode.InvalidOccurrence);
                if (facts is null || facts.Company != context.Company || facts.Fulfillment != fulfillment) return new(DeliveryCode.NotFound);
                if (!facts.InProgress || facts.HasDelivery) return new(DeliveryCode.BusinessPrecondition);
                if (facts.Lines is null || facts.NewDocumentNumber is null) return new(DeliveryCode.TechnicalFailure);
                IReadOnlyList<DeliveredLine> lines; DeliverySourceLine[] source;
                try
                {
                    source = facts.Lines.ToArray();
                    if (source.Any(x => x is null || string.IsNullOrWhiteSpace(x.SalesOrderLineId))) return new(DeliveryCode.BusinessPrecondition);
                    lines = DeliveryEligibility.Calculate(receiver, source.Select(x => new DeliveryLineInput(x.Id, x.Allocated, x.Departed)));
                }
                catch (ArgumentException) { return new(DeliveryCode.BusinessPrecondition); }
                catch (InvalidOperationException) { return new(DeliveryCode.BusinessPrecondition); }
                var destination = facts.Destination ?? await destinations.ReadVerifiedAsync(context.Company, fulfillment, token);
                if (destination is null) return new(DeliveryCode.TechnicalFailure);
                try
                {
                    expected = new(facts.NewDeliveryId, context.Company, fulfillment, receiver, destination, context.Actor, occurrence,
                        lines.Select((x, i) => new DeliveryMaterialLine(x.LineId, source[i].SalesOrderLineId, x.Quantity)));
                    expectedDocument = new(facts.NewDocumentId, facts.NewDocumentNumber, expected);
                    return new(DeliveryCode.Success, expected, expectedDocument, Completed: true);
                }
                catch (ArgumentException) { return new(DeliveryCode.BusinessPrecondition); }
                catch (InvalidOperationException) { return new(DeliveryCode.BusinessPrecondition); }
            }, ct);
            if (result is null) return new(DeliveryCode.UnknownOutcome);
            if (result.Code != DeliveryCode.Success) return new(result.Code);
            var actual = result.Delivery;
            if (actual is null || actual.Company != context.Company || actual.Fulfillment != fulfillment || actual.Receiver != receiver || actual.Occurrence != occurrence ||
                result.Document is null || !SameDelivery(actual, result.Document.Delivery) || !result.Completed || result.Version is null || string.IsNullOrWhiteSpace(result.Version.OpaqueValue)) return new(DeliveryCode.UnknownOutcome);
            if (result.Replayed ? invocations != 0 : invocations != 1 || expected is null || expectedDocument is null || !SameDelivery(actual, expected) || result.Document.Id != expectedDocument.Id || result.Document.Number != expectedDocument.Number)
                return new(DeliveryCode.UnknownOutcome);
            return result;
        }
        catch (OperationCanceledException) { throw; } catch (Exception) { return new(DeliveryCode.UnknownOutcome); }
    }
    private static bool SameDelivery(SuccessfulDelivery a, SuccessfulDelivery b) => a.Id == b.Id && a.Company == b.Company && a.Fulfillment == b.Fulfillment &&
        a.Receiver == b.Receiver && a.Actor == b.Actor && a.Occurrence == b.Occurrence && a.Lines.SequenceEqual(b.Lines) && a.Destination.Content.SequenceEqual(b.Destination.Content);
}
