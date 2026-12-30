using System.Globalization;
using Hamgam.Application.Party;
using Hamgam.Application.Sales;
using Hamgam.Application.Security;
using Hamgam.Application.Fulfillment;
using Hamgam.Fulfillment.Domain;
using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Contracts;
using Hamgam.Sales.Domain;
using Microsoft.AspNetCore.Mvc;
using System.Text.Json.Serialization;
using FoundationActor = Hamgam.Foundation.Contracts.ActorId;
using FoundationCompany = Hamgam.Foundation.Contracts.CompanyId;

namespace Hamgam.ApiHost.G12;

// These ports are deliberately unbound. Neither request headers nor route values establish trust.
public enum IdentityStatus { Authenticated, Unauthenticated, Unavailable }
public sealed record TrustedIdentity(FoundationActor Actor, FoundationCompany Company) : IEffectiveContext;
public sealed record IdentityResolution(IdentityStatus Status, TrustedIdentity? Identity = null);
public interface IG12TrustedIdentityProvider { ValueTask<IdentityResolution> ResolveAsync(CancellationToken ct); }
public interface IG12ReadAuthorizer { ValueTask<bool> CanReadAsync(TrustedIdentity identity, G12ReadResource resource, CancellationToken ct); }
public enum G12ReadResource { CustomerOrder, SalesOrder, DeliveryDocument }
public sealed record VersionedCustomerOrder(CustomerOrder Order, CustomerOrderVersion Version);
// Owner must supply state and opaque version from the same authoritative read.
public interface IVersionedCustomerOrderReader { ValueTask<VersionedCustomerOrder?> FindAsync(FoundationCompany company, CustomerOrderId id, CancellationToken ct); }

public sealed record ResourceRef(string CompanyId, string ObjectType, string Id);
public sealed record ResourceView<T>(ResourceRef Ref, string Version, T Facts);
public sealed record QuantityView(string Amount, string Uom);
public sealed record MoneyView(string Amount, string Currency);
public sealed record CustomerLineView(string LineId, string ProductId, QuantityView Quantity,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] CustomerOrderBundle? Bundle = null);
public sealed record SalesLineView(string LineId, [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? SourceLineId, string ProductId, QuantityView Quantity, [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] MoneyView? Price, [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] MoneyView? LineAmount = null);
public sealed record CommittedSalesLineView(string LineId, [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? SourceLineId, string ProductId, string ProductKind, QuantityView Quantity, MoneyView Price);
public sealed record SalesCommitmentView(string ActorId, DateTimeOffset At, string PartyKind, string PartyId, IReadOnlyList<CommittedSalesLineView> Lines,[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] MoneyView? Discount=null);
public sealed record SalesFinalDecisionView(string State,string ActorId,DateTimeOffset At,string? Reason);
public sealed record CustomerFacts(string BusinessNumber, ResourceRef Relationship, string State, IReadOnlyList<CustomerLineView> Lines, string? Notes = null, [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] object? Pricing=null);
public sealed record SalesFacts(string BusinessNumber, ResourceRef Relationship, string State, [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ResourceRef? Source, IReadOnlyList<SalesLineView> Lines, [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] SalesCommitmentView? Commitment = null,[property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] SalesFinalDecisionView? Finalization=null, [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] MoneyView? OrderTotal=null,[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] MoneyView? GrossTotal=null,[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] MoneyView? Discount=null,[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] MoneyView? NetTotal=null)
{
    public string SourceKind => Source is null ? "Direct" : "Derived";
}
public sealed record DeliveredLineView(string FulfillmentLineId, string SalesOrderLineId, QuantityView Quantity);
public sealed record DeliveryDocumentView(ResourceRef Document, string BusinessNumber, ResourceRef Delivery, ResourceRef Fulfillment,
    string Receiver, string ActorId, DateTimeOffset OccurredAt, string DestinationSnapshotBase64, IReadOnlyList<DeliveredLineView> Lines);
public sealed record ReadError(string Code, string Message);

// Shared adapter around the existing Application coordinators; no production DI registration.
public sealed class G12OrderReads(IG12TrustedIdentityProvider? identities, IG12ReadAuthorizer? authorization,
    IVersionedCustomerOrderReader? customers, ISalesOrderReader? sales, IDeliveryHistoryReader? deliveries = null)
{
    private sealed class Access(TrustedIdentity identity) : IEffectiveContextAccessor, ISalesReadAuthorizer, ISalesDraftAuthorizer, IDeliveryHistoryAuthorizer
    {
        public ValueTask<IEffectiveContext?> GetAsync(CancellationToken ct) => ValueTask.FromResult<IEffectiveContext?>(identity);
        public ValueTask<bool> CanReadCustomerOrdersAsync(IEffectiveContext c, CancellationToken ct) => ValueTask.FromResult(true);
        public ValueTask<bool> CanReadAsync(IEffectiveContext c, CancellationToken ct) => ValueTask.FromResult(true);
        public ValueTask<bool> CanMaintainAsync(IEffectiveContext c, CancellationToken ct) => ValueTask.FromResult(false);
    }
    // Request-local bridge: captures the exact owner result used by ReadCustomerOrders.
    private sealed class CustomerReader(IVersionedCustomerOrderReader reader) : ICustomerOrderReader
    {
        public VersionedCustomerOrder? Found { get; private set; }
        public async ValueTask<CustomerOrder?> FindByIdAsync(FoundationCompany c, CustomerOrderId id, CancellationToken ct) { Found = await reader.FindAsync(c,id,ct); return Found?.Order; }
        public ValueTask<CustomerOrder?> FindByNumberAsync(FoundationCompany c, CustomerOrderBusinessNumber n, CancellationToken ct) => throw new NotSupportedException();
        public ValueTask<IReadOnlyList<CustomerOrder>> ListAsync(FoundationCompany c, CustomerOrderId? id, int limit, CancellationToken ct) => throw new NotSupportedException();
    }
    public sealed record Outcome(int Status, object Body);
    private static Outcome Error(int status, string code) => new(status, new ReadError(code, "Request could not be completed."));
    private static ResourceRef Ref(FoundationCompany c, string type, string id) => new(c.Value,type,id);
    private static MoneyView? Calculated(SalesOrderAmounts.CalculatedAmount? amount) => amount is null ? null : new(amount.Amount, amount.Currency.Value);
    private static QuantityView Quantity(Quantity q) => new(q.Amount.ToString(CultureInfo.InvariantCulture),q.Uom.Value);
    private async ValueTask<(TrustedIdentity? Identity, Outcome? Failure)> Authenticate(G12ReadResource resource, CancellationToken ct)
    {
        if (identities is null || authorization is null) return (null,Error(503,"TechnicalFailure"));
        try {
            var resolution = await identities.ResolveAsync(ct);
            if (resolution is null || resolution.Status == IdentityStatus.Unavailable) return (null,Error(503,"TechnicalFailure"));
            if (resolution.Status != IdentityStatus.Authenticated || resolution.Identity?.Actor is null || resolution.Identity.Company is null) return (null,Error(401,"Unauthorized"));
            if (!await authorization.CanReadAsync(resolution.Identity,resource,ct)) return (null,Error(403,"Unauthorized"));
            return (resolution.Identity,null);
        } catch (OperationCanceledException) { throw; } catch (Exception) { return (null,Error(503,"TechnicalFailure")); }
    }
    public async ValueTask<Outcome> CustomerAsync(string id, CancellationToken ct)
    {
        var (identity,failure) = await Authenticate(G12ReadResource.CustomerOrder,ct); if (failure is not null) return failure;
        if (customers is null) return Error(503,"TechnicalFailure");
        CustomerOrderId typed; try { typed = new(id); } catch (ArgumentException) { return Error(400,"InvalidInput"); }
        var bridge = new CustomerReader(customers); var access = new Access(identity!);
        try {
            var result = await new ReadCustomerOrders(access,access,bridge).ByIdAsync(typed,ct);
            if (bridge.Found is not null && bridge.Found.Order is null) return Error(503,"TechnicalFailure");
            if (result.Code == CustomerOrderReadCode.NotFound) return Error(404,"NotFound");
            if (result.Code != CustomerOrderReadCode.Success || result.Value is null || bridge.Found?.Version is null || string.IsNullOrWhiteSpace(bridge.Found.Version.OpaqueValue)) return Error(503,"TechnicalFailure");
            var o=result.Value;
            return new(200,new ResourceView<CustomerFacts>(Ref(o.Company,"CustomerOrder",o.Id.Value),bridge.Found.Version.OpaqueValue,
                new(o.BusinessNumber.Value,Ref(o.Company,"CustomerRelationship",o.Relationship.Value),o.State.ToString(),o.Lines.Select(l=>new CustomerLineView(l.Id.Value,l.Product.Value,Quantity(l.Quantity),l.Bundle)).ToArray(),o.Notes,G12AcceptancePricing.Accepted(bridge.Found.Order))));
        } catch (OperationCanceledException) { throw; } catch (Exception) { return Error(503,"TechnicalFailure"); }
    }
    public async ValueTask<Outcome> SalesByNumberAsync(string? number, Hamgam.Sales.Persistence.SqlSalesDraftStore? store,
        Hamgam.Sales.Persistence.ISalesDraftNumberPolicy? policy, CancellationToken ct)
    {
        var (identity, failure) = await Authenticate(G12ReadResource.SalesOrder, ct);
        if (failure is not null) return failure;
        if (store is null || policy is null) return Error(503, "TechnicalFailure");
        if (string.IsNullOrWhiteSpace(number) || number.Length > 256) return Error(400, "InvalidInput");
        try
        {
            var id = await store.FindIdByNumberAsync(identity!.Company, new(number), policy, ct);
            return id is null ? Error(404, "NotFound") : await SalesAsync(id.Value, ct);
        }
        catch (OperationCanceledException) { throw; }
        catch (ArgumentException) { return Error(400, "InvalidInput"); }
        catch (Exception) { return Error(503, "TechnicalFailure"); }
    }

    public async ValueTask<Outcome> SalesAsync(string id, CancellationToken ct)
    {
        var (identity,failure) = await Authenticate(G12ReadResource.SalesOrder,ct); if (failure is not null) return failure;
        if (sales is null) return Error(503,"TechnicalFailure");
        SalesOrderId typed; try { typed = new(id); } catch (ArgumentException) { return Error(400,"InvalidInput"); }
        var access = new Access(identity!);
        var result = await new SalesDraftAccess(access,access,null,sales).ReadAsync(typed,ct);
        if (result.Code == SalesOrderAccessCode.NotFound) return Error(404,"NotFound");
        if (result.Code != SalesOrderAccessCode.Success || result.Order is null || result.Version is null) return Error(503,"TechnicalFailure");
        var o=result.Order;
        var commitment=o.Commitment;
        var totals=o.Discount is decimal discount?SalesOrderAmounts.WithDiscount(o.Lines,discount):null;
        if(commitment is not null && (commitment.Party is null || commitment.Lines.Any(l=>l.ProductKind is null))) return Error(503,"TechnicalFailure");
        return new(200,new ResourceView<SalesFacts>(Ref(o.Company,"SalesOrder",o.Id.Value),result.Version.OpaqueValue,
            new(o.BusinessNumber.Value,Ref(o.Company,"CustomerRelationship",o.Relationship.Value),o.Finalization?.State.ToString() ?? (o.Commitment is null ? "Draft" : "Committed"),o.Source is null ? null : Ref(o.Company,"CustomerOrder",o.Source.Value),
                o.Lines.Select(l=>new SalesLineView(l.Id.Value,l.SourceLineId?.Value,l.Product.Value,Quantity(l.Quantity),l.Price is null ? null : new(l.Price.Amount.ToString(CultureInfo.InvariantCulture),l.Price.Currency.Value),Calculated(SalesOrderAmounts.Line(l)))).ToArray(),
                commitment is null ? null : new(commitment.Actor.Value,commitment.At,commitment.Party!.Kind.ToString(),commitment.Party.Id,
                    commitment.Lines.Select(l=>new CommittedSalesLineView(l.Id.Value,l.SourceLineId?.Value,l.Product.Value,l.ProductKind!.Value.ToString(),Quantity(l.Quantity),new(l.Price.Amount.ToString(CultureInfo.InvariantCulture),l.Price.Currency.Value))).ToArray(),Calculated(totals?.Discount)),
                o.Finalization is null?null:new(o.Finalization.State.ToString(),o.Finalization.Actor.Value,o.Finalization.At,o.Finalization.Reason),Calculated(SalesOrderAmounts.Total(o.Lines)),Calculated(totals?.Gross),Calculated(totals?.Discount),Calculated(totals?.Net))));
    }
    public async ValueTask<Outcome> DocumentAsync(string id, CancellationToken ct)
    {
        var (identity,failure)=await Authenticate(G12ReadResource.DeliveryDocument,ct); if(failure is not null) return failure;
        if(deliveries is null) return Error(503,"TechnicalFailure");
        DeliveryDocumentId typed; try { typed=new(id); } catch(ArgumentException) { return Error(400,"InvalidInput"); }
        var access=new Access(identity!);
        var result=await new ReadDeliveryHistory(access,access,deliveries).ByDocumentAsync(typed,ct);
        if(result.Code==DeliveryReadCode.NotFound) return Error(404,"NotFound");
        if(result.Code!=DeliveryReadCode.Success || result.Delivery is null || result.Document is null) return Error(503,"TechnicalFailure");
        var d=result.Delivery; var document=result.Document;
        return new(200,new DeliveryDocumentView(Ref(d.Company,"DeliveryDocument",document.Id.Value),document.Number.Value,
            Ref(d.Company,"Delivery",d.Id.Value),Ref(d.Company,"Fulfillment",d.Fulfillment.Value),d.Receiver,d.Actor.Value,d.Occurrence,
            Convert.ToBase64String(d.Destination.Content.ToArray()),d.Lines.Select(l=>new DeliveredLineView(l.LineId.Value,l.SalesOrderLineId,Quantity(l.Quantity))).ToArray()));
    }
}

// Not mapped or registered by the production host; only isolated tests explicitly register these.
[NonController, ApiController, Route("candidate/customer-orders")]
public sealed class CustomerOrderReadController(G12OrderReads reads) : ControllerBase
{
    [HttpGet("{id}")] public async Task<IActionResult> Get(string id, CancellationToken ct) { var r=await reads.CustomerAsync(id,ct); return StatusCode(r.Status,r.Body); }
}
[NonController, ApiController, Route("candidate/sales-orders")]
public sealed class SalesOrderReadController(G12OrderReads reads) : ControllerBase
{
    [HttpGet("{id}")] public async Task<IActionResult> Get(string id, CancellationToken ct) { var r=await reads.SalesAsync(id,ct); return StatusCode(r.Status,r.Body); }
}
[NonController, ApiController, Route("candidate/delivery-documents")]
public sealed class DeliveryDocumentReadController(G12OrderReads reads) : ControllerBase
{
    [HttpGet("{id}")] public async Task<IActionResult> Get(string id, CancellationToken ct) { var r=await reads.DocumentAsync(id,ct); return StatusCode(r.Status,r.Body); }
}
