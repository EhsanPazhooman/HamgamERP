using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Party;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Party.Contracts;
using Hamgam.Party.Domain;
using Hamgam.Product.Contracts;
using Hamgam.Product.Domain;
using Hamgam.Sales.Contracts;
using Hamgam.Sales.Domain;

namespace Hamgam.Application.Sales;

public interface ISalesOrderActionAuthorizer
{
    ValueTask<bool> CanMaintainAsync(IEffectiveContext context, CancellationToken ct);
    ValueTask<bool> CanAcceptAsync(IEffectiveContext context, CancellationToken ct);
}

// No CP-02 provider is supplied here. Unavailable must fail closed.
public interface ICustomerOrderAcceptancePrerequisites
{
    ValueTask<bool> IsSatisfiedAsync(IEffectiveContext context, CustomerOrder order, CancellationToken ct);
}
public enum CustomerOrderActionCode { Success, ContextUnavailable, Unauthorized, InvalidInput, NotFound, BusinessPrecondition, StaleConflict, IdempotencyConflict, InProgress, TechnicalFailure, UnknownOutcome, NotApplied }
public sealed record CustomerOrderActionResult(CustomerOrderActionCode Code, CustomerOrder? Order = null, bool Replayed = false, CustomerOrderVersion? Version = null);
public enum CustomerOrderEditKind { ChangeRelationship, AddLine, EditLine, DeleteLine }
public sealed record CustomerOrderEdit(CustomerOrderEditKind Kind, CustomerRelationshipReference? Relationship = null, CustomerOrderLine? Line = null, CustomerOrderLineId? LineId = null);

// The owner transaction must load and scope the authoritative aggregate, enforce version,
// perform validation within its consistency boundary and atomically commit the returned state.
public interface ICustomerOrderMaintenanceTransaction
{
    ValueTask<CustomerOrderActionResult> ExecuteAsync(CompanyId company, CustomerOrderId id, CustomerOrderVersion version,
        Func<CustomerOrder, CancellationToken, ValueTask<CustomerOrderActionResult>> change, CancellationToken ct);
}
// In addition to maintenance guarantees, the transaction must apply the approved C-M key
// semantics and atomically persist decision and recorded outcome. No production implementation exists.
public interface ICustomerOrderAcceptanceTransaction
{
    ValueTask<CustomerOrderActionResult> ExecuteAsync(CompanyId company, CustomerOrderId id, CustomerOrderVersion version, string key,
        Func<CustomerOrder, CancellationToken, ValueTask<CustomerOrderActionResult>> decide, CancellationToken ct);
    ValueTask<CustomerOrderActionResult> ExecuteAsync(CompanyId company, CustomerOrderId id, CustomerOrderVersion version, string key,
        Func<CustomerOrder, CancellationToken, ValueTask<CustomerOrderActionResult>> decide, CancellationToken ct, AcceptancePricing? pricing)
        => pricing is null ? ExecuteAsync(company,id,version,key,decide,ct) : throw new NotSupportedException("Acceptance pricing is unavailable.");
}

public sealed class CustomerOrderActions(IEffectiveContextAccessor? contexts, ISalesOrderActionAuthorizer? authorizer,
    ICustomerRelationshipStore relationships, IProductStore products, ICustomerOrderAcceptancePrerequisites? prerequisites,
    ICustomerOrderMaintenanceTransaction maintenance, ICustomerOrderAcceptanceTransaction acceptance, TimeProvider clock)
{
    private async ValueTask<IEffectiveContext?> Context(CancellationToken ct) => contexts is null ? null : await contexts.GetAsync(ct);
    private static bool SameState(CustomerOrder expected, CustomerOrder actual) =>
        expected.Id == actual.Id && expected.Company == actual.Company && expected.Relationship == actual.Relationship &&
        expected.BusinessNumber == actual.BusinessNumber && expected.State == actual.State && expected.Acceptance == actual.Acceptance &&
        expected.Rejection == actual.Rejection && AcceptancePricing.Equal(expected.Pricing,actual.Pricing) && expected.Lines.SequenceEqual(actual.Lines);
    private static CustomerOrderActionResult FailureOnly(CustomerOrderActionCode code) => code switch
    {
        CustomerOrderActionCode.ContextUnavailable or CustomerOrderActionCode.Unauthorized or CustomerOrderActionCode.InvalidInput or
        CustomerOrderActionCode.NotFound or CustomerOrderActionCode.BusinessPrecondition or CustomerOrderActionCode.StaleConflict or
        CustomerOrderActionCode.IdempotencyConflict or CustomerOrderActionCode.InProgress or CustomerOrderActionCode.TechnicalFailure or
        CustomerOrderActionCode.UnknownOutcome => new(code),
        _ => new(CustomerOrderActionCode.UnknownOutcome)
    };
    private async ValueTask<bool> RelationshipValid(CompanyId company, CustomerRelationshipReference reference, bool active, CancellationToken ct)
    {
        var relationship = await relationships.FindByIdAsync(company, new CustomerRelationshipId(reference.Value), ct);
        return relationship is not null && relationship.Company == company && relationship.Id.Value == reference.Value && (!active || relationship.CanAcceptNewOrder);
    }
    private async ValueTask<bool> ProductsValid(CompanyId company, CustomerOrder order, CancellationToken ct)
    {
        foreach (var line in order.Lines)
        {
            var product = await products.FindAsync(company, new ProductId(line.Product.Value), ct);
            if (product is null || product.Company != company || product.Id.Value != line.Product.Value) return false;
        }
        return true;
    }
    public async ValueTask<CustomerOrderActionResult> MaintainAsync(CustomerOrderId? id, CustomerOrderVersion? version, CustomerOrderEdit? edit, CancellationToken ct = default)
    {
        var context = await Context(ct);
        if (context?.Actor is null || context.Company is null) return new(CustomerOrderActionCode.ContextUnavailable);
        if (authorizer is null || !await authorizer.CanMaintainAsync(context, ct)) return new(CustomerOrderActionCode.Unauthorized);
        if (id is null || version is null || string.IsNullOrWhiteSpace(version.OpaqueValue) || edit is null) return new(CustomerOrderActionCode.InvalidInput);
        try
        {
            CustomerOrder? expected = null;
            var result = await maintenance.ExecuteAsync(context.Company, id, version, async (order, token) =>
            {
                if (order.Company != context.Company || order.Id != id) return new(CustomerOrderActionCode.NotFound);
                if (order.State != CustomerOrderState.Open) return new(CustomerOrderActionCode.BusinessPrecondition);
                CustomerOrder changed;
                try
                {
                    var material = edit.Line;
                    if (material is not null && edit.Kind is CustomerOrderEditKind.AddLine or CustomerOrderEditKind.EditLine)
                    {
                        var existing = order.Lines.SingleOrDefault(line => line.Id == material.Id && line.Product == material.Product);
                        var product = await products.FindAsync(context.Company, new ProductId(material.Product.Value), token);
                        // Quantity-only editing retains the original historical unit.
                        var unit = existing?.Quantity.Uom ?? product?.Uom;
                        if (unit is null || (existing is null && product?.Kind != ProductKind.Good)) return new(CustomerOrderActionCode.InvalidInput);
                        material = new CustomerOrderLine(material.Id, material.Product, new Quantity(material.Quantity.Amount, unit));
                    }
                    changed = edit.Kind switch
                    {
                        CustomerOrderEditKind.ChangeRelationship when edit.Relationship is not null => order.ChangeRelationship(edit.Relationship),
                        CustomerOrderEditKind.AddLine when material is not null => order.AddLine(material),
                        CustomerOrderEditKind.EditLine when material is not null => order.EditLine(material),
                        CustomerOrderEditKind.DeleteLine when edit.LineId is not null => order.DeleteLine(edit.LineId),
                        _ => throw new ArgumentException("Invalid edit.")
                    };
                }
                catch (ArgumentException) { return new(CustomerOrderActionCode.InvalidInput); }
                if (!await RelationshipValid(context.Company, changed.Relationship, false, token) || !await ProductsValid(context.Company, changed, token)) return new(CustomerOrderActionCode.InvalidInput);
                expected = changed;
                return new(CustomerOrderActionCode.Success, changed);
            }, ct);
            if (result.Code == CustomerOrderActionCode.Success && (expected is null || result.Order is null || !SameState(expected, result.Order))) return new(CustomerOrderActionCode.UnknownOutcome);
            return result.Code == CustomerOrderActionCode.Success ? result : FailureOnly(result.Code);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception) { return new(CustomerOrderActionCode.UnknownOutcome); }
    }
    public async ValueTask<CustomerOrderActionResult> AcceptAsync(CustomerOrderId? id, CustomerOrderVersion? version, string? key, CancellationToken ct = default, AcceptancePricing? pricing=null)
    {
        var context = await Context(ct);
        if (context?.Actor is null || context.Company is null) return new(CustomerOrderActionCode.ContextUnavailable);
        if (authorizer is null || !await authorizer.CanAcceptAsync(context, ct)) return new(CustomerOrderActionCode.Unauthorized);
        if (id is null || version is null || string.IsNullOrWhiteSpace(version.OpaqueValue) || string.IsNullOrWhiteSpace(key)) return new(CustomerOrderActionCode.InvalidInput);
        try
        {
            CustomerOrder? expected = null;
            var decisionInvoked = false;
            var result = await acceptance.ExecuteAsync(context.Company, id, version, key, async (order, token) =>
            {
                decisionInvoked = true;
                if (order.Company != context.Company || order.Id != id) return new(CustomerOrderActionCode.NotFound);
                if (order.State != CustomerOrderState.Open || order.Lines.Count == 0) return new(CustomerOrderActionCode.BusinessPrecondition);
                if (prerequisites is null) return new(CustomerOrderActionCode.TechnicalFailure);
                if (!await RelationshipValid(context.Company, order.Relationship, true, token) || !await ProductsValid(context.Company, order, token) || !await prerequisites.IsSatisfiedAsync(context, order, token)) return new(CustomerOrderActionCode.BusinessPrecondition);
                try { expected = order.Accept(context.Actor, clock.GetUtcNow(),pricing); }
                catch (ArgumentException) { return new(CustomerOrderActionCode.InvalidInput); }
                return new(CustomerOrderActionCode.Success, expected);
            }, ct,pricing);
            if (result.Code == CustomerOrderActionCode.NotApplied)
                return new(decisionInvoked ? CustomerOrderActionCode.UnknownOutcome : CustomerOrderActionCode.NotApplied);
            if (result.Code == CustomerOrderActionCode.Success && (result.Version is null || string.IsNullOrWhiteSpace(result.Version.OpaqueValue) || result.Order is null || result.Order.Company != context.Company || result.Order.Id != id || result.Order.State != CustomerOrderState.Accepted || result.Order.Acceptance?.Actor != context.Actor || !AcceptancePricing.Equal(result.Order.Pricing,pricing) || (result.Replayed && decisionInvoked) || (!result.Replayed && (expected is null || !SameState(expected, result.Order))))) return new(CustomerOrderActionCode.UnknownOutcome);
            return result.Code == CustomerOrderActionCode.Success ? result : FailureOnly(result.Code);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception) { return new(CustomerOrderActionCode.UnknownOutcome); }
    }
}
