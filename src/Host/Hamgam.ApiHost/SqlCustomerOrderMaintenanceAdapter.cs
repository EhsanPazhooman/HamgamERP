using System.Data.Common;
using Hamgam.Application.Sales;
using Hamgam.Application.Party;
using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Contracts;
using Hamgam.Sales.Domain;
using Hamgam.Sales.Persistence;

// A deployment must provide an authoritative implementation that reads each
// relevant owner within this exact transaction and holds validity through commit.
// No implementation or production registration is supplied here.
public interface ICustomerOrderMaintenanceReferenceValidator
{
    Task<bool> ValidateAsync(DbTransaction transaction, CustomerOrder order, CancellationToken ct);
}

// Applicable CP-02 facts must remain valid in the same transaction.
public interface ICustomerOrderAcceptanceCoordinator
{
    Task<bool> ValidateAsync(DbTransaction transaction,CompanyId company,CustomerOrder accepted,CancellationToken ct);
}

public sealed class SqlCustomerOrderAcceptanceCoordinator(SqlCheckpointApprovalPolicy policy) : ICustomerOrderAcceptanceCoordinator
{
    public Task<bool> ValidateAsync(DbTransaction transaction,CompanyId company,CustomerOrder accepted,CancellationToken ct)
        => accepted.Company==company && accepted.State==CustomerOrderState.Accepted && accepted.Acceptance is not null
            ? policy.IsEligibleAsync(transaction,company,"SAL-04",ct,customer:accepted) : Task.FromResult(false);
}

public sealed class SqlCustomerOrderAcceptanceAdapter(SqlCustomerOrderMaintenance writer,IEffectiveContextAccessor contexts,ICustomerOrderAcceptanceCoordinator coordinator,SqlCustomerOrderMaintenanceReferenceValidator references,bool checkpointGoodOnly=false) : ICustomerOrderAcceptanceTransaction
{
    public async ValueTask<CustomerOrderActionResult> ExecuteAsync(CompanyId company,CustomerOrderId id,CustomerOrderVersion version,string key,
        Func<CustomerOrder,CancellationToken,ValueTask<CustomerOrderActionResult>> decide,CancellationToken ct)
        => await ExecuteAsync(company,id,version,key,decide,ct,null);
    public async ValueTask<CustomerOrderActionResult> ExecuteAsync(CompanyId company,CustomerOrderId id,CustomerOrderVersion version,string key,
        Func<CustomerOrder,CancellationToken,ValueTask<CustomerOrderActionResult>> decide,CancellationToken ct,AcceptancePricing? pricing)
    {
        var context=await contexts.GetAsync(ct);
        if(context?.Actor is null || context.Company!=company) return new(CustomerOrderActionCode.ContextUnavailable);
        var actor=context.Actor; CustomerOrderActionResult? rejected=null; bool priceChanged=false;
        var result=await writer.AcceptAsync(company,actor,id,version,key,
            (tx,token)=>Task.FromResult(true),
            async (order,token)=> { var outcome=await decide(order,token); if(outcome.Code!=CustomerOrderActionCode.Success || outcome.Order?.Acceptance?.Actor!=actor) { rejected=outcome.Code==CustomerOrderActionCode.Success?new(CustomerOrderActionCode.UnknownOutcome):new(outcome.Code); return null; } return outcome.Order; },
            async (tx,order,token)=> {
                if(pricing is not null) foreach(var line in order.Lines) {
                    var current=await references.ReadSalesPriceAsync(tx,company,line.Product,token);
                    if(current!=pricing.Price(line.Id)){priceChanged=true;return false;}
                }
                return await references.ValidateAcceptanceAsync(tx,order,token,requireGood:checkpointGoodOnly) && await coordinator.ValidateAsync(tx,company,order,token);
            },
            (tx,order,resultVersion,token)=>Task.CompletedTask,ct,pricing);
        return result.Status switch {
            SqlMaintenanceStatus.Committed when result.Order is not null && result.Version is not null=>new(CustomerOrderActionCode.Success,result.Order,Version:result.Version),
            SqlMaintenanceStatus.Replayed when result.Order is not null && result.Version is not null && result.Order.Acceptance?.Actor==actor=>new(CustomerOrderActionCode.Success,result.Order,true,result.Version),
            SqlMaintenanceStatus.IdempotencyConflict=>new(CustomerOrderActionCode.IdempotencyConflict),
            SqlMaintenanceStatus.NotApplied=>new(CustomerOrderActionCode.NotApplied),
            SqlMaintenanceStatus.InProgress=>new(CustomerOrderActionCode.InProgress),
            SqlMaintenanceStatus.NotFound=>new(CustomerOrderActionCode.NotFound),SqlMaintenanceStatus.Stale=>new(CustomerOrderActionCode.StaleConflict),
            SqlMaintenanceStatus.Rejected when rejected?.Code==CustomerOrderActionCode.Success && (rejected.Version is null || string.IsNullOrWhiteSpace(rejected.Version.OpaqueValue))=>new(CustomerOrderActionCode.UnknownOutcome),
            SqlMaintenanceStatus.Rejected=>rejected??new(CustomerOrderActionCode.BusinessPrecondition),SqlMaintenanceStatus.InvalidReference=>new(priceChanged?CustomerOrderActionCode.StaleConflict:CustomerOrderActionCode.BusinessPrecondition),
            SqlMaintenanceStatus.TechnicalFailure=>new(CustomerOrderActionCode.TechnicalFailure),_=>new(CustomerOrderActionCode.UnknownOutcome) };
    }
}

public sealed class SqlCustomerOrderMaintenanceAdapter(SqlCustomerOrderMaintenance writer,
    ICustomerOrderMaintenanceReferenceValidator validator) : ICustomerOrderMaintenanceTransaction
{
    public async ValueTask<CustomerOrderActionResult> ExecuteAsync(CompanyId company, CustomerOrderId id, CustomerOrderVersion version,
        Func<CustomerOrder, CancellationToken, ValueTask<CustomerOrderActionResult>> change, CancellationToken ct)
    {
        CustomerOrderActionResult? rejected = null;
        var result = await writer.ExecuteAsync(company, id, version, async (current, token) =>
        {
            var outcome = await change(current, token);
            if (outcome.Code == CustomerOrderActionCode.Success && outcome.Order is not null) return outcome.Order;
            rejected = outcome.Code == CustomerOrderActionCode.Success ? new(CustomerOrderActionCode.UnknownOutcome) : new(outcome.Code);
            return null;
        }, validator.ValidateAsync, ct);
        return result.Status switch
        {
            SqlMaintenanceStatus.Committed when result.Order is not null => new(CustomerOrderActionCode.Success, result.Order),
            SqlMaintenanceStatus.NotFound => new(CustomerOrderActionCode.NotFound),
            SqlMaintenanceStatus.Stale => new(CustomerOrderActionCode.StaleConflict),
            SqlMaintenanceStatus.Rejected => rejected ?? new(CustomerOrderActionCode.BusinessPrecondition),
            SqlMaintenanceStatus.InvalidReference => new(CustomerOrderActionCode.InvalidInput),
            SqlMaintenanceStatus.TechnicalFailure => new(CustomerOrderActionCode.TechnicalFailure),
            _ => new(CustomerOrderActionCode.UnknownOutcome)
        };
    }
}
